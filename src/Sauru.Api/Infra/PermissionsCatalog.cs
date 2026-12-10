namespace Sauru.Api.Infra;

public sealed record AppModuleDefinition(
    long Id,
    string Code,
    string Name,
    string GroupName,
    int DisplayOrder,
    bool InMenu);

public sealed record AppFunctionDefinition(
    long Id,
    long ModuleId,
    string Code,
    string Description,
    string Detail);

public static class UserRoles
{
    public const string RegionalManager = "RegionalManager";
    public const string StandardUser = "StandardUser";

    public static readonly IReadOnlyList<string> All =
    [
        RegionalManager,
        StandardUser
    ];

    public static bool IsValid(string? role) =>
        !string.IsNullOrWhiteSpace(role)
        && All.Contains(role.Trim(), StringComparer.Ordinal);

    public static string GetDisplayLabel(string? role) => role?.Trim() switch
    {
        RegionalManager => "Gestor Regional",
        StandardUser => "Usuário Comum",
        _ => role?.Trim() ?? string.Empty
    };
}

public static class AppModules
{
    public const long Overview = 1;
    public const long Map = 2;
    public const long Forecasts = 3;
    public const long Cities = 4;
    public const long Planning = 5;
    public const long Data = 6;
    public const long Users = 10;

    public static readonly IReadOnlyList<AppModuleDefinition> All =
    [
        new(Overview, "overview", "Visão geral", "Monitoramento", 1, true),
        new(Map, "map", "Mapa de saúde", "Monitoramento", 2, true),
        new(Forecasts, "forecasts", "Previsões", "Análise", 3, true),
        new(Cities, "cities", "Municípios", "Análise", 4, true),
        new(Planning, "planning", "Planejamento", "Operação", 5, true),
        new(Data, "data", "Dados e indicadores", "Governança", 6, true),
        new(Users, "users", "Usuários e permissões", "Administração", 10, false)
    ];

    private static readonly IReadOnlyDictionary<long, AppModuleDefinition> ById =
        All.ToDictionary(m => m.Id);

    private static readonly IReadOnlyDictionary<string, AppModuleDefinition> ByCode =
        All.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<long> AllIds { get; } = All.Select(m => m.Id).ToArray();

    public static bool IsValidId(long id) => ById.ContainsKey(id);

    public static bool TryGetCode(long id, out string code)
    {
        if (ById.TryGetValue(id, out var definition))
        {
            code = definition.Code;
            return true;
        }

        code = string.Empty;
        return false;
    }

    public static bool TryGetId(string? code, out long id)
    {
        if (!string.IsNullOrWhiteSpace(code) && ByCode.TryGetValue(code.Trim(), out var definition))
        {
            id = definition.Id;
            return true;
        }

        id = 0;
        return false;
    }

    public static string GetCode(long id) =>
        TryGetCode(id, out var code)
            ? code
            : throw new ArgumentOutOfRangeException(nameof(id), id, "Módulo desconhecido no catálogo.");

    public static long GetId(string code) =>
        TryGetId(code, out var id)
            ? id
            : throw new ArgumentException($"Código de módulo desconhecido: '{code}'.", nameof(code));
}

public static class AppFunctions
{
    public const long RunSimulation = 1;
    public const long ApproveTransfer = 2;
    public const long RejectTransfer = 3;
    public const long ViewDecisionHistory = 4;
    public const long UseAssistantAgent = 5;
    public const long ResetDemo = 6;
    public const long ManagePermissions = 7;

    public static readonly IReadOnlyList<AppFunctionDefinition> All =
    [
        new(RunSimulation, AppModules.Planning, "simulation.run",
            "Simular transferência (\"E se?\")",
            "Permite simular remanejamentos preventivos sem alterar a ocupação oficial."),
        new(ApproveTransfer, AppModules.Planning, "transfer.approve",
            "Aprovar transferência preventiva",
            "Registra aprovação de transferência e atualiza a ocupação conforme RN-09."),
        new(RejectTransfer, AppModules.Planning, "transfer.reject",
            "Recusar sugestão de transferência",
            "Registra recusa de sugestão de remanejamento no histórico conforme RN-09."),
        new(ViewDecisionHistory, AppModules.Data, "transfer.history",
            "Consultar histórico de decisões",
            "Permite visualizar o histórico de aprovações e recusas de transferência."),
        new(UseAssistantAgent, AppModules.Overview, "agent.chat",
            "Consultar Assistente IA",
            "Libera o uso do painel de Assistente IA para análise e recomendação."),
        new(ResetDemo, AppModules.Planning, "demo.reset",
            "Resetar cenário da demonstração",
            "Limpa decisões operacionais registradas e restaura o cenário base."),
        new(ManagePermissions, AppModules.Users, "permissions.manage",
            "Gerenciar permissões (editar/copiar/massa)",
            "Permite editar, copiar e aplicar permissões em massa para usuários.")
    ];

    private static readonly IReadOnlyDictionary<long, AppFunctionDefinition> ById =
        All.ToDictionary(f => f.Id);

    private static readonly IReadOnlyDictionary<string, AppFunctionDefinition> ByCode =
        All.ToDictionary(f => f.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<long> AllIds { get; } = All.Select(f => f.Id).ToArray();

    public static bool IsValidId(long id) => ById.ContainsKey(id);

    public static bool TryGetCode(long id, out string code)
    {
        if (ById.TryGetValue(id, out var definition))
        {
            code = definition.Code;
            return true;
        }

        code = string.Empty;
        return false;
    }

    public static bool TryGetId(string? code, out long id)
    {
        if (!string.IsNullOrWhiteSpace(code) && ByCode.TryGetValue(code.Trim(), out var definition))
        {
            id = definition.Id;
            return true;
        }

        id = 0;
        return false;
    }

    public static string GetCode(long id) =>
        TryGetCode(id, out var code)
            ? code
            : throw new ArgumentOutOfRangeException(nameof(id), id, "Função desconhecida no catálogo.");

    public static long GetId(string code) =>
        TryGetId(code, out var id)
            ? id
            : throw new ArgumentException($"Código de função desconhecido: '{code}'.", nameof(code));

    public static long GetModuleId(long id) =>
        ById.TryGetValue(id, out var definition)
            ? definition.ModuleId
            : throw new ArgumentOutOfRangeException(nameof(id), id, "Função desconhecida no catálogo.");
}
