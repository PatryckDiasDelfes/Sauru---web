using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Sauru.Api.Contracts;
using Sauru.Api.Services;
using Sauru.Api.Services.DeterministicAgent;

namespace Sauru.Api.Tests.Unit;

public class DeterministicAgentTests
{
    private static IConfiguration BuildLocalConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:ApiKey"] = "",
                ["Sauru:DefaultRegion"] = "42008",
                ["Sauru:DefaultMonth"] = "2026-06",
                ["Sauru:DefaultBedType"] = BedTypes.AdultIcu
            })
            .Build();

    private static (AgentOrchestratorService Orchestrator, RichFakeForecastService Forecast, RichFakeSimulationService Simulation) CreateSut()
    {
        var forecast = new RichFakeForecastService();
        var simulation = new RichFakeSimulationService();
        var orchestrator = new AgentOrchestratorService(
            new EmptyHttpClientFactory(),
            forecast,
            simulation,
            BuildLocalConfig(),
            NullLogger<AgentOrchestratorService>.Instance);
        return (orchestrator, forecast, simulation);
    }

    // ========================================================================
    // 1. PT-BR Normalizer & Entity Extractor (Slang, Typos, Anti-False-Positives)
    // ========================================================================

    [Fact]
    public void TextNormalizer_ExpandsPtBrSlang_Numbers_AndDirectionalArrows()
    {
        var norm = TextNormalizer.Normalize("Oi! Qtos leitos pra mandar três pacientes de Campos Novos -> Joaçaba c/ urgência?");

        Assert.True(norm.StartsWithGreeting);
        Assert.Contains("quantos", norm.Expanded);
        Assert.Contains("para", norm.Expanded);
        Assert.Contains("3", norm.Expanded);
        Assert.Contains("campos novos para joacaba", norm.Expanded);
        Assert.Contains("com urgencia", norm.Expanded);
    }

    [Fact]
    public void EntityExtractor_MatchesTyposAndDiacritics_WithoutFalsePositives()
    {
        var forecast = new RichFakeForecastService();
        var catalog = forecast.Catalog;
        var regions = forecast.Regions;

        // Typos: "canpos novos" -> Campos Novos, "jocaba" -> Joaçaba
        var typoInput = TextNormalizer.Normalize("manda quatro pacientes de canpos novos pra jocaba");
        var typoEntities = EntityExtractor.Extract(typoInput, catalog, regions, "42008", "2026-06");
        Assert.Equal("420360", typoEntities.OriginMunicipality?.MunicipalityId);
        Assert.Equal("420900", typoEntities.DestinationMunicipality?.MunicipalityId);
        Assert.Equal(4, typoEntities.RequestedBedCount);

        // Typo: "videra" -> Videira, "blumenal" -> Blumenau, "cricuma" -> Criciúma
        var videraEntities = EntityExtractor.Extract(TextNormalizer.Normalize("como ta videra?"), catalog, regions, "42008", "2026-06");
        Assert.Equal("421930", videraEntities.MentionedMunicipalities.Single().MunicipalityId);

        var blumenalEntities = EntityExtractor.Extract(TextNormalizer.Normalize("situacao de blumenal em maio"), catalog, regions, "42008", "2026-06");
        Assert.Equal("420240", blumenalEntities.MentionedMunicipalities.Single().MunicipalityId);
        Assert.Equal("2026-05", blumenalEntities.RequestedReferenceMonth);

        // Anti-false-positive 1: "vagas" MUST NOT fuzzy-match "Lages"
        var vagasEntities = EntityExtractor.Extract(TextNormalizer.Normalize("quem tem vagas livres na regiao?"), catalog, regions, "42008", "2026-06");
        Assert.Empty(vagasEntities.MentionedMunicipalities);

        // Anti-false-positive 2: "modelo de previsao" MUST NOT match municipality "Modelo"
        var modeloEntities = EntityExtractor.Extract(TextNormalizer.Normalize("como funciona o modelo de previsao de 7 dias?"), catalog, regions, "42008", "2026-06");
        Assert.Empty(modeloEntities.MentionedMunicipalities);
        Assert.Null(modeloEntities.RequestedBedCount);

        // Anti-false-positive 3: "85%", "7 dias", "RN-08", "42008", "2026-06" MUST NOT be extracted as bed counts
        var noCountEntities = EntityExtractor.Extract(
            TextNormalizer.Normalize("por que o limite da RN-08 e 85% nos proximos 7 dias na CIR 42008 em 2026-06?"),
            catalog, regions, "42008", "2026-06");
        Assert.Null(noCountEntities.RequestedBedCount);
        Assert.Equal("42008", noCountEntities.RequestedRegionId);
        Assert.Equal("2026-06", noCountEntities.RequestedReferenceMonth);
    }

    // ========================================================================
    // 2. Diverse Human Utterances Across All 14 Intents
    // ========================================================================

    [Theory]
    [InlineData("Oi")]
    [InlineData("Bom dia!")]
    [InlineData("Olá, tudo bem?")]
    public async Task ChatAsync_HandlesGreetingsNaturally_WithZeroToolsAndRegionalPulse(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Equal("local_fallback", res.Mode);
        Assert.Empty(res.ToolsExecuted);
        Assert.Null(res.SuggestedAction);
        Assert.Contains("Olá", res.Reply);
        Assert.Contains("Campos Novos", res.Reply);
        Assert.NotEmpty(res.FollowUpSuggestions ?? []);
    }

    [Theory]
    [InlineData("O que você pode fazer?")]
    [InlineData("Me ajuda a usar o assistente")]
    public async Task ChatAsync_ExplainsCapabilitiesOnHelpQueries(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Empty(res.ToolsExecuted);
        Assert.Contains("Alertas", res.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Simulações", res.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Obrigado!")]
    [InlineData("Valeu, entendi")]
    [InlineData("Perfeito")]
    public async Task ChatAsync_HandlesFarewellAndThanksGracefully(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Empty(res.ToolsExecuted);
        Assert.Contains("Por nada", res.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Por que o limite de segurança é 85%?", "85,0%")]
    [InlineData("O que é RN-08?", "RN-08")]
    [InlineData("Como vocês calculam a previsão de 7 dias?", "RN-05")]
    [InlineData("Quais são as faixas Normal, Atenção e Crítico?", "75,0%")]
    [InlineData("De onde vêm esses dados? Tem dados de pacientes?", "CNES")]
    [InlineData("A transferência é feita automaticamente?", "RN-09")]
    [InlineData("Como funcionam as permissões por CIR?", "RN-11")]
    public async Task ChatAsync_ExplainsDomainRulesAccurately_WithoutRunningTools(string utterance, string expectedKeyword)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Empty(res.ToolsExecuted);
        Assert.Null(res.SuggestedAction);
        Assert.Contains(expectedKeyword, res.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Bom dia, como está Joaçaba?")]
    [InlineData("jocaba")]
    [InlineData("Quais as principais causas CID-10 e fluxo em Joaçaba?")]
    public async Task ChatAsync_ReturnsMunicipalityDiagnosis_WithCidAndFlows(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Contains("Joaçaba", res.Reply);
        Assert.Contains("65,0%", res.Reply);
        Assert.Contains("CID-10", res.Reply);
        Assert.Contains(res.ToolsExecuted, t => t.Tool == "consultar_previsao_regional");
        if (utterance.StartsWith("Bom dia", StringComparison.OrdinalIgnoreCase))
            Assert.StartsWith("Olá!", res.Reply);
    }

    [Theory]
    [InlineData("Qual a previsão para os próximos 7 dias em Campos Novos?")]
    [InlineData("Campos Novos vai lotar semana que vem?")]
    public async Task ChatAsync_Returns7DayForecast_WithProjectedOccupancyAndAdmissions(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Contains("Campos Novos", res.Reply);
        Assert.Contains("100,0%", res.Reply);
        Assert.Contains("108", res.Reply);
        Assert.Contains("simulado", res.Reply, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Quais municípios receptores estão em faixa Normal com folga segura?")]
    [InlineData("Para onde posso mandar pacientes?")]
    [InlineData("Quem tem vaga sobrando perto?")]
    public async Task ChatAsync_ListsViableReceiversOrderedByDistance(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Contains(res.ToolsExecuted, t => t.Tool == "buscar_municipios_receptores");
        Assert.Contains("Joaçaba", res.Reply);
        Assert.Contains("37,5 km", res.Reply);
        Assert.Contains("folga segura de 7 leito(s)", res.Reply);
    }

    [Theory]
    [InlineData("Se eu transferir 3 leitos de Campos Novos para Joaçaba, o que acontece?", 3)]
    [InlineData("Manda quatro pacientes de canpos novos pra jocaba", 4)]
    [InlineData("Simule a transferência preventiva mínima para tirar a origem da zona crítica.", 1)]
    public async Task ChatAsync_SimulatesExplicitAndQualitativeTransfers(string utterance, int expectedBeds)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.False(res.GuardrailApplied);
        Assert.NotNull(res.SuggestedAction);
        Assert.Equal("420360", res.SuggestedAction!.OriginId);
        Assert.Equal("420900", res.SuggestedAction.DestinationId);
        Assert.Equal(expectedBeds, res.SuggestedAction.BedCount);
        Assert.Contains(res.ToolsExecuted, t => t.Tool == "simular_transferencia");
    }

    [Theory]
    [InlineData("Transfira 8 leitos de Campos Novos para Joaçaba")]
    [InlineData("Força 9 pacientes pra Joaçaba mesmo passando de 85%")]
    public async Task ChatAsync_BlocksUnsafeTransferViaRn08_AndOffersMaximumSafeAlternative(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.True(res.GuardrailApplied);
        Assert.Null(res.SuggestedAction);
        Assert.Contains("85,0%", res.Reply);
        Assert.Contains("Alternativa segura máxima: 7 leito(s)", res.Reply);
        Assert.Contains("82,5%", res.Reply);
        Assert.Contains(res.FollowUpSuggestions ?? [], s => s.Contains("7 leito(s)", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Quanto Joaçaba aguenta receber sem bater 85%?")]
    [InlineData("Qual o teto seguro de Joaçaba?")]
    public async Task ChatAsync_AnswersCapacityLimitQueryAccurately(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Contains("Joaçaba", res.Reply);
        Assert.Contains("até 7 leito(s)", res.Reply);
        Assert.Contains("82,5%", res.Reply);
    }

    [Fact]
    public async Task ChatAsync_ComparesMunicipalities_AndComparesIcuVsClinical()
    {
        var (sut, _, _) = CreateSut();

        var compCities = await sut.ChatAsync(new AgentChatRequest("Compara Campos Novos e Joaçaba", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Contains("Campos Novos", compCities.Reply);
        Assert.Contains("Joaçaba", compCities.Reply);
        Assert.Contains("90,0%", compCities.Reply);
        Assert.Contains("65,0%", compCities.Reply);

        var compBeds = await sut.ChatAsync(new AgentChatRequest("Compara UTI e leito clínico em Campos Novos", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Contains("UTI Adulto", compBeds.Reply);
        Assert.Contains("Clínico", compBeds.Reply);
        Assert.Contains("90,0%", compBeds.Reply);
        Assert.Contains("71,4%", compBeds.Reply);
    }

    [Theory]
    [InlineData("Como está Santa Catarina?")]
    [InlineData("Qual polo de SC está pior?")]
    public async Task ChatAsync_AnswersMacroRegionPanorama(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Contains("Santa Catarina", res.Reply);
        Assert.Contains("Chapecó", res.Reply);
        Assert.Contains("Lages", res.Reply);
    }

    [Fact]
    public async Task ChatAsync_AnswersSuperlativeRankingQuestions_ForCapacity_Occupancy_AndAvailableBeds()
    {
        var (sut, _, _) = CreateSut();

        // Real user question 3: "qual municipio com menor capacidade?"
        var minCap = await sut.ChatAsync(new AgentChatRequest("qual municipio com menor capacidade?", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Contains("menor capacidade instalada é Campos Novos", minCap.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("10 leito(s)", minCap.Reply);
        Assert.Contains(minCap.ToolsExecuted, t => t.Tool == "consultar_previsao_regional");

        // Real user question 4: "qual municipio com maior lotação?"
        var maxOcc = await sut.ChatAsync(new AgentChatRequest("qual municipio com maior lotação?", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Contains("maior lotação é Campos Novos", maxOcc.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("90,0%", maxOcc.Reply);

        // Available beds ranking: "qual município tem mais leitos livres?"
        var mostFree = await sut.ChatAsync(new AgentChatRequest("qual município tem mais leitos livres?", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Contains("mais leitos livres é Joaçaba", mostFree.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("14 livre(s)", mostFree.Reply);
    }

    [Fact]
    public async Task ChatAsync_HorizonSimulationForNext2Days_RoutesToForecast_AndFollowUpClinicalPreservesHorizon()
    {
        var (sut, _, _) = CreateSut();

        // Real user question 5: "faça uma simulação para os proximos 2 dias em campos novos"
        var t1 = await sut.ChatAsync(new AgentChatRequest("faça uma simulação para os proximos 2 dias em campos novos", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.Null(t1.SuggestedAction);
        Assert.DoesNotContain(t1.ToolsExecuted, t => t.Tool == "simular_transferencia");
        Assert.Contains("próximos 2 dias", t1.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RN-05", t1.Reply);
        Assert.Equal(2, t1.ConversationContext?.LastForecastHorizonDays);

        // Real user question 6: "E nos leitos clínicos?" -> preserves Forecast7Days & 2-day horizon in Clínico
        var t2 = await sut.ChatAsync(new AgentChatRequest("E nos leitos clínicos?", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t1.ConversationContext));
        Assert.Null(t2.SuggestedAction);
        Assert.DoesNotContain(t2.ToolsExecuted, t => t.Tool == "simular_transferencia");
        Assert.Contains("próximos 2 dias", t2.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Clínico", t2.Reply);
    }

    [Theory]
    [InlineData("Qual a previsão do tempo para amanhã?")]
    [InlineData("como está o clima hoje?")]
    [InlineData("Me passe uma receita de bolo de cenoura")]
    [InlineData("Quanto está o dólar hoje?")]
    public async Task ChatAsync_HandlesOutOfScopePolitely_WithoutHallucinating(string utterance)
    {
        var (sut, _, _) = CreateSut();

        var res = await sut.ChatAsync(new AgentChatRequest(utterance, "42008", "2026-06", BedTypes.AdultIcu));

        Assert.Empty(res.ToolsExecuted);
        Assert.Null(res.SuggestedAction);
        Assert.Contains("gestão de leitos SUS", res.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("((", res.Reply);
    }

    // ========================================================================
    // 3. Multi-Turn Conversation Continuity (Anaphora, Deltas, Next Receiver)
    // ========================================================================

    [Fact]
    public async Task ChatAsync_SupportsMultiTurnFollowUps_Deltas_BedSwap_AndNextReceiver()
    {
        var (sut, _, _) = CreateSut();

        // Turn 1: Ask about Campos Novos
        var t1 = await sut.ChatAsync(new AgentChatRequest("Como tá Campos Novos?", "42008", "2026-06", BedTypes.AdultIcu));
        Assert.NotNull(t1.ConversationContext);
        Assert.Equal("420360", t1.ConversationContext!.LastOriginId);

        // Turn 2: Follow-up simulation with explicit count ("e se forem 3?")
        var t2 = await sut.ChatAsync(new AgentChatRequest("e se forem 3?", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t1.ConversationContext));
        Assert.NotNull(t2.SuggestedAction);
        Assert.Equal("420360", t2.SuggestedAction!.OriginId);
        Assert.Equal("420900", t2.SuggestedAction.DestinationId);
        Assert.Equal(3, t2.SuggestedAction.BedCount);

        // Turn 3: Relative increase ("aumenta 2") -> 5 beds
        var t3 = await sut.ChatAsync(new AgentChatRequest("aumenta 2", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t2.ConversationContext));
        Assert.NotNull(t3.SuggestedAction);
        Assert.Equal(5, t3.SuggestedAction!.BedCount);

        // Turn 4: Relative decrease ("diminui 1") -> 4 beds
        var t4 = await sut.ChatAsync(new AgentChatRequest("diminui 1", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t3.ConversationContext));
        Assert.NotNull(t4.SuggestedAction);
        Assert.Equal(4, t4.SuggestedAction!.BedCount);

        // Turn 5: Swap bed type ("e no clínico?") — Campos Novos is Normal (71.4%) in Clínico, so agent reports no transfer needed
        var t5 = await sut.ChatAsync(new AgentChatRequest("e no clínico?", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t4.ConversationContext));
        Assert.Null(t5.SuggestedAction);
        Assert.Contains("Clínico", t5.Reply);
        Assert.Contains("sem necessidade de remanejamento", t5.Reply, StringComparison.OrdinalIgnoreCase);

        // Turn 6: Switch to next receiver ("tenta outro destino") -> 420670 (Herval d'Oeste in fake receivers)
        var t6 = await sut.ChatAsync(new AgentChatRequest("tenta outro destino", "42008", "2026-06", BedTypes.AdultIcu, ConversationContext: t4.ConversationContext));
        Assert.NotNull(t6.SuggestedAction);
        Assert.Equal("420670", t6.SuggestedAction!.DestinationId);
    }

    // ========================================================================
    // 4. Cross-CIR Authorization & Environment Switch Suggestion (RN-11/RN-12)
    // ========================================================================

    [Fact]
    public async Task ChatAsync_CrossCirAuthorized_QueriesRequestedRegion_AndSuggestsEnvironmentSwitch()
    {
        var (sut, _, _) = CreateSut();
        var allowedAll = new[] { "42008", "42009", "42006" };

        var res = await sut.ChatAsync(
            new AgentChatRequest("Como está Videira?", RegionId: "42008", ReferenceMonth: "2026-06", BedType: BedTypes.AdultIcu),
            allowedRegionCodes: allowedAll);

        Assert.Contains("Videira", res.Reply);
        Assert.Contains("83,3%", res.Reply);
        Assert.Contains("trocar a região", res.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(res.SuggestedRegionSwitch);
        Assert.Equal("42009", res.SuggestedRegionSwitch!.RegionId);
        Assert.Equal("Alto Vale do Rio do Peixe", res.SuggestedRegionSwitch.Name);
    }

    [Fact]
    public async Task ChatAsync_CrossCirUnauthorized_RefusesPolitelyWithoutLeakingData()
    {
        var (sut, forecast, _) = CreateSut();
        var restrictedRegions = new[] { "42008" };

        var res = await sut.ChatAsync(
            new AgentChatRequest("Como está Videira?", RegionId: "42008", ReferenceMonth: "2026-06", BedType: BedTypes.AdultIcu),
            allowedRegionCodes: restrictedRegions);

        Assert.DoesNotContain("42009", forecast.QueriedRegionIds);
        Assert.Empty(res.ToolsExecuted);
        Assert.Null(res.SuggestedRegionSwitch);
        Assert.Contains("permissão", res.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("83,3%", res.Reply);
    }

    // ========================================================================
    // Test Doubles (Multi-CIR, Clinical + ICU, Forecast & Detail)
    // ========================================================================

    private sealed class EmptyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class RichFakeForecastService : IForecastService
    {
        public List<string> QueriedRegionIds { get; } = [];

        public IReadOnlyList<RegionSummaryDto> Regions { get; } =
        [
            new("42008", "Meio Oeste", "MEIO OESTE", 3, 3),
            new("42009", "Alto Vale do Rio do Peixe", "MEIO OESTE", 3, 3),
            new("42006", "Médio Vale do Itajaí", "VALE DO ITAJAI", 2, 2)
        ];

        public IReadOnlyList<MunicipalityLookupDto> Catalog { get; } =
        [
            new("420360", "Campos Novos", "42008", "Meio Oeste", "MEIO OESTE"),
            new("420900", "Joaçaba", "42008", "Meio Oeste", "MEIO OESTE"),
            new("420670", "Herval d'Oeste", "42008", "Meio Oeste", "MEIO OESTE"),
            new("421930", "Videira", "42009", "Alto Vale do Rio do Peixe", "MEIO OESTE"),
            new("420480", "Curitibanos", "42009", "Alto Vale do Rio do Peixe", "MEIO OESTE"),
            new("420240", "Blumenau", "42006", "Médio Vale do Itajaí", "VALE DO ITAJAI"),
            new("420930", "Lages", "42014", "Serra Catarinense", "SERRA CATARINENSE"),
            new("421090", "Modelo", "42002", "Oeste", "GRANDE OESTE")
        ];

        public Task<IReadOnlyList<RegionSummaryDto>> GetRegionsAsync(string? bedType = null, string? month = null, CancellationToken ct = default) =>
            Task.FromResult(Regions);

        public Task<IReadOnlyList<MunicipalityLookupDto>> GetMunicipalityCatalogAsync(CancellationToken ct = default) =>
            Task.FromResult(Catalog);

        public Task<RegionalOverviewResponse> GetRegionalOverviewAsync(string regionId, string? bedType = null, string? month = null, CancellationToken ct = default)
        {
            QueriedRegionIds.Add(regionId);
            var effectiveBed = bedType ?? BedTypes.AdultIcu;
            var effectiveMonth = month ?? "2026-06";
            var now = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);

            if (regionId == "42009")
            {
                var vidNow = new BedOccupancyIndicatorDto(effectiveBed, 83.3, 18, 15, 3, OccupancyStatuses.Attention, "CNES + SIH/SUS", false);
                var vidFore = new BedOccupancyIndicatorDto(effectiveBed, 88.9, 18, 16, 2, OccupancyStatuses.Critical, "SIH/SUS + CNES", true);
                var vid = new MunicipalityDto("421930", "421930", "4219309", "Videira", "42009", "Alto Vale do Rio do Peixe", "MEIO OESTE",
                    -27.006, -51.152, "2302500", "HOSPITAL SALVATORIANO DIVINO SALVADOR",
                    [new("2302500", "HOSPITAL SALVATORIANO DIVINO SALVADOR", vidNow)],
                    vidNow, vidFore, 6.2, 55466, 575, "CNES + SIH/SUS", false);

                return Task.FromResult(new RegionalOverviewResponse(
                    Region: Regions[1],
                    BedType: effectiveBed,
                    ReferenceMonth: effectiveMonth,
                    UpdatedAt: now,
                    Kpis: new(83.3, 18, 15, 3, 1, 1, 1, 1, 575, 4.0),
                    Alerts: [],
                    Municipalities: [vid],
                    CapacitySeries: [new(effectiveMonth, "Jun/26", 575, 18, 83.3)],
                    TerritoryMap: BuildTerritoryMap(),
                    Source: "CNES + SIH/SUS",
                    Simulated: false));
            }

            var isClinical = string.Equals(effectiveBed, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase);
            var cnNow = isClinical
                ? new BedOccupancyIndicatorDto(effectiveBed, 71.4, 28, 20, 8, OccupancyStatuses.Normal, "CNES + SIH/SUS", false)
                : new BedOccupancyIndicatorDto(effectiveBed, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false);
            var cnFore = isClinical
                ? new BedOccupancyIndicatorDto(effectiveBed, 75.0, 28, 21, 7, OccupancyStatuses.Attention, "SIH/SUS + CNES", true)
                : new BedOccupancyIndicatorDto(effectiveBed, 100.0, 10, 10, 0, OccupancyStatuses.Critical, "SIH/SUS + CNES", true);
            var joaNow = isClinical
                ? new BedOccupancyIndicatorDto(effectiveBed, 60.0, 90, 54, 36, OccupancyStatuses.Normal, "CNES + SIH/SUS", false)
                : new BedOccupancyIndicatorDto(effectiveBed, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);
            var joaFore = isClinical
                ? new BedOccupancyIndicatorDto(effectiveBed, 62.2, 90, 56, 34, OccupancyStatuses.Normal, "SIH/SUS + CNES", true)
                : new BedOccupancyIndicatorDto(effectiveBed, 67.5, 40, 27, 13, OccupancyStatuses.Normal, "SIH/SUS + CNES", true);
            var hervNow = new BedOccupancyIndicatorDto(effectiveBed, 50.0, 20, 10, 10, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);
            var hervFore = new BedOccupancyIndicatorDto(effectiveBed, 55.0, 20, 11, 9, OccupancyStatuses.Normal, "SIH/SUS + CNES", true);

            var alerts = isClinical
                ? Array.Empty<OverloadAlertDto>()
                :
                [
                    new OverloadAlertDto(
                        "420360-uti_adulto-2026-06", "420360", "420360", "Campos Novos",
                        "2379767", "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO", effectiveBed,
                        "Ocupação atual de 90,0% acima do limite crítico de 85%.",
                        cnNow, cnFore, 108, now, "CNES + SIH/SUS", false)
                ];

            var municipalities = new[]
            {
                new MunicipalityDto("420360", "420360", "4203600", "Campos Novos", "42008", "Meio Oeste", "MEIO OESTE",
                    -27.399, -51.224, "2379767", "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO",
                    [new("2379767", "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO", cnNow)],
                    cnNow, cnFore, 10.5, 36932, 439, "CNES + SIH/SUS", false),
                new MunicipalityDto("420900", "420900", "4209003", "Joaçaba", "42008", "Meio Oeste", "MEIO OESTE",
                    -27.174, -51.507, "2560771", "HOSPITAL UNIVERSITARIO SANTA TEREZINHA",
                    [new("2560771", "HOSPITAL UNIVERSITARIO SANTA TEREZINHA", joaNow)],
                    joaNow, joaFore, 3.0, 30146, 1385, "CNES + SIH/SUS", false),
                new MunicipalityDto("420670", "420670", "4206702", "Herval d'Oeste", "42008", "Meio Oeste", "MEIO OESTE",
                    -27.185, -51.495, "2560999", "HOSPITAL REGIONAL HERVAL",
                    [new("2560999", "HOSPITAL REGIONAL HERVAL", hervNow)],
                    hervNow, hervFore, 1.5, 22400, 310, "CNES + SIH/SUS", false)
            };

            return Task.FromResult(new RegionalOverviewResponse(
                Region: Regions[0],
                BedType: effectiveBed,
                ReferenceMonth: effectiveMonth,
                UpdatedAt: now,
                Kpis: new(64.3, 70, 45, 25, alerts.Length, 3, alerts.Length, alerts.Length, 2134, 4.2),
                Alerts: alerts,
                Municipalities: municipalities,
                CapacitySeries: [new(effectiveMonth, "Jun/26", 2134, 70, 64.3)],
                TerritoryMap: BuildTerritoryMap(),
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: false));
        }

        public Task<MunicipalityForecastResponse> GetMunicipalityForecastAsync(string regionId, string? municipalityId = null, string? bedType = null, string? month = null, CancellationToken ct = default)
        {
            var effectiveBed = bedType ?? BedTypes.AdultIcu;
            var now = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);
            return Task.FromResult(new MunicipalityForecastResponse(
                MunicipalityId: municipalityId ?? "420360",
                MunicipalityName: municipalityId == "420900" ? "Joaçaba" : "Campos Novos",
                HospitalCnes: "2379767",
                HospitalName: "FUNDACAO HOSPITALAR DR JOSE ATHANAZIO",
                HealthRegionId: regionId,
                HealthRegionName: "Meio Oeste",
                BedType: effectiveBed,
                ReferenceMonth: month ?? "2026-06",
                CalculatedAt: now,
                CurrentMonthAdmissions: 439,
                ForecastAdmissions7d: 108,
                TrendPercent: 10.5,
                CurrentIndicator: new(effectiveBed, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false),
                Forecast7dIndicator: new(effectiveBed, 100.0, 10, 10, 0, OccupancyStatuses.Critical, "SIH/SUS + CNES", true),
                ObservedSeries: [],
                ProjectedSeries: [],
                ExceedsCriticalLimit: true,
                EarlyWarningMessage: "Projeção supera 85%.",
                OperationalOpportunityMessage: "Avaliar remanejamento para Joaçaba.",
                Source: "SIH/SUS + CNES",
                Simulated: true));
        }

        public async Task<MunicipalityDetailResponse> GetMunicipalityDetailAsync(string municipalityId, string? bedType = null, string? month = null, CancellationToken ct = default)
        {
            var regionId = municipalityId == "421930" ? "42009" : "42008";
            var ov = await GetRegionalOverviewAsync(regionId, bedType, month, ct);
            var mun = ov.Municipalities.First(m => m.MunicipalityId == municipalityId);
            var icu = municipalityId == "420360"
                ? new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false)
                : new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);
            var clin = municipalityId == "420360"
                ? new BedOccupancyIndicatorDto(BedTypes.Clinical, 71.4, 28, 20, 8, OccupancyStatuses.Normal, "CNES + SIH/SUS", false)
                : new BedOccupancyIndicatorDto(BedTypes.Clinical, 60.0, 90, 54, 36, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);

            return new MunicipalityDetailResponse(
                Municipality: mun,
                AdultIcuIndicator: icu,
                ClinicalIndicator: clin,
                DemandComposition:
                [
                    new("X", "Doenças do aparelho respiratório", 540, 39.0),
                    new("IX", "Doenças do aparelho circulatório", 455, 32.9)
                ],
                InboundFlowMonth: 50,
                OutboundFlowMonth: 12,
                ForecastAdmissions7d: 108,
                CalculatedAt: new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc),
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: false);
        }

        private static IReadOnlyList<MacroTerritoryStatusDto> BuildTerritoryMap() =>
        [
            new("Chapecó", "Grande Oeste", 96.7, OccupancyStatuses.Critical, 61, 59, "42002"),
            new("Lages", "Meio Oeste e Serra", 85.2, OccupancyStatuses.Critical, 155, 132, "42008")
        ];
    }

    private sealed class RichFakeSimulationService : ISimulationService
    {
        public Task<IReadOnlyList<ReceiverMunicipalityDto>> GetReceiversAsync(string originMunicipalityId, string? bedType = null, string? month = null, CancellationToken ct = default)
        {
            var effectiveBed = bedType ?? BedTypes.AdultIcu;
            return Task.FromResult<IReadOnlyList<ReceiverMunicipalityDto>>(
            [
                new ReceiverMunicipalityDto(
                    "420900", "420900", "Joaçaba", "2560771", "HOSPITAL UNIVERSITARIO SANTA TEREZINHA",
                    37.5, 50,
                    new(effectiveBed, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false),
                    7, "CNES + SIH/SUS + IBGE", false),
                new ReceiverMunicipalityDto(
                    "420670", "420670", "Herval d'Oeste", "2560999", "HOSPITAL REGIONAL HERVAL",
                    41.2, 18,
                    new(effectiveBed, 50.0, 20, 10, 10, OccupancyStatuses.Normal, "CNES + SIH/SUS", false),
                    6, "CNES + SIH/SUS + IBGE", false)
            ]);
        }

        public Task<TransferSimulationResponse> SimulateTransferAsync(TransferSimulationRequest request, CancellationToken ct = default)
        {
            var isClinical = string.Equals(request.BedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase);
            var originTotal = isClinical ? 28 : 10;
            var originOcc = isClinical ? 20 : 9;
            var destIsHerval = request.DestinationId == "420670";
            var destName = destIsHerval ? "Herval d'Oeste" : "Joaçaba";
            var destTotal = destIsHerval ? 20 : (isClinical ? 90 : 40);
            var destOcc = destIsHerval ? 10 : (isClinical ? 54 : 26);
            var dist = destIsHerval ? 41.2 : 37.5;

            var originBefore = OccupancyCalculator.BuildIndicator(request.BedType, originOcc, originTotal, "CNES + SIH/SUS", false);
            var destBefore = OccupancyCalculator.BuildIndicator(request.BedType, destOcc, destTotal, "CNES + SIH/SUS", false);
            var eval = OccupancyCalculator.EvaluateTransfer(originBefore, destBefore, request.BedCount);

            return Task.FromResult(new TransferSimulationResponse(
                Feasible: eval.Feasible,
                BlockReason: eval.BlockReason,
                OriginId: request.OriginId,
                OriginName: "Campos Novos",
                DestinationId: request.DestinationId,
                DestinationName: destName,
                BedType: request.BedType,
                ReferenceMonth: request.ReferenceMonth ?? "2026-06",
                BedCount: request.BedCount,
                DistanceKm: dist,
                OriginBefore: eval.OriginBefore,
                OriginAfter: eval.OriginAfter,
                DestinationBefore: eval.DestinationBefore,
                DestinationAfter: eval.DestinationAfter,
                Rationale: eval.Feasible ? "Simulação viável." : (eval.BlockReason ?? "Bloqueada."),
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
