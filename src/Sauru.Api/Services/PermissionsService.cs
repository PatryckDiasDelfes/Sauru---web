using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public sealed record PermissionDiff(int GrantedCount, int RevokedCount, string Summary);

public class PermissionsService(
    AccessControlService accessControl,
    PermissionsRepository permissionsRepository,
    UsersRepository usersRepository)
{
    private readonly AccessControlService _accessControl = accessControl;
    private readonly PermissionsRepository _permissionsRepository = permissionsRepository;
    private readonly UsersRepository _usersRepository = usersRepository;

    public static void EnsureNotSelfPermissionEdit(long editorUserId, long targetUserId)
    {
        if (editorUserId == targetUserId)
            throw new BusinessRuleException("Você não pode alterar as próprias permissões. Peça a outro gestor.");
    }

    public static PermissionDiff ComputeDiff(
        string targetUserName,
        UserPermissionsDto current,
        UserPermissionsDto updated)
    {
        var currentModules = NormalizeModules(current.Modules).ToHashSet();
        var updatedModules = NormalizeModules(updated.Modules).ToHashSet();
        var currentFunctions = current.Functions.ToHashSet();
        var updatedFunctions = updated.Functions.ToHashSet();

        var granted = updatedModules.Except(currentModules).Count()
            + updatedFunctions.Except(currentFunctions).Count();
        var revoked = currentModules.Except(updatedModules).Count()
            + currentFunctions.Except(updatedFunctions).Count();

        var grantedLabel = granted == 1 ? "acesso liberado" : "acessos liberados";
        var revokedLabel = revoked == 1 ? "retirado" : "retirados";
        var summary = $"{targetUserName}: {granted} {grantedLabel}, {revoked} {revokedLabel}";

        return new PermissionDiff(granted, revoked, summary);
    }

    public static UserPermissionsDto ComputeCopyResult(
        UserPermissionsDto currentTarget,
        UserPermissionsDto source,
        bool merge)
    {
        var sourceModules = NormalizeModules(source.Modules);
        var sourceFunctions = source.Functions.Distinct().OrderBy(f => f).ToList();

        if (!merge)
            return new UserPermissionsDto(sourceModules, sourceFunctions);

        var mergedModules = NormalizeModules(currentTarget.Modules.Concat(sourceModules));
        var mergedFunctions = currentTarget.Functions
            .Concat(sourceFunctions)
            .Distinct()
            .OrderBy(f => f)
            .ToList();

        return new UserPermissionsDto(mergedModules, mergedFunctions);
    }

    public static UserPermissionsDto ComputeBulkResult(
        UserPermissionsDto currentTarget,
        IReadOnlyCollection<long> moduleIds,
        IReadOnlyCollection<string> healthRegionCodes,
        IReadOnlyCollection<long> functionIds,
        bool grant)
    {
        var regions = healthRegionCodes
            .Select(r => (r ?? string.Empty).Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var pairs = moduleIds
            .Distinct()
            .SelectMany(moduleId => regions.Select(region => new ModulePermissionInput(region, moduleId)))
            .ToHashSet();

        var targetFunctions = functionIds.Distinct().ToHashSet();
        var currentModules = NormalizeModules(currentTarget.Modules);
        var currentFunctions = currentTarget.Functions.Distinct();

        if (grant)
        {
            var modules = NormalizeModules(currentModules.Concat(pairs));
            var functions = currentFunctions.Concat(targetFunctions).Distinct().OrderBy(f => f).ToList();
            return new UserPermissionsDto(modules, functions);
        }
        else
        {
            var modules = currentModules.Where(m => !pairs.Contains(m)).ToList();
            var functions = currentFunctions.Where(f => !targetFunctions.Contains(f)).OrderBy(f => f).ToList();
            return new UserPermissionsDto(modules, functions);
        }
    }

    public async Task<PermissionsCatalogResponse> GetCatalogAsync(
        long editorUserId,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        var modules = await _permissionsRepository.ListModulesAsync(ct);
        var functions = await _permissionsRepository.ListFunctionsAsync(ct);
        var regions = await _permissionsRepository.ListRegionsForUserModuleAsync(editorUserId, AppModules.Users, ct);
        var managedCodes = regions.Select(r => r.Code).ToList();

        return new PermissionsCatalogResponse(modules, functions, regions, managedCodes);
    }

    public async Task<UserPermissionsDto> GetUserPermissionsAsync(
        long editorUserId,
        long targetUserId,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        var target = await _usersRepository.FindDetailByIdAsync(targetUserId, ct)
            ?? throw new NotFoundException("Usuário não encontrado.");

        await _accessControl.EnsureCanViewUserAsync(editorUserId, target, ct);
        return await _permissionsRepository.GetUserPermissionsAsync(targetUserId, ct);
    }

    public async Task SaveUserPermissionsAsync(
        long editorUserId,
        long targetUserId,
        UserPermissionsDto permissions,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);
        await _accessControl.EnsureHasFunctionAsync(editorUserId, AppFunctions.ManagePermissions, ct);

        if (permissions is null)
            throw new BusinessRuleException("Informe as permissões do usuário.");

        await ApplyPermissionsAsync(editorUserId, targetUserId, _ => permissions, ct);
    }

    public async Task CopyPermissionsAsync(
        long editorUserId,
        CopyPermissionsRequest request,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);
        await _accessControl.EnsureHasFunctionAsync(editorUserId, AppFunctions.ManagePermissions, ct);

        if (request is null || request.SourceUserId <= 0)
            throw new BusinessRuleException("Escolha o usuário de origem para copiar as permissões.");

        if (request.TargetUserIds is null || request.TargetUserIds.Count == 0)
            throw new BusinessRuleException("Escolha ao menos um usuário de destino.");

        if (request.TargetUserIds.Contains(request.SourceUserId))
            throw new BusinessRuleException("O usuário de origem não pode estar entre os destinos.");

        var sourceUser = await _usersRepository.FindDetailByIdAsync(request.SourceUserId, ct)
            ?? throw new NotFoundException("Usuário de origem não encontrado.");
        await _accessControl.EnsureCanViewUserAsync(editorUserId, sourceUser, ct);

        var sourcePermissions = await _permissionsRepository.GetUserPermissionsAsync(request.SourceUserId, ct);
        foreach (var targetUserId in request.TargetUserIds.Distinct())
        {
            await ApplyPermissionsAsync(
                editorUserId,
                targetUserId,
                current => ComputeCopyResult(current, sourcePermissions, request.Merge),
                ct);
        }
    }

    public async Task ApplyBulkPermissionsAsync(
        long editorUserId,
        BulkPermissionsRequest request,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);
        await _accessControl.EnsureHasFunctionAsync(editorUserId, AppFunctions.ManagePermissions, ct);

        if (request is null || request.UserIds is null || request.UserIds.Count == 0)
            throw new BusinessRuleException("Escolha ao menos um usuário.");

        var moduleIds = request.ModuleIds ?? [];
        var regionCodes = request.HealthRegionCodes ?? [];
        var functionIds = request.FunctionIds ?? [];

        if (functionIds.Count == 0 && (moduleIds.Count == 0 || regionCodes.Count == 0))
            throw new BusinessRuleException("Escolha módulos e Regiões de Saúde, ou funções operacionais.");

        ValidateCatalogIds(moduleIds, functionIds);

        foreach (var targetUserId in request.UserIds.Distinct())
        {
            await ApplyPermissionsAsync(
                editorUserId,
                targetUserId,
                current => ComputeBulkResult(current, moduleIds, regionCodes, functionIds, request.Grant),
                ct);
        }
    }

    private async Task ApplyPermissionsAsync(
        long editorUserId,
        long targetUserId,
        Func<UserPermissionsDto, UserPermissionsDto> transform,
        CancellationToken ct)
    {
        EnsureNotSelfPermissionEdit(editorUserId, targetUserId);

        var target = await _usersRepository.FindDetailByIdAsync(targetUserId, ct)
            ?? throw new NotFoundException("Usuário não encontrado.");
        await _accessControl.EnsureCanManageUserAsync(editorUserId, target, ct);

        var current = await _permissionsRepository.GetUserPermissionsAsync(targetUserId, ct);
        var rawUpdated = transform(current);
        var updated = new UserPermissionsDto(
            NormalizeModules(rawUpdated.Modules ?? []),
            (rawUpdated.Functions ?? []).Distinct().OrderBy(f => f).ToList());

        ValidateCatalogIds(updated.Modules.Select(m => m.ModuleId), updated.Functions);
        await _accessControl.EnsureCanGrantAsync(editorUserId, updated.Modules, ct);

        var diff = ComputeDiff(target.Name, current, updated);
        if (diff.GrantedCount == 0 && diff.RevokedCount == 0)
            return;

        await _permissionsRepository.SaveUserPermissionsAsync(
            targetUserId,
            updated,
            diff.Summary,
            editorUserId,
            ct);
    }

    internal static IReadOnlyList<ModulePermissionInput> NormalizeModules(IEnumerable<ModulePermissionInput> modules) =>
        modules
            .Where(m => !string.IsNullOrWhiteSpace(m.HealthRegionId))
            .Select(m => new ModulePermissionInput(m.HealthRegionId.Trim(), m.ModuleId))
            .Distinct()
            .OrderBy(m => m.HealthRegionId, StringComparer.Ordinal)
            .ThenBy(m => m.ModuleId)
            .ToList();

    internal static void ValidateCatalogIds(IEnumerable<long> moduleIds, IEnumerable<long> functionIds)
    {
        foreach (var moduleId in moduleIds)
        {
            if (!AppModules.IsValidId(moduleId))
                throw new BusinessRuleException($"Módulo inválido no catálogo: {moduleId}.");
        }

        foreach (var functionId in functionIds)
        {
            if (!AppFunctions.IsValidId(functionId))
                throw new BusinessRuleException($"Função operacional inválida no catálogo: {functionId}.");
        }
    }
}
