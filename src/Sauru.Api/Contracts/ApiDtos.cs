using System.Text.Json.Serialization;

namespace Sauru.Api.Contracts;

public static class BedTypes
{
    public const string AdultIcu = "uti_adulto";
    public const string Clinical = "clinico";
}

public static class OccupancyStatuses
{
    public const string Normal = "Normal";
    public const string Attention = "Atenção";
    public const string Critical = "Crítico";
    public const string NoData = "Sem dados";
}

// ============================================================================
// Authentication & Profile
// ============================================================================

public record LoginRequest(
    string Login,
    string Password);

public record LoginResponse(
    string Token,
    DateTime ExpiresAt,
    string Name,
    string Email,
    string Role,
    [property: JsonPropertyName("regiao_padrao")] string? DefaultRegionCode = null,
    [property: JsonPropertyName("permissions")] IReadOnlyList<UserModuleGrantDto>? Permissions = null,
    [property: JsonPropertyName("functions")] IReadOnlyList<long>? Functions = null);

public record ManagerProfileDto(
    long Id,
    string Login,
    string Name,
    string Email,
    string Role,
    [property: JsonPropertyName("regiao_padrao")] string? DefaultRegionCode = null,
    [property: JsonPropertyName("permissions")] IReadOnlyList<UserModuleGrantDto>? Permissions = null,
    [property: JsonPropertyName("functions")] IReadOnlyList<long>? Functions = null);

// ============================================================================
// Health
// ============================================================================

public record HealthStatusDto(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("database")] string Database,
    [property: JsonPropertyName("data_loaded")] bool DataLoaded,
    [property: JsonPropertyName("loaded_records")] long LoadedRecords,
    [property: JsonPropertyName("checked_at")] DateTime CheckedAt);

// ============================================================================
// Core Occupancy, Territorial Overview & Alerts (RN-01 .. RN-06, RN-10)
// ============================================================================

public record BedOccupancyIndicatorDto(
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("taxa_ocupacao")] double OccupancyRate,
    [property: JsonPropertyName("leitos_totais")] int TotalBeds,
    [property: JsonPropertyName("leitos_ocupados")] int OccupiedBeds,
    [property: JsonPropertyName("leitos_disponiveis")] int AvailableBeds,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated,
    [property: JsonPropertyName("ocupacao_disponivel")] bool HasOccupancyData = true);

public record HospitalSummaryDto(
    [property: JsonPropertyName("cnes")] string Cnes,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("indicador_atual")] BedOccupancyIndicatorDto CurrentIndicator);

public record MunicipalityDto(
    [property: JsonPropertyName("municipio_id")] string MunicipalityId,
    [property: JsonPropertyName("codigo_ibge")] string IbgeCode,
    [property: JsonPropertyName("codigo_ibge7")] string Ibge7Code,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("regiao_saude_nome")] string HealthRegionName,
    [property: JsonPropertyName("macrorregiao_nome")] string MacroRegionName,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("hospital_cnes")] string? HospitalCnes,
    [property: JsonPropertyName("hospital_nome")] string? HospitalName,
    [property: JsonPropertyName("hospitais")] IReadOnlyList<HospitalSummaryDto> Hospitals,
    [property: JsonPropertyName("indicador_atual")] BedOccupancyIndicatorDto CurrentIndicator,
    [property: JsonPropertyName("indicador_previsto_7d")] BedOccupancyIndicatorDto Forecast7dIndicator,
    [property: JsonPropertyName("tendencia_percentual")] double TrendPercent,
    [property: JsonPropertyName("populacao")] int Population,
    [property: JsonPropertyName("internacoes_mes")] int MonthlyAdmissions,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated);

