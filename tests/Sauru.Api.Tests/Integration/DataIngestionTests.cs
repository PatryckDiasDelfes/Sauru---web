using System.Net.Http.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Tests.Integration;

public class DataIngestionTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task InvalidKitPreservesPublishedDataAndAValidRetryUpdatesIt()
    {
        using var scope = fixture.Services.CreateScope();
        var ingestion = scope.ServiceProvider.GetRequiredService<DataIngestionService>();
        var dataSource = scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>();
        var input = Path.GetFullPath(Path.Combine(
            SchemaMigrator.LocateInitDirectory(), "..", "..", "tests", "Sauru.Api.Tests", "Fixtures", "DemoData"));
        var initial = await ingestion.IngestDirectoryAsync(input, forceReload: true);
        Assert.Equal(11, initial.TablesLoaded);
        Assert.True(await ingestion.HasLoadedDataAsync());

        using var client = await fixture.AuthenticatedClientAsync();
        var ready = Assert.IsType<DataGovernanceResponse>(await client.GetFromJsonAsync<DataGovernanceResponse>(
            "/data/governance?regionId=42008&month=2026-06&bedType=uti_adulto"));
        Assert.Equal(initial.TotalRecords, ready.TotalLoadedRecords);
        Assert.All(ready.Sources, source =>
        {
            Assert.Equal("Sintético", source.Kind);
            Assert.Equal("Contagem conferida", source.Completeness);
            Assert.Equal("Cenário sintético SAURU", source.SourceReference);
        });
        var coverage = Assert.IsType<RegionalDataCoverageDto>(ready.Coverage);
        Assert.Equal(2, coverage.RegisteredMunicipalities);
        Assert.Equal(2, coverage.MunicipalitiesWithBedsAndAdmissions);
        Assert.True(coverage.HasRegionalFlow);
        Assert.True(coverage.MeetsMinimumCoverage);

        var outsidePeriod = await client.GetFromJsonAsync<DataGovernanceResponse>(
            "/data/governance?regionId=42008&month=2026-07&bedType=uti_adulto");
        Assert.False(Assert.IsType<RegionalDataCoverageDto>(outsidePeriod?.Coverage).MeetsMinimumCoverage);

        var temp = Directory.CreateTempSubdirectory("sauru-ingestion-");
        try
        {
            foreach (var file in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(temp.FullName, Path.GetRelativePath(input, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            var groups = Path.Combine(temp.FullName, "referencia", "grupos_leito.csv");
            await File.WriteAllLinesAsync(groups, ["bed_group_code,description", "2,Atualizado", "3,Complementar"]);
            var last = Path.Combine(temp.FullName, "srag_semanal.csv");
            var originalContents = await File.ReadAllLinesAsync(last);
            File.Delete(last);

            var missing = await Assert.ThrowsAsync<FileNotFoundException>(
                () => ingestion.IngestDirectoryAsync(temp.FullName, forceReload: true));
            Assert.Contains("srag_semanal.csv", missing.Message);

            await File.WriteAllLinesAsync(last, ["invalid_column"]);
            var badHeader = await Assert.ThrowsAsync<InvalidDataException>(
                () => ingestion.IngestDirectoryAsync(temp.FullName, forceReload: true));
            Assert.Contains("cabeçalho", badHeader.Message);

            await File.WriteAllLinesAsync(last, originalContents.Take(1));
            var wrongCount = await Assert.ThrowsAsync<InvalidDataException>(
                () => ingestion.IngestDirectoryAsync(temp.FullName, forceReload: true));
            Assert.Contains("srag_semanal.csv", wrongCount.Message);

            await using var connection = await dataSource.OpenConnectionAsync();
            const string selectDescription = "SELECT description FROM sauru.bed_group_ref WHERE bed_group_code = '2'";
            Assert.Equal("Clínico", await connection.QuerySingleAsync<string>(selectDescription));
            Assert.Equal(2, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*)::int FROM sauru.srag_weekly"));

            await File.WriteAllLinesAsync(last, originalContents);
            var retry = await ingestion.IngestDirectoryAsync(temp.FullName, forceReload: true);
            Assert.Equal(initial.TotalRecords, retry.TotalRecords);
            Assert.Equal("Atualizado", await connection.QuerySingleAsync<string>(selectDescription));
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
