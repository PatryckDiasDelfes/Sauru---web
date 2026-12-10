using System.Data;
using Dapper;
using Npgsql;
using Sauru.Api.Contracts;

namespace Sauru.Api.Data;

public static class AuditEntities
{
    public const string User = "USER";
}

public static class AuditActions
{
    public const string Create = "CREATE";
    public const string Update = "UPDATE";
    public const string Activate = "ACTIVATE";
    public const string Deactivate = "DEACTIVATE";
    public const string Permissions = "PERMISSIONS";
}

public class AuditLogger(NpgsqlDataSource dataSource)
{
    private const string InsertSql = """
        INSERT INTO sauru.audit_log (entity, record_id, action, user_id, details)
        VALUES (@entity, @recordId, @action, @userId, @details)
        """;

    private readonly NpgsqlDataSource _dataSource = dataSource;

    public Task LogAsync(
        IDbConnection connection,
        IDbTransaction? transaction,
        string entity,
        long recordId,
        string action,
        long? userId,
        string? details = null,
        CancellationToken ct = default) =>
        connection.ExecuteAsync(
            new CommandDefinition(
                InsertSql,
                new { entity, recordId, action, userId, details },
                transaction: transaction,
                cancellationToken: ct));

    public async Task LogAsync(
        string entity,
        long recordId,
        string action,
        long? userId,
        string? details = null,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await LogAsync(conn, null, entity, recordId, action, userId, details, ct);
    }

    public async Task<IReadOnlyList<AuditLogItemDto>> ListRecentAsync(
        string? entity = null,
        long? recordId = null,
        int limit = 50,
        CancellationToken ct = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 200);
        const string sql = """
            SELECT id         AS Id,
                   entity     AS Entity,
                   record_id  AS RecordId,
                   action     AS Action,
                   user_id    AS UserId,
                   details    AS Details,
                   created_at AS CreatedAt
              FROM sauru.audit_log
             WHERE (@entity IS NULL OR entity = @entity)
               AND (@recordId IS NULL OR record_id = @recordId)
             ORDER BY id DESC
             LIMIT @limit
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<AuditLogItemDto>(
            new CommandDefinition(
                sql,
                new { entity = string.IsNullOrWhiteSpace(entity) ? null : entity.Trim(), recordId, limit = safeLimit },
                cancellationToken: ct));

        return rows.ToList();
    }
}