public record OverloadAlertDto(
    [property: JsonPropertyName("alerta_id")] string AlertId,
    [property: JsonPropertyName("municipio_id")] string MunicipalityId,
    [property: JsonPropertyName("codigo_ibge")] string IbgeCode,
    [property: JsonPropertyName("municipio_nome")] string MunicipalityName,
    [property: JsonPropertyName("hospital_cnes")] string? HospitalCnes,
    [property: JsonPropertyName("hospital_nome")] string? HospitalName,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("motivo")] string Reason,
    [property: JsonPropertyName("indicador_atual")] BedOccupancyIndicatorDto CurrentIndicator,
    [property: JsonPropertyName("indicador_previsto_7d")] BedOccupancyIndicatorDto Forecast7dIndicator,
    [property: JsonPropertyName("internacoes_previstas_7d")] int ForecastAdmissions7d,
    [property: JsonPropertyName("calculado_em")] DateTime CalculatedAt,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated);

public record RegionSummaryDto(
    [property: JsonPropertyName("regiao_id")] string RegionId,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("macrorregiao_nome")] string MacroRegionName,
    [property: JsonPropertyName("total_municipios")] int TotalMunicipalities,
    [property: JsonPropertyName("total_hospitais_com_leito")] int TotalHospitalsWithBeds);

public record RegionalKpisDto(
    [property: JsonPropertyName("taxa_ocupacao")] double OccupancyRate,
    [property: JsonPropertyName("leitos_totais")] int TotalBeds,
    [property: JsonPropertyName("leitos_ocupados")] int OccupiedBeds,
    [property: JsonPropertyName("leitos_disponiveis")] int AvailableBeds,
    [property: JsonPropertyName("municipios_em_risco")] int MunicipalitiesAtRisk,
    [property: JsonPropertyName("total_municipios")] int TotalMunicipalities,
    [property: JsonPropertyName("alertas_ativos")] int ActiveAlerts,
    [property: JsonPropertyName("alertas_criticos")] int CriticalAlerts,
    [property: JsonPropertyName("internacoes_mes")] int MonthlyAdmissions,
    [property: JsonPropertyName("variacao_ocupacao_pp")] double OccupancyDeltaPp,
    [property: JsonPropertyName("ocupacao_disponivel")] bool HasOccupancyData = true);

public record CapacitySeriesPointDto(
    [property: JsonPropertyName("mes")] string Month,
    [property: JsonPropertyName("rotulo")] string Label,
    [property: JsonPropertyName("demanda_internacoes")] int AdmissionDemand,
    [property: JsonPropertyName("leitos_sus")] int SusBeds,
    [property: JsonPropertyName("taxa_ocupacao")] double OccupancyRate,
    [property: JsonPropertyName("ocupacao_disponivel")] bool HasOccupancyData = true);

public record MacroTerritoryStatusDto(
    [property: JsonPropertyName("polo")] string Hub,
    [property: JsonPropertyName("macrorregiao")] string MacroRegion,
    [property: JsonPropertyName("taxa_ocupacao")] double OccupancyRate,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("leitos_totais")] int TotalBeds,
    [property: JsonPropertyName("leitos_ocupados")] int OccupiedBeds,
    [property: JsonPropertyName("regiao_principal_id")] string PrimaryRegionId,
    [property: JsonPropertyName("ocupacao_disponivel")] bool HasOccupancyData = true);

public record RegionalOverviewResponse(
    [property: JsonPropertyName("regiao")] RegionSummaryDto Region,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("atualizado_em")] DateTime UpdatedAt,
    [property: JsonPropertyName("kpis")] RegionalKpisDto Kpis,
    [property: JsonPropertyName("alertas")] IReadOnlyList<OverloadAlertDto> Alerts,
    [property: JsonPropertyName("municipios")] IReadOnlyList<MunicipalityDto> Municipalities,
    [property: JsonPropertyName("serie_capacidade")] IReadOnlyList<CapacitySeriesPointDto> CapacitySeries,
    [property: JsonPropertyName("mapa_territorios")] IReadOnlyList<MacroTerritoryStatusDto> TerritoryMap,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated);

// ============================================================================
// Forecasts & Municipality Detail (RN-05, RN-06)
// ============================================================================

