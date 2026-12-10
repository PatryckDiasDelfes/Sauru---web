using System.Text.RegularExpressions;
using Sauru.Api.Contracts;

namespace Sauru.Api.Services.DeterministicAgent;

/// <summary>
/// Weighted deterministic intent classifier supporting 14 intents, multi-intent composition,
/// multi-turn follow-up resolution, and explicit out-of-scope detection.
/// </summary>
public static partial class IntentClassifier
{
    private static readonly string[] OutOfScopePhrases =
    [
        "previsao do tempo", "vai chover", "clima", "temperatura ambiente",
        "receita de", "bolo", "futebol", "jogo de ontem", "brasileirao",
        "cotacao", "dolar", "bitcoin", "acoes da bolsa", "piada", "conte uma historia",
        "filme", "musica", "novela", "horoscopo", "eleicao", "presidente"
    ];

    public static ClassifiedIntent Classify(
        NormalizedInput input,
        ExtractedEntities entities,
        AgentConversationContextDto? previousContext)
    {
        var text = input.Expanded;
        var tokens = input.Tokens;

        // 0. Guard against obvious off-domain utterances ("previsão do tempo", "receita de bolo", etc.)
        if (OutOfScopePhrases.Any(p => text.Contains(p, StringComparison.Ordinal))
            && !HasHealthDomainSignal(text, entities))
        {
            return new ClassifiedIntent(AgentIntent.OutOfScopeOrAmbiguous, null, 0.95, false);
        }

        // 1. Check multi-turn continuation when previous context exists and message is a short/elliptical follow-up
        if (previousContext is not null && TryClassifyFollowUp(text, tokens, entities, previousContext, out var followUpIntent))
        {
            return followUpIntent;
        }

        var scores = new Dictionary<AgentIntent, double>();
        foreach (var intent in Enum.GetValues<AgentIntent>())
            scores[intent] = 0.0;

        void Add(AgentIntent intent, double weight) => scores[intent] += weight;

        // --- Conversational & Meta ---
        if (GreetingRegex().IsMatch(text))
            Add(AgentIntent.Greeting, 3.0);

        if (HelpRegex().IsMatch(text))
            Add(AgentIntent.HelpCapabilities, 5.5);

        if (FarewellRegex().IsMatch(text))
            Add(AgentIntent.FarewellThanks, 4.0);

        // --- Explain Rules & Concepts ---
        if (ExplainPhraseRegex().IsMatch(text))
            Add(AgentIntent.ExplainRuleOrConcept, 4.8);

        if (entities.ExplainTopic != ExplainTopic.General)
        {
            var explainBoost = QuestionConceptRegex().IsMatch(text) || !HasOperationalActionSignal(text, entities)
                ? 4.2
                : 1.5;
            Add(AgentIntent.ExplainRuleOrConcept, explainBoost);
        }

        // --- Capacity Limit Query ("quanto Joaçaba aguenta sem bater 85%?") ---
        if (CapacityLimitRegex().IsMatch(text))
            Add(AgentIntent.CapacityLimitQuery, 5.5);

        if (entities.BedCountModifier == BedCountModifier.MaximumSafe && !entities.MentionsTransferVerb && !ReceiversRegex().IsMatch(text))
            Add(AgentIntent.CapacityLimitQuery, 3.0);

        // --- Compare Municipalities / Bed Types / Ranking & Extremum ("menor capacidade", "maior lotação") ---
        if (CompareRegex().IsMatch(text))
            Add(AgentIntent.CompareMunicipalitiesOrBedTypes, 4.8);

        if (entities.RankingMetric != RankingMetric.None
            && entities.MentionedMunicipalities.Count != 1
            && !entities.MentionsExplicitTransferAction
            && !CapacityLimitRegex().IsMatch(text))
        {
            Add(AgentIntent.CompareMunicipalitiesOrBedTypes, 5.8);
        }

        if (entities.CompareBothBedTypes)
            Add(AgentIntent.CompareMunicipalitiesOrBedTypes, 4.0);

        if (entities.MentionedMunicipalities.Count >= 2 && !entities.MentionsTransferVerb && entities.RequestedBedCount is null)
            Add(AgentIntent.CompareMunicipalitiesOrBedTypes, 3.5);

        // --- Macro-Region / State Panorama ---
        if (MacroPanoramaRegex().IsMatch(text))
            Add(AgentIntent.MacroRegionPanorama, 5.0);

        // --- N-Day / 7-Day Forecast & Trend ("simulação para os próximos 2 dias", "vai lotar amanhã?") ---
        if (ForecastRegex().IsMatch(text))
            Add(AgentIntent.Forecast7Days, 4.4);

        var isHorizonSimulation = entities.ForecastHorizonDays.HasValue
            && !ExplainPhraseRegex().IsMatch(text)
            && !entities.MentionsExplicitTransferAction
            && entities.RequestedBedCount is null
            && entities.DestinationMunicipality is null;

        if (isHorizonSimulation)
            Add(AgentIntent.Forecast7Days, 6.2);

        // --- Find Viable Receivers ---
        if (ReceiversRegex().IsMatch(text))
            Add(AgentIntent.FindReceivers, 5.2);

        // --- Simulate Specific Transfer ---
        if (SimulatePhraseRegex().IsMatch(text) && !isHorizonSimulation)
            Add(AgentIntent.SimulateSpecificTransfer, 4.0);

        if (entities.RequestedBedCount.HasValue || entities.BedCountDelta.HasValue)
            Add(AgentIntent.SimulateSpecificTransfer, 4.5);

        if (entities.MentionsExplicitTransferAction && (entities.DestinationMunicipality is not null || entities.OriginMunicipality is not null))
            Add(AgentIntent.SimulateSpecificTransfer, 3.8);

        if (entities.WantsNextReceiver)
            Add(AgentIntent.SimulateSpecificTransfer, 4.0);

        if (entities.BedCountModifier is BedCountModifier.MinimumToExitCritical or BedCountModifier.MaximumSafe
            && entities.MentionsExplicitTransferAction)
        {
            Add(AgentIntent.SimulateSpecificTransfer, 3.5);
        }

        // --- Recommend Transfer ---
        if (RecommendRegex().IsMatch(text))
            Add(AgentIntent.RecommendTransfer, 4.6);

        if (entities.MentionsExplicitTransferAction && entities.RequestedBedCount is null && entities.DestinationMunicipality is null)
            Add(AgentIntent.RecommendTransfer, 2.5);

        // --- Regional Overview & Overload Alerts ---
        if (RegionalAlertsRegex().IsMatch(text))
            Add(AgentIntent.RegionalOverviewAndAlerts, 4.2);

        if (entities.RequestedRegionId is not null && entities.MentionedMunicipalities.Count == 0)
            Add(AgentIntent.RegionalOverviewAndAlerts, 2.5);

        // --- Municipality Status & Detail ---
        if (MunicipalityDetailRegex().IsMatch(text))
            Add(AgentIntent.MunicipalityStatusDetail, 3.8);

        if (entities.MentionedMunicipalities.Count == 1
            && !entities.MentionsTransferVerb
            && entities.RequestedBedCount is null)
        {
            Add(AgentIntent.MunicipalityStatusDetail, 3.4);
        }

        // Suppress pure Greeting / Farewell when substantive domain intent is also present
        var maxDomainScore = scores
            .Where(kv => kv.Key is not (AgentIntent.Greeting or AgentIntent.FarewellThanks or AgentIntent.OutOfScopeOrAmbiguous))
            .Max(kv => kv.Value);

        if (maxDomainScore >= 2.5)
        {
            scores[AgentIntent.Greeting] = 0.0;
            scores[AgentIntent.FarewellThanks] = 0.0;
        }

        // Disambiguate RecommendTransfer vs SimulateSpecificTransfer:
        // Explicit bed count / explicit destination -> SimulateSpecificTransfer wins;
        // "recomenda / sugere / o que fazer" without explicit bed count -> RecommendTransfer wins.
        if (scores[AgentIntent.RecommendTransfer] > 0 && scores[AgentIntent.SimulateSpecificTransfer] > 0)
        {
            if (entities.RequestedBedCount.HasValue || entities.BedCountDelta.HasValue || entities.DestinationMunicipality is not null)
                scores[AgentIntent.SimulateSpecificTransfer] += 1.5;
            else
                scores[AgentIntent.RecommendTransfer] += 1.0;
        }

        var ranked = scores
            .Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Value)
            .ToList();

