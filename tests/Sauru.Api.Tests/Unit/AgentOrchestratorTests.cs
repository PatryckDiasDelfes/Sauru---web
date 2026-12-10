using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Sauru.Api.Contracts;
using Sauru.Api.Services;

namespace Sauru.Api.Tests.Unit;

public class AgentOrchestratorTests
{
    private static IConfiguration BuildLlmConfig(string apiKey) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:BaseUrl"] = "https://mock-llm.local/v1",
                ["Llm:ApiKey"] = apiKey,
                ["Llm:Model"] = "gpt-4o-mini",
                ["Llm:TimeoutSeconds"] = "10",
                ["Sauru:DefaultRegion"] = "42008",
                ["Sauru:DefaultMonth"] = "2026-06",
                ["Sauru:DefaultBedType"] = BedTypes.AdultIcu
            })
            .Build();

    [Fact]
    public async Task ChatAsync_ExecutesAllThreeToolCalls_SendsRoleToolBack_AndReturnsSafeSuggestedAction()
    {
        var llmResponses = new Queue<string>(
        [
            // Turn 1: invoke consultar_previsao_regional
            """
            {
              "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                  "role": "assistant",
                  "content": null,
                  "tool_calls": [{
                    "id": "call_1",
                    "type": "function",
                    "function": {
                      "name": "consultar_previsao_regional",
                      "arguments": "{\"regiao_id\":\"42008\",\"mes_referencia\":\"2026-06\"}"
                    }
                  }]
                }
              }]
            }
            """,
            // Turn 2: invoke buscar_municipios_receptores
            """
            {
              "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                  "role": "assistant",
                  "content": null,
                  "tool_calls": [{
                    "id": "call_2",
                    "type": "function",
                    "function": {
                      "name": "buscar_municipios_receptores",
                      "arguments": "{\"municipio_origem_id\":\"420360\",\"tipo_leito\":\"uti_adulto\"}"
                    }
                  }]
                }
              }]
            }
            """,
            // Turn 3: invoke simular_transferencia
            """
            {
              "choices": [{
                "finish_reason": "tool_calls",
                "message": {
                  "role": "assistant",
                  "content": null,
                  "tool_calls": [{
                    "id": "call_3",
                    "type": "function",
                    "function": {
                      "name": "simular_transferencia",
                      "arguments": "{\"origem_id\":\"420360\",\"destino_id\":\"420900\",\"tipo_leito\":\"uti_adulto\",\"qtd_leitos\":2}"
                    }
                  }]
                }
              }]
            }
            """,
            // Turn 4: final structured response in PT-BR
            """
            {
              "choices": [{
                "finish_reason": "stop",
                "message": {
                  "role": "assistant",
                  "content": "{\"reply\":\"Campos Novos está em sobrecarga crítica (90,0% em UTI Adulto). Recomendo remanejar 2 leitos para Joaçaba (37,5 km), reduzindo a origem para 70,0% e mantendo o destino em 70,0% (abaixo de 85%).\",\"suggested_action\":{\"origem_id\":\"420360\",\"origem_nome\":\"Campos Novos\",\"destino_id\":\"420900\",\"destino_nome\":\"Joaçaba\",\"tipo_leito\":\"uti_adulto\",\"qtd_leitos\":2,\"mes_referencia\":\"2026-06\"}}"
                }
              }]
            }
            """
        ]);

        var handler = new RecordingHttpMessageHandler(llmResponses);
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: "test-api-key"),
            NullLogger<AgentOrchestratorService>.Instance);

        var response = await orchestrator.ChatAsync(new AgentChatRequest(
            Message: "Analise a sobrecarga da região 42008 e sugira remanejamento seguro.",
            RegionId: "42008",
            ReferenceMonth: "2026-06",
            BedType: BedTypes.AdultIcu));

        Assert.Equal("llm", response.Mode);
        Assert.False(response.GuardrailApplied);
        Assert.Contains("Campos Novos", response.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Joaçaba", response.Reply, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(4, handler.RecordedBodies.Count);

        // Verify tools were declared in first request
        using var firstReq = JsonDocument.Parse(handler.RecordedBodies[0]);
        var toolNames = firstReq.RootElement.GetProperty("tools")
            .EnumerateArray()
            .Select(t => t.GetProperty("function").GetProperty("name").GetString())
            .ToArray();
        Assert.Contains("consultar_previsao_regional", toolNames);
        Assert.Contains("buscar_municipios_receptores", toolNames);
        Assert.Contains("simular_transferencia", toolNames);

        // Verify role="tool" messages were sent back in the final request
        using var finalReq = JsonDocument.Parse(handler.RecordedBodies[^1]);
        var toolMessages = finalReq.RootElement.GetProperty("messages")
            .EnumerateArray()
            .Where(m => m.GetProperty("role").GetString() == "tool")
            .ToList();
        Assert.Equal(3, toolMessages.Count);
        Assert.Equal("call_1", toolMessages[0].GetProperty("tool_call_id").GetString());
        Assert.Equal("call_2", toolMessages[1].GetProperty("tool_call_id").GetString());
        Assert.Equal("call_3", toolMessages[2].GetProperty("tool_call_id").GetString());

        // Verify executed tool trace
        Assert.Contains(response.ToolsExecuted, t => t.Tool == "consultar_previsao_regional");
        Assert.Contains(response.ToolsExecuted, t => t.Tool == "buscar_municipios_receptores");
        Assert.Contains(response.ToolsExecuted, t => t.Tool == "simular_transferencia");

        // Verify safe suggested action
        Assert.NotNull(response.SuggestedAction);
        Assert.Equal("420360", response.SuggestedAction!.OriginId);
        Assert.Equal("420900", response.SuggestedAction.DestinationId);
        Assert.Equal(2, response.SuggestedAction.BedCount);
    }

    [Fact]
    public async Task ChatAsync_ServerGuardrailBlocksUnsafeSuggestedAction_WhenDestinationReaches85PercentOrMore()
    {
        var llmResponses = new Queue<string>(
        [
            """
            {
              "choices": [{
                "finish_reason": "stop",
                "message": {
                  "role": "assistant",
                  "content": "{\"reply\":\"Recomendo transferir 8 leitos de Campos Novos para Joaçaba.\",\"suggested_action\":{\"origem_id\":\"420360\",\"origem_nome\":\"Campos Novos\",\"destino_id\":\"420900\",\"destino_nome\":\"Joaçaba\",\"tipo_leito\":\"uti_adulto\",\"qtd_leitos\":8,\"mes_referencia\":\"2026-06\"}}"
                }
              }]
            }
            """
        ]);

        var handler = new RecordingHttpMessageHandler(llmResponses);
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: "test-api-key"),
            NullLogger<AgentOrchestratorService>.Instance);

        var response = await orchestrator.ChatAsync(new AgentChatRequest(
            Message: "Transfira 8 pacientes de UTI para Joaçaba.",
            RegionId: "42008",
            ReferenceMonth: "2026-06",
            BedType: BedTypes.AdultIcu));

        Assert.True(response.GuardrailApplied);
        Assert.Null(response.SuggestedAction);
        Assert.Contains("85", response.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ChatAsync_UsesDeterministicLocalFallback_WhenLlmApiKeyIsEmpty()
    {
        var handler = new RecordingHttpMessageHandler(new Queue<string>());
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: ""),
            NullLogger<AgentOrchestratorService>.Instance);

        var response = await orchestrator.ChatAsync(new AgentChatRequest(
            Message: "Existe sobrecarga crítica na região?",
            RegionId: "42008",
            ReferenceMonth: "2026-06",
            BedType: BedTypes.AdultIcu));

        Assert.Empty(handler.RecordedBodies);
        Assert.Equal("local_fallback", response.Mode);
        Assert.False(response.GuardrailApplied);
        Assert.False(string.IsNullOrWhiteSpace(response.Reply));
        Assert.NotEmpty(response.ToolsExecuted);
        Assert.NotNull(response.SuggestedAction);
        Assert.Equal("420360", response.SuggestedAction!.OriginId);
        Assert.Equal("420900", response.SuggestedAction.DestinationId);
        Assert.True(response.SuggestedAction.BedCount > 0);
        Assert.True(response.SuggestedAction.BedCount <= 7);
    }

    [Fact]
    public async Task ChatAsync_ParsesMarkdownFencedJson_AndCanonicalizesSafeSuggestedAction()
    {
        var llmResponses = new Queue<string>(
        [
            """
            {
              "choices": [{
                "finish_reason": "stop",
                "message": {
                  "role": "assistant",
                  "content": "```json\n{\"reply\":\"Transferir 2 leitos de UTI Adulto de Campos Novos para Joaçaba mantém ambos em faixa Normal.\",\"suggested_action\":{\"origem_id\":\"420360\",\"origem_nome\":\"\",\"destino_id\":\"420900\",\"destino_nome\":\"\",\"tipo_leito\":\"uti_adulto\",\"qtd_leitos\":2,\"mes_referencia\":\"2026-06\"}}\n```"
                }
              }]
            }
            """
        ]);

        var handler = new RecordingHttpMessageHandler(llmResponses);
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: "test-api-key"),
            NullLogger<AgentOrchestratorService>.Instance);

        var response = await orchestrator.ChatAsync(new AgentChatRequest(
            Message: "Sugira um remanejamento seguro.",
            RegionId: "42008",
            ReferenceMonth: "2026-06",
            BedType: BedTypes.AdultIcu));

        Assert.Equal("llm", response.Mode);
        Assert.False(response.GuardrailApplied);
        Assert.NotNull(response.SuggestedAction);
        Assert.Equal("Campos Novos", response.SuggestedAction!.OriginName);
        Assert.Equal("Joaçaba", response.SuggestedAction.DestinationName);
        Assert.Equal(2, response.SuggestedAction.BedCount);
    }

    [Fact]
    public async Task ChatAsync_FallsBackDeterministically_WhenLlmProviderReturnsHttpError()
    {
        var handler = new FailingHttpMessageHandler(HttpStatusCode.ServiceUnavailable);
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: "test-api-key"),
            NullLogger<AgentOrchestratorService>.Instance);

        var response = await orchestrator.ChatAsync(new AgentChatRequest(
            Message: "Analise sobrecarga na região 42008.",
            RegionId: "42008",
            ReferenceMonth: "2026-06",
            BedType: BedTypes.AdultIcu));

        Assert.Equal("local_fallback", response.Mode);
        Assert.False(response.GuardrailApplied);
        Assert.NotEmpty(response.ToolsExecuted);
        Assert.NotNull(response.SuggestedAction);
        Assert.Equal("420360", response.SuggestedAction!.OriginId);
        Assert.Equal("420900", response.SuggestedAction.DestinationId);
    }

    [Fact]
    public async Task ChatAsync_ThrowsBusinessRuleException_WhenMessageIsBlank()
    {
        var handler = new RecordingHttpMessageHandler(new Queue<string>());
        var orchestrator = new AgentOrchestratorService(
            new FakeHttpClientFactory(handler),
            new FakeForecastService(),
            new FakeSimulationService(),
            BuildLlmConfig(apiKey: ""),
            NullLogger<AgentOrchestratorService>.Instance);

        await Assert.ThrowsAsync<Sauru.Api.Infra.BusinessRuleException>(() =>
            orchestrator.ChatAsync(new AgentChatRequest("   ")));
    }

    // ========================================================================
    // Test Doubles
    // ========================================================================

    private sealed class FailingHttpMessageHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent("{\"error\":\"unavailable\"}", Encoding.UTF8, "application/json")
            });
    }

    private sealed class RecordingHttpMessageHandler(Queue<string> responses) : HttpMessageHandler
    {
        public List<string> RecordedBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is not null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : string.Empty;
            RecordedBodies.Add(body);

            var nextJson = responses.Dequeue();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(nextJson, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false) { BaseAddress = new Uri("https://mock-llm.local/v1/") };
    }

    private sealed class FakeForecastService : IForecastService
    {
        private static readonly BedOccupancyIndicatorDto CamposNovosNow =
            new(BedTypes.AdultIcu, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false);
        private static readonly BedOccupancyIndicatorDto CamposNovosForecast =
            new(BedTypes.AdultIcu, 100.0, 10, 10, 0, OccupancyStatuses.Critical, "SIH/SUS + CNES", true);
        private static readonly BedOccupancyIndicatorDto JoacabaNow =
            new(BedTypes.AdultIcu, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);
        private static readonly BedOccupancyIndicatorDto JoacabaForecast =
            new(BedTypes.AdultIcu, 67.5, 40, 27, 13, OccupancyStatuses.Normal, "SIH/SUS + CNES", true);

        public Task<IReadOnlyList<RegionSummaryDto>> GetRegionsAsync(string? bedType = null, string? month = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RegionSummaryDto>>([
                new("42008", "Meio Oeste", "MEIO OESTE", 2, 3)
            ]);

        public Task<RegionalOverviewResponse> GetRegionalOverviewAsync(string regionId, string? bedType = null, string? month = null, CancellationToken ct = default)
        {
            var now = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);
            var alert = new OverloadAlertDto(
                AlertId: "420360-uti_adulto-2026-06",
                MunicipalityId: "420360",
                IbgeCode: "420360",
                MunicipalityName: "Campos Novos",
                HospitalCnes: "2379767",
                HospitalName: "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO",
                BedType: BedTypes.AdultIcu,
                Reason: "Ocupação atual de 90,0% acima do limite crítico de 85%.",
                CurrentIndicator: CamposNovosNow,
                Forecast7dIndicator: CamposNovosForecast,
                ForecastAdmissions7d: 108,
                CalculatedAt: now,
                Source: "CNES + SIH/SUS",
                Simulated: false);

            var municipalities = new[]
            {
                new MunicipalityDto("420360", "420360", "4203600", "Campos Novos", "42008", "Meio Oeste", "MEIO OESTE",
                    -27.399, -51.224, "2379767", "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO",
                    [new("2379767", "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO", CamposNovosNow)],
                    CamposNovosNow, CamposNovosForecast, 10.5, 36932, 439, "CNES + SIH/SUS", false),
                new MunicipalityDto("420900", "420900", "4209003", "Joaçaba", "42008", "Meio Oeste", "MEIO OESTE",
                    -27.174, -51.507, "2560771", "HOSPITAL UNIVERSITARIO SANTA TEREZINHA",
                    [new("2560771", "HOSPITAL UNIVERSITARIO SANTA TEREZINHA", JoacabaNow)],
                    JoacabaNow, JoacabaForecast, 3.0, 30146, 1385, "CNES + SIH/SUS", false)
            };

            return Task.FromResult(new RegionalOverviewResponse(
                Region: new("42008", "Meio Oeste", "MEIO OESTE", 2, 3),
                BedType: bedType ?? BedTypes.AdultIcu,
                ReferenceMonth: month ?? "2026-06",
                UpdatedAt: now,
                Kpis: new(70.0, 50, 35, 15, 1, 2, 1, 1, 1824, 4.2),
                Alerts: [alert],
                Municipalities: municipalities,
                CapacitySeries: [new("2026-06", "Jun/26", 1824, 50, 70.0)],
                TerritoryMap: [new("Joaçaba", "MEIO OESTE", 70.0, OccupancyStatuses.Normal, 50, 35, "42008")],
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: false));
        }

        public Task<MunicipalityForecastResponse> GetMunicipalityForecastAsync(string regionId, string? municipalityId = null, string? bedType = null, string? month = null, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<MunicipalityDetailResponse> GetMunicipalityDetailAsync(string municipalityId, string? bedType = null, string? month = null, CancellationToken ct = default) =>
            throw new NotImplementedException();
    }

    private sealed class FakeSimulationService : ISimulationService
    {
        public Task<IReadOnlyList<ReceiverMunicipalityDto>> GetReceiversAsync(string originMunicipalityId, string? bedType = null, string? month = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReceiverMunicipalityDto>>([
                new ReceiverMunicipalityDto(
                    MunicipalityId: "420900",
                    IbgeCode: "420900",
                    MunicipalityName: "Joaçaba",
                    HospitalCnes: "2560771",
                    HospitalName: "HOSPITAL UNIVERSITARIO SANTA TEREZINHA",
                    DistanceKm: 37.5,
                    HistoricalMonthlyFlow: 50,
                    CurrentIndicator: new(BedTypes.AdultIcu, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false),
                    SafeReceptionCapacity: 7,
                    Source: "CNES + SIH/SUS + IBGE",
                    Simulated: false)
            ]);

        public Task<TransferSimulationResponse> SimulateTransferAsync(TransferSimulationRequest request, CancellationToken ct = default)
        {
            var destOccupiedAfter = Math.Min(40, 26 + request.BedCount);
            var destRateAfter = Math.Round(destOccupiedAfter * 100.0 / 40.0, 1);
            var originOccupiedAfter = Math.Max(0, 9 - request.BedCount);
            var originRateAfter = Math.Round(originOccupiedAfter * 100.0 / 10.0, 1);
            var feasible = destRateAfter < 85.0 && request.BedCount > 0 && request.BedCount <= 9;

            return Task.FromResult(new TransferSimulationResponse(
                Feasible: feasible,
                BlockReason: feasible ? null : "Transferência bloqueada: o destino atingiria ou ultrapassaria o limite crítico de 85%.",
                OriginId: request.OriginId,
                OriginName: "Campos Novos",
                DestinationId: request.DestinationId,
                DestinationName: "Joaçaba",
                BedType: request.BedType,
                ReferenceMonth: request.ReferenceMonth ?? "2026-06",
                BedCount: request.BedCount,
                DistanceKm: 37.5,
                OriginBefore: new(request.BedType, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false),
                OriginAfter: new(request.BedType, originRateAfter, 10, originOccupiedAfter, 10 - originOccupiedAfter, originRateAfter > 85 ? OccupancyStatuses.Critical : originRateAfter >= 75 ? OccupancyStatuses.Attention : OccupancyStatuses.Normal, "Simulação SAURU", true),
                DestinationBefore: new(request.BedType, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false),
                DestinationAfter: new(request.BedType, destRateAfter, 40, destOccupiedAfter, 40 - destOccupiedAfter, destRateAfter > 85 ? OccupancyStatuses.Critical : destRateAfter >= 75 ? OccupancyStatuses.Attention : OccupancyStatuses.Normal, "Simulação SAURU", true),
                Rationale: feasible
                    ? "Redistribuição viável dentro do limite de segurança (< 85%)."
                    : "Destino ultrapassa o limite seguro de 85%.",
                Source: "Simulação SAURU (CNES + SIH/SUS)",
                Simulated: true));
        }

        public Task<TransferDecisionRecordDto> RecordDecisionAsync(TransferDecisionRequest request, long managerUserId, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<TransferDecisionRecordDto>> GetDecisionsAsync(string? regionId = null, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<DemoResetResponse> ResetDemoAsync(CancellationToken ct = default) =>
            throw new NotImplementedException();
    }
}