public record ForecastPointDto(
    [property: JsonPropertyName("rotulo")] string Label,
    [property: JsonPropertyName("valor")] double Value,
    [property: JsonPropertyName("minimo")] double Min,
    [property: JsonPropertyName("maximo")] double Max,
    [property: JsonPropertyName("projetado")] bool Projected);

public record BedDayForecastDto(
    [property: JsonPropertyName("inicio_janela")] DateOnly WindowStart,
    [property: JsonPropertyName("fim_janela")] DateOnly WindowEnd,
    [property: JsonPropertyName("granularidade")] string Granularity,
    [property: JsonPropertyName("competencia_capacidade")] string CapacityReferenceMonth,
    [property: JsonPropertyName("leitos_sus_referencia")] int ReferenceBeds,
    [property: JsonPropertyName("demanda_leitos_dia")] long DemandBedDays,
    [property: JsonPropertyName("capacidade_leitos_dia")] long CapacityBedDays,
    [property: JsonPropertyName("margem_leitos_dia")] long MarginBedDays,
    [property: JsonPropertyName("deficit_leitos_dia")] long DeficitBedDays,
    [property: JsonPropertyName("pressao_percentual")] double PressurePercent,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("competencias_sazonais")] int SeasonalMonths);

public record MunicipalityForecastResponse(
    [property: JsonPropertyName("municipio_id")] string MunicipalityId,
    [property: JsonPropertyName("municipio_nome")] string MunicipalityName,
    [property: JsonPropertyName("hospital_cnes")] string? HospitalCnes,
    [property: JsonPropertyName("hospital_nome")] string? HospitalName,
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("regiao_saude_nome")] string HealthRegionName,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("calculado_em")] DateTime CalculatedAt,
    [property: JsonPropertyName("internacoes_mes_atual")] int CurrentMonthAdmissions,
    [property: JsonPropertyName("internacoes_previstas_7d")] int ForecastAdmissions7d,
    [property: JsonPropertyName("tendencia_percentual")] double TrendPercent,
    [property: JsonPropertyName("indicador_atual")] BedOccupancyIndicatorDto CurrentIndicator,
    [property: JsonPropertyName("indicador_previsto_7d")] BedOccupancyIndicatorDto Forecast7dIndicator,
    [property: JsonPropertyName("serie_observada")] IReadOnlyList<ForecastPointDto> ObservedSeries,
    [property: JsonPropertyName("serie_projetada")] IReadOnlyList<ForecastPointDto> ProjectedSeries,
    [property: JsonPropertyName("ultrapassa_limite_critico")] bool ExceedsCriticalLimit,
    [property: JsonPropertyName("alerta_sinal")] string EarlyWarningMessage,
    [property: JsonPropertyName("oportunidade_operacional")] string OperationalOpportunityMessage,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated,
    [property: JsonPropertyName("demanda_capacidade")] BedDayForecastDto? BedDayForecast = null);

public record DemandCompositionItemDto(
    [property: JsonPropertyName("capitulo")] string Chapter,
    [property: JsonPropertyName("descricao")] string Description,
    [property: JsonPropertyName("internacoes")] int Admissions,
    [property: JsonPropertyName("participacao_percentual")] double SharePercent);

public record MunicipalityDetailResponse(
    [property: JsonPropertyName("municipio")] MunicipalityDto Municipality,
    [property: JsonPropertyName("indicador_uti_adulto")] BedOccupancyIndicatorDto AdultIcuIndicator,
    [property: JsonPropertyName("indicador_clinico")] BedOccupancyIndicatorDto ClinicalIndicator,
    [property: JsonPropertyName("composicao_demanda")] IReadOnlyList<DemandCompositionItemDto> DemandComposition,
    [property: JsonPropertyName("fluxo_recebido_mes")] int InboundFlowMonth,
    [property: JsonPropertyName("fluxo_enviado_mes")] int OutboundFlowMonth,
    [property: JsonPropertyName("internacoes_previstas_7d")] int ForecastAdmissions7d,
    [property: JsonPropertyName("calculado_em")] DateTime CalculatedAt,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated);

