using System.Security.Cryptography;
using System.Text;
using Dapper;
using Npgsql;

namespace Sauru.Api.Infra;

public static class SchemaMigrator
{
    private const long MigrationLockKey = 8365858285000001L;

    private const string EnsureMigrationTableSql = """
        CREATE SCHEMA IF NOT EXISTS sauru;
        CREATE TABLE IF NOT EXISTS sauru.schema_migration (
            name       VARCHAR(200) PRIMARY KEY,
            hash       CHAR(64)     NOT NULL,
            applied_at TIMESTAMPTZ  NOT NULL DEFAULT now()
        );
        """;

    public static string LocateInitDirectory(string? startDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(startDirectory))
        {
            if (Directory.Exists(startDirectory))
            {
                var nested = Path.Combine(startDirectory, "database", "init");
                if (Directory.Exists(nested) && Directory.GetFiles(startDirectory, "*.sql").Length == 0)
                    return nested;

                return startDirectory;
            }

            throw new DirectoryNotFoundException($"Diretório de migrações não encontrado: {startDirectory}");
        }

        foreach (var root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var current = new DirectoryInfo(root);
            while (current is not null)
            {
                var candidate = Path.Combine(current.FullName, "database", "init");
                if (Directory.Exists(candidate))
                    return candidate;

                current = current.Parent;
            }
        }

        throw new DirectoryNotFoundException("Diretório database/init não encontrado.");
    }

    public static async Task<int> ApplyAsync(
        string connectionString,
        string initDirectory,
        CancellationToken cancellationToken = default)
    {
        var files = Directory.GetFiles(initDirectory, "*.sql")
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToArray();

        if (files.Length == 0)
            throw new InvalidOperationException($"Nenhum script .sql encontrado em {initDirectory}.");

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(
            new CommandDefinition("SELECT pg_advisory_lock(@key)", new { key = MigrationLockKey }, cancellationToken: cancellationToken));

        try
        {
            await connection.ExecuteAsync(
                new CommandDefinition(EnsureMigrationTableSql, cancellationToken: cancellationToken));

            var appliedRows = await connection.QueryAsync<(string Name, string Hash)>(
                new CommandDefinition("SELECT name, hash FROM sauru.schema_migration", cancellationToken: cancellationToken));

            var existing = appliedRows.ToDictionary(row => row.Name, row => row.Hash.Trim(), StringComparer.Ordinal);
            var appliedCount = 0;

            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file);
                var sql = NormalizeLineEndings(await File.ReadAllTextAsync(file, Encoding.UTF8, cancellationToken));
                var hash = ComputeSha256(sql);

                if (existing.TryGetValue(fileName, out var recordedHash))
                {
                    if (!string.Equals(recordedHash, hash, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(
                            $"O script de migração '{fileName}' foi alterado após ser aplicado (hash divergente).");

                    continue;
                }

                await using var tx = await connection.BeginTransactionAsync(cancellationToken);
                await using (var cmd = new NpgsqlCommand(sql, connection, tx) { CommandTimeout = 300 })
                {
                    await cmd.ExecuteNonQueryAsync(cancellationToken);
                }

                await connection.ExecuteAsync(
                    new CommandDefinition(
                        "INSERT INTO sauru.schema_migration (name, hash) VALUES (@name, @hash)",
                        new { name = fileName, hash },
                        transaction: tx,
                        cancellationToken: cancellationToken));

                await tx.CommitAsync(cancellationToken);
                appliedCount++;
            }

            return appliedCount;
        }
        finally
        {
            await connection.ExecuteAsync(
                new CommandDefinition("SELECT pg_advisory_unlock(@key)", new { key = MigrationLockKey }));
        }
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n").Replace("\r", "\n");

    private static string ComputeSha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
