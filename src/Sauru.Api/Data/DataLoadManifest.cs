using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sauru.Api.Data;

internal sealed record DatasetMetadata(
    [property: JsonPropertyName("kind")] string? Kind,
    [property: JsonPropertyName("source")] string? Source,
    [property: JsonPropertyName("period")] string? Period,
    [property: JsonPropertyName("expected_records")] long? ExpectedRecords);

internal sealed record DataLoadManifest(
    [property: JsonPropertyName("datasets")] Dictionary<string, DatasetMetadata?>? Datasets)
{
    internal const string Undocumented = "undocumented";
    internal const string Official = "official";
    internal const string Synthetic = "synthetic";

    internal static async Task<IReadOnlyDictionary<string, DatasetMetadata>> ReadAsync(
        string directory,
        IReadOnlySet<string> knownDatasets,
        CancellationToken ct)
    {
        var path = Path.Combine(directory, "manifest.json");
        var metadata = new Dictionary<string, DatasetMetadata>(StringComparer.Ordinal);
        if (!File.Exists(path))
            return metadata;

        DataLoadManifest? manifest;
        await using var stream = File.OpenRead(path);
        try
        {
            manifest = await JsonSerializer.DeserializeAsync<DataLoadManifest>(stream, cancellationToken: ct);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("O manifest.json contém JSON inválido.", ex);
        }

        if (manifest?.Datasets is null)
            throw new InvalidDataException("O manifest.json deve informar o objeto datasets.");

        foreach (var (dataset, entry) in manifest.Datasets)
        {
            if (!knownDatasets.Contains(dataset))
                throw new InvalidDataException($"O manifest.json lista o arquivo desconhecido '{dataset}'.");

            var kind = entry?.Kind?.Trim().ToLowerInvariant();
            if (entry is null || kind is not (Official or Synthetic))
                throw new InvalidDataException($"Declare official ou synthetic no campo kind de '{dataset}'.");

            var source = string.IsNullOrWhiteSpace(entry.Source) ? null : entry.Source.Trim();
            if (kind == Official && source is null)
                throw new InvalidDataException($"Informe a referência da publicação no campo source de '{dataset}'.");

            var period = string.IsNullOrWhiteSpace(entry.Period) ? null : entry.Period.Trim();
            if (period is { Length: > 60 })
                throw new InvalidDataException($"Use até 60 caracteres no campo period de '{dataset}'.");

            if (entry.ExpectedRecords is < 0)
                throw new InvalidDataException($"Informe uma contagem não negativa no campo expected_records de '{dataset}'.");

            metadata.Add(dataset, entry with { Kind = kind, Source = source, Period = period });
        }

        return metadata;
    }
}