// ============================================================================
// Receivers, Simulation & Manager Decisions (RN-07 .. RN-09)
// ============================================================================

public record ReceiverMunicipalityDto(
    [property: JsonPropertyName("municipio_id")] string MunicipalityId,
    [property: JsonPropertyName("codigo_ibge")] string IbgeCode,
    [property: JsonPropertyName("municipio_nome")] string MunicipalityName,
    [property: JsonPropertyName("hospital_cnes")] string? HospitalCnes,
    [property: JsonPropertyName("hospital_nome")] string? HospitalName,
    [property: JsonPropertyName("distancia_km")] double DistanceKm,
    [property: JsonPropertyName("fluxo_historico_mensal")] int HistoricalMonthlyFlow,
    [property: JsonPropertyName("indicador_atual")] BedOccupancyIndicatorDto CurrentIndicator,
    [property: JsonPropertyName("capacidade_recepcao_segura")] int SafeReceptionCapacity,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated,
    [property: JsonPropertyName("demanda_projetada")] BedDayForecastDto? ProjectedDemand = null,
    [property: JsonPropertyName("historico_fluxo_disponivel")] bool? HasFlowHistory = null,
    [property: JsonPropertyName("justificativa_ranking")] string? RankingReason = null);

public record TransferSimulationRequest(
    [property: JsonPropertyName("origem_id")] string OriginId,
    [property: JsonPropertyName("destino_id")] string DestinationId,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("qtd_leitos")] int BedCount,
    [property: JsonPropertyName("mes_referencia")] string? ReferenceMonth = null);

public record TransferWindowDto(
    [property: JsonPropertyName("leitos_dia_remanejados")] long TransferredBedDays,
    [property: JsonPropertyName("origem_antes")] BedDayForecastDto OriginBefore,
    [property: JsonPropertyName("origem_depois")] BedDayForecastDto OriginAfter,
    [property: JsonPropertyName("destino_antes")] BedDayForecastDto DestinationBefore,
    [property: JsonPropertyName("destino_depois")] BedDayForecastDto DestinationAfter,
    [property: JsonPropertyName("origem_sai_da_faixa_critica")] bool OriginLeavesCritical,
    [property: JsonPropertyName("destino_abaixo_do_limite")] bool DestinationBelowLimit);

public record TransferSimulationResponse(
    [property: JsonPropertyName("viavel")] bool Feasible,
    [property: JsonPropertyName("motivo_bloqueio")] string? BlockReason,
    [property: JsonPropertyName("origem_id")] string OriginId,
    [property: JsonPropertyName("origem_nome")] string OriginName,
    [property: JsonPropertyName("destino_id")] string DestinationId,
    [property: JsonPropertyName("destino_nome")] string DestinationName,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("qtd_leitos")] int BedCount,
    [property: JsonPropertyName("distancia_km")] double DistanceKm,
    [property: JsonPropertyName("origem_antes")] BedOccupancyIndicatorDto OriginBefore,
    [property: JsonPropertyName("origem_depois")] BedOccupancyIndicatorDto OriginAfter,
    [property: JsonPropertyName("destino_antes")] BedOccupancyIndicatorDto DestinationBefore,
    [property: JsonPropertyName("destino_depois")] BedOccupancyIndicatorDto DestinationAfter,
    [property: JsonPropertyName("justificativa")] string Rationale,
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("simulado")] bool Simulated,
    [property: JsonPropertyName("janela_projetada")] TransferWindowDto? ProjectedWindow = null)
{
    [JsonIgnore]
    public bool UsesProjectedWindow { get; init; }
}

public record TransferDecisionRequest(
    [property: JsonPropertyName("origem_id")] string OriginId,
    [property: JsonPropertyName("destino_id")] string DestinationId,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("qtd_leitos")] int BedCount,
    [property: JsonPropertyName("decisao")] string Decision,
    [property: JsonPropertyName("mes_referencia")] string? ReferenceMonth = null,
    [property: JsonPropertyName("observacao")] string? Note = null);

