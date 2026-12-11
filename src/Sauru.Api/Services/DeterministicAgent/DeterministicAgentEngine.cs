using System.Globalization;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Services.DeterministicAgent;

/// <summary>
/// Full deterministic NLU + tool-orchestration engine used when LLM_API_KEY is absent
/// or the external provider fails. Parses diverse PT-BR human utterances, validates cross-CIR
/// RBAC permissions, invokes official forecast/simulation services selectively, enforces RN-08,
/// maintains lightweight multi-turn context, and returns contextual follow-up suggestions.
/// </summary>
public sealed class DeterministicAgentEngine(
    IForecastService forecastService,
    ISimulationService simulationService,
    Func<AgentSuggestedActionDto?, string, string, string, CancellationToken, Task<(AgentSuggestedActionDto? Action, bool GuardrailApplied, string Reply)>> guardrailValidator,
    Func<RegionalOverviewResponse, AgentToolTraceDto> buildRegionalTrace,
    Func<string, string, string, IReadOnlyList<ReceiverMunicipalityDto>, AgentToolTraceDto> buildReceiversTrace,
    Func<TransferSimulationResponse, AgentToolTraceDto> buildSimulationTrace)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public async Task<AgentChatResponse> ExecuteAsync(
        string userMessage,
        string activeRegionId,
        string activeReferenceMonth,
        string activeBedType,
        string? activeOriginMunicipalityId,
        AgentConversationContextDto? previousContext,
        IReadOnlySet<string>? allowedRegionCodes,
        CancellationToken ct)
    {
        var trace = new List<AgentToolTraceDto>();

        // 1. Normalize human utterance
        var normalized = TextNormalizer.Normalize(userMessage);

        // 2. Load lightweight catalog & region list for entity matching (fallback gracefully if test double omits them)
        var regions = await SafeGetRegionsAsync(activeBedType, activeReferenceMonth, ct);
        var catalog = await SafeGetCatalogAsync(ct);

        // Ensure current region municipalities are always available even when GetMunicipalityCatalogAsync returns empty (e.g. minimal unit-test fakes)
        RegionalOverviewResponse? activeOverviewCache = null;
        if (catalog.Count == 0)
        {
            activeOverviewCache = await SafeGetOverviewAsync(activeRegionId, activeBedType, activeReferenceMonth, ct);
            if (activeOverviewCache is not null)
            {
                catalog = activeOverviewCache.Municipalities
                    .Select(m => new MunicipalityLookupDto(
                        m.MunicipalityId,
                        m.Name,
                        m.HealthRegionId,
                        m.HealthRegionName,
                        m.MacroRegionName))
                    .ToList();

                if (regions.Count == 0)
                    regions = [activeOverviewCache.Region];
            }
        }

        // 3. Extract entities & classify intent
        var entities = EntityExtractor.Extract(normalized, catalog, regions, activeRegionId, activeReferenceMonth);
        var classified = IntentClassifier.Classify(normalized, entities, previousContext);

        // 4. Handle zero-tool conversational / conceptual intents immediately
        if (classified.Primary == AgentIntent.FarewellThanks)
        {
            return new AgentChatResponse(
                Reply: DeterministicResponseBuilder.BuildFarewell(),
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: ["Ver alertas críticos da região", "Simular remanejamento seguro"],
                ConversationContext: previousContext);
        }

        if (classified.Primary == AgentIntent.ExplainRuleOrConcept)
        {
            var explainReply = DeterministicResponseBuilder.PrependGreetingIfNeeded(
                DeterministicResponseBuilder.BuildRuleExplanation(entities.ExplainTopic),
                normalized.StartsWithGreeting);

            return new AgentChatResponse(
                Reply: explainReply,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: ["Ver alertas críticos da região", "Quais municípios têm folga segura?"],
                ConversationContext: previousContext);
        }

        // 5. Resolve effective parameters (utterance > previous turn on follow-up > active screen)
        var effectiveBedType = entities.RequestedBedType
            ?? (classified.UsedPreviousContext ? previousContext?.LastBedType : null)
            ?? activeBedType;

        var effectiveMonth = entities.RequestedReferenceMonth
            ?? (classified.UsedPreviousContext ? previousContext?.LastReferenceMonth : null)
            ?? activeReferenceMonth;

        var requestedRegionId = entities.RequestedRegionId
            ?? (classified.UsedPreviousContext && entities.MentionedMunicipalities.Count == 0
                ? previousContext?.LastRegionId
                : null);

        var targetRegionId = !string.IsNullOrWhiteSpace(requestedRegionId)
            ? requestedRegionId
            : activeRegionId;

        var activeRegionName = regions.FirstOrDefault(r => string.Equals(r.RegionId, activeRegionId, StringComparison.Ordinal))?.Name
            ?? activeOverviewCache?.Region.Name
            ?? activeRegionId;

        // 6. Enforce RBAC for cross-CIR entities mentioned in free text (RN-11/RN-12)
        if (allowedRegionCodes is not null)
        {
            var unauthorizedMunicipality = entities.MentionedMunicipalities
                .FirstOrDefault(m => !allowedRegionCodes.Contains(m.HealthRegionId));

            if (unauthorizedMunicipality is not null)
            {
                var deniedReply = DeterministicResponseBuilder.BuildCrossRegionAccessDenied(
                    $"{unauthorizedMunicipality.Name} (CIR {unauthorizedMunicipality.HealthRegionId} · {unauthorizedMunicipality.HealthRegionName})",
                    activeRegionId,
                    activeRegionName);

                return new AgentChatResponse(
                    Reply: deniedReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: [$"Como está a CIR {activeRegionName}?", "Quais alertas críticos temos aqui?"],
                    ConversationContext: previousContext);
            }

            if (!allowedRegionCodes.Contains(targetRegionId))
            {
                var targetName = entities.RequestedRegionName
                    ?? regions.FirstOrDefault(r => string.Equals(r.RegionId, targetRegionId, StringComparison.Ordinal))?.Name
                    ?? targetRegionId;

                var deniedReply = DeterministicResponseBuilder.BuildCrossRegionAccessDenied(
                    $"CIR {targetRegionId} ({targetName})",
                    activeRegionId,
                    activeRegionName);

                return new AgentChatResponse(
                    Reply: deniedReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: [$"Como está a CIR {activeRegionName}?", "Quais alertas críticos temos aqui?"],
                    ConversationContext: previousContext);
            }
        }

        // Helper to fetch regional overview with trace deduplication
        async Task<RegionalOverviewResponse> LoadOverviewAsync(string regId, string bType, string month)
        {
            if (activeOverviewCache is not null
                && string.Equals(activeOverviewCache.Region.RegionId, regId, StringComparison.Ordinal)
                && string.Equals(activeOverviewCache.BedType, bType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(activeOverviewCache.ReferenceMonth, month, StringComparison.Ordinal))
            {
                trace.Add(buildRegionalTrace(activeOverviewCache));
                return activeOverviewCache;
            }

            var loaded = await forecastService.GetRegionalOverviewAsync(regId, bType, month, ct);
            trace.Add(buildRegionalTrace(loaded));
            return loaded;
        }

        // Helper to attach cross-CIR switch suggestion when the user asked about a different authorized CIR
        (string Reply, AgentSuggestedRegionDto? SwitchHint) FinalizeCrossRegion(
            string reply,
            RegionalOverviewResponse queriedOverview)
        {
            var isDifferentRegion = !string.Equals(queriedOverview.Region.RegionId, activeRegionId, StringComparison.Ordinal);
            var decorated = DeterministicResponseBuilder.PrependGreetingIfNeeded(reply, normalized.StartsWithGreeting);

            if (!isDifferentRegion)
                return (decorated, null);

            var withHint = DeterministicResponseBuilder.AppendEnvironmentSwitchHint(
                decorated,
                activeRegionId,
                activeRegionName,
                queriedOverview.Region.RegionId,
                queriedOverview.Region.Name);

            return (withHint, new AgentSuggestedRegionDto(queriedOverview.Region.RegionId, queriedOverview.Region.Name));
        }

        // 7. Route by Primary Intent
        switch (classified.Primary)
        {
            case AgentIntent.Greeting:
            {
                var ov = await SafeGetOverviewAsync(activeRegionId, effectiveBedType, effectiveMonth, ct);
                var reply = DeterministicResponseBuilder.BuildGreeting(ov, effectiveBedType);
                var suggestions = BuildDefaultSuggestions(ov);
                return new AgentChatResponse(
                    Reply: reply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: suggestions,
                    ConversationContext: previousContext);
            }

            case AgentIntent.HelpCapabilities:
            {
                var ov = await SafeGetOverviewAsync(activeRegionId, effectiveBedType, effectiveMonth, ct);
                var reply = DeterministicResponseBuilder.BuildHelpCapabilities(ov, effectiveBedType);
                return new AgentChatResponse(
                    Reply: reply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: BuildDefaultSuggestions(ov),
                    ConversationContext: previousContext);
            }

            case AgentIntent.OutOfScopeOrAmbiguous:
            {
                var ov = await SafeGetOverviewAsync(activeRegionId, effectiveBedType, effectiveMonth, ct);
                var reply = DeterministicResponseBuilder.BuildOutOfScopeOrAmbiguous(ov, effectiveBedType);
                return new AgentChatResponse(
                    Reply: reply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: BuildDefaultSuggestions(ov),
                    ConversationContext: previousContext);
            }

            case AgentIntent.MacroRegionPanorama:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);
                var reply = DeterministicResponseBuilder.BuildMacroRegionPanorama(ov, effectiveBedType);
                var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);
                var nextCtx = BuildContext(AgentIntent.MacroRegionPanorama, ov.Region.RegionId, null, null, effectiveBedType, null, effectiveMonth, null);

                return new AgentChatResponse(
                    Reply: finalReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: ["Ver alertas críticos da região", "Comparar leitos clínicos"],
                    SuggestedRegionSwitch: switchHint,
                    ConversationContext: nextCtx);
            }

            case AgentIntent.MunicipalityStatusDetail:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);
                var target = ResolveTargetMunicipality(ov, entities, previousContext, activeOriginMunicipalityId, preferOrigin: true);
                if (target is null)
                    return BuildNoBedsResponse(ov, effectiveBedType, entities.MentionedMunicipalities.FirstOrDefault()?.Name, trace, previousContext, FinalizeCrossRegion);

                var detail = await SafeGetMunicipalityDetailAsync(target.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                IReadOnlyList<ReceiverMunicipalityDto>? receivers = null;
                if (target.CurrentIndicator.OccupancyRate >= OccupancyCalculator.AttentionThreshold)
                {
                    receivers = await simulationService.GetReceiversAsync(target.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                    trace.Add(buildReceiversTrace(target.MunicipalityId, target.Name, effectiveBedType, receivers));
                }

                var reply = DeterministicResponseBuilder.BuildMunicipalityDetail(target, detail, receivers, effectiveBedType);
                var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);

                var otherBedLabel = string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                    ? "UTI Adulto"
                    : "leito clínico";
                var suggestions = new List<string>
                {
                    $"Previsão de 7 dias para {target.Name}",
                    $"E em {otherBedLabel}?"
                };
                if (receivers is { Count: > 0 })
                    suggestions.Insert(0, $"Simular transferência de {target.Name} para {receivers[0].MunicipalityName}");
                else
                    suggestions.Add($"Quanto {target.Name} aguenta sem bater 85%?");

                var nextCtx = BuildContext(
                    AgentIntent.MunicipalityStatusDetail,
                    ov.Region.RegionId,
                    target.MunicipalityId,
                    receivers?.FirstOrDefault()?.MunicipalityId,
                    effectiveBedType,
                    null,
                    effectiveMonth,
                    receivers?.Select(r => r.MunicipalityId).ToList());

                return new AgentChatResponse(
                    Reply: finalReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: suggestions.Take(3).ToList(),
                    SuggestedRegionSwitch: switchHint,
                    ConversationContext: nextCtx);
            }

            case AgentIntent.Forecast7Days:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);
                var target = ResolveTargetMunicipality(ov, entities, previousContext, activeOriginMunicipalityId, preferOrigin: true);
                if (target is null)
                    return BuildNoBedsResponse(ov, effectiveBedType, entities.MentionedMunicipalities.FirstOrDefault()?.Name, trace, previousContext, FinalizeCrossRegion);

                var effectiveHorizon = entities.ForecastHorizonDays
                    ?? (classified.UsedPreviousContext ? previousContext?.LastForecastHorizonDays : null)
                    ?? 7;

                var forecast = await SafeGetMunicipalityForecastAsync(ov.Region.RegionId, target.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                ReceiverMunicipalityDto? closestReceiver = null;
                if (target.CurrentIndicator.OccupancyRate > OccupancyCalculator.CriticalThreshold
                    || (forecast?.Forecast7dIndicator.OccupancyRate ?? target.Forecast7dIndicator.OccupancyRate) > OccupancyCalculator.CriticalThreshold)
                {
                    var receivers = await simulationService.GetReceiversAsync(target.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                    trace.Add(buildReceiversTrace(target.MunicipalityId, target.Name, effectiveBedType, receivers));
                    closestReceiver = receivers.FirstOrDefault(r => r.SafeReceptionCapacity > 0) ?? receivers.FirstOrDefault();
                }

                var reply = DeterministicResponseBuilder.BuildForecast7Days(target, forecast, effectiveBedType, effectiveHorizon, closestReceiver);
                var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);

                var otherBedPrompt = string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                    ? "E na UTI Adulto?"
                    : "E nos leitos clínicos?";
                var suggestions = new List<string>();
                if (closestReceiver is not null)
                    suggestions.Add($"Simular transferência de {target.Name} para {closestReceiver.MunicipalityName}");
                else
                    suggestions.Add($"Receptores viáveis para {target.Name}");
                suggestions.Add(otherBedPrompt);
                suggestions.Add($"Diagnóstico completo de {target.Name}");

                var nextCtx = BuildContext(
                    AgentIntent.Forecast7Days,
                    ov.Region.RegionId,
                    target.MunicipalityId,
                    closestReceiver?.MunicipalityId,
                    effectiveBedType,
                    null,
                    effectiveMonth,
                    closestReceiver is not null ? [closestReceiver.MunicipalityId] : null,
                    effectiveHorizon);

                return new AgentChatResponse(
                    Reply: finalReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: suggestions.Take(3).ToList(),
                    SuggestedRegionSwitch: switchHint,
                    ConversationContext: nextCtx);
            }

            case AgentIntent.FindReceivers:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);
                var origin = ResolveTargetMunicipality(ov, entities, previousContext, activeOriginMunicipalityId, preferOrigin: true);
                if (origin is null)
                    return BuildNoBedsResponse(ov, effectiveBedType, entities.MentionedMunicipalities.FirstOrDefault()?.Name, trace, previousContext, FinalizeCrossRegion);

                var receivers = await simulationService.GetReceiversAsync(origin.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                trace.Add(buildReceiversTrace(origin.MunicipalityId, origin.Name, effectiveBedType, receivers));

                var reply = DeterministicResponseBuilder.BuildReceiversList(origin, receivers, effectiveBedType);
                var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);

                var suggestions = new List<string>();
                if (receivers.Count > 0)
                {
                    var top = receivers[0];
                    var optBeds = ComputeOptimalSafeBedCount(origin.CurrentIndicator, origin.Forecast7dIndicator, top.SafeReceptionCapacity);
                    suggestions.Add($"Simular {optBeds} leito(s) de {origin.Name} para {top.MunicipalityName}");
                    if (receivers.Count > 1)
                        suggestions.Add($"Simular transferência para {receivers[1].MunicipalityName}");
                }
                suggestions.Add($"Ver previsão de 7 dias para {origin.Name}");

                var nextCtx = BuildContext(
                    AgentIntent.FindReceivers,
                    ov.Region.RegionId,
                    origin.MunicipalityId,
                    receivers.FirstOrDefault()?.MunicipalityId,
                    effectiveBedType,
                    null,
                    effectiveMonth,
                    receivers.Select(r => r.MunicipalityId).ToList());

                return new AgentChatResponse(
                    Reply: finalReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: suggestions.Take(3).ToList(),
                    SuggestedRegionSwitch: switchHint,
                    ConversationContext: nextCtx);
            }

            case AgentIntent.CapacityLimitQuery:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);
                var target = ResolveTargetMunicipality(ov, entities, previousContext, activeOriginMunicipalityId, preferOrigin: false);
                if (target is null)
                    return BuildNoBedsResponse(ov, effectiveBedType, entities.MentionedMunicipalities.FirstOrDefault()?.Name, trace, previousContext, FinalizeCrossRegion);

                var (maxSafe, rateAtMax) = ComputeMaxSafeInbound(target.CurrentIndicator);
                var reply = DeterministicResponseBuilder.BuildCapacityLimitReply(target, maxSafe, rateAtMax, effectiveBedType);
                var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);

                var suggestions = new List<string>();
                if (maxSafe > 0)
                    suggestions.Add($"Simular {Math.Min(2, maxSafe)} leito(s) para {target.Name}");
                suggestions.Add($"Diagnóstico completo de {target.Name}");
                suggestions.Add("Ver alertas críticos da região");

                var nextCtx = BuildContext(AgentIntent.CapacityLimitQuery, ov.Region.RegionId, null, target.MunicipalityId, effectiveBedType, maxSafe > 0 ? maxSafe : null, effectiveMonth, null);

                return new AgentChatResponse(
                    Reply: finalReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: suggestions.Take(3).ToList(),
                    SuggestedRegionSwitch: switchHint,
                    ConversationContext: nextCtx);
            }

            case AgentIntent.CompareMunicipalitiesOrBedTypes:
            {
                var ov = await LoadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);

                if (entities.CompareBothBedTypes)
                {
                    var target = ResolveTargetMunicipality(ov, entities, previousContext, activeOriginMunicipalityId, preferOrigin: true);
                    if (target is null)
                        return BuildNoBedsResponse(ov, effectiveBedType, entities.MentionedMunicipalities.FirstOrDefault()?.Name, trace, previousContext, FinalizeCrossRegion);

                    var detail = await SafeGetMunicipalityDetailAsync(target.MunicipalityId, effectiveBedType, effectiveMonth, ct);
                    BedOccupancyIndicatorDto icuInd;
                    BedOccupancyIndicatorDto clinInd;

                    if (detail is not null)
                    {
                        icuInd = detail.AdultIcuIndicator;
                        clinInd = detail.ClinicalIndicator;
                    }
                    else
                    {
                        var otherType = string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                            ? BedTypes.AdultIcu
                            : BedTypes.Clinical;
                        var otherOv = await SafeGetOverviewAsync(ov.Region.RegionId, otherType, effectiveMonth, ct);
                        var otherMun = otherOv?.Municipalities.FirstOrDefault(m =>
                            string.Equals(m.MunicipalityId, target.MunicipalityId, StringComparison.OrdinalIgnoreCase));
                        var emptyOther = new BedOccupancyIndicatorDto(otherType, 0, 0, 0, 0, OccupancyStatuses.Normal, "CNES", false);

                        icuInd = string.Equals(effectiveBedType, BedTypes.AdultIcu, StringComparison.OrdinalIgnoreCase)
                            ? target.CurrentIndicator
                            : otherMun?.CurrentIndicator ?? emptyOther;
                        clinInd = string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                            ? target.CurrentIndicator
                            : otherMun?.CurrentIndicator ?? emptyOther;
                    }

                    var reply = DeterministicResponseBuilder.BuildCompareBedTypes(target, icuInd, clinInd);
                    var (finalReply, switchHint) = FinalizeCrossRegion(reply, ov);
                    var nextCtx = BuildContext(AgentIntent.CompareMunicipalitiesOrBedTypes, ov.Region.RegionId, target.MunicipalityId, null, effectiveBedType, null, effectiveMonth, null);

                    return new AgentChatResponse(
                        Reply: finalReply,
                        Mode: "local_fallback",
                        ToolsExecuted: trace,
                        SuggestedAction: null,
                        GuardrailApplied: false,
                        FollowUpSuggestions: [$"Simular transferência a partir de {target.Name}", $"Previsão de 7 dias para {target.Name}"],
                        SuggestedRegionSwitch: switchHint,
                        ConversationContext: nextCtx);
                }

                // Compare mentioned municipalities (or full regional ranking)
                var compared = new List<MunicipalityDto>();
                if (entities.MentionedMunicipalities.Count >= 2)
                {
                    foreach (var lookup in entities.MentionedMunicipalities)
                    {
                        var inOv = ov.Municipalities.FirstOrDefault(m =>
                            string.Equals(m.MunicipalityId, lookup.MunicipalityId, StringComparison.OrdinalIgnoreCase));
                        if (inOv is not null)
                        {
                            compared.Add(inOv);
                        }
                        else
                        {
                            var otherOv = await SafeGetOverviewAsync(lookup.HealthRegionId, effectiveBedType, effectiveMonth, ct);
                            var found = otherOv?.Municipalities.FirstOrDefault(m =>
                                string.Equals(m.MunicipalityId, lookup.MunicipalityId, StringComparison.OrdinalIgnoreCase));
                            if (found is not null)
                                compared.Add(found);
                        }
                    }
                }

                if (compared.Count == 0)
                    compared = ov.Municipalities.ToList();

                var compReply = DeterministicResponseBuilder.BuildCompareMunicipalities(
                    ov,
                    compared,
                    effectiveBedType,
                    entities.RankingMetric,
                    entities.RankingOrder);
                var (finalCompReply, compSwitchHint) = FinalizeCrossRegion(compReply, ov);
                var topRisk = compared.OrderByDescending(m => m.CurrentIndicator.OccupancyRate).FirstOrDefault();
                var compSuggestions = new List<string>();
                if (entities.RankingMetric == RankingMetric.TotalCapacity)
                    compSuggestions.Add("Qual município com maior lotação?");
                else
                    compSuggestions.Add("Qual município com menor capacidade?");
                if (topRisk is not null)
                    compSuggestions.Add($"Diagnóstico de {topRisk.Name}");
                compSuggestions.Add("Ver panorama de Santa Catarina");

                var compCtx = BuildContext(AgentIntent.CompareMunicipalitiesOrBedTypes, ov.Region.RegionId, topRisk?.MunicipalityId, null, effectiveBedType, null, effectiveMonth, null);

                return new AgentChatResponse(
                    Reply: finalCompReply,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: compSuggestions.Take(3).ToList(),
                    SuggestedRegionSwitch: compSwitchHint,
                    ConversationContext: compCtx);
            }

            case AgentIntent.SimulateSpecificTransfer:
            {
                return await ExecuteSpecificSimulationAsync(
                    targetRegionId,
                    effectiveBedType,
                    effectiveMonth,
                    activeOriginMunicipalityId,
                    entities,
                    previousContext,
                    classified.UsedPreviousContext,
                    LoadOverviewAsync,
                    FinalizeCrossRegion,
                    trace,
                    ct);
            }

            case AgentIntent.RecommendTransfer:
            case AgentIntent.RegionalOverviewAndAlerts:
            default:
            {
                return await ExecuteRegionalOrRecommendationAsync(
                    classified.Primary,
                    targetRegionId,
                    effectiveBedType,
                    effectiveMonth,
                    activeOriginMunicipalityId,
                    entities,
                    previousContext,
                    LoadOverviewAsync,
                    FinalizeCrossRegion,
                    trace,
                    ct);
            }
        }
    }

    private async Task<AgentChatResponse> ExecuteSpecificSimulationAsync(
        string targetRegionId,
        string effectiveBedType,
        string effectiveMonth,
        string? activeOriginMunicipalityId,
        ExtractedEntities entities,
        AgentConversationContextDto? previousContext,
        bool isFollowUp,
        Func<string, string, string, Task<RegionalOverviewResponse>> loadOverviewAsync,
        Func<string, RegionalOverviewResponse, (string Reply, AgentSuggestedRegionDto? SwitchHint)> finalizeCrossRegion,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        // If explicit origin municipality belongs to a different region, align targetRegionId to origin's CIR
        if (entities.OriginMunicipality is not null)
            targetRegionId = entities.OriginMunicipality.HealthRegionId;
        else if (entities.DestinationMunicipality is not null && entities.RequestedRegionId is null)
            targetRegionId = entities.DestinationMunicipality.HealthRegionId;

        var ov = await loadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);

        // Resolve Origin
        MunicipalityDto? origin = null;
        if (entities.OriginMunicipality is not null)
        {
            origin = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, entities.OriginMunicipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));
        }

        if (origin is null && !string.IsNullOrWhiteSpace(previousContext?.LastOriginId))
        {
            origin = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, previousContext.LastOriginId, StringComparison.OrdinalIgnoreCase));
        }

        if (origin is null && !string.IsNullOrWhiteSpace(activeOriginMunicipalityId))
        {
            origin = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, activeOriginMunicipalityId, StringComparison.OrdinalIgnoreCase));
        }

        if (origin is null)
        {
            var topAlert = ov.Alerts.FirstOrDefault();
            origin = topAlert is not null
                ? ov.Municipalities.FirstOrDefault(m => string.Equals(m.MunicipalityId, topAlert.MunicipalityId, StringComparison.OrdinalIgnoreCase))
                : ov.Municipalities.FirstOrDefault(m => !string.Equals(m.MunicipalityId, entities.DestinationMunicipality?.MunicipalityId, StringComparison.OrdinalIgnoreCase));
        }

        if (origin is null)
            return BuildNoBedsResponse(ov, effectiveBedType, entities.OriginMunicipality?.Name, trace, previousContext, finalizeCrossRegion);

        // If the user swapped bed type via follow-up ("E nos leitos clínicos?") without forcing a transfer
        // and the origin municipality is already operating comfortably in Normal range (< 75%), avoid recommending an unnecessary transfer.
        var isBedTypeSwapOnly = isFollowUp
            && entities.RequestedBedType is not null
            && !entities.MentionsExplicitTransferAction
            && !entities.RequestedBedCount.HasValue
            && !entities.BedCountDelta.HasValue
            && !entities.WantsNextReceiver;

        if (isBedTypeSwapOnly && origin.CurrentIndicator.OccupancyRate < OccupancyCalculator.AttentionThreshold)
        {
            var noNeedReply = DeterministicResponseBuilder.BuildNormalBedTypeNoTransferNeeded(origin, effectiveBedType);
            var (finalNoNeed, switchHintNoNeed) = finalizeCrossRegion(noNeedReply, ov);
            var otherBedLabel = string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                ? "UTI Adulto"
                : "leitos clínicos";
            return new AgentChatResponse(
                Reply: finalNoNeed,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions:
                [
                    $"Simular 2 leitos de {DeterministicResponseBuilder.FormatBedLabel(effectiveBedType)} de {origin.Name}",
                    $"Previsão de 7 dias para {origin.Name}",
                    $"Voltar para {otherBedLabel}"
                ],
                SuggestedRegionSwitch: switchHintNoNeed,
                ConversationContext: BuildContext(AgentIntent.MunicipalityStatusDetail, ov.Region.RegionId, origin.MunicipalityId, null, effectiveBedType, null, effectiveMonth, null));
        }

        // Fetch receivers for origin
        var receivers = await simulationService.GetReceiversAsync(origin.MunicipalityId, effectiveBedType, effectiveMonth, ct);
        trace.Add(buildReceiversTrace(origin.MunicipalityId, origin.Name, effectiveBedType, receivers));

        // Resolve Destination
        string? destId = entities.DestinationMunicipality?.MunicipalityId;
        if (string.IsNullOrWhiteSpace(destId) && entities.WantsNextReceiver)
        {
            var prevDest = previousContext?.LastDestinationId;
            var receiverPool = receivers.Select(r => r.MunicipalityId).ToList();
            if (receiverPool.Count > 0)
            {
                var idx = prevDest is not null ? receiverPool.IndexOf(prevDest) : -1;
                destId = idx >= 0 && idx + 1 < receiverPool.Count
                    ? receiverPool[idx + 1]
                    : receiverPool.FirstOrDefault(id => !string.Equals(id, prevDest, StringComparison.OrdinalIgnoreCase));
            }

            if (string.IsNullOrWhiteSpace(destId))
            {
                var noAltReply = string.Format(
                    PtBr,
                    "Não há outro município receptor em faixa Normal (< 75%) disponível na CIR {0} ({1}) além do já avaliado para {2} (RN-07 · Fonte: CNES + SIH/SUS).",
                    ov.Region.RegionId,
                    ov.Region.Name,
                    origin.Name);
                var (finalNoAlt, switchHintNoAlt) = finalizeCrossRegion(noAltReply, ov);
                return new AgentChatResponse(
                    Reply: finalNoAlt,
                    Mode: "local_fallback",
                    ToolsExecuted: trace,
                    SuggestedAction: null,
                    GuardrailApplied: false,
                    FollowUpSuggestions: [$"Ver diagnóstico de {origin.Name}", "Ver alertas críticos da região"],
                    SuggestedRegionSwitch: switchHintNoAlt,
                    ConversationContext: previousContext);
            }
        }

        if (string.IsNullOrWhiteSpace(destId) && !string.IsNullOrWhiteSpace(previousContext?.LastDestinationId)
            && !string.Equals(previousContext.LastDestinationId, origin.MunicipalityId, StringComparison.OrdinalIgnoreCase)
            && ov.Municipalities.Any(m => string.Equals(m.MunicipalityId, previousContext.LastDestinationId, StringComparison.OrdinalIgnoreCase)))
        {
            destId = previousContext.LastDestinationId;
        }

        if (string.IsNullOrWhiteSpace(destId))
            destId = receivers.FirstOrDefault(r => r.SafeReceptionCapacity > 0)?.MunicipalityId
                     ?? receivers.FirstOrDefault()?.MunicipalityId;

        if (string.IsNullOrWhiteSpace(destId) || string.Equals(destId, origin.MunicipalityId, StringComparison.OrdinalIgnoreCase))
        {
            var noDestReply = string.Format(
                PtBr,
                "Não encontrei um município receptor viável (< 75% na mesma CIR {0}) para simular a transferência a partir de {1} em {2} (RN-07 · Fonte: CNES + SIH/SUS).",
                ov.Region.RegionId,
                origin.Name,
                DeterministicResponseBuilder.FormatBedLabel(effectiveBedType));
            var (finalNoDest, switchHintNoDest) = finalizeCrossRegion(noDestReply, ov);
            return new AgentChatResponse(
                Reply: finalNoDest,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: ["Testar em leito clínico", "Ver panorama macrorregional de SC"],
                SuggestedRegionSwitch: switchHintNoDest,
                ConversationContext: BuildContext(AgentIntent.SimulateSpecificTransfer, ov.Region.RegionId, origin.MunicipalityId, null, effectiveBedType, null, effectiveMonth, null));
        }

        var matchedReceiver = receivers.FirstOrDefault(r => string.Equals(r.MunicipalityId, destId, StringComparison.OrdinalIgnoreCase));
        var destMunicipality = ov.Municipalities.FirstOrDefault(m => string.Equals(m.MunicipalityId, destId, StringComparison.OrdinalIgnoreCase));

        // Check cross-CIR mismatch when user explicitly named origin and destination from different CIRs
        if (destMunicipality is null && entities.DestinationMunicipality is not null
            && !string.Equals(entities.DestinationMunicipality.HealthRegionId, origin.HealthRegionId, StringComparison.Ordinal))
        {
            var crossCirReply = string.Format(
                PtBr,
                "{0} (CIR {1}) e {2} (CIR {3}) pertencem a Regiões de Saúde diferentes. Pela RN-07, o remanejamento prioriza receptores dentro da mesma CIR ({1} · {4}).",
                origin.Name,
                origin.HealthRegionId,
                entities.DestinationMunicipality.Name,
                entities.DestinationMunicipality.HealthRegionId,
                ov.Region.Name);

            var (finalCrossReply, switchHintCross) = finalizeCrossRegion(crossCirReply, ov);
            var crossSuggestions = receivers.Count > 0
                ? new[] { $"Simular de {origin.Name} para {receivers[0].MunicipalityName}", $"Receptores viáveis na CIR {origin.HealthRegionId}" }
                : new[] { $"Como está {entities.DestinationMunicipality.Name}?", $"Ver diagnóstico de {origin.Name}" };

            return new AgentChatResponse(
                Reply: finalCrossReply,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: crossSuggestions,
                SuggestedRegionSwitch: switchHintCross,
                ConversationContext: BuildContext(AgentIntent.SimulateSpecificTransfer, ov.Region.RegionId, origin.MunicipalityId, null, effectiveBedType, null, effectiveMonth, receivers.Select(r => r.MunicipalityId).ToList()));
        }

        // Compute bed count (explicit > delta > modifier > previous > optimal)
        var maxSafeAtDest = matchedReceiver?.SafeReceptionCapacity
            ?? (destMunicipality is not null ? ComputeMaxSafeInbound(destMunicipality.CurrentIndicator).MaxSafeBeds : 1);

        int bedCount;
        if (entities.RequestedBedCount.HasValue)
        {
            bedCount = entities.RequestedBedCount.Value;
        }
        else if (entities.BedCountDelta.HasValue)
        {
            var baseCount = previousContext?.LastBedCount
                ?? ComputeOptimalSafeBedCount(origin.CurrentIndicator, origin.Forecast7dIndicator, Math.Max(1, maxSafeAtDest));
            bedCount = Math.Max(1, baseCount + entities.BedCountDelta.Value);
        }
        else if (entities.BedCountModifier == BedCountModifier.MaximumSafe)
        {
            bedCount = Math.Max(1, Math.Min(Math.Max(1, maxSafeAtDest), Math.Max(1, origin.CurrentIndicator.OccupiedBeds)));
        }
        else if (entities.BedCountModifier == BedCountModifier.MinimumToExitCritical)
        {
            bedCount = ComputeMinimumToExitCritical(origin.CurrentIndicator, Math.Max(1, maxSafeAtDest));
        }
        else if (entities.WantsNextReceiver && previousContext?.LastBedCount is > 0)
        {
            bedCount = previousContext.LastBedCount.Value;
        }
        else
        {
            bedCount = ComputeOptimalSafeBedCount(origin.CurrentIndicator, origin.Forecast7dIndicator, Math.Max(1, maxSafeAtDest));
        }

        if (origin.CurrentIndicator.OccupiedBeds <= 0)
        {
            var zeroOccReply = string.Format(
                PtBr,
                "{0} não possui leitos ocupados de {1} na competência {2} ({3}/{4} leitos), portanto não há pacientes para transferir (Fonte: CNES + SIH/SUS).",
                origin.Name,
                DeterministicResponseBuilder.FormatBedLabel(effectiveBedType),
                effectiveMonth,
                origin.CurrentIndicator.OccupiedBeds,
                origin.CurrentIndicator.TotalBeds);
            var (finalZero, switchHintZero) = finalizeCrossRegion(zeroOccReply, ov);
            return new AgentChatResponse(
                Reply: finalZero,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: ["Ver alertas críticos da região", "Testar outro tipo de leito"],
                SuggestedRegionSwitch: switchHintZero,
                ConversationContext: BuildContext(AgentIntent.SimulateSpecificTransfer, ov.Region.RegionId, origin.MunicipalityId, destId, effectiveBedType, null, effectiveMonth, receivers.Select(r => r.MunicipalityId).ToList()));
        }

        if (!entities.RequestedBedCount.HasValue)
            bedCount = Math.Clamp(bedCount, 1, origin.CurrentIndicator.OccupiedBeds);
        else
            bedCount = Math.Max(1, bedCount);

        TransferSimulationResponse simulation;
        try
        {
            simulation = await simulationService.SimulateTransferAsync(
                new TransferSimulationRequest(origin.MunicipalityId, destId, effectiveBedType, bedCount, effectiveMonth),
                ct);
            trace.Add(buildSimulationTrace(simulation));
        }
        catch (Exception ex) when (ex is BusinessRuleException or NotFoundException)
        {
            var errReply = $"Não foi possível simular a transferência: {ex.Message}";
            var (finalErr, switchHintErr) = finalizeCrossRegion(errReply, ov);
            return new AgentChatResponse(
                Reply: finalErr,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: true,
                FollowUpSuggestions: [$"Receptores viáveis para {origin.Name}", "Ver alertas críticos da região"],
                SuggestedRegionSwitch: switchHintErr,
                ConversationContext: previousContext);
        }

        var maxSafeTransfer = 0;
        double? safeRateAtMax = null;
        if (simulation.ProjectedWindow is { } projectedWindow)
        {
            var originBeds = projectedWindow.OriginBefore.DemandBedDays
                / OccupancyCalculator.GetWindowDays(projectedWindow.OriginBefore);
            maxSafeTransfer = (int)Math.Min(
                originBeds, OccupancyCalculator.CalculateSafeReceptionCapacity(projectedWindow.DestinationBefore));
            if (maxSafeTransfer > 0)
                safeRateAtMax = OccupancyCalculator.ApplyProjectedBedAdjustment(
                    projectedWindow.DestinationBefore, maxSafeTransfer).PressurePercent;
        }
        else if (!simulation.UsesProjectedWindow)
        {
            var (maxSafeDestRaw, _) = ComputeMaxSafeInbound(simulation.DestinationBefore);
            maxSafeTransfer = Math.Min(maxSafeDestRaw, simulation.OriginBefore.OccupiedBeds);
            if (maxSafeTransfer > 0)
                safeRateAtMax = OccupancyCalculator.CalculateRate(
                    simulation.DestinationBefore.OccupiedBeds + maxSafeTransfer, simulation.DestinationBefore.TotalBeds);
        }
        var baseReply = DeterministicResponseBuilder.BuildSimulationReply(
            simulation,
            matchedReceiver,
            maxSafeTransfer,
            safeRateAtMax);

        var candidateAction = new AgentSuggestedActionDto(
            OriginId: simulation.OriginId,
            OriginName: simulation.OriginName,
            DestinationId: simulation.DestinationId,
            DestinationName: simulation.DestinationName,
            BedType: simulation.BedType,
            BedCount: simulation.BedCount,
            ReferenceMonth: simulation.ReferenceMonth,
            RegionId: ov.Region.RegionId);

        // Pass through server guardrail (even if infeasible so GuardrailApplied reflects RN-08 truthfully)
        AgentSuggestedActionDto? validatedAction;
        bool guardrailApplied;
        string guardrailReply;

        if (simulation.Feasible)
        {
            (validatedAction, guardrailApplied, guardrailReply) = await guardrailValidator(
                candidateAction, baseReply, effectiveBedType, effectiveMonth, ct);
        }
        else
        {
            validatedAction = null;
            guardrailApplied = true;
            guardrailReply = baseReply;
        }

        var (finalReply, switchHint) = finalizeCrossRegion(guardrailReply, ov);

        var suggestions = new List<string>();
        if (!simulation.Feasible && maxSafeTransfer > 0)
        {
            suggestions.Add($"Simular {maxSafeTransfer} leito(s) para {simulation.DestinationName}");
        }
        else if (simulation.Feasible)
        {
            if (simulation.BedCount + 1 <= maxSafeTransfer)
                suggestions.Add($"E se forem {simulation.BedCount + 1} leitos?");
            if (simulation.BedCount > 1)
                suggestions.Add($"E se forem {simulation.BedCount - 1} leitos?");
        }
        if (receivers.Count > 1)
            suggestions.Add("Tentar outro destino");
        suggestions.Add(string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
            ? "Testar em UTI Adulto"
            : "E nos leitos clínicos?");

        var nextCtx = BuildContext(
            AgentIntent.SimulateSpecificTransfer,
            ov.Region.RegionId,
            simulation.OriginId,
            simulation.DestinationId,
            simulation.BedType,
            simulation.BedCount,
            simulation.ReferenceMonth,
            receivers.Select(r => r.MunicipalityId).ToList());

        return new AgentChatResponse(
            Reply: finalReply,
            Mode: "local_fallback",
            ToolsExecuted: trace,
            SuggestedAction: validatedAction,
            GuardrailApplied: guardrailApplied,
            FollowUpSuggestions: suggestions.Take(3).ToList(),
            SuggestedRegionSwitch: switchHint,
            ConversationContext: nextCtx);
    }

    private async Task<AgentChatResponse> ExecuteRegionalOrRecommendationAsync(
        AgentIntent intent,
        string targetRegionId,
        string effectiveBedType,
        string effectiveMonth,
        string? activeOriginMunicipalityId,
        ExtractedEntities entities,
        AgentConversationContextDto? previousContext,
        Func<string, string, string, Task<RegionalOverviewResponse>> loadOverviewAsync,
        Func<string, RegionalOverviewResponse, (string Reply, AgentSuggestedRegionDto? SwitchHint)> finalizeCrossRegion,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        var ov = await loadOverviewAsync(targetRegionId, effectiveBedType, effectiveMonth);

        // Identify target municipality (explicit > alert > active screen focus > top occupancy)
        MunicipalityDto? targetMunicipality = null;
        if (entities.OriginMunicipality is not null)
        {
            targetMunicipality = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, entities.OriginMunicipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));
        }
        else if (!string.IsNullOrWhiteSpace(activeOriginMunicipalityId) && entities.MentionedMunicipalities.Count == 0 && intent == AgentIntent.RecommendTransfer)
        {
            // When recommending on a region, prefer an alerted municipality if active focus isn't alerted
            var focused = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, activeOriginMunicipalityId, StringComparison.OrdinalIgnoreCase));
            var focusedAlert = focused is not null
                ? ov.Alerts.FirstOrDefault(a => string.Equals(a.MunicipalityId, focused.MunicipalityId, StringComparison.OrdinalIgnoreCase))
                : null;
            targetMunicipality = focusedAlert is not null ? focused : null;
        }

        OverloadAlertDto? targetAlert;
        if (targetMunicipality is not null)
        {
            targetAlert = ov.Alerts.FirstOrDefault(a =>
                string.Equals(a.MunicipalityId, targetMunicipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            targetAlert = ov.Alerts.FirstOrDefault();
            targetMunicipality = targetAlert is not null
                ? ov.Municipalities.FirstOrDefault(m =>
                      string.Equals(m.MunicipalityId, targetAlert.MunicipalityId, StringComparison.OrdinalIgnoreCase))
                  ?? ov.Municipalities.FirstOrDefault()
                : ov.Municipalities.FirstOrDefault();
        }

        if (targetMunicipality is null)
            return BuildNoBedsResponse(ov, effectiveBedType, null, trace, previousContext, finalizeCrossRegion);

        // Always fetch receivers when there's an alert or explicit recommendation request
        var receivers = await simulationService.GetReceiversAsync(targetMunicipality.MunicipalityId, effectiveBedType, effectiveMonth, ct);
        trace.Add(buildReceiversTrace(targetMunicipality.MunicipalityId, targetMunicipality.Name, effectiveBedType, receivers));

        if (targetAlert is null)
        {
            var stableReply = DeterministicResponseBuilder.BuildRegionalOverview(ov, effectiveBedType, null, null);
            var (finalStable, switchHintStable) = finalizeCrossRegion(stableReply, ov);
            var stableSuggestions = new List<string>
            {
                $"Diagnóstico de {targetMunicipality.Name}",
                $"Previsão de 7 dias para {targetMunicipality.Name}",
                string.Equals(effectiveBedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                    ? "Ver em UTI Adulto"
                    : "Ver em leitos clínicos"
            };
            var stableCtx = BuildContext(intent, ov.Region.RegionId, targetMunicipality.MunicipalityId, null, effectiveBedType, null, effectiveMonth, receivers.Select(r => r.MunicipalityId).ToList());

            return new AgentChatResponse(
                Reply: finalStable,
                Mode: "local_fallback",
                ToolsExecuted: trace,
                SuggestedAction: null,
                GuardrailApplied: false,
                FollowUpSuggestions: stableSuggestions,
                SuggestedRegionSwitch: switchHintStable,
                ConversationContext: stableCtx);
        }

        var bestReceiver = receivers.FirstOrDefault(r => r.SafeReceptionCapacity > 0);
        TransferSimulationResponse? simulation = null;
        AgentSuggestedActionDto? validatedAction = null;
        var guardrailApplied = false;

        if (bestReceiver is not null && targetMunicipality.CurrentIndicator.OccupiedBeds > 0)
        {
            var recommendedBeds = entities.BedCountModifier == BedCountModifier.MinimumToExitCritical
                ? ComputeMinimumToExitCritical(targetMunicipality.CurrentIndicator, bestReceiver.SafeReceptionCapacity)
                : ComputeOptimalSafeBedCount(
                    targetMunicipality.CurrentIndicator,
                    targetMunicipality.Forecast7dIndicator,
                    bestReceiver.SafeReceptionCapacity);

            simulation = await simulationService.SimulateTransferAsync(
                new TransferSimulationRequest(
                    OriginId: targetMunicipality.MunicipalityId,
                    DestinationId: bestReceiver.MunicipalityId,
                    BedType: effectiveBedType,
                    BedCount: recommendedBeds,
                    ReferenceMonth: effectiveMonth),
                ct);
            trace.Add(buildSimulationTrace(simulation));
        }

        var baseReply = DeterministicResponseBuilder.BuildRegionalOverview(ov, effectiveBedType, bestReceiver, simulation);

        if (simulation is not null && simulation.Feasible)
        {
            var candidateAction = new AgentSuggestedActionDto(
                OriginId: simulation.OriginId,
                OriginName: simulation.OriginName,
                DestinationId: simulation.DestinationId,
                DestinationName: simulation.DestinationName,
                BedType: simulation.BedType,
                BedCount: simulation.BedCount,
                ReferenceMonth: simulation.ReferenceMonth,
                RegionId: ov.Region.RegionId);

            (validatedAction, guardrailApplied, baseReply) = await guardrailValidator(
                candidateAction, baseReply, effectiveBedType, effectiveMonth, ct);
        }

        var (finalReply, switchHint) = finalizeCrossRegion(baseReply, ov);

        var suggestions = new List<string>();
        if (simulation is not null && simulation.Feasible)
        {
            suggestions.Add($"E se forem {simulation.BedCount + 1} leitos?");
            if (receivers.Count > 1)
                suggestions.Add("Tentar outro destino");
        }
        suggestions.Add($"Previsão de 7 dias para {targetMunicipality.Name}");
        suggestions.Add($"Comparar municípios de {ov.Region.Name}");

        var nextCtx = BuildContext(
            simulation is not null ? AgentIntent.RecommendTransfer : AgentIntent.RegionalOverviewAndAlerts,
            ov.Region.RegionId,
            targetMunicipality.MunicipalityId,
            bestReceiver?.MunicipalityId,
            effectiveBedType,
            simulation?.BedCount,
            effectiveMonth,
            receivers.Select(r => r.MunicipalityId).ToList());

        return new AgentChatResponse(
            Reply: finalReply,
            Mode: "local_fallback",
            ToolsExecuted: trace,
            SuggestedAction: validatedAction,
            GuardrailApplied: guardrailApplied,
            FollowUpSuggestions: suggestions.Take(3).ToList(),
            SuggestedRegionSwitch: switchHint,
            ConversationContext: nextCtx);
    }

    private static AgentChatResponse BuildNoBedsResponse(
        RegionalOverviewResponse ov,
        string bedType,
        string? requestedCityName,
        List<AgentToolTraceDto> trace,
        AgentConversationContextDto? previousContext,
        Func<string, RegionalOverviewResponse, (string Reply, AgentSuggestedRegionDto? SwitchHint)> finalizeCrossRegion)
    {
        var bedLabel = DeterministicResponseBuilder.FormatBedLabel(bedType);
        var otherLabel = string.Equals(bedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
            ? "UTI Adulto"
            : "leito clínico";

        var rawReply = !string.IsNullOrWhiteSpace(requestedCityName)
            ? string.Format(
                PtBr,
                "{0} (CIR {1} · {2}) não possui leitos SUS de {3} registrados na competência {4}. Deseja verificar em {5} ou consultar os municípios com leitos desta CIR? (Fonte: CNES)",
                requestedCityName,
                ov.Region.RegionId,
                ov.Region.Name,
                bedLabel,
                ov.ReferenceMonth,
                otherLabel)
            : string.Format(
                PtBr,
                "A Região de Saúde {0} ({1}) não possui leitos SUS de {2} registrados na competência {3} (Fonte: CNES + SIH/SUS).",
                ov.Region.Name,
                ov.Region.RegionId,
                bedLabel,
                ov.ReferenceMonth);

        var (finalReply, switchHint) = finalizeCrossRegion(rawReply, ov);
        return new AgentChatResponse(
            Reply: finalReply,
            Mode: "local_fallback",
            ToolsExecuted: trace,
            SuggestedAction: null,
            GuardrailApplied: false,
            FollowUpSuggestions: [$"Ver em {otherLabel}", $"Resumo da CIR {ov.Region.Name}"],
            SuggestedRegionSwitch: switchHint,
            ConversationContext: previousContext);
    }

    private static MunicipalityDto? ResolveTargetMunicipality(
        RegionalOverviewResponse ov,
        ExtractedEntities entities,
        AgentConversationContextDto? previousContext,
        string? activeOriginMunicipalityId,
        bool preferOrigin)
    {
        var explicitLookup = preferOrigin
            ? entities.OriginMunicipality ?? entities.MentionedMunicipalities.FirstOrDefault() ?? entities.DestinationMunicipality
            : entities.DestinationMunicipality ?? entities.MentionedMunicipalities.FirstOrDefault() ?? entities.OriginMunicipality;

        if (explicitLookup is not null)
        {
            return ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, explicitLookup.MunicipalityId, StringComparison.OrdinalIgnoreCase));
        }

        var prevId = preferOrigin
            ? previousContext?.LastOriginId ?? previousContext?.LastDestinationId
            : previousContext?.LastDestinationId ?? previousContext?.LastOriginId;

        if (!string.IsNullOrWhiteSpace(prevId))
        {
            var fromPrev = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, prevId, StringComparison.OrdinalIgnoreCase));
            if (fromPrev is not null)
                return fromPrev;
        }

        if (!string.IsNullOrWhiteSpace(activeOriginMunicipalityId))
        {
            var fromScreen = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, activeOriginMunicipalityId, StringComparison.OrdinalIgnoreCase));
            if (fromScreen is not null)
                return fromScreen;
        }

        var topAlert = ov.Alerts.FirstOrDefault();
        if (topAlert is not null)
        {
            var alerted = ov.Municipalities.FirstOrDefault(m =>
                string.Equals(m.MunicipalityId, topAlert.MunicipalityId, StringComparison.OrdinalIgnoreCase));
            if (alerted is not null)
                return alerted;
        }

        return ov.Municipalities.FirstOrDefault();
    }

    private static IReadOnlyList<string> BuildDefaultSuggestions(RegionalOverviewResponse? ov)
    {
        if (ov is null)
            return ["Existe sobrecarga crítica na região?", "Quais municípios têm folga segura?", "Como funciona o limite de 85%?"];

        var topAlert = ov.Alerts.FirstOrDefault();
        if (topAlert is not null)
        {
            return
            [
                $"Qual remanejamento seguro você recomenda para {topAlert.MunicipalityName}?",
                $"Previsão de 7 dias para {topAlert.MunicipalityName}",
                "Quais municípios têm folga segura?"
            ];
        }

        var firstCity = ov.Municipalities.FirstOrDefault()?.Name;
        return firstCity is not null
            ? [$"Como está {firstCity}?", "Comparar municípios da região", "Como funciona o limite de 85%?"]
            : ["Panorama macrorregional de SC", "Como funciona o limite de 85%?"];
    }

    private static AgentConversationContextDto BuildContext(
        AgentIntent intent,
        string regionId,
        string? originId,
        string? destId,
        string bedType,
        int? bedCount,
        string month,
        IReadOnlyList<string>? receiverIds,
        int? forecastHorizonDays = null) =>
        new(
            LastIntent: intent.ToString(),
            LastRegionId: regionId,
            LastOriginId: originId,
            LastDestinationId: destId,
            LastBedType: bedType,
            LastBedCount: bedCount,
            LastReferenceMonth: month,
            LastReceiverIds: receiverIds,
            LastForecastHorizonDays: forecastHorizonDays);

    internal static (int MaxSafeBeds, double RateAtMax) ComputeMaxSafeInbound(BedOccupancyIndicatorDto target)
    {
        if (target.TotalBeds <= 0)
            return (0, target.OccupancyRate);

        var maxSafe = 0;
        var rateAtMax = target.OccupancyRate;
        var maxRoom = Math.Max(0, target.TotalBeds - target.OccupiedBeds);

        for (var add = 1; add <= maxRoom; add++)
        {
            var nextRate = OccupancyCalculator.CalculateRate(target.OccupiedBeds + add, target.TotalBeds);
            if (nextRate < OccupancyCalculator.CriticalThreshold)
            {
                maxSafe = add;
                rateAtMax = nextRate;
            }
            else
            {
                break;
            }
        }

        return (maxSafe, rateAtMax);
    }

    internal static int ComputeMinimumToExitCritical(BedOccupancyIndicatorDto origin, int receiverSafeCapacity)
    {
        var maxTransferable = Math.Min(receiverSafeCapacity, origin.OccupiedBeds);
        if (maxTransferable <= 1)
            return Math.Max(1, maxTransferable);

        for (var move = 1; move <= maxTransferable; move++)
        {
            var nextRate = OccupancyCalculator.CalculateRate(origin.OccupiedBeds - move, origin.TotalBeds);
            if (nextRate <= OccupancyCalculator.CriticalThreshold)
                return move;
        }

        return maxTransferable;
    }

    internal static int ComputeOptimalSafeBedCount(
        BedOccupancyIndicatorDto originCurrent,
        BedOccupancyIndicatorDto originForecast,
        int receiverSafeCapacity)
    {
        var maxTransferable = Math.Min(receiverSafeCapacity, originCurrent.OccupiedBeds);
        if (maxTransferable <= 1)
            return Math.Max(1, maxTransferable);

        int desired;
        if (originCurrent.OccupancyRate > OccupancyCalculator.CriticalThreshold)
        {
            var targetNormalOccupied = Math.Max(0, (int)Math.Ceiling(originCurrent.TotalBeds * (OccupancyCalculator.AttentionThreshold / 100.0)) - 1);
            desired = Math.Max(1, originCurrent.OccupiedBeds - targetNormalOccupied);
        }
        else
        {
            var targetSafeOccupied = Math.Max(0, (int)Math.Floor(originCurrent.TotalBeds * (OccupancyCalculator.CriticalThreshold / 100.0)));
            desired = Math.Max(1, originForecast.OccupiedBeds - targetSafeOccupied);
        }

        return Math.Clamp(desired, 1, maxTransferable);
    }

    private async Task<IReadOnlyList<RegionSummaryDto>> SafeGetRegionsAsync(string bedType, string month, CancellationToken ct)
    {
        try { return await forecastService.GetRegionsAsync(bedType, month, ct); }
        catch (Exception ex) when (ex is NotImplementedException or NotFoundException) { return []; }
    }

    private async Task<IReadOnlyList<MunicipalityLookupDto>> SafeGetCatalogAsync(CancellationToken ct)
    {
        try { return await forecastService.GetMunicipalityCatalogAsync(ct); }
        catch (Exception ex) when (ex is NotImplementedException or NotFoundException) { return []; }
    }

    private async Task<RegionalOverviewResponse?> SafeGetOverviewAsync(string regionId, string bedType, string month, CancellationToken ct)
    {
        try { return await forecastService.GetRegionalOverviewAsync(regionId, bedType, month, ct); }
        catch (Exception ex) when (ex is NotImplementedException or NotFoundException or BusinessRuleException) { return null; }
    }

    private async Task<MunicipalityDetailResponse?> SafeGetMunicipalityDetailAsync(string ibge6, string bedType, string month, CancellationToken ct)
    {
        try { return await forecastService.GetMunicipalityDetailAsync(ibge6, bedType, month, ct); }
        catch (Exception ex) when (ex is NotImplementedException or NotFoundException) { return null; }
    }

    private async Task<MunicipalityForecastResponse?> SafeGetMunicipalityForecastAsync(string regionId, string ibge6, string bedType, string month, CancellationToken ct)
    {
        try { return await forecastService.GetMunicipalityForecastAsync(regionId, ibge6, bedType, month, ct); }
        catch (Exception ex) when (ex is NotImplementedException or NotFoundException) { return null; }
    }
}