        if (ranked.Count == 0 || ranked[0].Value < 2.0)
        {
            // Fallback: if a specific municipality or bed type / month was mentioned without explicit verb
            if (entities.MentionedMunicipalities.Count == 1)
                return new ClassifiedIntent(AgentIntent.MunicipalityStatusDetail, null, 0.65, false);

            if (entities.RequestedRegionId is not null || entities.RequestedBedType is not null || entities.RequestedReferenceMonth is not null)
                return new ClassifiedIntent(AgentIntent.RegionalOverviewAndAlerts, null, 0.60, false);

            return new ClassifiedIntent(AgentIntent.OutOfScopeOrAmbiguous, null, 0.30, false);
        }

        var primary = ranked[0].Key;
        var primaryScore = ranked[0].Value;
        AgentIntent? secondary = null;

        // Detect useful composite intents (e.g. "quem está crítico e qual remanejamento recomenda?")
        if (ranked.Count >= 2 && ranked[1].Value >= 3.5 && ranked[1].Key != primary)
        {
            var candidateSecondary = ranked[1].Key;
            var isValidCombo =
                (primary == AgentIntent.RecommendTransfer && candidateSecondary is AgentIntent.RegionalOverviewAndAlerts or AgentIntent.FindReceivers)
                || (primary == AgentIntent.RegionalOverviewAndAlerts && candidateSecondary is AgentIntent.RecommendTransfer or AgentIntent.FindReceivers or AgentIntent.SimulateSpecificTransfer)
                || (primary == AgentIntent.SimulateSpecificTransfer && candidateSecondary is AgentIntent.RegionalOverviewAndAlerts or AgentIntent.FindReceivers);

            if (isValidCombo)
                secondary = candidateSecondary;
        }

