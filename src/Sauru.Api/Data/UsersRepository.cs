using System.Data;
using Dapper;
using Npgsql;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Data;

public class UsersRepository(
    NpgsqlDataSource dataSource,
    SessionCache sessionCache,
    AuditLogger auditLogger)
{
    private sealed record UserRow(
        long Id,
        string Login,
        string Name,
        string Email,
        string Role,
        string DefaultRegionCode,
        bool Active,
        DateTime? LastAccessAt,
        DateTime CreatedAt);

    private readonly NpgsqlDataSource _dataSource = dataSource;
    private readonly SessionCache _sessionCache = sessionCache;
    private readonly AuditLogger _auditLogger = auditLogger;

    public async Task<IReadOnlyList<UserSummaryDto>> ListVisibleAsync(
        IReadOnlyCollection<string> managedRegionCodes,
        long editorUserId,
        CancellationToken ct = default)
    {
        var regions = managedRegionCodes.Select(r => r.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        const string sql = """
            SELECT u.id                        AS Id,
                   u.login                     AS Login,
                   u.name                      AS Name,
                   u.email                     AS Email,
                   u.role                      AS Role,
                   TRIM(u.default_region_code) AS DefaultRegionCode,
                   u.active                    AS Active,
                   u.last_access_at            AS LastAccessAt,
                   (SELECT COUNT(*)::int FROM sauru.user_module_permission um WHERE um.user_id = u.id) AS ModuleCount,
                   (SELECT COUNT(*)::int FROM sauru.user_function_permission uf WHERE uf.user_id = u.id) AS FunctionCount,
                   u.created_at                AS CreatedAt
              FROM sauru.manager_user u
             WHERE u.id = @editorUserId
                OR EXISTS (
                    SELECT 1
                      FROM sauru.user_module_permission um
                     WHERE um.user_id = u.id
                       AND um.health_region_code = ANY(@regions)
                )
                OR (
                    NOT EXISTS (SELECT 1 FROM sauru.user_module_permission um WHERE um.user_id = u.id)
                    AND u.default_region_code = ANY(@regions)
                )
             ORDER BY u.active DESC, u.name ASC, u.id ASC
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<UserSummaryDto>(
            new CommandDefinition(sql, new { editorUserId, regions }, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<UserDetailDto?> FindDetailByIdAsync(long id, CancellationToken ct = default)
    {
        const string userSql = """
            SELECT id                        AS Id,
                   login                     AS Login,
                   name                      AS Name,
                   email                     AS Email,
                   role                      AS Role,
                   TRIM(default_region_code) AS DefaultRegionCode,
                   active                    AS Active,
                   last_access_at            AS LastAccessAt,
                   created_at                AS CreatedAt
              FROM sauru.manager_user
             WHERE id = @id
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var row = await conn.QueryFirstOrDefaultAsync<UserRow>(
            new CommandDefinition(userSql, new { id }, cancellationToken: ct));

        if (row is null)
            return null;

        var modules = (await conn.QueryAsync<ModulePermissionInput>(
            new CommandDefinition(
                """
                SELECT TRIM(health_region_code) AS HealthRegionId,
                       module_id                AS ModuleId
                  FROM sauru.user_module_permission
                 WHERE user_id = @id
                 ORDER BY health_region_code, module_id
                """,
                new { id },
                cancellationToken: ct))).ToList();

        var functions = (await conn.QueryAsync<long>(
            new CommandDefinition(
                """
                SELECT function_id
                  FROM sauru.user_function_permission
                 WHERE user_id = @id
                 ORDER BY function_id
                """,
                new { id },
                cancellationToken: ct))).ToList();

        return new UserDetailDto(
            Id: row.Id,
            Login: row.Login,
            Name: row.Name,
            Email: row.Email,
            Role: row.Role,
            DefaultRegionCode: row.DefaultRegionCode,
            Active: row.Active,
            LastAccessAt: row.LastAccessAt,
            CreatedAt: row.CreatedAt,
            Modules: modules,
            Functions: functions);
    }

    public async Task<string?> FindConflictFieldAsync(
        long? excludeUserId,
        string login,
        string email,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT CASE
                       WHEN lower(login) = lower(@login) THEN 'login'
                       ELSE 'e-mail'
                   END
              FROM sauru.manager_user
             WHERE id IS DISTINCT FROM @excludeUserId
               AND (lower(login) = lower(@login) OR lower(email) = lower(@email))
             LIMIT 1
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(sql, new { excludeUserId, login, email }, cancellationToken: ct));
    }

    public async Task<UserDetailDto> CreateAsync(
        string login,
        string email,
        string name,
        string role,
        string passwordHash,
        string defaultRegionCode,
        UserPermissionsDto permissions,
        long editorUserId,
        CancellationToken ct = default)
    {
        var distinctModules = permissions.Modules
            .Select(m => new ModulePermissionInput(m.HealthRegionId.Trim(), m.ModuleId))
            .Distinct()
            .OrderBy(m => m.HealthRegionId, StringComparer.Ordinal)
            .ThenBy(m => m.ModuleId)
            .ToList();
        var distinctFunctions = permissions.Functions.Distinct().OrderBy(f => f).ToList();

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var inserted = await conn.QuerySingleAsync<(long Id, DateTime CreatedAt)>(
            new CommandDefinition(
                """
                INSERT INTO sauru.manager_user
                    (login, email, name, role, password_hash, default_region_code, active)
                VALUES
                    (@login, @email, @name, @role, @passwordHash, @defaultRegionCode, TRUE)
                RETURNING id, created_at
                """,
                new { login, email, name, role, passwordHash, defaultRegionCode },
                transaction: tx,
                cancellationToken: ct));

        await InsertPermissionsAsync(conn, tx, inserted.Id, distinctModules, distinctFunctions, ct);

        await _auditLogger.LogAsync(
            conn,
            tx,
            AuditEntities.User,
            inserted.Id,
            AuditActions.Create,
            editorUserId,
            $"Login {login}",
            ct);

        await tx.CommitAsync(ct);

        return new UserDetailDto(
            Id: inserted.Id,
            Login: login,
            Name: name,
            Email: email,
            Role: role,
            DefaultRegionCode: defaultRegionCode,
            Active: true,
            LastAccessAt: null,
            CreatedAt: inserted.CreatedAt,
            Modules: distinctModules,
            Functions: distinctFunctions);
    }

    public async Task UpdateAsync(
        long targetUserId,
        string login,
        string email,
        string name,
        string role,
        string defaultRegionCode,
        string? newPasswordHash,
        UserPermissionsDto permissions,
        bool rotateSession,
        long editorUserId,
        CancellationToken ct = default)
    {
        var distinctModules = permissions.Modules
            .Select(m => new ModulePermissionInput(m.HealthRegionId.Trim(), m.ModuleId))
            .Distinct()
            .ToList();
        var distinctFunctions = permissions.Functions.Distinct().ToList();

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var passwordClause = newPasswordHash is not null ? ", password_hash = @newPasswordHash" : string.Empty;
        var stampClause = rotateSession ? ", session_stamp = gen_random_uuid()::text" : string.Empty;

        var affected = await conn.ExecuteAsync(
            new CommandDefinition(
                $"""
                UPDATE sauru.manager_user
                   SET login               = @login,
                       email               = @email,
                       name                = @name,
                       role                = @role,
                       default_region_code = @defaultRegionCode,
                       updated_at          = now(){passwordClause}{stampClause}
                 WHERE id = @targetUserId
                """,
                new
                {
                    targetUserId,
                    login,
                    email,
                    name,
                    role,
                    defaultRegionCode,
                    newPasswordHash
                },
                transaction: tx,
                cancellationToken: ct));

        if (affected == 0)
            throw new NotFoundException("Usuário não encontrado.");

        await conn.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM sauru.user_module_permission WHERE user_id = @targetUserId",
                new { targetUserId },
                transaction: tx,
                cancellationToken: ct));

        await conn.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM sauru.user_function_permission WHERE user_id = @targetUserId",
                new { targetUserId },
                transaction: tx,
                cancellationToken: ct));

        await InsertPermissionsAsync(conn, tx, targetUserId, distinctModules, distinctFunctions, ct);

        await _auditLogger.LogAsync(
            conn,
            tx,
            AuditEntities.User,
            targetUserId,
            AuditActions.Update,
            editorUserId,
            rotateSession ? "Cadastro atualizado com renovação de sessão" : "Cadastro atualizado",
            ct);

        await tx.CommitAsync(ct);

        if (rotateSession)
            _sessionCache.Invalidate(targetUserId);
    }

    public async Task UpdateStatusAsync(
        long targetUserId,
        bool active,
        long editorUserId,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var affected = await conn.ExecuteAsync(
            new CommandDefinition(
                """
                UPDATE sauru.manager_user
                   SET active        = @active,
                       session_stamp = gen_random_uuid()::text,
                       updated_at    = now()
                 WHERE id = @targetUserId
                   AND active <> @active
                """,
                new { targetUserId, active },
                transaction: tx,
                cancellationToken: ct));

        if (affected == 0)
        {
            await tx.RollbackAsync(ct);
            return;
        }

        await _auditLogger.LogAsync(
            conn,
            tx,
            AuditEntities.User,
            targetUserId,
            active ? AuditActions.Activate : AuditActions.Deactivate,
            editorUserId,
            active ? "Usuário ativado" : "Usuário inativado",
            ct);

        await tx.CommitAsync(ct);
        _sessionCache.Invalidate(targetUserId);
    }

    private static async Task InsertPermissionsAsync(
        IDbConnection conn,
        IDbTransaction tx,
        long userId,
        IReadOnlyCollection<ModulePermissionInput> modules,
        IReadOnlyCollection<long> functions,
        CancellationToken ct)
    {
        if (modules.Count > 0)
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO sauru.user_module_permission (user_id, health_region_code, module_id)
                    VALUES (@userId, @HealthRegionId, @ModuleId)
                    ON CONFLICT DO NOTHING
                    """,
                    modules.Select(m => new { userId, m.HealthRegionId, m.ModuleId }),
                    transaction: tx,
                    cancellationToken: ct));
        }

        if (functions.Count > 0)
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO sauru.user_function_permission (user_id, function_id)
                    VALUES (@userId, @functionId)
                    ON CONFLICT DO NOTHING
                    """,
                    functions.Select(functionId => new { userId, functionId }),
                    transaction: tx,
                    cancellationToken: ct));
        }
    }
}
