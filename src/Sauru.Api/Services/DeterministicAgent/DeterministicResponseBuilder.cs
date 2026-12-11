using System.Globalization;
using System.Text;
using Sauru.Api.Contracts;

namespace Sauru.Api.Services.DeterministicAgent;

/// <summary>
/// Builds balanced, scannable PT-BR replies (concise executive lead + focused bullets when helpful),
/// grounded strictly in official tool outputs, RN-01..RN-12 rules, and environment-switch hints.
/// </summary>
public static class DeterministicResponseBuilder
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string FormatBedLabel(string bedType) =>
        string.Equals(bedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
            ? "Clínico"
            : "UTI Adulto";

    public static string AppendEnvironmentSwitchHint(
        string reply,
        string activeRegionId,
        string activeRegionName,
        string queriedRegionId,
        string queriedRegionName)
    {
        if (string.Equals(activeRegionId, queriedRegionId, StringComparison.OrdinalIgnoreCase))
            return reply;

        var hint = string.Format(
            PtBr,
            "Ambiente atual: CIR {0} ({1}). Para acompanhar {2} ({3}) no painel, recomendo trocar a região no seletor do topo.",
            activeRegionId,
            activeRegionName,
            queriedRegionName,
            queriedRegionId);

        return $"{reply.Trim()}\n\n{hint}";
    }

    public static string PrependGreetingIfNeeded(string reply, bool startsWithGreeting)
    {
        if (!startsWithGreeting || reply.StartsWith("Olá", StringComparison.OrdinalIgnoreCase))
            return reply;

        return $"Olá! {reply}";
    }

    public static string BuildGreeting(RegionalOverviewResponse? overview, string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        if (overview is null)
        {
            return "Olá! Sou o Assistente IA do SAURU. Posso analisar ocupação de leitos, previsões de 7 dias, receptores viáveis e simular transferências seguras (< 85%). Como posso ajudar?";
        }

        var topAlert = overview.Alerts.FirstOrDefault();
        if (topAlert is not null)
        {
            return string.Format(
                PtBr,
                "Olá! Estou acompanhando a CIR {0} ({1}) em {2} ({3}).\n" +
                "• Pulso atual: {4} alerta(s) crítico(s), com destaque para {5} em {6:0.0}% ({7}/{8} leitos).\n" +
                "Posso detalhar um município, listar receptores viáveis ou simular um remanejamento seguro.",
                overview.Region.RegionId,
                overview.Region.Name,
                bedLabel,
                overview.ReferenceMonth,
                overview.Alerts.Count,
                topAlert.MunicipalityName,
                topAlert.CurrentIndicator.OccupancyRate,
                topAlert.CurrentIndicator.OccupiedBeds,
                topAlert.CurrentIndicator.TotalBeds);
        }

        return string.Format(
            PtBr,
            "Olá! Estou acompanhando a CIR {0} ({1}) em {2} ({3}).\n" +
            "• Pulso atual: operação sob controle ({4:0.0}%, {5}/{6} leitos), sem alertas críticos (> 85%).\n" +
            "Como posso ajudar? Posso consultar municípios, previsões de 7 dias ou simular cenários.",
            overview.Region.RegionId,
            overview.Region.Name,
            bedLabel,
            overview.ReferenceMonth,
            overview.Kpis.OccupancyRate,
            overview.Kpis.OccupiedBeds,
            overview.Kpis.TotalBeds);
    }

    public static string BuildHelpCapabilities(RegionalOverviewResponse? overview, string bedType)
    {
        var sampleCity = overview?.Alerts.FirstOrDefault()?.MunicipalityName
                         ?? overview?.Municipalities.FirstOrDefault()?.Name
                         ?? "Campos Novos";
        var secondCity = overview?.Municipalities
            .FirstOrDefault(m => !string.Equals(m.Name, sampleCity, StringComparison.OrdinalIgnoreCase))?.Name
            ?? "Joaçaba";

        return string.Format(
            PtBr,
            "Sou o Assistente IA do SAURU para gestão regional de leitos SUS em Santa Catarina ({0}). Você pode conversar naturalmente comigo sobre:\n" +
            "• Alertas e panorama: \"Quem está em sobrecarga crítica?\" ou \"Como está Santa Catarina?\"\n" +
            "• Diagnóstico e previsão 7d: \"Como está {1}?\" ou \"Qual a previsão de 7 dias para {1}?\"\n" +
            "• Receptores e capacidade: \"Para onde posso transferir?\" ou \"Quanto {2} aguenta sem bater 85%?\"\n" +
            "• Simulações \"E se?\": \"Simule 3 leitos de {1} para {2}\" (e ajustes como \"e se forem 4?\" ou \"e no clínico?\")\n" +
            "• Regras e metodologia: \"Por que o limite é 85%?\" ou \"Como a previsão é calculada?\"",
            FormatBedLabel(bedType),
            sampleCity,
            secondCity);
    }

    public static string BuildFarewell() =>
        "Por nada! Sempre que precisar revisar alertas, comparar leitos ou simular um remanejamento seguro (< 85%), é só chamar por aqui.";

    public static string BuildRuleExplanation(ExplainTopic topic) => topic switch
    {
        ExplainTopic.CriticalThreshold85 or ExplainTopic.GuardrailRn08 =>
            "O limite de 85,0% é a linha de corte crítica de segurança operacional do SAURU (RN-04 e RN-08).\n" +
            "• Acima de 85%, o hospital perde margem para urgências inesperadas e entra em alerta crítico.\n" +
            "• Pela RN-08 (guardrail), nenhuma simulação ou recomendação da IA pode levar o município receptor a atingir ou ultrapassar 85,0% após receber os pacientes.",

        ExplainTopic.StatusBandsRn04 =>
            "As faixas de ocupação do SAURU seguem a regra RN-04:\n" +
            "• Normal (< 75,0% — verde): operação confortável, apto a atuar como receptor.\n" +
            "• Atenção (75,0% a 85,0% — amarelo): monitoramento próximo, sem novas entradas recomendadas.\n" +
            "• Crítico (> 85,0% — vermelho): alerta prioritário de sobrecarga no topo do painel.",

        ExplainTopic.ForecastMethodRn05 =>
            "A previsão de 7 dias (RN-05) estima a demanda de internações de forma transparente e auditável:\n" +
            "• Parte da média histórica de internações do mesmo mês em anos anteriores (SIH/SUS).\n" +
            "• Aplica ajuste pela tendência dos meses recentes e converte a pressão esperada em ocupação projetada sobre os leitos SUS vigentes (CNES), exibindo sempre a data do cálculo e marcação \"simulado\".",

        ExplainTopic.ReceiversRuleRn07 =>
            "A seleção de municípios receptores segue a regra RN-07:\n" +
            "• Considera apenas hospitais na mesma Região de Saúde (CIR), com o mesmo tipo de leito (UTI Adulto ou Clínico) e em status Normal (< 75%).\n" +
            "• Lista até 3 opções ordenadas da menor para a maior distância em linha reta (IBGE), mostrando a folga segura abaixo de 85% e o fluxo histórico mensal.",

        ExplainTopic.DecisionRn09 =>
            "Pela regra RN-09, o SAURU nunca executa transferências automaticamente.\n" +
            "• Toda sugestão da IA é apenas uma simulação preventiva (\"E se?\").\n" +
            "• Somente após o clique explícito do gestor em Aprovar ou Recusar na tela de Planejamento a decisão é registrada e a ocupação simulada é atualizada.",

        ExplainTopic.DataSourcesRn10 =>
            "Os indicadores do SAURU usam exclusivamente dados públicos agregados do SUS, sem nenhum dado individual de pacientes (RN-10):\n" +
            "• CNES: cadastro hospitalar e capacidade mensal de leitos SUS.\n" +
            "• SIH/SUS: internações agregadas, diárias de UTI, CID-10 e fluxo intermunicipal.\n" +
            "• IBGE / SIVEP-Gripe: base territorial, distâncias, população e vigilância SRAG.\n" +
            "• Projeções e transferências aparecem sempre identificadas como \"simulado\".",

        ExplainTopic.PermissionsRn11 =>
            "O controle de acesso do SAURU (RN-11 a RN-13) opera em duas camadas independentes:\n" +
            "• Módulos × Região de Saúde (CIR): controla quais telas e quais das 17 CIRs de SC o usuário pode consultar.\n" +
            "• Funções operacionais: liberam ações específicas como simular, aprovar/recusar transferências, consultar o Assistente IA e gerenciar permissões (via perfil do Gestor Regional).",

        _ =>
            "O SAURU apoia o Gestor Regional de Saúde em SC com base em 10 regras operacionais (RN-01 a RN-10):\n" +
            "• Monitora ocupação real de leitos SUS (CNES + SIH/SUS) nas faixas Normal (< 75%), Atenção (75%–85%) e Crítico (> 85%).\n" +
            "• Projeta demanda para 7 dias (RN-05), ranqueia até 3 receptores vizinhos na mesma CIR (RN-07) e bloqueia qualquer destino ≥ 85% (RN-08), sempre exigindo aprovação humana (RN-09)."
    };

    public static string BuildRegionalOverview(
        RegionalOverviewResponse overview,
        string bedType,
        ReceiverMunicipalityDto? bestReceiver,
        TransferSimulationResponse? simulation)
    {
        var bedLabel = FormatBedLabel(bedType);
        var sb = new StringBuilder();

        if (overview.Municipalities.Count == 0)
        {
            return string.Format(
                PtBr,
                "A CIR {0} ({1}) não possui leitos SUS de {2} registrados na competência {3} (Fonte: CNES + SIH/SUS).",
                overview.Region.RegionId,
                overview.Region.Name,
                bedLabel,
                overview.ReferenceMonth);
        }

        if (overview.Alerts.Count == 0)
        {
            var top = overview.Municipalities[0];
            sb.AppendFormat(
                PtBr,
                "CIR {0} ({1}, {2}) está sob controle em {3}, sem alertas críticos (> 85%).\n",
                overview.Region.RegionId,
                overview.Region.Name,
                overview.ReferenceMonth,
                bedLabel);
            sb.AppendFormat(
                PtBr,
                "• Ocupação regional: {0:0.0}% ({1}/{2} leitos, {3} livre(s)).\n",
                overview.Kpis.OccupancyRate,
                overview.Kpis.OccupiedBeds,
                overview.Kpis.TotalBeds,
                overview.Kpis.AvailableBeds);
            sb.AppendFormat(
                PtBr,
                "• Maior pressão no momento: {0} com {1:0.0}% ({2}, {3}/{4} leitos).\n",
                top.Name,
                top.CurrentIndicator.OccupancyRate,
                top.CurrentIndicator.Status,
                top.CurrentIndicator.OccupiedBeds,
                top.CurrentIndicator.TotalBeds);
            sb.Append("Nenhum remanejamento preventivo é necessário agora (Fonte: CNES + SIH/SUS).");
            return sb.ToString();
        }

        var topAlert = overview.Alerts[0];
        sb.AppendFormat(
            PtBr,
            "CIR {0} ({1}, {2}) tem {3} alerta(s) crítico(s) em {4} — ocupação regional em {5:0.0}% ({6}/{7} leitos).\n",
            overview.Region.RegionId,
            overview.Region.Name,
            overview.ReferenceMonth,
            overview.Alerts.Count,
            bedLabel,
            overview.Kpis.OccupancyRate,
            overview.Kpis.OccupiedBeds,
            overview.Kpis.TotalBeds);

        foreach (var alert in overview.Alerts.Take(3))
        {
            sb.AppendFormat(
                PtBr,
                "• {0}: {1:0.0}% atual ({2}/{3} leitos) e {4:0.0}% previstos em 7 dias ({5}).\n",
                alert.MunicipalityName,
                alert.CurrentIndicator.OccupancyRate,
                alert.CurrentIndicator.OccupiedBeds,
                alert.CurrentIndicator.TotalBeds,
                alert.Forecast7dIndicator.OccupancyRate,
                alert.CurrentIndicator.Status);
        }

        if (simulation is not null && simulation.Feasible && bestReceiver is not null)
        {
            sb.AppendFormat(
                PtBr,
                "• Ação segura sugerida (simulada): transferir {0} leito(s) de {1} para {2} ({3:0.0} km) — {1} cai para {4:0.0}% ({5}) e {2} vai de {6:0.0}% para {7:0.0}% ({8}, abaixo de 85%).\n",
                simulation.BedCount,
                simulation.OriginName,
                simulation.DestinationName,
                simulation.DistanceKm,
                simulation.OriginAfter.OccupancyRate,
                simulation.OriginAfter.Status,
                simulation.DestinationBefore.OccupancyRate,
                simulation.DestinationAfter.OccupancyRate,
                simulation.DestinationAfter.Status);
            sb.Append("Ação simulada sujeita à aprovação do gestor (RN-09 · Fonte: CNES + SIH/SUS).");
        }
        else
        {
            sb.AppendFormat(
                PtBr,
                "• Não há receptor em faixa Normal com folga segura (< 85%) na CIR {0} para remanejamento imediato a partir de {1} (Fonte: CNES + SIH/SUS).",
                overview.Region.RegionId,
                topAlert.MunicipalityName);
        }

        return sb.ToString();
    }

    public static string BuildMunicipalityDetail(
        MunicipalityDto municipality,
        MunicipalityDetailResponse? detail,
        IReadOnlyList<ReceiverMunicipalityDto>? receivers,
        string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        var curr = municipality.CurrentIndicator;
        var fore = municipality.Forecast7dIndicator;
        var sb = new StringBuilder();

        sb.AppendFormat(
            PtBr,
            "{0} (CIR {1} · {2}) opera em faixa {3} para {4}: {5:0.0}% ({6}/{7} leitos, {8} livre(s)).\n",
            municipality.Name,
            municipality.HealthRegionId,
            municipality.HealthRegionName,
            curr.Status,
            bedLabel,
            curr.OccupancyRate,
            curr.OccupiedBeds,
            curr.TotalBeds,
            curr.AvailableBeds);

        if (!string.IsNullOrWhiteSpace(municipality.HospitalName))
        {
            sb.AppendFormat(
                PtBr,
                "• Unidade de referência: {0} (CNES {1}).\n",
                municipality.HospitalName,
                municipality.HospitalCnes ?? "-");
        }

        sb.AppendFormat(
            PtBr,
            "• Previsão 7 dias (simulada): {0:0.0}% ({1}) com tendência de {2:+0.0;-0.0;0.0}%.\n",
            fore.OccupancyRate,
            fore.Status,
            municipality.TrendPercent);

        if (detail is not null)
        {
            var otherIndicator = string.Equals(bedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                ? detail.AdultIcuIndicator
                : detail.ClinicalIndicator;
            var otherLabel = string.Equals(bedType, BedTypes.Clinical, StringComparison.OrdinalIgnoreCase)
                ? "UTI Adulto"
                : "Clínico";

            if (otherIndicator.TotalBeds > 0)
            {
                sb.AppendFormat(
                    PtBr,
                    "• {0}: {1:0.0}% ({2}/{3} leitos, {4}).\n",
                    otherLabel,
                    otherIndicator.OccupancyRate,
                    otherIndicator.OccupiedBeds,
                    otherIndicator.TotalBeds,
                    otherIndicator.Status);
            }

            var topCauses = detail.DemandComposition.Take(2).ToList();
            if (topCauses.Count > 0)
            {
                var causeText = string.Join("; ", topCauses.Select(c => string.Format(
                    PtBr, "Cap. {0} — {1} ({2:0.0}%)", c.Chapter, c.Description, c.SharePercent)));
                sb.AppendFormat(PtBr, "• Principais causas (CID-10): {0}.\n", causeText);
            }

            if (detail.InboundFlowMonth > 0 || detail.OutboundFlowMonth > 0)
            {
                sb.AppendFormat(
                    PtBr,
                    "• Fluxo intermunicipal no mês: {0} recebidas / {1} enviadas.\n",
                    detail.InboundFlowMonth,
                    detail.OutboundFlowMonth);
            }
        }

        if (receivers is { Count: > 0 } && curr.OccupancyRate >= OccupancyCalculator.AttentionThreshold)
        {
            var top = receivers[0];
            sb.AppendFormat(
                PtBr,
                "• Receptor mais próximo (RN-07): {0} ({1:0.0} km, {2:0.0}%, folga segura de {3} leito(s)).\n",
                top.MunicipalityName,
                top.DistanceKm,
                top.CurrentIndicator.OccupancyRate,
                top.SafeReceptionCapacity);
        }

        sb.Append("Fonte: CNES + SIH/SUS + IBGE.");
        return sb.ToString();
    }

    public static string BuildForecast7Days(
        MunicipalityDto municipality,
        MunicipalityForecastResponse? forecast,
        string bedType,
        int? requestedHorizonDays = null,
        ReceiverMunicipalityDto? closestReceiver = null)
    {
        var bedLabel = FormatBedLabel(bedType);
        var curr = forecast?.CurrentIndicator ?? municipality.CurrentIndicator;
        var fore = forecast?.Forecast7dIndicator ?? municipality.Forecast7dIndicator;
        var trend = forecast?.TrendPercent ?? municipality.TrendPercent;
        var sb = new StringBuilder();

        var isCustomHorizon = requestedHorizonDays.HasValue && requestedHorizonDays.Value != 7;
        var horizonDays = requestedHorizonDays ?? 7;

        var riskSummary = fore.OccupancyRate > OccupancyCalculator.CriticalThreshold
            ? "com risco de sobrecarga crítica (> 85%)"
            : fore.OccupancyRate >= OccupancyCalculator.AttentionThreshold
                ? "em faixa de Atenção (75%–85%)"
                : "dentro da faixa Normal (< 75%)";

        if (isCustomHorizon)
        {
            var fraction = Math.Clamp(horizonDays / 7.0, 0.0, 1.0);
            var interpOccupied = (int)Math.Round(
                curr.OccupiedBeds + (fore.OccupiedBeds - curr.OccupiedBeds) * fraction,
                MidpointRounding.AwayFromZero);
            var interpRate = OccupancyCalculator.CalculateRate(interpOccupied, curr.TotalBeds);
            var interpStatus = OccupancyCalculator.ClassifyStatus(interpRate);
            var interpAdmissions = forecast is not null
                ? Math.Max(0, (int)Math.Round(forecast.ForecastAdmissions7d * (horizonDays / 7.0), MidpointRounding.AwayFromZero))
                : (int?)null;

            var dayWord = horizonDays == 1 ? "dia" : "dias";
            sb.AppendFormat(
                PtBr,
                "Projeção para os próximos {0} {1} em {2} ({3}, simulado): ocupação estimada em {4:0.0}% ({5}/{6} leitos · {7}).\n",
                horizonDays,
                dayWord,
                municipality.Name,
                bedLabel,
                interpRate,
                interpOccupied,
                curr.TotalBeds,
                interpStatus);

            sb.AppendFormat(
                PtBr,
                "• Nota RN-05: a janela oficial do SAURU é de 7 dias ({0:0.0}% atual → {1:0.0}% em 7 dias, {2}); o recorte de {3} {4} é uma estimativa proporcional sobre essa curva.\n",
                curr.OccupancyRate,
                fore.OccupancyRate,
                riskSummary,
                horizonDays,
                dayWord);

            if (forecast is not null && interpAdmissions.HasValue)
            {
                sb.AppendFormat(
                    PtBr,
                    "• Demanda esperada: ~{0} internação(ões) em {1} {2} ({3} em 7 dias; tendência {4:+0.0;-0.0;0.0}%; calculado em {5:dd/MM/yyyy}).\n",
                    interpAdmissions.Value,
                    horizonDays,
                    dayWord,
                    forecast.ForecastAdmissions7d,
                    trend,
                    forecast.CalculatedAt);
            }
        }
        else
        {
            sb.AppendFormat(
                PtBr,
                "Previsão de 7 dias para {0} ({1}, simulado): projeção de {2:0.0}% {3}.\n",
                municipality.Name,
                bedLabel,
                fore.OccupancyRate,
                riskSummary);

            sb.AppendFormat(
                PtBr,
                "• Ocupação atual: {0:0.0}% ({1}/{2} leitos) → projetada: {3:0.0}% ({4}/{5} leitos).\n",
                curr.OccupancyRate,
                curr.OccupiedBeds,
                curr.TotalBeds,
                fore.OccupancyRate,
                fore.OccupiedBeds,
                fore.TotalBeds);

            if (forecast is not null)
            {
                sb.AppendFormat(
                    PtBr,
                    "• Demanda esperada: {0} internação(ões) nos próximos 7 dias (tendência {1:+0.0;-0.0;0.0}% sobre {2} no mês; calculado em {3:dd/MM/yyyy}).\n",
                    forecast.ForecastAdmissions7d,
                    trend,
                    forecast.CurrentMonthAdmissions,
                    forecast.CalculatedAt);
            }
            else
            {
                sb.AppendFormat(
                    PtBr,
                    "• Tendência recente: {0:+0.0;-0.0;0.0}% (RN-05).\n",
                    trend);
            }
        }

        if (closestReceiver is not null && (curr.OccupancyRate > OccupancyCalculator.CriticalThreshold || fore.OccupancyRate > OccupancyCalculator.CriticalThreshold))
        {
            sb.AppendFormat(
                PtBr,
                "• Receptor mais próximo para contingência (RN-07): {0} ({1:0.0} km, {2:0.0}%, folga segura de {3} leito(s)).\n",
                closestReceiver.MunicipalityName,
                closestReceiver.DistanceKm,
                closestReceiver.CurrentIndicator.OccupancyRate,
                closestReceiver.SafeReceptionCapacity);
        }

        sb.Append("Fonte: SIH/SUS + CNES (projeção simulada).");
        return sb.ToString();
    }

    public static string BuildReceiversList(
        MunicipalityDto origin,
        IReadOnlyList<ReceiverMunicipalityDto> receivers,
        string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        if (receivers.Count == 0)
        {
            return string.Format(
                PtBr,
                "Não há municípios receptores em faixa Normal (< 75%) na CIR {0} ({1}) para {2} a partir de {3} (RN-07 · Fonte: CNES + SIH/SUS).",
                origin.HealthRegionId,
                origin.HealthRegionName,
                bedLabel,
                origin.Name);
        }

        var sb = new StringBuilder();
        sb.AppendFormat(
            PtBr,
            "Encontrei {0} receptor(es) viável(is) na CIR {1} ({2}) para {3} em {4} (RN-07, {5}).\n",
            receivers.Count,
            origin.HealthRegionId,
            origin.HealthRegionName,
            origin.Name,
            bedLabel,
            receivers.Any(r => r.ProjectedDemand is not null)
                ? "ordenados pelo fluxo médio, com desempate por distância e pressão"
                : "ordenados por menor distância");

        for (var i = 0; i < receivers.Count; i++)
        {
            var r = receivers[i];
            if (r.ProjectedDemand is { } projection)
            {
                sb.AppendFormat(PtBr,
                    "• {0}º {1}, pressão projetada de {2:0.0}%, folga de {3} leito(s) equivalentes e {4:0.0} km. {5}\n",
                    i + 1, r.MunicipalityName, projection.PressurePercent, r.SafeReceptionCapacity,
                    r.DistanceKm, r.RankingReason);
                continue;
            }

            sb.AppendFormat(
                PtBr,
                "• {0}º {1}: {2:0.0}% atual ({3}/{4} leitos), folga segura de {5} leito(s) (< 85%), {6:0.0} km e fluxo de {7} int./mês.\n",
                i + 1,
                r.MunicipalityName,
                r.CurrentIndicator.OccupancyRate,
                r.CurrentIndicator.OccupiedBeds,
                r.CurrentIndicator.TotalBeds,
                r.SafeReceptionCapacity,
                r.DistanceKm,
                r.HistoricalMonthlyFlow);
        }

        sb.Append("Fonte: CNES + SIH/SUS + IBGE.");
        return sb.ToString();
    }

    public static string BuildSimulationReply(
        TransferSimulationResponse simulation,
        ReceiverMunicipalityDto? matchedReceiver,
        int maxSafeBedsAtDestination,
        double? safeRateAtMax)
    {
        if (simulation.ProjectedWindow is { } window)
        {
            if (!simulation.Feasible)
            {
                var reason = simulation.BlockReason ?? simulation.Rationale;
                return maxSafeBedsAtDestination > 0 && safeRateAtMax.HasValue
                    ? reason + string.Format(PtBr,
                        " Na mesma janela, até {0} leito(s) equivalentes deixariam o destino em {1:0.0}%.",
                        maxSafeBedsAtDestination, safeRateAtMax.Value)
                    : reason;
            }

            var origin = window.OriginLeavesCritical
                ? "A origem sai da faixa crítica."
                : window.OriginAfter.Status == OccupancyStatuses.Critical
                    ? "A origem permanece na faixa crítica."
                    : "A origem fica fora da faixa crítica.";
            return $"{simulation.Rationale} {origin} O destino fica abaixo de 85%. Decisão simulada sujeita à aprovação do gestor (RN-09).";
        }
        if (simulation.UsesProjectedWindow)
            return simulation.BlockReason ?? simulation.Rationale;

        var bedLabel = FormatBedLabel(simulation.BedType);
        var sb = new StringBuilder();

        if (simulation.Feasible)
        {
            sb.AppendFormat(
                PtBr,
                "Simulação viável (simulado): transferir {0} leito(s) de {1} de {2} para {3} ({4:0.0} km) mantém o destino abaixo de 85,0%.\n",
                simulation.BedCount,
                bedLabel,
                simulation.OriginName,
                simulation.DestinationName,
                simulation.DistanceKm);

            sb.AppendFormat(
                PtBr,
                "• Origem ({0}): {1:0.0}% ({2}/{3}) → {4:0.0}% ({5}/{6}, {7}).\n",
                simulation.OriginName,
                simulation.OriginBefore.OccupancyRate,
                simulation.OriginBefore.OccupiedBeds,
                simulation.OriginBefore.TotalBeds,
                simulation.OriginAfter.OccupancyRate,
                simulation.OriginAfter.OccupiedBeds,
                simulation.OriginAfter.TotalBeds,
                simulation.OriginAfter.Status);

            sb.AppendFormat(
                PtBr,
                "• Destino ({0}): {1:0.0}% ({2}/{3}) → {4:0.0}% ({5}/{6}, {7}).\n",
                simulation.DestinationName,
                simulation.DestinationBefore.OccupancyRate,
                simulation.DestinationBefore.OccupiedBeds,
                simulation.DestinationBefore.TotalBeds,
                simulation.DestinationAfter.OccupancyRate,
                simulation.DestinationAfter.OccupiedBeds,
                simulation.DestinationAfter.TotalBeds,
                simulation.DestinationAfter.Status);

            if (matchedReceiver is not null)
            {
                sb.AppendFormat(
                    PtBr,
                    "• Fluxo histórico mensal: {0} internação(ões)/mês · folga segura máxima do destino: {1} leito(s).\n",
                    matchedReceiver.HistoricalMonthlyFlow,
                    matchedReceiver.SafeReceptionCapacity);
            }

            sb.Append("Ação simulada sujeita à aprovação do gestor (RN-09 · Fonte: CNES + SIH/SUS).");
            return sb.ToString();
        }

        // Blocked (RN-08 destination >= 85% or exceeds origin occupied beds)
        var exceedsOrigin = simulation.BedCount > simulation.OriginBefore.OccupiedBeds;
        if (exceedsOrigin)
        {
            sb.AppendFormat(
                PtBr,
                "Transferência inviável: {0} possui apenas {1} leito(s) ocupado(s) de {2} (solicitados {3}).\n",
                simulation.OriginName,
                simulation.OriginBefore.OccupiedBeds,
                bedLabel,
                simulation.BedCount);
        }
        else
        {
            sb.AppendFormat(
                PtBr,
                "Transferência bloqueada pela RN-08: enviar {0} leito(s) de {1} de {2} para {3} levaria o destino de {4:0.0}% para {5:0.0}% (limite seguro < 85,0%).\n",
                simulation.BedCount,
                bedLabel,
                simulation.OriginName,
                simulation.DestinationName,
                simulation.DestinationBefore.OccupancyRate,
                simulation.DestinationAfter.OccupancyRate);
        }

        if (maxSafeBedsAtDestination > 0 && safeRateAtMax.HasValue)
        {
            sb.AppendFormat(
                PtBr,
                "• Alternativa segura máxima: {0} leito(s) para {1} (destino ficaria em {2:0.0}%, abaixo de 85,0%).\n",
                maxSafeBedsAtDestination,
                simulation.DestinationName,
                safeRateAtMax.Value);
        }
        else
        {
            sb.AppendFormat(
                PtBr,
                "• {0} não possui folga segura abaixo de 85,0% no momento; tente outro município receptor na mesma CIR.\n",
                simulation.DestinationName);
        }

        sb.Append("Fonte: CNES + SIH/SUS (simulado).");
        return sb.ToString();
    }

    public static string BuildCapacityLimitReply(
        MunicipalityDto target,
        int maxSafeBeds,
        double rateAtMax,
        string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        var curr = target.CurrentIndicator;

        if (maxSafeBeds <= 0)
        {
            return string.Format(
                PtBr,
                "{0} não possui margem segura para receber novos pacientes em {1} sem atingir ou ultrapassar 85,0% (RN-08).\n" +
                "• Situação atual: {2:0.0}% ({3}/{4} leitos, {5}).\n" +
                "Fonte: CNES + SIH/SUS.",
                target.Name,
                bedLabel,
                curr.OccupancyRate,
                curr.OccupiedBeds,
                curr.TotalBeds,
                curr.Status);
        }

        var eligibilityNote = curr.OccupancyRate < OccupancyCalculator.AttentionThreshold
            ? "Elegível como receptor (status Normal < 75%, RN-07)."
            : "Atenção: embora haja margem matemática até 85%, o município não está em faixa Normal (< 75%) exigida pela RN-07.";

        return string.Format(
            PtBr,
            "{0} suporta receber até {1} leito(s)/paciente(s) em {2} mantendo-se abaixo do limite crítico de 85,0% (RN-08).\n" +
            "• Atual: {3:0.0}% ({4}/{5} leitos) → com +{1} leito(s): {6:0.0}% ({7}/{5} leitos).\n" +
            "• {8}\n" +
            "Fonte: CNES + SIH/SUS.",
            target.Name,
            maxSafeBeds,
            bedLabel,
            curr.OccupancyRate,
            curr.OccupiedBeds,
            curr.TotalBeds,
            rateAtMax,
            curr.OccupiedBeds + maxSafeBeds,
            eligibilityNote);
    }

    public static string BuildCompareMunicipalities(
        RegionalOverviewResponse overview,
        IReadOnlyList<MunicipalityDto> compared,
        string bedType,
        RankingMetric metric = RankingMetric.None,
        RankingOrder order = RankingOrder.None)
    {
        var bedLabel = FormatBedLabel(bedType);
        var effectiveMetric = metric == RankingMetric.None ? RankingMetric.OccupancyRate : metric;
        var effectiveOrder = order == RankingOrder.None ? RankingOrder.Highest : order;

        List<MunicipalityDto> ordered = (effectiveMetric, effectiveOrder) switch
        {
            (RankingMetric.TotalCapacity, RankingOrder.Lowest) =>
                compared.OrderBy(m => m.CurrentIndicator.TotalBeds).ThenByDescending(m => m.CurrentIndicator.OccupancyRate).ToList(),
            (RankingMetric.TotalCapacity, _) =>
                compared.OrderByDescending(m => m.CurrentIndicator.TotalBeds).ThenByDescending(m => m.CurrentIndicator.OccupancyRate).ToList(),
            (RankingMetric.AvailableBeds, RankingOrder.Lowest) =>
                compared.OrderBy(m => m.CurrentIndicator.AvailableBeds).ThenByDescending(m => m.CurrentIndicator.OccupancyRate).ToList(),
            (RankingMetric.AvailableBeds, _) =>
                compared.OrderByDescending(m => m.CurrentIndicator.AvailableBeds).ThenBy(m => m.CurrentIndicator.OccupancyRate).ToList(),
            (RankingMetric.Admissions, RankingOrder.Lowest) =>
                compared.OrderBy(m => m.MonthlyAdmissions).ToList(),
            (RankingMetric.Admissions, _) =>
                compared.OrderByDescending(m => m.MonthlyAdmissions).ToList(),
            (RankingMetric.Population, RankingOrder.Lowest) =>
                compared.OrderBy(m => m.Population).ToList(),
            (RankingMetric.Population, _) =>
                compared.OrderByDescending(m => m.Population).ToList(),
            (_, RankingOrder.Lowest) =>
                compared.OrderBy(m => m.CurrentIndicator.OccupancyRate).ThenByDescending(m => m.CurrentIndicator.AvailableBeds).ToList(),
            _ =>
                compared.OrderByDescending(m => m.CurrentIndicator.OccupancyRate).ThenByDescending(m => m.CurrentIndicator.TotalBeds).ToList()
        };

        var sb = new StringBuilder();
        if (metric != RankingMetric.None && ordered.Count > 0)
        {
            var winner = ordered[0];
            var ind = winner.CurrentIndicator;
            var headline = (effectiveMetric, effectiveOrder) switch
            {
                (RankingMetric.TotalCapacity, RankingOrder.Lowest) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com menor capacidade instalada é {3}, com {4} leito(s) SUS ({5:0.0}% ocupados · {6}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.TotalBeds, ind.OccupancyRate, ind.Status),
                (RankingMetric.TotalCapacity, _) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com maior capacidade instalada é {3}, com {4} leito(s) SUS ({5:0.0}% ocupados · {6}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.TotalBeds, ind.OccupancyRate, ind.Status),
                (RankingMetric.AvailableBeds, RankingOrder.Lowest) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com menos leitos livres é {3}, com {4} livre(s) de {5} ({6:0.0}% · {7}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.AvailableBeds, ind.TotalBeds, ind.OccupancyRate, ind.Status),
                (RankingMetric.AvailableBeds, _) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com mais leitos livres é {3}, com {4} livre(s) de {5} ({6:0.0}% · {7}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.AvailableBeds, ind.TotalBeds, ind.OccupancyRate, ind.Status),
                (RankingMetric.Admissions, RankingOrder.Lowest) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com menos internações registradas é {3} ({4:N0} internações/mês).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, winner.MonthlyAdmissions),
                (RankingMetric.Admissions, _) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com mais internações registradas é {3} ({4:N0} internações/mês).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, winner.MonthlyAdmissions),
                (_, RankingOrder.Lowest) =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com menor lotação é {3}, em {4:0.0}% ({5}/{6} leitos · {7}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.OccupancyRate, ind.OccupiedBeds, ind.TotalBeds, ind.Status),
                _ =>
                    string.Format(PtBr, "Na CIR {0} ({1} · {2}), o município com maior lotação é {3}, em {4:0.0}% ({5}/{6} leitos · {7}).\n",
                        overview.Region.RegionId, overview.Region.Name, bedLabel, winner.Name, ind.OccupancyRate, ind.OccupiedBeds, ind.TotalBeds, ind.Status)
            };
            sb.Append(headline);
        }
        else
        {
            sb.AppendFormat(
                PtBr,
                "Comparativo de ocupação em {0} ({1} · {2}):\n",
                bedLabel,
                overview.Region.Name,
                overview.ReferenceMonth);
        }

        foreach (var m in ordered.Take(5))
        {
            var ind = m.CurrentIndicator;
            sb.AppendFormat(
                PtBr,
                "• {0}: {1:0.0}% ({2}/{3} leitos, {4} livre(s) · {5}) | prev. 7d: {6:0.0}%.\n",
                m.Name,
                ind.OccupancyRate,
                ind.OccupiedBeds,
                ind.TotalBeds,
                ind.AvailableBeds,
                ind.Status,
                m.Forecast7dIndicator.OccupancyRate);
        }

        sb.Append("Fonte: CNES + SIH/SUS.");
        return sb.ToString();
    }

    public static string BuildNormalBedTypeNoTransferNeeded(
        MunicipalityDto origin,
        string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        var ind = origin.CurrentIndicator;
        return string.Format(
            PtBr,
            "Em leitos de {0}, {1} (CIR {2} · {3}) opera em faixa {4} com {5:0.0}% ({6}/{7} leitos, {8} livre(s)) — sem sobrecarga e sem necessidade de remanejamento no momento.\n" +
            "• Previsão 7 dias (simulada): {9:0.0}% ({10}).\n" +
            "Fonte: CNES + SIH/SUS.",
            bedLabel,
            origin.Name,
            origin.HealthRegionId,
            origin.HealthRegionName,
            ind.Status,
            ind.OccupancyRate,
            ind.OccupiedBeds,
            ind.TotalBeds,
            ind.AvailableBeds,
            origin.Forecast7dIndicator.OccupancyRate,
            origin.Forecast7dIndicator.Status);
    }

    public static string BuildCompareBedTypes(
        MunicipalityDto municipality,
        BedOccupancyIndicatorDto icu,
        BedOccupancyIndicatorDto clinical)
    {
        var sb = new StringBuilder();
        sb.AppendFormat(
            PtBr,
            "Comparativo UTI Adulto × Clínico em {0} (CIR {1}):\n",
            municipality.Name,
            municipality.HealthRegionId);

        sb.AppendFormat(
            PtBr,
            "• UTI Adulto: {0}.\n",
            icu.TotalBeds > 0
                ? string.Format(PtBr, "{0:0.0}% ({1}/{2} leitos, {3} livre(s) · {4})", icu.OccupancyRate, icu.OccupiedBeds, icu.TotalBeds, icu.AvailableBeds, icu.Status)
                : "sem leitos SUS registrados nesta competência");

        sb.AppendFormat(
            PtBr,
            "• Clínico: {0}.\n",
            clinical.TotalBeds > 0
                ? string.Format(PtBr, "{0:0.0}% ({1}/{2} leitos, {3} livre(s) · {4})", clinical.OccupancyRate, clinical.OccupiedBeds, clinical.TotalBeds, clinical.AvailableBeds, clinical.Status)
                : "sem leitos SUS registrados nesta competência");

        sb.Append("Fonte: CNES + SIH/SUS.");
        return sb.ToString();
    }

    public static string BuildMacroRegionPanorama(RegionalOverviewResponse overview, string bedType)
    {
        var bedLabel = FormatBedLabel(bedType);
        var ordered = overview.TerritoryMap
            .OrderByDescending(t => t.OccupancyRate)
            .ToList();

        if (ordered.Count == 0)
        {
            return "Não há consolidado macrorregional disponível para esta competência (Fonte: CNES + SIH/SUS).";
        }

        var criticalCount = ordered.Count(t => t.OccupancyRate > OccupancyCalculator.CriticalThreshold);
        var sb = new StringBuilder();
        sb.AppendFormat(
            PtBr,
            "Panorama macrorregional de Santa Catarina em {0} ({1}): {2} de {3} polos em faixa crítica (> 85%).\n",
            bedLabel,
            overview.ReferenceMonth,
            criticalCount,
            ordered.Count);

        foreach (var t in ordered)
        {
            sb.AppendFormat(
                PtBr,
                "• {0} ({1}): {2:0.0}% ({3}/{4} leitos · {5}).\n",
                t.Hub,
                t.MacroRegion,
                t.OccupancyRate,
                t.OccupiedBeds,
                t.TotalBeds,
                t.Status);
        }

        sb.Append("Fonte: CNES + SIH/SUS.");
        return sb.ToString();
    }

    public static string BuildCrossRegionAccessDenied(
        string requestedLabel,
        string activeRegionId,
        string activeRegionName) =>
        string.Format(
            PtBr,
            "Seu perfil não tem permissão para consultar dados de {0} (RN-11/RN-12). Posso analisar alertas, municípios e simulações na CIR {1} ({2}) ou em outras regiões liberadas para sua conta.",
            requestedLabel,
            activeRegionId,
            activeRegionName);

    public static string BuildOutOfScopeOrAmbiguous(RegionalOverviewResponse? overview, string bedType)
    {
        var regionInfo = overview is not null
            ? $"CIR {overview.Region.RegionId} · {overview.Region.Name}"
            : "Região de Saúde selecionada";

        return string.Format(
            PtBr,
            "Meu foco é apoiar a gestão de leitos SUS e remanejamentos em Santa Catarina ({0} · {1}). Não identifiquei uma consulta sobre leitos na sua mensagem.\n" +
            "• Experimente perguntar sobre maior lotação, menor capacidade, previsão dos próximos dias, receptores viáveis ou simular uma transferência.",
            regionInfo,
            FormatBedLabel(bedType));
    }
}
