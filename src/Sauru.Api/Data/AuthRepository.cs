using Dapper;
using Npgsql;
using Sauru.Api.Infra;

namespace Sauru.Api.Data;

public sealed record ManagerUserRecord(
    long Id,
    string Login,
    string Email,
    string Name,
    string Role,
    string PasswordHash,
    string SessionStamp,
    bool Active,
    string DefaultRegionCode);

public class AuthRepository(NpgsqlDataSource dataSource, SessionCache sessionCache)
{
    private const string SelectUserColumns = """
        SELECT id                        AS Id,
               login                     AS Login,
               email                     AS Email,
               name                      AS Name,
               role                      AS Role,
               password_hash             AS PasswordHash,
               session_stamp             AS SessionStamp,
               active                    AS Active,
               TRIM(default_region_code) AS DefaultRegionCode
          FROM sauru.manager_user
        """;

    private readonly NpgsqlDataSource _dataSource = dataSource;
    private readonly SessionCache _sessionCache = sessionCache;

    public async Task<ManagerUserRecord?> FindByLoginOrEmailAsync(string loginOrEmail, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<ManagerUserRecord>(
            new CommandDefinition(
                $"{SelectUserColumns} WHERE active = TRUE AND (lower(login) = lower(@loginOrEmail) OR lower(email) = lower(@loginOrEmail)) LIMIT 1",
                new { loginOrEmail },
                cancellationToken: ct));
    }

    public async Task<ManagerUserRecord?> FindByLoginOrEmailIncludingInactiveAsync(
        string login,
        string email,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<ManagerUserRecord>(
            new CommandDefinition(
                $"{SelectUserColumns} WHERE lower(login) = lower(@login) OR lower(email) = lower(@email) LIMIT 1",
                new { login, email },
                cancellationToken: ct));
    }

    public async Task<ManagerUserRecord?> FindByIdAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<ManagerUserRecord>(
            new CommandDefinition(
                $"{SelectUserColumns} WHERE id = @id AND active = TRUE",
                new { id },
                cancellationToken: ct));
    }

    public async Task<bool> ValidateSessionAsync(long userId, string stamp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stamp))
            return false;

        if (!_sessionCache.TryGet(userId, out var cached))
        {
            await using var conn = await _dataSource.OpenConnectionAsync(ct);
            var row = await conn.QueryFirstOrDefaultAsync<SessionEntry>(
                new CommandDefinition(
                    """
                    SELECT id            AS UserId,
                           session_stamp AS Stamp,
                           active        AS Active
                      FROM sauru.manager_user
                     WHERE id = @userId
                    """,
                    new { userId },
                    cancellationToken: ct));

            cached = row ?? new SessionEntry(userId, string.Empty, false);
            _sessionCache.Set(userId, cached);
        }

        return cached is not null
            && cached.Active
            && string.Equals(cached.Stamp, stamp, StringComparison.Ordinal);
    }

    public async Task<string> RotateSessionStampAsync(long userId, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var newStamp = await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(
                """
                UPDATE sauru.manager_user
                   SET session_stamp = gen_random_uuid()::text,
                       updated_at    = now()
                 WHERE id = @userId
                RETURNING session_stamp
                """,
                new { userId },
                cancellationToken: ct));

        _sessionCache.Invalidate(userId);
        return newStamp ?? string.Empty;
    }

    public async Task RecordLastAccessAsync(long userId, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            new CommandDefinition(
                "UPDATE sauru.manager_user SET last_access_at = now() WHERE id = @userId",
                new { userId },
                cancellationToken: ct));
    }

    public async Task UpdatePasswordHashAsync(long userId, string passwordHash, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            new CommandDefinition(
                "UPDATE sauru.manager_user SET password_hash = @passwordHash, updated_at = now() WHERE id = @userId",
                new { userId, passwordHash },
                cancellationToken: ct));
    }

    public async Task<long?> EnsureDefaultManagerAsync(
        string login,
        string email,
        string name,
        string role,
        string passwordHash,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var existingId = await conn.ExecuteScalarAsync<long?>(
            new CommandDefinition(
                """
                SELECT id
                  FROM sauru.manager_user
                 WHERE lower(login) = lower(@login) OR lower(email) = lower(@email)
                 LIMIT 1
                """,
                new { login, email },
                cancellationToken: ct));

        if (existingId is null)
        {
            var insertedId = await conn.ExecuteScalarAsync<long?>(
                new CommandDefinition(
                    """
                    INSERT INTO sauru.manager_user (login, email, name, role, password_hash, active)
                    VALUES (@login, @email, @name, @role, @passwordHash, TRUE)
                    ON CONFLICT DO NOTHING
                    RETURNING id
                    """,
                    new { login, email, name, role, passwordHash },
                    cancellationToken: ct));

            return insertedId ?? await conn.ExecuteScalarAsync<long?>(
                new CommandDefinition(
                    """
                    SELECT id
                      FROM sauru.manager_user
                     WHERE lower(login) = lower(@login) OR lower(email) = lower(@email)
                     LIMIT 1
                    """,
                    new { login, email },
                    cancellationToken: ct));
        }

        await conn.ExecuteAsync(
            new CommandDefinition(
                """
                UPDATE sauru.manager_user
                   SET login         = @login,
                       email         = @email,
                       name          = @name,
                       role          = @role,
                       password_hash = @passwordHash,
                       active        = TRUE,
                       updated_at    = now()
                 WHERE id = @id
                """,
                new { id = existingId.Value, login, email, name, role, passwordHash },
                cancellationToken: ct));

        _sessionCache.Invalidate(existingId.Value);
        return existingId.Value;
    }
}
