using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Tests.Integration;

public class ApiFixture : WebApplicationFactory<Program>
{
    public const string ManagerLogin = "gestor.regional";
    public const string ManagerEmail = "gestor@saude.sc.gov.br";
    public const string ManagerPassword = "Sauru@2026";
    public const string StandardUserLogin = "usuario.padrao";
    public const string StandardUserEmail = "usuario@saude.sc.gov.br";
    public const string StandardUserPassword = "Sauru@2026";

    private readonly string _databaseName;
    private readonly string _connectionString;
    private readonly ConcurrentDictionary<string, string> _tokens = new();
    private int _databaseDropped;

    public ApiFixture()
    {
        var prefix = Environment.GetEnvironmentVariable("SAURU_TEST_DB_PREFIX") ?? "sauru_tests";
        if (!Regex.IsMatch(prefix, "^[a-zA-Z_][a-zA-Z0-9_]{0,40}$"))
            throw new InvalidOperationException("SAURU_TEST_DB_PREFIX inválido.");

        var password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "sauru_dev";
        var portSetting = Environment.GetEnvironmentVariable("SAURU_TEST_DB_PORT") ?? "5441";
        if (!int.TryParse(portSetting, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("SAURU_TEST_DB_PORT inválida.");

        _databaseName = $"{prefix}_{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 13, 60)].ToLowerInvariant();
        _connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = Environment.GetEnvironmentVariable("SAURU_TEST_DB_HOST") ?? "localhost",
            Port = port,
            Database = _databaseName,
            Username = "sauru",
            Password = password,
            SearchPath = "sauru"
        }.ConnectionString;

        RecreateAndSeedDatabase();
    }

    private void RecreateAndSeedDatabase()
    {
        using (var server = new NpgsqlConnection(
                   new NpgsqlConnectionStringBuilder(_connectionString)
                   {
                       Database = "postgres",
                       SearchPath = null
                   }.ConnectionString))
        {
            server.Open();
            server.Execute($"DROP DATABASE IF EXISTS {_databaseName} WITH (FORCE)");
            server.Execute($"CREATE DATABASE {_databaseName}");
        }

        try
        {
            SchemaMigrator.ApplyAsync(_connectionString, SchemaMigrator.LocateInitDirectory())
                .GetAwaiter()
                .GetResult();
            SeedLightweightRegionalData();
        }
        catch
        {
            DropDatabase();
            throw;
        }
    }

    private void SeedLightweightRegionalData()
    {
        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        // Reference tables (CNES & CID-10)
        conn.Execute("""
            INSERT INTO sauru.bed_group_ref (bed_group_code, description) VALUES
              ('2', 'Clínico'),
              ('3', 'Complementar / UTI')
            ON CONFLICT DO NOTHING;

            INSERT INTO sauru.bed_type_ref (bed_type_code, description) VALUES
              ('33', 'Clínica Geral'),
              ('41', 'Clínica Médica'),
              ('75', 'UTI Adulto - Tipo II')
            ON CONFLICT DO NOTHING;

            INSERT INTO sauru.cid10_chapter_ref (chapter, description, cid_range) VALUES
              ('I', 'Algumas doenças infecciosas e parasitárias', 'A00-B99'),
              ('IX', 'Doenças do aparelho circulatório', 'I00-I99'),
              ('X', 'Doenças do aparelho respiratório', 'J00-J99'),
              ('XIX', 'Lesões, envenenamento e causas externas', 'S00-T98')
            ON CONFLICT DO NOTHING;
            """);

        // Real SC municipalities: CIR 42008 (Meio Oeste) + CIR 42009 (Alto Vale do Rio do Peixe)
        conn.Execute("""
            INSERT INTO sauru.municipality
              (ibge6, ibge7, name, health_region_code, health_region_name, macro_region_code, macro_region_name,
               latitude, longitude, altitude_m, area_km2, is_capital)
            VALUES
              ('420360', '4203600', 'Campos Novos', '42008', 'Meio Oeste', '4217', 'MEIO OESTE', -27.399053, -51.223673, 934, 1717.697, FALSE),
              ('420900', '4209003', 'Joaçaba',      '42008', 'Meio Oeste', '4217', 'MEIO OESTE', -27.173945, -51.506690, 522,  241.637, FALSE),
              ('421930', '4219309', 'Videira',      '42009', 'Alto Vale do Rio do Peixe', '4217', 'MEIO OESTE', -27.006129, -51.151705, 750, 384.127, FALSE),
              ('420480', '4204806', 'Curitibanos',  '42009', 'Alto Vale do Rio do Peixe', '4217', 'MEIO OESTE', -27.282983, -50.582601, 987, 949.865, FALSE),
              ('420300', '4203006', 'Caçador',      '42009', 'Alto Vale do Rio do Peixe', '4217', 'MEIO OESTE', -26.775348, -51.019035, 920, 983.424, FALSE)
            ON CONFLICT DO NOTHING;
            """);

        // Population (IBGE)
        conn.Execute("""
            INSERT INTO sauru.population (ibge6, ibge7, year, population, source) VALUES
              ('420360', '4203600', 2026, 36932, 'Estimativa IBGE'),
              ('420900', '4209003', 2026, 30146, 'Estimativa IBGE'),
              ('421930', '4219309', 2026, 55466, 'Estimativa IBGE'),
              ('420480', '4204806', 2026, 40045, 'Estimativa IBGE'),
              ('420300', '4203006', 2026, 73720, 'Estimativa IBGE')
            ON CONFLICT DO NOTHING;
            """);

        // Real Haversine distances (km)
        conn.Execute("""
            INSERT INTO sauru.municipality_distance (origin_ibge6, destination_ibge6, distance_km) VALUES
              ('420360', '420900', 37.5), ('420900', '420360', 37.5),
              ('420360', '421930', 44.3), ('421930', '420360', 44.3),
              ('420360', '420480', 64.6), ('420480', '420360', 64.6),
              ('420360', '420300', 72.3), ('420300', '420360', 72.3),
              ('420900', '421930', 39.8), ('421930', '420900', 39.8),
              ('420900', '420300', 65.6), ('420300', '420900', 65.6),
              ('420900', '420480', 92.2), ('420480', '420900', 92.2),
              ('421930', '420300', 28.8), ('420300', '421930', 28.8),
              ('421930', '420480', 64.2), ('420480', '421930', 64.2),
              ('420480', '420300', 71.1), ('420300', '420480', 71.1)
            ON CONFLICT DO NOTHING;
            """);

        // Real CNES Establishments (7-digit strings preserving leading zeros)
        conn.Execute("""
            INSERT INTO sauru.establishment
              (cnes, ibge6, trade_name, legal_name, unit_type_code, unit_type, has_hospital_care, active)
            VALUES
              ('2379767', '420360', 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO', 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO', '05', 'HOSPITAL GERAL', TRUE, TRUE),
              ('2560771', '420900', 'HOSPITAL UNIVERSITARIO SANTA TEREZINHA', 'HOSPITAL UNIVERSITARIO SANTA TEREZINHA', '05', 'HOSPITAL GERAL', TRUE, TRUE),
              ('3039250', '420900', 'HOSPITAL SAO MIGUEL IMAS', 'HOSPITAL SAO MIGUEL IMAS', '05', 'HOSPITAL GERAL', TRUE, TRUE),
              ('2302500', '421930', 'HOSPITAL SALVATORIANO DIVINO SALVADOR', 'HOSPITAL SALVATORIANO DIVINO SALVADOR', '05', 'HOSPITAL GERAL', TRUE, TRUE),
              ('2302101', '420480', 'HOSPITAL HELIO ANJOS ORTIZ', 'HOSPITAL HELIO ANJOS ORTIZ', '05', 'HOSPITAL GERAL', TRUE, TRUE),
              ('2301830', '420300', 'HOSPITAL MAICE', 'HOSPITAL MAICE', '05', 'HOSPITAL GERAL', TRUE, TRUE)
            ON CONFLICT DO NOTHING;
            """);

        // Monthly SUS beds across 2026-04 .. 2026-06 (Campos Novos 10 UTI + 28 clinical; Joaçaba 40 UTI + 91 clinical)
        foreach (var month in new[] { "2026-04", "2026-05", "2026-06" })
        {
            conn.Execute("""
                INSERT INTO sauru.monthly_bed
                  (reference_month, cnes, ibge6, bed_group_code, bed_type_code, existing_beds, sus_beds, non_sus_beds)
                VALUES
                  (@month, '2379767', '420360', '3', '75', 10, 10, 0),
                  (@month, '2379767', '420360', '2', '33', 32, 26, 6),
                  (@month, '2379767', '420360', '2', '41',  2,  2, 0),
                  (@month, '2560771', '420900', '3', '75', 20, 20, 0),
                  (@month, '2560771', '420900', '2', '33', 80, 73, 7),
                  (@month, '3039250', '420900', '3', '75', 20, 20, 0),
                  (@month, '3039250', '420900', '2', '33', 20, 18, 2),
                  (@month, '2302500', '421930', '3', '75', 18, 18, 0),
                  (@month, '2302500', '421930', '2', '33', 57, 53, 4),
                  (@month, '2302101', '420480', '3', '75',  8,  8, 0),
                  (@month, '2302101', '420480', '2', '33', 34, 24, 10),
                  (@month, '2301830', '420300', '3', '75', 20, 20, 0),
                  (@month, '2301830', '420300', '2', '33', 26, 20, 6)
                ON CONFLICT DO NOTHING;
                """, new { month });
        }

        // Monthly admissions (SIH/SUS):
        // June 2026: Campos Novos icu_days=259 -> round(259/30)=9/10 (90.0% Critical)
        //            Joaçaba icu_days=772 -> round(772/30)=26/40 (65.0% Normal)
        //            Videira icu_days=450 -> 15/18 (83.3% Attention)
        //            Curitibanos icu_days=422 -> clamped 8/8 (100.0% Critical)
        //            Caçador icu_days=446 -> 15/20 (75.0% Attention)
        conn.Execute("""
            INSERT INTO sauru.monthly_admission
              (reference_month, ibge6, cid_chapter, care_character, admissions, icu_admissions, patient_days, icu_days, deaths, total_value)
            VALUES
              -- Historical same-month series for RN-05 forecast (2024-06, 2025-06)
              ('2024-06', '420360', 'X',   'urgencia', 220, 14, 620, 190,  8, 210000.00),
              ('2024-06', '420360', 'IX',  'urgencia', 160,  8, 430,  40,  5, 160000.00),
              ('2025-06', '420360', 'X',   'urgencia', 240, 16, 680, 200,  9, 230000.00),
              ('2025-06', '420360', 'IX',  'urgencia', 170,  9, 450,  45,  6, 175000.00),
              ('2024-06', '420900', 'X',   'urgencia', 680, 40, 2150, 420, 22, 740000.00),
              ('2024-06', '420900', 'IX',  'urgencia', 580, 32, 1800, 300, 18, 690000.00),
              ('2025-06', '420900', 'X',   'urgencia', 710, 42, 2250, 430, 24, 780000.00),
              ('2025-06', '420900', 'IX',  'urgencia', 600, 34, 1900, 315, 19, 710000.00),

              -- Recent trend months (2026-04, 2026-05)
              ('2026-04', '420360', 'X',   'urgencia', 230, 15, 630, 185,  8, 225000.00),
              ('2026-04', '420360', 'IX',  'urgencia', 165,  9, 440,  45,  5, 170000.00),
              ('2026-05', '420360', 'X',   'urgencia', 248, 17, 680, 200,  9, 240000.00),
              ('2026-05', '420360', 'IX',  'urgencia', 172, 10, 460,  48,  6, 182000.00),
              ('2026-04', '420900', 'X',   'urgencia', 700, 41, 2200, 415, 21, 760000.00),
              ('2026-04', '420900', 'IX',  'urgencia', 600, 33, 1920, 320, 18, 705000.00),
              ('2026-05', '420900', 'X',   'urgencia', 725, 43, 2300, 425, 23, 790000.00),
              ('2026-05', '420900', 'IX',  'urgencia', 615, 35, 1980, 330, 19, 725000.00),

              -- Reference month 2026-06 (Campos Novos total icu_days=259, admissions=439, patient_days=1197)
              ('2026-06', '420360', 'X',   'urgencia', 195, 14, 540, 140,  7, 215000.00),
              ('2026-06', '420360', 'IX',  'urgencia', 124,  9, 347,  75,  5, 165000.00),
              ('2026-06', '420360', 'XIX', 'urgencia',  72,  4, 190,  32,  2,  98000.00),
              ('2026-06', '420360', 'I',   'urgencia',  48,  2, 120,  12,  1,  62000.00),

              -- Reference month 2026-06 (Joaçaba total icu_days=772, admissions=1385, patient_days=4395)
              ('2026-06', '420900', 'X',   'urgencia', 540, 34, 1750, 340, 19, 680000.00),
              ('2026-06', '420900', 'IX',  'urgencia', 455, 28, 1445, 262, 16, 610000.00),
              ('2026-06', '420900', 'XIX', 'urgencia', 240, 12,  750, 110,  7, 310000.00),
              ('2026-06', '420900', 'I',   'urgencia', 150,  6,  450,  60,  4, 195000.00),

              -- Reference month 2026-06 (CIR 42009: Videira, Curitibanos, Caçador)
              ('2026-06', '421930', 'X',   'urgencia', 575, 36, 2264, 450, 20, 740000.00),
              ('2026-06', '420480', 'X',   'urgencia', 575, 34, 2747, 422, 21, 710000.00),
              ('2026-06', '420300', 'X',   'urgencia', 449, 32, 1966, 446, 17, 650000.00)
            ON CONFLICT DO NOTHING;
            """);

        // Additional months exercise coverage by bed type, explicit zeros and missing rows.
        conn.Execute("""
            INSERT INTO sauru.monthly_bed
              (reference_month, cnes, ibge6, bed_group_code, bed_type_code, existing_beds, sus_beds, non_sus_beds)
            VALUES
              ('2026-07', '2379767', '420360', '3', '75', 10, 10, 0),
              ('2026-07', '2560771', '420900', '3', '75', 20, 20, 0),
              ('2026-08', '2379767', '420360', '2', '33', 32, 26, 6),
              ('2026-09', '2379767', '420360', '3', '75', 10, 10, 0),
              ('2026-10', '2379767', '420360', '3', '75', 10, 0, 10),
              ('2027-01', '2379767', '420360', '3', '75', 10, 10, 0),
              ('2027-01', '2560771', '420900', '3', '75', 40, 40, 0)
            ON CONFLICT DO NOTHING;

            INSERT INTO sauru.monthly_admission
              (reference_month, ibge6, cid_chapter, care_character, admissions, icu_admissions, patient_days, icu_days, deaths, total_value)
            VALUES
              ('2026-07', '420360', 'X', 'urgencia', 0, 0, 0, 0, 0, 0),
              ('2026-08', '420360', 'X', 'urgencia', 1, 0, 4, 0, 0, 0),
              ('2026-09', '420900', 'X', 'urgencia', 1, 1, 4, 2, 0, 0),
              ('2026-10', '420360', 'X', 'urgencia', 1, 1, 4, 2, 0, 0),
              ('2027-01', '420360', 'X', 'urgencia', 240, 60, 1200, 279, 0, 0),
              ('2027-01', '420900', 'X', 'urgencia', 540, 90, 2200, 806, 0, 0)
            ON CONFLICT DO NOTHING;
        """);

        // Patient flows (SIH/SUS)
        conn.Execute("""
            INSERT INTO sauru.patient_flow
              (reference_month, residence_ibge6, hospitalization_ibge6, admissions, patient_days, total_value)
            VALUES
              ('2026-06', '420360', '420900',  50,  194, 173077.06),
              ('2026-06', '420360', '420360', 221,  823, 311765.89),
              ('2026-06', '420360', '420480',  13,  145,  81562.36),
              ('2026-06', '420360', '420300',   9,   31,  54628.87),
              ('2026-06', '420900', '420900', 620, 2100, 820000.00)
            ON CONFLICT DO NOTHING;
            """);

        // Data ingestion log (RN-10)
        conn.Execute("""
            INSERT INTO sauru.data_ingestion_log
              (dataset_name, source_name, period_label, record_count, status, loaded_at)
            VALUES
              ('municipios.csv', 'IBGE / DATASUS', '2026', 5, 'Completo', NOW()),
              ('estabelecimentos.csv', 'CNES', '2026-06', 6, 'Completo', NOW()),
              ('leitos_mensal.csv', 'CNES', '2026-04 — 2026-06', 39, 'Completo', NOW()),
              ('internacoes_mensal.csv', 'SIH/SUS', '2024-06 — 2026-06', 27, 'Completo', NOW()),
              ('fluxo_pacientes.csv', 'SIH/SUS', '2026-06', 5, 'Completo', NOW())
            ON CONFLICT DO NOTHING;
            """);
    }

    private void DropDatabase()
    {
        if (Interlocked.Exchange(ref _databaseDropped, 1) != 0)
            return;

        using var server = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(_connectionString)
            {
                Database = "postgres",
                SearchPath = null
            }.ConnectionString);
        server.Open();
        server.Execute($"DROP DATABASE IF EXISTS {_databaseName} WITH (FORCE)");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseSetting("ConnectionStrings:Sauru", _connectionString)
            .UseSetting("Jwt:Key", "sauru-integration-test-jwt-secret-key-at-least-32-bytes!")
            .UseSetting("RateLimits:LoginPerMinute", "1000")
            .UseSetting("Manager:Login", ManagerLogin)
            .UseSetting("Manager:Email", ManagerEmail)
            .UseSetting("Manager:Password", ManagerPassword)
            .UseSetting("Llm:ApiKey", "")
            .UseSetting("Sauru:DefaultRegion", "42008")
            .UseSetting("Sauru:DefaultMonth", "2026-06");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) DropDatabase();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        DropDatabase();
    }

    public HttpClient CreateAnonymousClient() => CreateClient();

    public async Task<HttpClient> AuthenticatedClientAsync(
        string? login = null,
        string? password = null)
    {
        var effectiveLogin = login ?? ManagerLogin;
        var effectivePassword = password ?? ManagerPassword;

        if (!_tokens.TryGetValue(effectiveLogin, out var token))
        {
            var response = await CreateClient().PostAsJsonAsync(
                "/auth/login",
                new LoginRequest(effectiveLogin, effectivePassword));
            response.EnsureSuccessStatusCode();
            var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
            token = payload?.Token ?? throw new InvalidOperationException("Login não retornou token JWT.");
            _tokens[effectiveLogin] = token;
        }

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public Task<HttpClient> StandardUserClientAsync() =>
        AuthenticatedClientAsync(StandardUserLogin, StandardUserPassword);

    public async Task<HttpClient> LoginFreshClientAsync(
        string? login = null,
        string? password = null)
    {
        var effectiveLogin = login ?? ManagerLogin;
        var effectivePassword = password ?? ManagerPassword;

        var response = await CreateClient().PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(effectiveLogin, effectivePassword));
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        var token = payload?.Token ?? throw new InvalidOperationException("Login não retornou token JWT.");

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public void ClearCachedTokens() => _tokens.Clear();

    public async Task<T?> SqlAsync<T>(string sql, object? parameters = null)
    {
        await using var conn = await Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        return await conn.ExecuteScalarAsync<T>(sql, parameters);
    }
}

[CollectionDefinition("sauru-api")]
public class SauruApiCollection : ICollectionFixture<ApiFixture>;
