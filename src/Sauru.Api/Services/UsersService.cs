using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public class UsersService(
    AccessControlService accessControl,
    UsersRepository usersRepository,
    PermissionsRepository permissionsRepository)
{
    private const string DefaultHealthRegionCode = "42008";
    private const int MinPasswordLength = 6;

    private readonly AccessControlService _accessControl = accessControl;
    private readonly UsersRepository _usersRepository = usersRepository;
    private readonly PermissionsRepository _permissionsRepository = permissionsRepository;

    public static void EnsureNotSelfDeactivation(long editorUserId, long targetUserId, bool active)
    {
        if (editorUserId == targetUserId && !active)
            throw new BusinessRuleException("Você não pode inativar a própria conta.");
    }

    public static void EnsureNoSelfPrivilegeOrEmailChange(
        long editorUserId,
        long targetUserId,
        string currentEmail,
        string requestedEmail,
        UserPermissionsDto currentPermissions,
        UserPermissionsDto requestedPermissions)
    {
        if (editorUserId != targetUserId)
            return;

        var currentModules = PermissionsService.NormalizeModules(currentPermissions.Modules).ToHashSet();
        var requestedModules = PermissionsService.NormalizeModules(requestedPermissions.Modules).ToHashSet();
        var currentFunctions = currentPermissions.Functions.ToHashSet();
        var requestedFunctions = requestedPermissions.Functions.ToHashSet();

        if (!currentModules.SetEquals(requestedModules) || !currentFunctions.SetEquals(requestedFunctions))
            throw new BusinessRuleException("Você não pode alterar as próprias permissões. Peça a outro gestor.");

        if (!string.Equals((currentEmail ?? string.Empty).Trim(), (requestedEmail ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Você não pode alterar o próprio e-mail por aqui. Peça a outro gestor.");
    }

    public async Task<IReadOnlyList<UserSummaryDto>> ListAsync(
        long editorUserId,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);
        var managedRegions = await _accessControl.GetManagedRegionCodesAsync(editorUserId, ct);
        return await _usersRepository.ListVisibleAsync(managedRegions, editorUserId, ct);
    }

    public async Task<UsersSupportResponse> GetSupportAsync(
        long editorUserId,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        var modules = await _permissionsRepository.ListModulesAsync(ct);
        var functions = await _permissionsRepository.ListFunctionsAsync(ct);
        var regions = await _permissionsRepository.ListRegionsForUserModuleAsync(editorUserId, AppModules.Users, ct);
        var roles = UserRoles.All
            .Select(code => new UserRoleOptionDto(code, UserRoles.GetDisplayLabel(code)))
            .ToList();

        return new UsersSupportResponse(modules, functions, regions, roles);
    }

    public async Task<UserDetailDto> GetByIdAsync(
        long editorUserId,
        long targetUserId,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        var target = await _usersRepository.FindDetailByIdAsync(targetUserId, ct)
            ?? throw new NotFoundException("Usuário não encontrado.");
        await _accessControl.EnsureCanViewUserAsync(editorUserId, target, ct);

        return target;
    }

    public async Task<UserDetailDto> CreateAsync(
        long editorUserId,
        CreateUserRequest request,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        if (request is null)
            throw new BusinessRuleException("Os dados do usuário são obrigatórios.");

        var (name, login, email, role) = ValidateCommonFields(request.Name, request.Login, request.Email, request.Role);

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinPasswordLength)
            throw new BusinessRuleException($"A senha inicial deve ter pelo menos {MinPasswordLength} caracteres.");

        var defaultRegionCode = string.IsNullOrWhiteSpace(request.DefaultRegionCode)
            ? DefaultHealthRegionCode
            : request.DefaultRegionCode.Trim();

        if (!await _permissionsRepository.RegionExistsAsync(defaultRegionCode, ct))
            throw new BusinessRuleException($"Região de Saúde padrão '{defaultRegionCode}' inválida.");

        var managedRegions = (await _accessControl.GetManagedRegionCodesAsync(editorUserId, ct))
            .ToHashSet(StringComparer.Ordinal);
        if (!managedRegions.Contains(defaultRegionCode))
            throw new AccessDeniedException("Você só pode definir uma Região de Saúde padrão que você administra.");

        var modules = PermissionsService.NormalizeModules(request.Modules ?? []);
        var functions = (request.Functions ?? []).Distinct().OrderBy(f => f).ToList();
        PermissionsService.ValidateCatalogIds(modules.Select(m => m.ModuleId), functions);
        AccessControlService.EnsureCanGrantPermissions(managedRegions, modules);

        var conflict = await _usersRepository.FindConflictFieldAsync(null, login, email, ct);
        if (conflict is not null)
            throw new BusinessRuleException($"Já existe um usuário cadastrado com esse {conflict}.");

        var passwordHash = PasswordHasher.Hash(request.Password);
        return await _usersRepository.CreateAsync(
            login,
            email,
            name,
            role,
            passwordHash,
            defaultRegionCode,
            new UserPermissionsDto(modules, functions),
            editorUserId,
            ct);
    }

    public async Task UpdateAsync(
        long editorUserId,
        long targetUserId,
        UpdateUserRequest request,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        if (request is null)
            throw new BusinessRuleException("Os dados do usuário são obrigatórios.");

        var target = await _usersRepository.FindDetailByIdAsync(targetUserId, ct)
            ?? throw new NotFoundException("Usuário não encontrado.");
        await _accessControl.EnsureCanManageUserAsync(editorUserId, target, ct);

        var (name, login, email, role) = ValidateCommonFields(request.Name, request.Login, request.Email, request.Role);

        if (!string.IsNullOrEmpty(request.Password) && request.Password.Length < MinPasswordLength)
            throw new BusinessRuleException($"A nova senha deve ter pelo menos {MinPasswordLength} caracteres.");

        var defaultRegionCode = string.IsNullOrWhiteSpace(request.DefaultRegionCode)
            ? target.DefaultRegionCode
            : request.DefaultRegionCode.Trim();

        if (!await _permissionsRepository.RegionExistsAsync(defaultRegionCode, ct))
            throw new BusinessRuleException($"Região de Saúde padrão '{defaultRegionCode}' inválida.");

        var currentPermissions = new UserPermissionsDto(target.Modules, target.Functions);
        var requestedModules = request.Modules is null
            ? target.Modules
            : PermissionsService.NormalizeModules(request.Modules);
        var requestedFunctions = request.Functions is null
            ? target.Functions
            : request.Functions.Distinct().OrderBy(f => f).ToList();
        var requestedPermissions = new UserPermissionsDto(requestedModules, requestedFunctions);

        EnsureNoSelfPrivilegeOrEmailChange(
            editorUserId,
            targetUserId,
            target.Email,
            email,
            currentPermissions,
            requestedPermissions);

        if (editorUserId == targetUserId && !string.Equals(target.Role, role, StringComparison.Ordinal))
            throw new BusinessRuleException("Você não pode alterar o próprio perfil. Peça a outro gestor.");

        if (editorUserId != targetUserId)
        {
            PermissionsService.ValidateCatalogIds(requestedModules.Select(m => m.ModuleId), requestedFunctions);
            var managedRegions = (await _accessControl.GetManagedRegionCodesAsync(editorUserId, ct))
                .ToHashSet(StringComparer.Ordinal);
            if (!managedRegions.Contains(defaultRegionCode))
                throw new AccessDeniedException("Você só pode definir uma Região de Saúde padrão que você administra.");
            AccessControlService.EnsureCanGrantPermissions(managedRegions, requestedModules);
        }

        var conflict = await _usersRepository.FindConflictFieldAsync(targetUserId, login, email, ct);
        if (conflict is not null)
            throw new BusinessRuleException($"Já existe um usuário cadastrado com esse {conflict}.");

        var newPasswordHash = string.IsNullOrWhiteSpace(request.Password)
            ? null
            : PasswordHasher.Hash(request.Password);

        var rotateSession = !string.Equals(target.Email, email, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.Role, role, StringComparison.Ordinal)
            || newPasswordHash is not null;

        await _usersRepository.UpdateAsync(
            targetUserId,
            login,
            email,
            name,
            role,
            defaultRegionCode,
            newPasswordHash,
            requestedPermissions,
            rotateSession,
            editorUserId,
            ct);
    }

    public async Task UpdateStatusAsync(
        long editorUserId,
        long targetUserId,
        UpdateUserStatusRequest request,
        CancellationToken ct = default)
    {
        await _accessControl.EnsureCanManageUsersAsync(editorUserId, ct);

        if (request is null)
            throw new BusinessRuleException("Informe a situação do usuário.");

        EnsureNotSelfDeactivation(editorUserId, targetUserId, request.Active);

        var target = await _usersRepository.FindDetailByIdAsync(targetUserId, ct)
            ?? throw new NotFoundException("Usuário não encontrado.");
        await _accessControl.EnsureCanManageUserAsync(editorUserId, target, ct);

        await _usersRepository.UpdateStatusAsync(targetUserId, request.Active, editorUserId, ct);
    }

    private static (string Name, string Login, string Email, string Role) ValidateCommonFields(
        string? rawName,
        string? rawLogin,
        string? rawEmail,
        string? rawRole)
    {
        var name = (rawName ?? string.Empty).Trim();
        var login = (rawLogin ?? string.Empty).Trim();
        var email = (rawEmail ?? string.Empty).Trim();
        var role = (rawRole ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("O nome do usuário é obrigatório.");
        if (name.Length > 150)
            throw new BusinessRuleException("O nome do usuário não pode ultrapassar 150 caracteres.");

        if (string.IsNullOrWhiteSpace(login) || login.Any(char.IsWhiteSpace))
            throw new BusinessRuleException("Informe um login válido sem espaços.");
        if (login.Length > 100)
            throw new BusinessRuleException("O login não pode ultrapassar 100 caracteres.");

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || email.Length > 200)
            throw new BusinessRuleException("Informe um endereço de e-mail válido.");

        if (!UserRoles.IsValid(role))
            throw new BusinessRuleException("Perfil inválido. Informe 'RegionalManager' ou 'StandardUser'.");

        return (name, login, email, role);
    }
}