public record TransferDecisionRecordDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("origem_id")] string OriginId,
    [property: JsonPropertyName("origem_nome")] string OriginName,
    [property: JsonPropertyName("origem_cnes")] string? OriginCnes,
    [property: JsonPropertyName("destino_id")] string DestinationId,
    [property: JsonPropertyName("destino_nome")] string DestinationName,
    [property: JsonPropertyName("destino_cnes")] string? DestinationCnes,
    [property: JsonPropertyName("qtd_leitos")] int BedCount,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("taxa_origem_antes")] double OriginRateBefore,
    [property: JsonPropertyName("taxa_origem_depois")] double OriginRateAfter,
    [property: JsonPropertyName("taxa_destino_antes")] double DestinationRateBefore,
    [property: JsonPropertyName("taxa_destino_depois")] double DestinationRateAfter,
    [property: JsonPropertyName("distancia_km")] double DistanceKm,
    [property: JsonPropertyName("decidido_em")] DateTime DecidedAt,
    [property: JsonPropertyName("observacao")] string? Note,
    [property: JsonPropertyName("simulado")] bool Simulated,
    [property: JsonPropertyName("mes_projetado")] string? ForecastMonth = null);

public record DemoResetResponse(
    [property: JsonPropertyName("reset")] bool Reset,
    [property: JsonPropertyName("decisoes_removidas")] int RemovedDecisions,
    [property: JsonPropertyName("mensagem")] string Message);

// ============================================================================
// Data Governance & Transparency (RN-10)
// ============================================================================

public record DataSourceItemDto(
    [property: JsonPropertyName("fonte")] string Source,
    [property: JsonPropertyName("conjunto")] string Dataset,
    [property: JsonPropertyName("periodo")] string Period,
    [property: JsonPropertyName("completude")] string Completeness,
    [property: JsonPropertyName("tipo")] string Kind,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("registros")] long RecordCount,
    [property: JsonPropertyName("referencia_fonte")] string? SourceReference = null);

public record RegionalDataCoverageDto(
    [property: JsonPropertyName("regiao_id")] string RegionId,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("municipios_cadastrados")] int RegisteredMunicipalities,
    [property: JsonPropertyName("municipios_com_leitos_e_internacoes")] int MunicipalitiesWithBedsAndAdmissions,
    [property: JsonPropertyName("tem_fluxo_regional")] bool HasRegionalFlow,
    [property: JsonPropertyName("cobertura_minima")] bool MeetsMinimumCoverage);

