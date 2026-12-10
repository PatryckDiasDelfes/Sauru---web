using System.Net;
using System.Net.Http.Json;
using Sauru.Api.Contracts;

namespace Sauru.Api.Tests.Integration;

[Collection("sauru-api")]
public class AgentEndpointTests(ApiFixture fixture)
{
    [Fact]
    public async Task PostAgentChat_ReturnsPtBrReply_ExecutedTools_AndSafeSuggestedAction()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/agent/chat",
            new AgentChatRequest(
                Message: "Qual município da região 42008 apresenta risco crítico de sobrecarga de UTI Adulto e qual remanejamento seguro você recomenda?",
                RegionId: "42008",
                ReferenceMonth: "2026-06",
                BedType: BedTypes.AdultIcu));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var chat = await response.Content.ReadFromJsonAsync<AgentChatResponse>();
        Assert.NotNull(chat);
        Assert.False(string.IsNullOrWhiteSpace(chat!.Reply));
        Assert.NotEmpty(chat.ToolsExecuted);
        Assert.Contains(chat.ToolsExecuted, t => t.Tool == "consultar_previsao_regional");
        Assert.Contains(chat.ToolsExecuted, t => t.Tool == "buscar_municipios_receptores");
        Assert.Contains(chat.ToolsExecuted, t => t.Tool == "simular_transferencia");

        Assert.NotNull(chat.SuggestedAction);
        Assert.Equal("420360", chat.SuggestedAction!.OriginId);
        Assert.Equal("420900", chat.SuggestedAction.DestinationId);
        Assert.Equal(BedTypes.AdultIcu, chat.SuggestedAction.BedType);
        Assert.True(chat.SuggestedAction.BedCount > 0);

        // Cross-check suggested action against the simulation endpoint to ensure destination stays strictly < 85%
        var simResponse = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest(
                chat.SuggestedAction.OriginId,
                chat.SuggestedAction.DestinationId,
                chat.SuggestedAction.BedType,
                chat.SuggestedAction.BedCount,
                chat.SuggestedAction.ReferenceMonth));

        Assert.Equal(HttpStatusCode.OK, simResponse.StatusCode);
        var simulation = await simResponse.Content.ReadFromJsonAsync<TransferSimulationResponse>();
        Assert.NotNull(simulation);
        Assert.True(simulation!.Feasible);
        Assert.True(simulation.DestinationAfter.OccupancyRate < 85.0);
    }

    [Fact]
    public async Task PostAgentChat_Returns401Unauthorized_WhenAnonymous()
    {
        var client = fixture.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync(
            "/agent/chat",
            new AgentChatRequest("Qual a situação da região 42008?"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostAgentChat_Returns422UnprocessableEntity_WhenMessageIsBlank()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/agent/chat",
            new AgentChatRequest("   "));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
