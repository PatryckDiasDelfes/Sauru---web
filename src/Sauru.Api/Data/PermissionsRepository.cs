using Dapper;
using Npgsql;
using Sauru.Api.Contracts;

namespace Sauru.Api.Data;

public class PermissionsRepository(NpgsqlDataSource dataSource, AuditLogger auditLogger)
{
    private readonly NpgsqlDataSource _dataSource = dataSource;
    private readonly AuditLogger _auditLogger = auditLogger;

    public async Task<IReadOnlyList<ModuleCatalogItemDto>> ListModulesAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT id            AS Id,
                   code          AS Code,
                   description   AS Description,
                   group_name    AS GroupName,
                   display_order AS DisplayOrder,
                   in_menu       AS InMenu
              FROM sauru.app_module
             WHERE active = TRUE
             ORDER BY display_order, id
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<ModuleCatalogItemDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<FunctionCatalogItemDto>> ListFunctionsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT id          AS Id,
                   module_id   AS ModuleId,
                   code        AS Code,
                   description AS Description,
                   detail      AS Detail
              FROM sauru.app_function
             ORDER BY module_id, display_order, id
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<FunctionCatalogItemDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<HealthRegionOptionDto>> ListRegionsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT TRIM(code)        AS Code,
                   name              AS Name,
                   macro_region_name AS MacroRegionName
              FROM sauru.health_region
             WHERE active = TRUE
             ORDER BY code
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<HealthRegionOptionDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<bool> RegionExistsAsync(string healthRegionCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(healthRegionCode))
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.health_region
                 WHERE code = @code
                   AND active = TRUE
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { code = healthRegionCode.Trim() }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<HealthRegionOptionDto>> ListRegionsForUserModuleAsync(
        long userId,
        long moduleId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT DISTINCT TRIM(r.code) AS Code,
                   r.name                AS Name,
                   r.macro_region_name   AS MacroRegionName
              FROM sauru.user_module_permission p
              JOIN sauru.health_region r
                ON r.code = p.health_region_code
               AND r.active = TRUE
             WHERE p.user_id = @userId
               AND p.module_id = @moduleId
             ORDER BY Code
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<HealthRegionOptionDto>(
            new CommandDefinition(sql, new { userId, moduleId }, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<string>> ListRegionCodesForUserModuleAsync(
        long userId,
        long moduleId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT DISTINCT TRIM(p.health_region_code)
              FROM sauru.user_module_permission p
              JOIN sauru.health_region r
                ON r.code = p.health_region_code
               AND r.active = TRUE
             WHERE p.user_id = @userId
               AND p.module_id = @moduleId
             ORDER BY 1
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<string>(
            new CommandDefinition(sql, new { userId, moduleId }, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<string>> ListAccessibleRegionCodesAsync(
        long userId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT DISTINCT TRIM(p.health_region_code)
              FROM sauru.user_module_permission p
              JOIN sauru.health_region r
                ON r.code = p.health_region_code
               AND r.active = TRUE
             WHERE p.user_id = @userId
             ORDER BY 1
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<string>(
            new CommandDefinition(sql, new { userId }, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<UserModuleGrantDto>> GetUserModuleGrantsAsync(
        long userId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT TRIM(p.health_region_code) AS HealthRegionId,
                   m.id                       AS ModuleId,
                   m.code                     AS ModuleCode,
                   m.description              AS ModuleName,
                   m.in_menu                  AS InMenu,
                   m.display_order            AS DisplayOrder
              FROM sauru.user_module_permission p
              JOIN sauru.app_module m
                ON m.id = p.module_id
               AND m.active = TRUE
              JOIN sauru.health_region r
                ON r.code = p.health_region_code
               AND r.active = TRUE
             WHERE p.user_id = @userId
             ORDER BY HealthRegionId, m.display_order, m.id
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<UserModuleGrantDto>(
            new CommandDefinition(sql, new { userId }, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<long>> GetUserFunctionIdsAsync(
        long userId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT function_id
              FROM sauru.user_function_permission
             WHERE user_id = @userId
             ORDER BY function_id
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<long>(
            new CommandDefinition(sql, new { userId }, cancellationToken: ct))).ToList();
    }

    public async Task<UserPermissionsDto> GetUserPermissionsAsync(
        long userId,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        var modules = (await conn.QueryAsync<ModulePermissionInput>(
            new CommandDefinition(
                """
                SELECT TRIM(health_region_code) AS HealthRegionId,
                       module_id                AS ModuleId
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                 ORDER BY health_region_code, module_id
                """,
                new { userId },
                cancellationToken: ct))).ToList();

        var functions = (await conn.QueryAsync<long>(
            new CommandDefinition(
                """
                SELECT function_id
                  FROM sauru.user_function_permission
                 WHERE user_id = @userId
                 ORDER BY function_id
                """,
                new { userId },
                cancellationToken: ct))).ToList();

        return new UserPermissionsDto(modules, functions);
    }

    public async Task<bool> HasModuleInAnyRegionAsync(
        long userId,
        long moduleId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                   AND module_id = @moduleId
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { userId, moduleId }, cancellationToken: ct));
    }

    public async Task<bool> HasAnyModuleInAnyRegionAsync(
        long userId,
        IReadOnlyCollection<long> moduleIds,
        CancellationToken ct = default)
    {
        if (moduleIds.Count == 0)
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                   AND module_id = ANY(@moduleIds)
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { userId, moduleIds = moduleIds.ToArray() }, cancellationToken: ct));
    }

    public async Task<bool> HasModuleInRegionAsync(
        long userId,
        string healthRegionCode,
        long moduleId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(healthRegionCode))
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                   AND health_region_code = @healthRegionCode
                   AND module_id = @moduleId
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                sql,
                new { userId, healthRegionCode = healthRegionCode.Trim(), moduleId },
                cancellationToken: ct));
    }

    public async Task<bool> HasAnyModuleInRegionAsync(
        long userId,
        string healthRegionCode,
        IReadOnlyCollection<long> moduleIds,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(healthRegionCode) || moduleIds.Count == 0)
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                   AND health_region_code = @healthRegionCode
                   AND module_id = ANY(@moduleIds)
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                sql,
                new { userId, healthRegionCode = healthRegionCode.Trim(), moduleIds = moduleIds.ToArray() },
                cancellationToken: ct));
    }

    public async Task<bool> HasAnyRegionAccessAsync(
        long userId,
        string healthRegionCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(healthRegionCode))
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_module_permission
                 WHERE user_id = @userId
                   AND health_region_code = @healthRegionCode
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                sql,
                new { userId, healthRegionCode = healthRegionCode.Trim() },
                cancellationToken: ct));
    }

    public async Task<bool> HasFunctionAsync(
        long userId,
        long functionId,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_function_permission
                 WHERE user_id = @userId
                   AND function_id = @functionId
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { userId, functionId }, cancellationToken: ct));
    }

    public async Task<bool> HasAnyFunctionAsync(
        long userId,
        IReadOnlyCollection<long> functionIds,
        CancellationToken ct = default)
    {
        if (functionIds.Count == 0)
            return false;

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                  FROM sauru.user_function_permission
                 WHERE user_id = @userId
                   AND function_id = ANY(@functionIds)
            )
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { userId, functionIds = functionIds.ToArray() }, cancellationToken: ct));
    }

    public async Task<string?> FindMunicipalityRegionCodeAsync(
        string ibge6,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ibge6))
            return null;

        const string sql = """
            SELECT TRIM(health_region_code)
              FROM sauru.municipality
             WHERE ibge6 = @ibge6
             LIMIT 1
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(sql, new { ibge6 = ibge6.Trim() }, cancellationToken: ct));
    }

    public async Task SaveUserPermissionsAsync(
        long targetUserId,
        UserPermissionsDto permissions,
        string auditDetails,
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

        if (distinctModules.Count > 0)
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO sauru.user_module_permission (user_id, health_region_code, module_id)
                    VALUES (@targetUserId, @HealthRegionId, @ModuleId)
                    ON CONFLICT DO NOTHING
                    """,
                    distinctModules.Select(m => new { targetUserId, m.HealthRegionId, m.ModuleId }),
                    transaction: tx,
                    cancellationToken: ct));
        }

        if (distinctFunctions.Count > 0)
        {
            await conn.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO sauru.user_function_permission (user_id, function_id)
                    VALUES (@targetUserId, @functionId)
                    ON CONFLICT DO NOTHING
                    """,
                    distinctFunctions.Select(functionId => new { targetUserId, functionId }),
                    transaction: tx,
                    cancellationToken: ct));
        }

        await conn.ExecuteAsync(
            new CommandDefinition(
                "UPDATE sauru.manager_user SET updated_at = now() WHERE id = @targetUserId",
                new { targetUserId },
                transaction: tx,
                cancellationToken: ct));

        await _auditLogger.LogAsync(
            conn,
            tx,
            AuditEntities.User,
            targetUserId,
            AuditActions.Permissions,
            editorUserId,
            auditDetails,
            ct);

        await tx.CommitAsync(ct);
    }

    public async Task GrantFullManagerPermissionsAsync(long userId, CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO sauru.user_module_permission (user_id, health_region_code, module_id)
                SELECT @userId, r.code, m.id
                  FROM sauru.health_region r
                 CROSS JOIN sauru.app_module m
                 WHERE r.active = TRUE
                   AND m.active = TRUE
                ON CONFLICT DO NOTHING
                """,
                new { userId },
                transaction: tx,
                cancellationToken: ct));

        await conn.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO sauru.user_function_permission (user_id, function_id)
                SELECT @userId, f.id
                  FROM sauru.app_function f
                ON CONFLICT DO NOTHING
                """,
                new { userId },
                transaction: tx,
                cancellationToken: ct));

        await tx.CommitAsync(ct);
    }
}
