using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public class AccessControlService(PermissionsRepository permissionsRepository)
{
    private readonly PermissionsRepository _permissionsRepository = permissionsRepository;

    public static void EnsureCanGrantPermissions(
        IReadOnlyCollection<string> managedRegionCodes,
        IEnumerable<ModulePermissionInput> requestedModules)
    {
        var managed = managedRegionCodes
            .Select(code => (code ?? string.Empty).Trim())
            .ToHashSet(StringComparer.Ordinal);

        if (requestedModules.Any(m => !managed.Contains((m.HealthRegionId ?? string.Empty).Trim())))
            throw new AccessDeniedException("Você só pode conceder acessos nas Regiões de Saúde em que administra usuários.");
    }

    public Task EnsureCanManageUsersAsync(long editorUserId, CancellationToken ct = default) =>
        EnsureHasModuleInAnyRegionAsync(editorUserId, AppModules.Users, ct);

    public async Task EnsureHasModuleInAnyRegionAsync(
        long userId,
        long moduleId,
        CancellationToken ct = default)
    {
        if (!await _permissionsRepository.HasModuleInAnyRegionAsync(userId, moduleId, ct))
            throw new AccessDeniedException(BuildModuleDeniedMessage(moduleId));
    }

    public async Task EnsureHasModuleInRegionAsync(
        long userId,
        string healthRegionCode,
        long moduleId,
        CancellationToken ct = default)
    {
        var normalized = (healthRegionCode ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized)
            || !await _permissionsRepository.HasModuleInRegionAsync(userId, normalized, moduleId, ct))
        {
            throw new AccessDeniedException("Você não tem permissão para acessar este módulo nesta Região de Saúde.");
        }
    }

    public async Task EnsureHasAnyModuleInRegionAsync(
        long userId,
        string healthRegionCode,
        IReadOnlyCollection<long> moduleIds,
        CancellationToken ct = default)
    {
        var normalized = (healthRegionCode ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized)
            || !await _permissionsRepository.HasAnyModuleInRegionAsync(userId, normalized, moduleIds, ct))
        {
            throw new AccessDeniedException("Você não tem permissão para acessar os dados desta Região de Saúde.");
        }
    }

    public async Task EnsureHasRegionAccessAsync(
        long userId,
        string healthRegionCode,
        CancellationToken ct = default)
    {
        var normalized = (healthRegionCode ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized)
            || !await _permissionsRepository.HasAnyRegionAccessAsync(userId, normalized, ct))
        {
            throw new AccessDeniedException("Você não tem permissão para acessar esta Região de Saúde.");
        }
    }

    public async Task EnsureHasRegionAccessForMunicipalityAsync(
        long userId,
        string ibge6,
        CancellationToken ct = default)
    {
        var regionCode = await _permissionsRepository.FindMunicipalityRegionCodeAsync(ibge6, ct);
        if (regionCode is not null)
            await EnsureHasRegionAccessAsync(userId, regionCode, ct);
    }

    public async Task EnsureHasModuleForMunicipalityAsync(
        long userId,
        string ibge6,
        long moduleId,
        CancellationToken ct = default)
    {
        await EnsureHasModuleInAnyRegionAsync(userId, moduleId, ct);

        var regionCode = await _permissionsRepository.FindMunicipalityRegionCodeAsync(ibge6, ct);
        if (regionCode is not null)
            await EnsureHasModuleInRegionAsync(userId, regionCode, moduleId, ct);
    }

    public async Task EnsureHasAnyModuleForMunicipalityAsync(
        long userId,
        string ibge6,
        IReadOnlyCollection<long> moduleIds,
        CancellationToken ct = default)
    {
        if (!await _permissionsRepository.HasAnyModuleInAnyRegionAsync(userId, moduleIds, ct))
            throw new AccessDeniedException("Você não tem permissão para acessar este módulo.");

        var regionCode = await _permissionsRepository.FindMunicipalityRegionCodeAsync(ibge6, ct);
        if (regionCode is not null)
            await EnsureHasAnyModuleInRegionAsync(userId, regionCode, moduleIds, ct);
    }

    public async Task EnsureHasFunctionAsync(
        long userId,
        long functionId,
        CancellationToken ct = default)
    {
        if (!await _permissionsRepository.HasFunctionAsync(userId, functionId, ct))
            throw new AccessDeniedException("Você não tem permissão para executar esta operação.");
    }

    public async Task EnsureHasAnyFunctionAsync(
        long userId,
        IReadOnlyCollection<long> functionIds,
        CancellationToken ct = default)
    {
        if (!await _permissionsRepository.HasAnyFunctionAsync(userId, functionIds, ct))
            throw new AccessDeniedException("Você não tem permissão para executar esta operação.");
    }

    public Task<bool> HasFunctionAsync(
        long userId,
        long functionId,
        CancellationToken ct = default) =>
        _permissionsRepository.HasFunctionAsync(userId, functionId, ct);

    public Task<IReadOnlyList<string>> GetAccessibleRegionCodesAsync(
        long userId,
        CancellationToken ct = default) =>
        _permissionsRepository.ListAccessibleRegionCodesAsync(userId, ct);

    public Task<IReadOnlyList<string>> GetAllowedRegionsAsync(
        long userId,
        long? moduleId = null,
        CancellationToken ct = default) =>
        moduleId.HasValue
            ? _permissionsRepository.ListRegionCodesForUserModuleAsync(userId, moduleId.Value, ct)
            : _permissionsRepository.ListAccessibleRegionCodesAsync(userId, ct);

    public Task<IReadOnlyList<string>> GetManagedRegionCodesAsync(
        long userId,
        CancellationToken ct = default) =>
        _permissionsRepository.ListRegionCodesForUserModuleAsync(userId, AppModules.Users, ct);

    public async Task EnsureCanGrantAsync(
        long editorUserId,
        IEnumerable<ModulePermissionInput> requestedModules,
        CancellationToken ct = default)
    {
        var managedRegions = await GetManagedRegionCodesAsync(editorUserId, ct);
        EnsureCanGrantPermissions(managedRegions, requestedModules);
    }

    public async Task EnsureCanViewUserAsync(
        long editorUserId,
        UserDetailDto targetUser,
        CancellationToken ct = default)
    {
        if (targetUser.Id == editorUserId)
            return;

        var managed = (await GetManagedRegionCodesAsync(editorUserId, ct)).ToHashSet(StringComparer.Ordinal);
        var visible = targetUser.Modules.Count > 0
            ? targetUser.Modules.Any(m => managed.Contains(m.HealthRegionId))
            : managed.Contains(targetUser.DefaultRegionCode);

        if (!visible)
            throw new AccessDeniedException("Este usuário pertence a Regiões de Saúde que você não administra.");
    }

    public async Task EnsureCanManageUserAsync(
        long editorUserId,
        UserDetailDto targetUser,
        CancellationToken ct = default)
    {
        if (targetUser.Id == editorUserId)
            return;

        var managed = (await GetManagedRegionCodesAsync(editorUserId, ct)).ToHashSet(StringComparer.Ordinal);
        if (targetUser.Modules.Count == 0)
        {
            if (!managed.Contains(targetUser.DefaultRegionCode))
                throw new AccessDeniedException("Este usuário pertence a uma Região de Saúde que você não administra.");
            return;
        }

        if (targetUser.Modules.Any(m => !managed.Contains(m.HealthRegionId)))
            throw new AccessDeniedException("Este usuário possui acessos em Regiões de Saúde que você não administra.");
    }

    private static string BuildModuleDeniedMessage(long moduleId) =>
        moduleId == AppModules.Users
            ? "Você não tem acesso ao cadastro de usuários e permissões."
            : "Você não tem permissão para acessar este módulo.";
}
