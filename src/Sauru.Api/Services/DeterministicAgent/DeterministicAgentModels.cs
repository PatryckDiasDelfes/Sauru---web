using Sauru.Api.Contracts;

namespace Sauru.Api.Services.DeterministicAgent;

public enum AgentIntent
{
    Greeting,
    HelpCapabilities,
    FarewellThanks,
    ExplainRuleOrConcept,
    RegionalOverviewAndAlerts,
    MunicipalityStatusDetail,
    Forecast7Days,
    FindReceivers,
    SimulateSpecificTransfer,
    RecommendTransfer,
    CapacityLimitQuery,
    CompareMunicipalitiesOrBedTypes,
    MacroRegionPanorama,
    OutOfScopeOrAmbiguous
}

public enum BedCountModifier
{
    None,
    MinimumToExitCritical,
    MaximumSafe,
    IncreaseDelta,
    DecreaseDelta
}

public enum RankingMetric
{
    None,
    OccupancyRate,
    TotalCapacity,
    AvailableBeds,
    Admissions,
    Population
}

public enum RankingOrder
{
    None,
    Highest,
    Lowest
}

public enum ExplainTopic
{
    General,
    CriticalThreshold85,
    StatusBandsRn04,
    ForecastMethodRn05,
    ReceiversRuleRn07,
    GuardrailRn08,
    DecisionRn09,
    DataSourcesRn10,
    PermissionsRn11
}

public sealed record NormalizedInput(
    string Raw,
    string Normalized,
    string Expanded,
    IReadOnlyList<string> Tokens,
    IReadOnlyList<string> ContentTokens,
    bool StartsWithGreeting);

public sealed record MunicipalityMatch(
    MunicipalityLookupDto Municipality,
    int TokenStart,
    int TokenEnd,
    int EditDistance,
    string? RoleHint);

public sealed record ExtractedEntities(
    MunicipalityLookupDto? OriginMunicipality,
    MunicipalityLookupDto? DestinationMunicipality,
    IReadOnlyList<MunicipalityLookupDto> MentionedMunicipalities,
    string? RequestedRegionId,
    string? RequestedRegionName,
    string? RequestedMacroHub,
    string? RequestedBedType,
    bool CompareBothBedTypes,
    int? RequestedBedCount,
    int? BedCountDelta,
    BedCountModifier BedCountModifier,
    string? RequestedReferenceMonth,
    int? ForecastHorizonDays,
    RankingMetric RankingMetric,
    RankingOrder RankingOrder,
    bool WantsNextReceiver,
    bool IsFollowUpSignal,
    bool MentionsTransferVerb,
    bool MentionsExplicitTransferAction,
    ExplainTopic ExplainTopic);

public sealed record ClassifiedIntent(
    AgentIntent Primary,
    AgentIntent? Secondary,
    double Confidence,
    bool UsedPreviousContext);