        var confidence = Math.Clamp(primaryScore / 6.5, 0.45, 0.99);
        return new ClassifiedIntent(primary, secondary, confidence, false);
    }

    private static bool TryClassifyFollowUp(
        string text,
        IReadOnlyList<string> tokens,
        ExtractedEntities entities,
        AgentConversationContextDto previous,
        out ClassifiedIntent classified)
    {
        classified = default!;
        if (!Enum.TryParse<AgentIntent>(previous.LastIntent, ignoreCase: true, out var prevIntent))
            return false;

        // Ignore follow-up inheritance if the user clearly switched to Greeting/Help/Explain/Farewell
        if (HelpRegex().IsMatch(text) || ExplainPhraseRegex().IsMatch(text) || FarewellRegex().IsMatch(text))
            return false;

        // 1. Relative delta ("aumenta 2", "diminui 1", "mais 1")
        if (entities.BedCountDelta.HasValue)
        {
            classified = new ClassifiedIntent(AgentIntent.SimulateSpecificTransfer, null, 0.92, true);
            return true;
        }

        // 2. "Outro destino" / "segundo receptor"
        if (entities.WantsNextReceiver)
        {
            classified = new ClassifiedIntent(AgentIntent.SimulateSpecificTransfer, null, 0.90, true);
            return true;
        }

        // 3. Explicit bed count in a short follow-up ("e se forem 4?", "tenta 5", "com 3")
        if (entities.RequestedBedCount.HasValue && (entities.IsFollowUpSignal || tokens.Count <= 6))
        {
            classified = new ClassifiedIntent(AgentIntent.SimulateSpecificTransfer, null, 0.90, true);
            return true;
        }

        // 4. Short parameter-swap follow-up ("e no clínico?", "e em maio?", "e em Joaçaba?", "e para Curitibanos?")
        var onlySwappedParameter = entities.IsFollowUpSignal
            && tokens.Count <= 7
            && !RegionalAlertsRegex().IsMatch(text)
            && !ForecastRegex().IsMatch(text)
            && !ReceiversRegex().IsMatch(text)
            && !CompareRegex().IsMatch(text)
            && !CapacityLimitRegex().IsMatch(text)
            && (entities.RequestedBedType is not null
                || entities.RequestedReferenceMonth is not null
                || entities.MentionedMunicipalities.Count == 1
                || entities.RequestedRegionId is not null);

        if (!onlySwappedParameter)
            return false;

        // If previous turn was a simulation/recommendation and user says "e para Videira?" -> simulate with new destination
        if (prevIntent is AgentIntent.SimulateSpecificTransfer or AgentIntent.RecommendTransfer
            && entities.DestinationMunicipality is not null)
        {
            classified = new ClassifiedIntent(AgentIntent.SimulateSpecificTransfer, null, 0.88, true);
            return true;
        }

        // If user says "e em Joaçaba?" after an overview or municipality detail -> MunicipalityStatusDetail
        if (entities.MentionedMunicipalities.Count == 1
            && prevIntent is AgentIntent.RegionalOverviewAndAlerts or AgentIntent.MunicipalityStatusDetail or AgentIntent.Forecast7Days or AgentIntent.CapacityLimitQuery)
        {
            var nextIntent = prevIntent == AgentIntent.RegionalOverviewAndAlerts
                ? AgentIntent.MunicipalityStatusDetail
                : prevIntent;
            classified = new ClassifiedIntent(nextIntent, null, 0.86, true);
            return true;
        }

        // Bed type or month swap inherits previous operational intent
        if (prevIntent is AgentIntent.RegionalOverviewAndAlerts
            or AgentIntent.MunicipalityStatusDetail
            or AgentIntent.Forecast7Days
            or AgentIntent.FindReceivers
            or AgentIntent.SimulateSpecificTransfer
            or AgentIntent.RecommendTransfer
            or AgentIntent.CapacityLimitQuery
            or AgentIntent.CompareMunicipalitiesOrBedTypes
            or AgentIntent.MacroRegionPanorama)
        {
            classified = new ClassifiedIntent(prevIntent, null, 0.85, true);
            return true;
        }

        return false;
    }

    private static bool HasHealthDomainSignal(string text, ExtractedEntities entities) =>
        entities.MentionedMunicipalities.Count > 0
        || entities.RequestedRegionId is not null
        || entities.RequestedBedType is not null
        || entities.MentionsTransferVerb
        || text.Contains("leito", StringComparison.Ordinal)
        || text.Contains("hospital", StringComparison.Ordinal)
        || text.Contains("ocupacao", StringComparison.Ordinal)
        || text.Contains("internac", StringComparison.Ordinal)
        || text.Contains("alerta", StringComparison.Ordinal)
        || text.Contains("sus", StringComparison.Ordinal)
        || text.Contains("cnes", StringComparison.Ordinal)
        || text.Contains("cir", StringComparison.Ordinal);

    private static bool HasOperationalActionSignal(string text, ExtractedEntities entities) =>
        entities.MentionsTransferVerb
        || entities.RequestedBedCount.HasValue
        || entities.MentionedMunicipalities.Count > 0
        || RegionalAlertsRegex().IsMatch(text)
        || ReceiversRegex().IsMatch(text);

    [GeneratedRegex(@"\b(?:oi|ola|opa|bom\s+dia|boa\s+tarde|boa\s+noite|tudo\s+bem|tudo\s+bom|e\s+ai|eai|salve)\b", RegexOptions.CultureInvariant)]
    private static partial Regex GreetingRegex();

    [GeneratedRegex(@"\b(?:o\s+que\s+voce\s+(?:faz|pode\s+fazer|consegue)|como\s+(?:usar|funciona\s+o\s+assistente|te\s+uso)|me\s+ajuda|ajuda|exemplos\s+de\s+perguntas|quais\s+perguntas|suas\s+funcoes|menu\s+de\s+ajuda)\b", RegexOptions.CultureInvariant)]
    private static partial Regex HelpRegex();

    [GeneratedRegex(@"^(?:muito\s+)?(?:obrigado|obrigada|valeu|show|perfeito|entendi|entendido|otimo|beleza|ok|ok\s+obrigado|ate\s+logo|tchau|grato|grata|era\s+isso)(?:\s+(?:mesmo|assistente|sauru|valeu|obrigado|entendi|perfeito|tchau))?$", RegexOptions.CultureInvariant)]
    private static partial Regex FarewellRegex();

    [GeneratedRegex(@"\b(?:o\s+que\s+(?:e|eh|significa|sao)|quais\s+(?:sao\s+)?(?:as\s+|os\s+)?(?:faixas|regras|criterios|fontes)|por\s+que|porque|como\s+(?:o\s+sauru\s+|voce\s+|voces\s+|se\s+)?(?:funciona|funcionam|calcula|calculam|e\s+calculad\w*|eh\s+calculad\w*|escolhe|escolhem|classifica)|explica|explique|qual\s+a\s+regra|me\s+explica|de\s+onde\s+vem|qual\s+a\s+fonte|e\s+feita\s+automatic\w*|funciona\s+automatic\w*|precisa\s+(?:de\s+)?aprovacao)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplainPhraseRegex();

    [GeneratedRegex(@"\b(?:o\s+que|como|por\s+que|porque|explica|explique|regra|regras|significa|funciona|funcionam|fonte|fontes|metodologia|calculo|calcula|calculam|automatic\w*|faixas)\b", RegexOptions.CultureInvariant)]
    private static partial Regex QuestionConceptRegex();

    [GeneratedRegex(@"\b(?:quanto\s+(?:aguenta|suporta|cabe|comporta)|quantos\s+(?:leitos?|pacientes?)?\s*(?:ainda\s+)?(?:aguenta|suporta|cabem|comporta|pode\s+receber|consegue\s+receber)|teto\s+seguro|qual\s+a\s+folga\s+(?:segura|maxima)|folga\s+maxima|capacidade\s+(?:maxima\s+)?(?:segura|de\s+recepcao)|ate\s+quantos\s+(?:leitos?|pacientes?)|sem\s+(?:bater|passar|atingir|ultrapassar)\s*(?:os\s*)?85)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CapacityLimitRegex();

    [GeneratedRegex(@"\b(?:compara|comparar|comparacao|comparativo|diferenca\s+entre|versus|ranking|ordena|ordenar|mais\s+lotad\w*|menos\s+lotad\w*|mais\s+chei\w*|mais\s+vazi\w*|maior\s+(?:ocupacao|lotacao|capacidade|demanda|folga|disponibilidade|pressao)|menor\s+(?:ocupacao|lotacao|capacidade|demanda|folga|disponibilidade|pressao)|mais\s+leitos|menos\s+leitos|pior\s+(?:municipio|cidade)|melhor\s+(?:municipio|cidade)|todos\s+os\s+municipios|lista\s+(?:de\s+)?municipios)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CompareRegex();

    [GeneratedRegex(@"\b(?:santa\s+catarina|estado\s+todo|estadual|macrorregi|macro\s+regi|panorama\s+(?:macrorregional|estadual|de\s+sc)|polos\s+de\s+sc|qual\s+polo|quais\s+polos|como\s+esta\s+sc|situacao\s+de\s+sc)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MacroPanoramaRegex();

    [GeneratedRegex(@"\b(?:previsao|previsoes|previsto|prevista|projecao|projetad\w*|proximos?\s+\d+\s+dias?|\d+\s+dias?|7d|amanha|semana\s+que\s+vem|proxima\s+semana|tendencia|vai\s+lotar|vai\s+sobrecarregar|risco\s+futuro|crescimento\s+de\s+internacoes)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ForecastRegex();

    [GeneratedRegex(@"\b(?:receptor|receptores|para\s+onde|onde\s+(?:posso\s+)?(?:mandar|enviar|transferir|levar)|quem\s+(?:pode\s+receber|tem\s+(?:vaga|folga|leito\s+livre|leitos\s+livres))|vizinho|vizinhos|faixa\s+normal|cidades\s+com\s+folga|hospitais\s+disponiveis|quem\s+esta\s+tranquilo|quem\s+esta\s+com\s+folga)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ReceiversRegex();

    [GeneratedRegex(@"\b(?:simula|simular|simulacao|e\s+se\b|testa|testar|antes\s+(?:e|versus)\s+depois)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SimulatePhraseRegex();

    [GeneratedRegex(@"\b(?:recomenda|recomendacao|sugere|sugira|sugestao|o\s+que\s+(?:fazer|voce\s+faria|devemos\s+fazer|recomenda|sugere)|melhor\s+(?:remanejamento|transferencia|acao|estrategia|plano|destino)|plano\s+de\s+acao|tirar\s+da\s+zona\s+critica|desafogar|aliviar\s+a\s+pressao|resolver\s+a\s+sobrecarga)\b", RegexOptions.CultureInvariant)]
    private static partial Regex RecommendRegex();

    [GeneratedRegex(@"\b(?:sobrecarga|alerta|alertas|critico|critica|criticos|lotado|lotada|lotados|lotacao|pegando\s+fogo|aperto|pressao|resumo|visao\s+geral|como\s+esta\s+a\s+regiao|situacao\s+(?:da\s+regiao|regional|atual|geral|hoje)|como\s+estamos|panorama\s+regional|status\s+da\s+regiao|quem\s+esta\s+(?:critico|em\s+alerta|em\s+risco|lotado))\b", RegexOptions.CultureInvariant)]
    private static partial Regex RegionalAlertsRegex();

    [GeneratedRegex(@"\b(?:diagnostico|detalhe|detalhes|causas|cid|cid-10|cid10|fluxo|hospitais\s+de|hospital\s+de|quantos\s+leitos|leitos\s+livres|leitos\s+disponiveis|leitos\s+ocupados|taxa\s+de\s+ocupacao|como\s+esta|situacao\s+de|status\s+de|populacao)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MunicipalityDetailRegex();
}
