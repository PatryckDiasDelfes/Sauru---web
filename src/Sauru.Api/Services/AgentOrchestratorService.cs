using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services.DeterministicAgent;

namespace Sauru.Api.Services;

public class AgentOrchestratorService(
    IHttpClientFactory httpClientFactory,
    IForecastService forecastService,
    ISimulationService simulationService,
    IConfiguration configuration,
    ILogger<AgentOrchestratorService> logger)
{
    public const string LlmHttpClientName = "LlmProvider";

    private const int MaxToolRounds = 5;
    private const string DefaultBaseUrl = "https://api.openai.com/v1";
    private const string DefaultModel = "gpt-4o-mini";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
    private readonly IForecastService _forecastService = forecastService;
    private readonly ISimulationService _simulationService = simulationService;
    private readonly IConfiguration _configuration = configuration;
    private readonly ILogger<AgentOrchestratorService> _logger = logger;

    private string DefaultRegion => _configuration["Sauru:DefaultRegion"] ?? "42008";
    private string DefaultMonth => _configuration["Sauru:DefaultMonth"] ?? "2026-06";
    private string DefaultBedType => _configuration["Sauru:DefaultBedType"] ?? BedTypes.AdultIcu;

    public Task<AgentChatResponse> ChatAsync(
        AgentChatRequest request,
        CancellationToken ct = default) =>
        ChatAsync(request, allowedRegionCodes: null, ct);

    public async Task<AgentChatResponse> ChatAsync(
        AgentChatRequest request,
        IReadOnlyCollection<string>? allowedRegionCodes,
        CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
            throw new BusinessRuleException("A mensagem para o agente é obrigatória.");

        var regionId = string.IsNullOrWhiteSpace(request.RegionId) ? DefaultRegion : request.RegionId.Trim();
        var referenceMonth = OccupancyCalculator.NormalizeReferenceMonth(request.ReferenceMonth, DefaultMonth);
        var bedType = OccupancyCalculator.NormalizeBedType(request.BedType, DefaultBedType);
        var originMunicipalityId = string.IsNullOrWhiteSpace(request.OriginMunicipalityId)
            ? null
            : request.OriginMunicipalityId.Trim();
        var allowedSet = allowedRegionCodes is not null
            ? new HashSet<string>(allowedRegionCodes, StringComparer.Ordinal)
            : null;

        var apiKey = _configuration["Llm:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return await RunLocalFallbackAsync(
                request.Message.Trim(),
                regionId,
                referenceMonth,
                bedType,
                originMunicipalityId,
                request.ConversationContext,
                allowedSet,
                ct);
        }

        try
        {
            return await RunLlmLoopAsync(
                request.Message.Trim(),
                regionId,
                referenceMonth,
                bedType,
                originMunicipalityId,
                request.ConversationContext,
                allowedSet,
                apiKey,
                ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(
                ex,
                "Falha ao comunicar com o provedor LLM para a região {RegionId}. Aplicando fallback determinístico local.",
                regionId);

            return await RunLocalFallbackAsync(
                request.Message.Trim(),
                regionId,
                referenceMonth,
                bedType,
                originMunicipalityId,
                request.ConversationContext,
                allowedSet,
                ct);
        }
    }

    // ========================================================================
    // OpenAI-Compatible Direct HTTP Function Calling Loop
    // ========================================================================

    private async Task<AgentChatResponse> RunLlmLoopAsync(
        string userMessage,
        string regionId,
        string referenceMonth,
        string bedType,
        string? originMunicipalityId,
        AgentConversationContextDto? conversationContext,
        IReadOnlySet<string>? allowedRegionCodes,
        string apiKey,
        CancellationToken ct)
    {
        var baseUrl = _configuration["Llm:BaseUrl"]?.Trim();
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = DefaultBaseUrl;

        var model = _configuration["Llm:Model"]?.Trim();
        if (string.IsNullOrWhiteSpace(model))
            model = DefaultModel;

        var timeoutSeconds = _configuration.GetValue("Llm:TimeoutSeconds", 25);
        if (timeoutSeconds <= 0)
            timeoutSeconds = 25;

        var endpoint = $"{baseUrl.TrimEnd('/')}/chat/completions";
        var toolsExecuted = new List<AgentToolTraceDto>();
        var messages = new JsonArray
        {
            new JsonObject
            {
                ["role"] = "system",
                ["content"] = BuildSystemPrompt(regionId, referenceMonth, bedType, originMunicipalityId)
            },
            new JsonObject
            {
                ["role"] = "user",
                ["content"] = userMessage
            }
        };

        using var client = _httpClientFactory.CreateClient(LlmHttpClientName);
        string? finalContent = null;

        for (var round = 0; round <= MaxToolRounds; round++)
        {
            var allowTools = round < MaxToolRounds;
            var payload = new JsonObject
            {
                ["model"] = model,
                ["temperature"] = 0.1,
                ["messages"] = messages.DeepClone()
            };

            if (allowTools)
            {
                payload["tools"] = BuildToolDefinitions();
                payload["tool_choice"] = "auto";
            }

            using var responseDoc = await PostChatCompletionAsync(
                client,
                endpoint,
                apiKey,
                payload.ToJsonString(JsonOptions),
                TimeSpan.FromSeconds(timeoutSeconds),
                ct);

            var choiceMessage = ExtractAssistantMessage(responseDoc.RootElement);
            var hasToolCalls = choiceMessage.TryGetProperty("tool_calls", out var toolCallsEl)
                               && toolCallsEl.ValueKind == JsonValueKind.Array
                               && toolCallsEl.GetArrayLength() > 0;

            if (hasToolCalls && allowTools)
            {
                var assistantNode = JsonNode.Parse(choiceMessage.GetRawText())
                    ?? new JsonObject { ["role"] = "assistant", ["content"] = null };
                messages.Add(assistantNode);

                foreach (var toolCall in toolCallsEl.EnumerateArray())
                {
                    var callId = GetStringProperty(toolCall, "id") ?? Guid.NewGuid().ToString("N");
                    var functionEl = toolCall.GetProperty("function");
                    var toolName = GetStringProperty(functionEl, "name") ?? string.Empty;
                    var rawArguments = GetStringProperty(functionEl, "arguments") ?? "{}";

                    var toolResultJson = await ExecuteToolCallAsync(
                        toolName,
                        rawArguments,
                        regionId,
                        referenceMonth,
                        bedType,
                        originMunicipalityId,
                        toolsExecuted,
                        ct);

                    messages.Add(new JsonObject
                    {
                        ["role"] = "tool",
                        ["tool_call_id"] = callId,
                        ["content"] = toolResultJson
                    });
                }

                continue;
            }

            finalContent = GetStringProperty(choiceMessage, "content");
            break;
        }

        if (string.IsNullOrWhiteSpace(finalContent))
        {
            return await RunLocalFallbackAsync(
                userMessage,
                regionId,
                referenceMonth,
                bedType,
                originMunicipalityId,
                conversationContext,
                allowedRegionCodes,
                ct);
        }

        var (reply, parsedAction) = ParseAssistantOutput(finalContent, bedType, referenceMonth);
        var (validatedAction, guardrailApplied, finalReply) = await ApplyServerGuardrailAsync(
            parsedAction,
            reply,
            bedType,
            referenceMonth,
            ct);

        return new AgentChatResponse(
            Reply: finalReply,
            Mode: "llm",
            ToolsExecuted: toolsExecuted,
            SuggestedAction: validatedAction,
            GuardrailApplied: guardrailApplied);
    }

    private static async Task<JsonDocument> PostChatCompletionAsync(
        HttpClient client,
        string endpoint,
        string apiKey,
        string requestJson,
        TimeSpan timeout,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        using var response = await client.SendAsync(request, timeoutCts.Token);
        var responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Provedor LLM retornou HTTP {(int)response.StatusCode}.",
                inner: null,
                statusCode: response.StatusCode);
        }

        return JsonDocument.Parse(responseBody);
    }

    private static JsonElement ExtractAssistantMessage(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("Resposta do provedor LLM sem 'choices'.");
        }

        var firstChoice = choices[0];
        if (!firstChoice.TryGetProperty("message", out var message)
            || message.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Resposta do provedor LLM sem 'message'.");
        }

        return message;
    }

    // ========================================================================
    // Tool Dispatch (Exact 3 Tools from AGENTS.md §3)
    // ========================================================================

    private async Task<string> ExecuteToolCallAsync(
        string toolName,
        string rawArguments,
        string contextRegionId,
        string contextMonth,
        string contextBedType,
        string? contextOriginId,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        JsonDocument? argsDoc = null;
        try
        {
            argsDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(rawArguments) ? "{}" : rawArguments);
            var args = argsDoc.RootElement;

            return toolName switch
            {
                "consultar_previsao_regional" => await ExecuteRegionalForecastToolAsync(
                    args, contextRegionId, contextMonth, contextBedType, trace, ct),

                "buscar_municipios_receptores" => await ExecuteReceiversToolAsync(
                    args, contextOriginId, contextBedType, contextMonth, trace, ct),

                "simular_transferencia" => await ExecuteSimulationToolAsync(
                    args, contextBedType, contextMonth, trace, ct),

                _ => RecordAndSerializeToolError(
                    toolName,
                    rawArguments,
                    $"Ferramenta não reconhecida: '{toolName}'. Utilize apenas consultar_previsao_regional, buscar_municipios_receptores ou simular_transferencia.",
                    trace)
            };
        }
        catch (Exception ex) when (ex is BusinessRuleException or NotFoundException or JsonException)
        {
            return RecordAndSerializeToolError(toolName, rawArguments, ex.Message, trace);
        }
        finally
        {
            argsDoc?.Dispose();
        }
    }

    private async Task<string> ExecuteRegionalForecastToolAsync(
        JsonElement args,
        string contextRegionId,
        string contextMonth,
        string contextBedType,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        var regionId = GetStringProperty(args, "regiao_id");
        if (string.IsNullOrWhiteSpace(regionId))
            regionId = contextRegionId;

        var month = GetStringProperty(args, "mes_referencia");
        if (string.IsNullOrWhiteSpace(month))
            month = contextMonth;

        var overview = await _forecastService.GetRegionalOverviewAsync(regionId, contextBedType, month, ct);
        trace.Add(BuildRegionalTrace(overview));

        var toolPayload = new
        {
            regiao = overview.Region,
            tipo_leito = overview.BedType,
            mes_referencia = overview.ReferenceMonth,
            kpis = overview.Kpis,
            alertas = overview.Alerts,
            municipios = overview.Municipalities.Select(m => new
            {
                municipio_id = m.MunicipalityId,
                nome = m.Name,
                hospital_cnes = m.HospitalCnes,
                hospital_nome = m.HospitalName,
                indicador_atual = m.CurrentIndicator,
                indicador_previsto_7d = m.Forecast7dIndicator,
                tendencia_percentual = m.TrendPercent
            }),
            fonte = overview.Source
        };

        return JsonSerializer.Serialize(toolPayload, JsonOptions);
    }

    private async Task<string> ExecuteReceiversToolAsync(
        JsonElement args,
        string? contextOriginId,
        string contextBedType,
        string contextMonth,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        var originId = GetStringProperty(args, "municipio_origem_id");
        if (string.IsNullOrWhiteSpace(originId))
            originId = contextOriginId;

        if (string.IsNullOrWhiteSpace(originId))
            throw new BusinessRuleException("O parâmetro 'municipio_origem_id' é obrigatório para buscar receptores.");

        var bedType = GetStringProperty(args, "tipo_leito");
        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, contextBedType);

        var receivers = await _simulationService.GetReceiversAsync(originId, effectiveBedType, contextMonth, ct);
        trace.Add(BuildReceiversTrace(originId, originId, effectiveBedType, receivers));
        return JsonSerializer.Serialize(receivers, JsonOptions);
    }

    private async Task<string> ExecuteSimulationToolAsync(
        JsonElement args,
        string contextBedType,
        string contextMonth,
        List<AgentToolTraceDto> trace,
        CancellationToken ct)
    {
        var originId = GetStringProperty(args, "origem_id") ?? string.Empty;
        var destinationId = GetStringProperty(args, "destino_id") ?? string.Empty;
        var bedType = OccupancyCalculator.NormalizeBedType(GetStringProperty(args, "tipo_leito"), contextBedType);
        var bedCount = TryGetIntProperty(args, "qtd_leitos", out var parsedCount) ? parsedCount : 0;

        var simulation = await _simulationService.SimulateTransferAsync(
            new TransferSimulationRequest(originId, destinationId, bedType, bedCount, contextMonth),
            ct);

        trace.Add(BuildSimulationTrace(simulation));
        return JsonSerializer.Serialize(simulation, JsonOptions);
    }

    private static AgentToolTraceDto BuildRegionalTrace(RegionalOverviewResponse overview) =>
        new(
            Tool: "consultar_previsao_regional",
            ArgumentsJson: JsonSerializer.Serialize(
                new { regiao_id = overview.Region.RegionId, mes_referencia = overview.ReferenceMonth },
                JsonOptions),
            Summary: string.Format(
                PtBr,
                "Região {0} ({1}, {2}): {3} alerta(s) crítico(s), ocupação regional de {4:0.0}% ({5}/{6} leitos).",
                overview.Region.RegionId,
                overview.Region.Name,
                overview.ReferenceMonth,
                overview.Alerts.Count,
                overview.Kpis.OccupancyRate,
                overview.Kpis.OccupiedBeds,
                overview.Kpis.TotalBeds));

    private static AgentToolTraceDto BuildReceiversTrace(
        string originId,
        string originLabel,
        string bedType,
        IReadOnlyList<ReceiverMunicipalityDto> receivers) =>
        new(
            Tool: "buscar_municipios_receptores",
            ArgumentsJson: JsonSerializer.Serialize(
                new { municipio_origem_id = originId, tipo_leito = bedType },
                JsonOptions),
            Summary: receivers.Count > 0
                ? string.Format(
                    PtBr,
                    "{0} receptor(es) viável(is) para {1}: {2}.",
                    receivers.Count,
                    originLabel,
                    string.Join("; ", receivers.Select(r => string.Format(
                        PtBr,
                        "{0} ({1:0.0} km, {2:0.0}%, folga segura de {3} leito(s))",
                        r.MunicipalityName,
                        r.DistanceKm,
                        r.ProjectedDemand?.PressurePercent ?? r.CurrentIndicator.OccupancyRate,
                        r.SafeReceptionCapacity))))
                : $"Nenhum município receptor em status Normal encontrado na mesma CIR para {originLabel}.");

    private static AgentToolTraceDto BuildSimulationTrace(TransferSimulationResponse simulation) =>
        new(
            Tool: "simular_transferencia",
            ArgumentsJson: JsonSerializer.Serialize(
                new
                {
                    origem_id = simulation.OriginId,
                    destino_id = simulation.DestinationId,
                    tipo_leito = simulation.BedType,
                    qtd_leitos = simulation.BedCount
                },
                JsonOptions),
            Summary: simulation.ProjectedWindow is not null
                ? simulation.Rationale
                : simulation.Feasible
                ? string.Format(
                    PtBr,
                    "Simulação viável ({0} → {1}, {2} leito(s)): origem {3:0.0}% → {4:0.0}%; destino {5:0.0}% → {6:0.0}%.",
                    simulation.OriginName,
                    simulation.DestinationName,
                    simulation.BedCount,
                    simulation.OriginBefore.OccupancyRate,
                    simulation.OriginAfter.OccupancyRate,
                    simulation.DestinationBefore.OccupancyRate,
                    simulation.DestinationAfter.OccupancyRate)
                : string.Format(
                    PtBr,
                    "Simulação bloqueada ({0} → {1}, {2} leito(s)): {3}",
                    simulation.OriginName,
                    simulation.DestinationName,
                    simulation.BedCount,
                    simulation.BlockReason ?? "destino ultrapassa o limite de 85,0%."));

    private static string RecordAndSerializeToolError(
        string toolName,
        string rawArguments,
        string errorMessage,
        List<AgentToolTraceDto> trace)
    {
        trace.Add(new AgentToolTraceDto(
            string.IsNullOrWhiteSpace(toolName) ? "unknown_tool" : toolName,
            string.IsNullOrWhiteSpace(rawArguments) ? "{}" : rawArguments,
            $"Erro na execução da ferramenta: {errorMessage}"));

        return JsonSerializer.Serialize(new { erro = errorMessage }, JsonOptions);
    }

    // ========================================================================
    // Server-Side Guardrail Revalidation (RN-08)
    // ========================================================================

    private async Task<(AgentSuggestedActionDto? Action, bool GuardrailApplied, string Reply)> ApplyServerGuardrailAsync(
        AgentSuggestedActionDto? candidate,
        string reply,
        string contextBedType,
        string contextMonth,
        CancellationToken ct)
    {
        if (candidate is null)
            return (null, false, reply);

        try
        {
            var normalizedBedType = OccupancyCalculator.NormalizeBedType(candidate.BedType, contextBedType);
            var normalizedMonth = OccupancyCalculator.NormalizeReferenceMonth(candidate.ReferenceMonth, contextMonth);

            if (string.IsNullOrWhiteSpace(candidate.OriginId)
                || string.IsNullOrWhiteSpace(candidate.DestinationId)
                || candidate.BedCount <= 0)
            {
                const string invalidReason = "parâmetros de origem, destino ou quantidade de leitos inválidos para remanejamento seguro (< 85,0%).";
                return (null, true, AppendGuardrailNotice(reply, invalidReason));
            }

            var validation = await _simulationService.SimulateTransferAsync(
                new TransferSimulationRequest(
                    candidate.OriginId.Trim(),
                    candidate.DestinationId.Trim(),
                    normalizedBedType,
                    candidate.BedCount,
                    normalizedMonth),
                ct);

            var destinationPressure = validation.ProjectedWindow?.DestinationAfter.PressurePercent
                ?? validation.DestinationAfter.OccupancyRate;
            var isSafe = validation.Feasible && (validation.ProjectedWindow?.DestinationBelowLimit
                ?? destinationPressure < OccupancyCalculator.CriticalThreshold);

            if (!isSafe)
            {
                var reason = validation.BlockReason
                    ?? string.Format(
                        PtBr,
                        "o destino ({0}) atingiria {1:0.0}% de ocupação, alcançando ou ultrapassando o limite crítico de 85,0% (RN-08).",
                        validation.DestinationName,
                        destinationPressure);

                return (null, true, AppendGuardrailNotice(reply, reason));
            }

            var canonicalAction = new AgentSuggestedActionDto(
                OriginId: validation.OriginId,
                OriginName: validation.OriginName,
                DestinationId: validation.DestinationId,
                DestinationName: validation.DestinationName,
                BedType: validation.BedType,
                BedCount: validation.BedCount,
                ReferenceMonth: validation.ReferenceMonth,
                RegionId: candidate.RegionId);

            return (canonicalAction, false, reply);
        }
        catch (Exception ex) when (ex is BusinessRuleException or NotFoundException)
        {
            return (null, true, AppendGuardrailNotice(reply, ex.Message));
        }
    }

    private static string AppendGuardrailNotice(string reply, string reason)
    {
        var notice = reason.Contains("85", StringComparison.OrdinalIgnoreCase)
            ? $"Guardrail de segurança (RN-08) aplicado: sugestão de transferência bloqueada pelo servidor — {reason}"
            : $"Guardrail de segurança (RN-08, limite < 85,0%) aplicado: sugestão de transferência bloqueada pelo servidor — {reason}";

        return string.IsNullOrWhiteSpace(reply)
            ? notice
            : $"{reply.Trim()}\n\n{notice}";
    }

    // ========================================================================
    // Deterministic Local Intelligence Engine (No LLM_API_KEY or Fallback)
    // ========================================================================

    private Task<AgentChatResponse> RunLocalFallbackAsync(
        string userMessage,
        string regionId,
        string referenceMonth,
        string bedType,
        string? originMunicipalityId,
        AgentConversationContextDto? conversationContext,
        IReadOnlySet<string>? allowedRegionCodes,
        CancellationToken ct)
    {
        var engine = new DeterministicAgentEngine(
            _forecastService,
            _simulationService,
            ApplyServerGuardrailAsync,
            BuildRegionalTrace,
            BuildReceiversTrace,
            BuildSimulationTrace);

        return engine.ExecuteAsync(
            userMessage,
            regionId,
            referenceMonth,
            bedType,
            originMunicipalityId,
            conversationContext,
            allowedRegionCodes,
            ct);
    }

    // ========================================================================
    // Prompt, Tool Definitions & Output Parsing
    // ========================================================================

    private static string BuildSystemPrompt(
        string regionId,
        string referenceMonth,
        string bedType,
        string? originMunicipalityId)
    {
        var originLine = string.IsNullOrWhiteSpace(originMunicipalityId)
            ? string.Empty
            : $"\n- Município de origem em foco: {originMunicipalityId}";

        return $$$"""
            Você é o Agente Inteligente do SAURU (Sistema de Alocação e Utilização de Recursos de Saúde), apoiando o Gestor Regional de Saúde em Santa Catarina.

            Contexto atual da tela:
            - Região de Saúde (CIR): {{{regionId}}}
            - Competência fechada: {{{referenceMonth}}}
            - Tipo de leito: {{{bedType}}}{{{originLine}}}

            Regras obrigatórias:
            1. Utilize as ferramentas disponíveis (`consultar_previsao_regional`, `buscar_municipios_receptores`, `simular_transferencia`) antes de recomendar qualquer ação.
            2. Baseie-se ESTRITAMENTE nos números retornados pelas ferramentas. NUNCA invente taxas, leitos, distâncias, códigos IBGE ou nomes.
            3. GUARDRAIL RN-08: NUNCA sugira transferência que leve o município receptor a atingir ou ultrapassar 85,0% de ocupação (`destino_depois.taxa_ocupacao` deve ser estritamente menor que 85,0% e `viavel == true`).
            4. RN-07: Considere apenas municípios receptores da mesma Região de Saúde, mesmo tipo de leito e status Normal (< 75%), priorizando menor distância.
            5. Escreva respostas curtas, técnicas e orientadas à decisão rápida em Português (PT-BR), lembrando que toda recomendação é simulada e depende da aprovação do gestor (RN-09/RN-10).
            6. Retorne sua resposta final como um único objeto JSON válido (sem texto fora do JSON) no formato:
            {"reply":"Texto técnico curto em PT-BR.","suggested_action":{"origem_id":"420360","origem_nome":"Campos Novos","destino_id":"420900","destino_nome":"Joaçaba","tipo_leito":"{{{bedType}}}","qtd_leitos":2,"mes_referencia":"{{{referenceMonth}}}"}}
            Se não houver transferência segura viável ou recomendada, defina `"suggested_action": null`.
            """;
    }

    private static JsonArray BuildToolDefinitions() =>
    [
        new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = "consultar_previsao_regional",
                ["description"] = "Consulta a visão geral e a previsão de 7 dias de uma Região de Saúde (CIR), retornando alertas críticos (> 85%), municípios com ocupação atual/prevista e KPIs regionais (CNES + SIH/SUS).",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["regiao_id"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Código da Região de Saúde (CIR), por exemplo 42008."
                        },
                        ["mes_referencia"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Mês de referência fechado no formato AAAA-MM, por exemplo 2026-06."
                        }
                    },
                    ["required"] = new JsonArray("regiao_id", "mes_referencia")
                }
            }
        },
        new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = "buscar_municipios_receptores",
                ["description"] = "Lista até 3 municípios receptores viáveis na mesma Região de Saúde com mesmo tipo de leito e status Normal (< 75%), ordenados pela menor distância em linha reta (RN-07), incluindo folga segura abaixo de 85%.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["municipio_origem_id"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Código IBGE de 6 dígitos do município de origem em alerta, por exemplo 420360."
                        },
                        ["tipo_leito"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["enum"] = new JsonArray(BedTypes.AdultIcu, BedTypes.Clinical),
                            ["description"] = "Tipo de leito SUS: uti_adulto ou clinico."
                        }
                    },
                    ["required"] = new JsonArray("municipio_origem_id", "tipo_leito")
                }
            }
        },
        new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = "simular_transferencia",
                ["description"] = "Simula (somente leitura) a transferência preventiva de leitos/pacientes entre origem e destino, retornando indicadores Antes vs. Depois e verificando o bloqueio RN-08 (destino < 85%).",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["origem_id"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Código IBGE de 6 dígitos do município de origem."
                        },
                        ["destino_id"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["description"] = "Código IBGE de 6 dígitos do município receptor."
                        },
                        ["tipo_leito"] = new JsonObject
                        {
                            ["type"] = "string",
                            ["enum"] = new JsonArray(BedTypes.AdultIcu, BedTypes.Clinical),
                            ["description"] = "Tipo de leito SUS: uti_adulto ou clinico."
                        },
                        ["qtd_leitos"] = new JsonObject
                        {
                            ["type"] = "integer",
                            ["minimum"] = 1,
                            ["description"] = "Quantidade inteira de leitos/pacientes a transferir na simulação."
                        }
                    },
                    ["required"] = new JsonArray("origem_id", "destino_id", "tipo_leito", "qtd_leitos")
                }
            }
        }
    ];

    internal static (string Reply, AgentSuggestedActionDto? SuggestedAction) ParseAssistantOutput(
        string rawContent,
        string defaultBedType,
        string defaultMonth)
    {
        var trimmed = rawContent.Trim();
        var candidateJson = ExtractJsonObjectCandidate(trimmed);

        if (candidateJson is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(candidateJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var root = doc.RootElement;
                    var reply = GetStringProperty(root, "reply");
                    AgentSuggestedActionDto? suggestedAction = null;

                    if (root.TryGetProperty("suggested_action", out var actionEl)
                        && actionEl.ValueKind == JsonValueKind.Object)
                    {
                        var originId = GetStringProperty(actionEl, "origem_id") ?? string.Empty;
                        var originName = GetStringProperty(actionEl, "origem_nome") ?? string.Empty;
                        var destId = GetStringProperty(actionEl, "destino_id") ?? string.Empty;
                        var destName = GetStringProperty(actionEl, "destino_nome") ?? string.Empty;
                        var bedType = GetStringProperty(actionEl, "tipo_leito") ?? defaultBedType;
                        var bedCount = TryGetIntProperty(actionEl, "qtd_leitos", out var parsed) ? parsed : 0;
                        var month = GetStringProperty(actionEl, "mes_referencia") ?? defaultMonth;

                        suggestedAction = new AgentSuggestedActionDto(
                            OriginId: originId,
                            OriginName: originName,
                            DestinationId: destId,
                            DestinationName: destName,
                            BedType: bedType,
                            BedCount: bedCount,
                            ReferenceMonth: month);
                    }

                    if (!string.IsNullOrWhiteSpace(reply))
                        return (reply.Trim(), suggestedAction);

                    if (suggestedAction is not null)
                        return ("Recomendação estruturada gerada a partir dos dados regionais.", suggestedAction);
                }
            }
            catch (JsonException)
            {
                // Fall back to returning the raw PT-BR assistant text
            }
        }

        return (trimmed, null);
    }

    private static string? ExtractJsonObjectCandidate(string text)
    {
        var cleaned = text;
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = cleaned.IndexOf('\n');
            if (firstNewline >= 0)
            {
                cleaned = cleaned[(firstNewline + 1)..];
                var closingFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
                if (closingFence >= 0)
                    cleaned = cleaned[..closingFence];
                cleaned = cleaned.Trim();
            }
        }

        if (cleaned.StartsWith('{') && cleaned.EndsWith('}'))
            return cleaned;

        var start = cleaned.IndexOf('{');
        var end = cleaned.LastIndexOf('}');
        if (start >= 0 && end > start)
            return cleaned[start..(end + 1)];

        return null;
    }

    private static string? GetStringProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }

    private static bool TryGetIntProperty(JsonElement element, string propertyName, out int value)
    {
        value = 0;
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var prop))
            return false;

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out value))
            return true;

        if (prop.ValueKind == JsonValueKind.String
            && int.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        return false;
    }
}
