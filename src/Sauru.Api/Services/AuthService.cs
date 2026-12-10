using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public class AuthService(
    AuthRepository repository,
    PermissionsRepository permissionsRepository,
    TokenService tokenService,
    SessionCache sessionCache)
{
    private readonly AuthRepository _repository = repository;
    private readonly PermissionsRepository _permissionsRepository = permissionsRepository;
    private readonly TokenService _tokenService = tokenService;
    private readonly SessionCache _sessionCache = sessionCache;

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var identifier = request.Login?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(request.Password))
            throw new UnauthorizedException("Login ou senha inválidos.");

        var user = await _repository.FindByLoginOrEmailAsync(identifier, ct);
        if (user is null || !user.Active || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Login ou senha inválidos.");

        if (PasswordHasher.NeedsUpgrade(user.PasswordHash))
        {
            var upgradedHash = PasswordHasher.Hash(request.Password);
            await _repository.UpdatePasswordHashAsync(user.Id, upgradedHash, ct);
        }

        await _repository.RecordLastAccessAsync(user.Id, ct);
        _sessionCache.Set(user.Id, new SessionEntry(user.Id, user.SessionStamp, true));

        var permissions = await _permissionsRepository.GetUserModuleGrantsAsync(user.Id, ct);
        var functions = await _permissionsRepository.GetUserFunctionIdsAsync(user.Id, ct);

        var profile = new ManagerProfileDto(
            user.Id,
            user.Login,
            user.Name,
            user.Email,
            user.Role,
            user.DefaultRegionCode,
            permissions,
            functions);
        var tokenResult = _tokenService.Generate(profile, user.SessionStamp);

        return new LoginResponse(
            Token: tokenResult.Token,
            ExpiresAt: tokenResult.ExpiresAt,
            Name: user.Name,
            Email: user.Email,
            Role: user.Role,
            DefaultRegionCode: user.DefaultRegionCode,
            Permissions: permissions,
            Functions: functions);
    }

    public async Task LogoutAsync(long userId, CancellationToken ct = default)
    {
        await _repository.RotateSessionStampAsync(userId, ct);
        _sessionCache.Invalidate(userId);
    }

    public async Task<ManagerProfileDto> GetProfileAsync(long userId, CancellationToken ct = default)
    {
        var user = await _repository.FindByIdAsync(userId, ct)
            ?? throw new UnauthorizedException("Sessão encerrada ou usuário inativo.");

        var permissions = await _permissionsRepository.GetUserModuleGrantsAsync(user.Id, ct);
        var functions = await _permissionsRepository.GetUserFunctionIdsAsync(user.Id, ct);

        return new ManagerProfileDto(
            user.Id,
            user.Login,
            user.Name,
            user.Email,
            user.Role,
            user.DefaultRegionCode,
            permissions,
            functions);
    }

    public Task<bool> ValidateSessionAsync(long userId, string stamp, CancellationToken ct = default) =>
        _repository.ValidateSessionAsync(userId, stamp, ct);

    public async Task EnsureDefaultManagerAsync(IConfiguration configuration, CancellationToken ct = default)
    {
        var login = FirstNonEmpty(configuration["Manager:Login"], configuration["MANAGER_LOGIN"]) ?? "gestor.regional";
        var email = FirstNonEmpty(configuration["Manager:Email"], configuration["MANAGER_EMAIL"]) ?? "gestor@saude.sc.gov.br";
        var name = FirstNonEmpty(configuration["Manager:Name"], configuration["MANAGER_NAME"]) ?? "Gestor Regional de Saúde";
        var role = FirstNonEmpty(configuration["Manager:Role"], configuration["MANAGER_ROLE"]) ?? UserRoles.RegionalManager;
        var password = FirstNonEmpty(configuration["Manager:Password"], configuration["MANAGER_PASSWORD"]);

        var existing = await _repository.FindByLoginOrEmailIncludingInactiveAsync(login, email, ct);

        if (string.IsNullOrWhiteSpace(password))
        {
            if (existing is not null && string.Equals(existing.Role, UserRoles.RegionalManager, StringComparison.Ordinal))
                await _permissionsRepository.GrantFullManagerPermissionsAsync(existing.Id, ct);
            return;
        }

        if (existing is not null
            && existing.Active
            && string.Equals(existing.Login, login, StringComparison.Ordinal)
            && string.Equals(existing.Email, email, StringComparison.Ordinal)
            && string.Equals(existing.Name, name, StringComparison.Ordinal)
            && string.Equals(existing.Role, role, StringComparison.Ordinal)
            && PasswordHasher.Verify(password, existing.PasswordHash))
        {
            if (string.Equals(existing.Role, UserRoles.RegionalManager, StringComparison.Ordinal))
                await _permissionsRepository.GrantFullManagerPermissionsAsync(existing.Id, ct);
            return;
        }

        var passwordHash = PasswordHasher.Hash(password);
        var managerId = await _repository.EnsureDefaultManagerAsync(login, email, name, role, passwordHash, ct);
        if (managerId.HasValue && string.Equals(role, UserRoles.RegionalManager, StringComparison.Ordinal))
            await _permissionsRepository.GrantFullManagerPermissionsAsync(managerId.Value, ct);
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