public record DataGovernanceResponse(
    [property: JsonPropertyName("fontes")] IReadOnlyList<DataSourceItemDto> Sources,
    [property: JsonPropertyName("total_registros_carregados")] long TotalLoadedRecords,
    [property: JsonPropertyName("ultima_carga")] DateTime? LastLoadedAt,
    [property: JsonPropertyName("competencia_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("decisoes_recentes")] IReadOnlyList<TransferDecisionRecordDto> RecentDecisions,
    [property: JsonPropertyName("aviso_transparencia")] string TransparencyNotice,
    [property: JsonPropertyName("cobertura_recorte")] RegionalDataCoverageDto? Coverage = null);

// ============================================================================
// Intelligent Agent (Function Calling / Tool Use & Deterministic Engine)
// ============================================================================

public record MunicipalityLookupDto(
    [property: JsonPropertyName("municipio_id")] string MunicipalityId,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("regiao_saude_nome")] string HealthRegionName,
    [property: JsonPropertyName("macrorregiao_nome")] string MacroRegionName);

public record AgentSuggestedRegionDto(
    [property: JsonPropertyName("regiao_id")] string RegionId,
    [property: JsonPropertyName("nome")] string Name);

public record AgentStatusResponse(
    [property: JsonPropertyName("mode")] string Mode,
    [property: JsonPropertyName("llm_configured")] bool LlmConfigured);

public record AgentConversationContextDto(
    [property: JsonPropertyName("ultima_intencao")] string? LastIntent = null,
    [property: JsonPropertyName("ultima_regiao_id")] string? LastRegionId = null,
    [property: JsonPropertyName("ultima_origem_id")] string? LastOriginId = null,
    [property: JsonPropertyName("ultimo_destino_id")] string? LastDestinationId = null,
    [property: JsonPropertyName("ultimo_tipo_leito")] string? LastBedType = null,
    [property: JsonPropertyName("ultima_qtd_leitos")] int? LastBedCount = null,
    [property: JsonPropertyName("ultimo_mes_referencia")] string? LastReferenceMonth = null,
    [property: JsonPropertyName("ultimos_receptores_ids")] IReadOnlyList<string>? LastReceiverIds = null,
    [property: JsonPropertyName("ultimo_horizonte_dias")] int? LastForecastHorizonDays = null);

public record AgentSuggestedActionDto(
    [property: JsonPropertyName("origem_id")] string OriginId,
    [property: JsonPropertyName("origem_nome")] string OriginName,
    [property: JsonPropertyName("destino_id")] string DestinationId,
    [property: JsonPropertyName("destino_nome")] string DestinationName,
    [property: JsonPropertyName("tipo_leito")] string BedType,
    [property: JsonPropertyName("qtd_leitos")] int BedCount,
    [property: JsonPropertyName("mes_referencia")] string ReferenceMonth,
    [property: JsonPropertyName("regiao_id")] string? RegionId = null);

public record AgentToolTraceDto(
    [property: JsonPropertyName("tool")] string Tool,
    [property: JsonPropertyName("arguments_json")] string ArgumentsJson,
    [property: JsonPropertyName("summary")] string Summary);

public record AgentChatRequest(
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("regiao_id")] string? RegionId = null,
    [property: JsonPropertyName("mes_referencia")] string? ReferenceMonth = null,
    [property: JsonPropertyName("tipo_leito")] string? BedType = null,
    [property: JsonPropertyName("municipio_origem_id")] string? OriginMunicipalityId = null,
    [property: JsonPropertyName("contexto_conversa")] AgentConversationContextDto? ConversationContext = null);

public record AgentChatResponse(
    [property: JsonPropertyName("reply")] string Reply,
    [property: JsonPropertyName("mode")] string Mode,
    [property: JsonPropertyName("tools_executed")] IReadOnlyList<AgentToolTraceDto> ToolsExecuted,
    [property: JsonPropertyName("suggested_action")] AgentSuggestedActionDto? SuggestedAction,
    [property: JsonPropertyName("guardrail_applied")] bool GuardrailApplied,
    [property: JsonPropertyName("sugestoes_proximas")] IReadOnlyList<string>? FollowUpSuggestions = null,
    [property: JsonPropertyName("troca_ambiente_sugerida")] AgentSuggestedRegionDto? SuggestedRegionSwitch = null,
    [property: JsonPropertyName("contexto_conversa")] AgentConversationContextDto? ConversationContext = null);

// ============================================================================
// Granular Permissions, Users Management & Audit Trail
// ============================================================================

public record UserModuleGrantDto(
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("modulo_id")] long ModuleId,
    [property: JsonPropertyName("modulo_codigo")] string ModuleCode,
    [property: JsonPropertyName("modulo_nome")] string ModuleName,
    [property: JsonPropertyName("menu")] bool InMenu,
    [property: JsonPropertyName("ordem")] int DisplayOrder);

public record ModulePermissionInput(
    [property: JsonPropertyName("regiao_saude_id")] string HealthRegionId,
    [property: JsonPropertyName("modulo_id")] long ModuleId);

public record ModuleCatalogItemDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("descricao")] string Description,
    [property: JsonPropertyName("grupo")] string GroupName,
    [property: JsonPropertyName("ordem")] int DisplayOrder,
    [property: JsonPropertyName("menu")] bool InMenu);

public record FunctionCatalogItemDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("modulo_id")] long ModuleId,
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("descricao")] string Description,
    [property: JsonPropertyName("detalhe")] string Detail);

public record HealthRegionOptionDto(
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("macrorregiao")] string MacroRegionName);

public record PermissionsCatalogResponse(
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModuleCatalogItemDto> Modules,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<FunctionCatalogItemDto> Functions,
    [property: JsonPropertyName("regioes")] IReadOnlyList<HealthRegionOptionDto> Regions,
    [property: JsonPropertyName("regioes_administradas")] IReadOnlyList<string> ManagedRegionCodes);

public record UserPermissionsDto(
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModulePermissionInput> Modules,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<long> Functions);

public record CopyPermissionsRequest(
    [property: JsonPropertyName("origem_usuario_id")] long SourceUserId,
    [property: JsonPropertyName("destinos_usuario_ids")] IReadOnlyList<long> TargetUserIds,
    [property: JsonPropertyName("somar")] bool Merge = false);

public record BulkPermissionsRequest(
    [property: JsonPropertyName("usuario_ids")] IReadOnlyList<long> UserIds,
    [property: JsonPropertyName("modulos")] IReadOnlyList<long> ModuleIds,
    [property: JsonPropertyName("regioes")] IReadOnlyList<string> HealthRegionCodes,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<long> FunctionIds,
    [property: JsonPropertyName("liberar")] bool Grant);

public record UserRoleOptionDto(
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("rotulo")] string Label);

public record UserSummaryDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("login")] string Login,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("perfil")] string Role,
    [property: JsonPropertyName("regiao_padrao")] string DefaultRegionCode,
    [property: JsonPropertyName("ativo")] bool Active,
    [property: JsonPropertyName("ultimo_acesso")] DateTime? LastAccessAt,
    [property: JsonPropertyName("total_modulos")] int ModuleCount,
    [property: JsonPropertyName("total_funcoes")] int FunctionCount,
    [property: JsonPropertyName("criado_em")] DateTime CreatedAt);

public record UserDetailDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("login")] string Login,
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("perfil")] string Role,
    [property: JsonPropertyName("regiao_padrao")] string DefaultRegionCode,
    [property: JsonPropertyName("ativo")] bool Active,
    [property: JsonPropertyName("ultimo_acesso")] DateTime? LastAccessAt,
    [property: JsonPropertyName("criado_em")] DateTime CreatedAt,
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModulePermissionInput> Modules,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<long> Functions);

public record CreateUserRequest(
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("login")] string Login,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("perfil")] string Role,
    [property: JsonPropertyName("senha")] string Password,
    [property: JsonPropertyName("regiao_padrao")] string? DefaultRegionCode = null,
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModulePermissionInput>? Modules = null,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<long>? Functions = null);

public record UpdateUserRequest(
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("login")] string Login,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("perfil")] string Role,
    [property: JsonPropertyName("regiao_padrao")] string? DefaultRegionCode = null,
    [property: JsonPropertyName("senha")] string? Password = null,
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModulePermissionInput>? Modules = null,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<long>? Functions = null);

public record UpdateUserStatusRequest(
    [property: JsonPropertyName("ativo")] bool Active);

public record UsersSupportResponse(
    [property: JsonPropertyName("modulos")] IReadOnlyList<ModuleCatalogItemDto> Modules,
    [property: JsonPropertyName("funcoes")] IReadOnlyList<FunctionCatalogItemDto> Functions,
    [property: JsonPropertyName("regioes")] IReadOnlyList<HealthRegionOptionDto> Regions,
    [property: JsonPropertyName("perfis")] IReadOnlyList<UserRoleOptionDto> Roles);

public record AuditLogItemDto(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("entidade")] string Entity,
    [property: JsonPropertyName("registro_id")] long RecordId,
    [property: JsonPropertyName("acao")] string Action,
    [property: JsonPropertyName("usuario_id")] long? UserId,
    [property: JsonPropertyName("detalhes")] string? Details,
    [property: JsonPropertyName("criado_em")] DateTime CreatedAt);
