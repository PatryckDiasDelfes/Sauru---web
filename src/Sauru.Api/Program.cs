using System.Text;
using System.Threading.RateLimiting;
using Carter;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;
using Sauru.Api.Data;
using Sauru.Api.Infra;
using Sauru.Api.Services;

DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Sauru") ?? string.Empty;

// ============================================================================
// CLI Commands: --migrate and --ingest (exit without booting HTTP server)
// ============================================================================
var runMigrate = args.Contains("--migrate", StringComparer.OrdinalIgnoreCase);
var runIngest = args.Contains("--ingest", StringComparer.OrdinalIgnoreCase);
var forceIngest = args.Contains("--force-ingest", StringComparer.OrdinalIgnoreCase);

if (runMigrate || runIngest)
{
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("Configure ConnectionStrings:Sauru para executar --migrate ou --ingest.");

    string? customInitDir = null;
    string? customDataDir = null;
    foreach (var arg in args)
    {
        if (arg.StartsWith("--init-dir=", StringComparison.OrdinalIgnoreCase))
            customInitDir = arg["--init-dir=".Length..];
        else if (arg.StartsWith("--data-dir=", StringComparison.OrdinalIgnoreCase))
            customDataDir = arg["--data-dir=".Length..];
    }

    if (runMigrate)
    {
        var initDirectory = SchemaMigrator.LocateInitDirectory(customInitDir);
        var applied = await SchemaMigrator.ApplyAsync(connectionString, initDirectory);
        Console.WriteLine($"Migrações concluídas: {applied} aplicadas ({initDirectory}).");

        await using var dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
        var cache = new SessionCache();
        var authRepository = new AuthRepository(dataSource, cache);
        var permissionsRepository = new PermissionsRepository(dataSource, new AuditLogger(dataSource));
        var authService = new AuthService(authRepository, permissionsRepository, new TokenService(builder.Configuration), cache);
        await authService.EnsureDefaultManagerAsync(builder.Configuration);
    }

    if (runIngest)
    {
        await using var dataSource = new NpgsqlDataSourceBuilder(connectionString).Build();
        using var loggerFactory = LoggerFactory.Create(logging => logging.AddConsole());
        var ingestionService = new DataIngestionService(
            dataSource,
            builder.Configuration,
            loggerFactory.CreateLogger<DataIngestionService>());

        var dataDirectory = DataIngestionService.LocateDataDirectory(
            customDataDir ?? builder.Configuration["Sauru:DataDirectory"]);
        var summary = await ingestionService.IngestDirectoryAsync(dataDirectory, forceReload: forceIngest);

        Console.WriteLine(
            $"Ingestão concluída: {summary.TotalRecords:N0} registros totais ({summary.TablesLoaded} tabelas carregadas) em {summary.CompletedAt:O}.");
    }

    return;
}

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Sauru para iniciar a API.");

var jwtKey = TokenService.ResolveSigningKeyValue(builder.Configuration);
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Configure Jwt:Key com pelo menos 32 bytes (variável JWT_KEY no Docker).");

// ============================================================================
// Dependency Injection
// ============================================================================
builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString).Build());
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(new SessionCache());
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<AuthRepository>();
builder.Services.AddScoped<HealthRepository>();
builder.Services.AddScoped<AuditLogger>();
builder.Services.AddScoped<PermissionsRepository>();
builder.Services.AddScoped<UsersRepository>();
builder.Services.AddScoped<DataIngestionService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AccessControlService>();
builder.Services.AddScoped<PermissionsService>();
builder.Services.AddScoped<UsersService>();
builder.Services.AddScoped<IForecastService, ForecastService>();
builder.Services.AddScoped<ISimulationService, SimulationService>();
builder.Services.AddScoped<AgentOrchestratorService>();
builder.Services.AddHttpClient(AgentOrchestratorService.LlmHttpClientName);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCarter();

// ============================================================================
// Authentication & Authorization (Fallback requires authenticated user)
// ============================================================================
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = TokenService.BuildValidationParameters(builder.Configuration);
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var rawId = principal?.GetUserIdOrNull();
                var stamp = principal?.GetStampOrNull();

                if (!long.TryParse(rawId, out var userId) || string.IsNullOrWhiteSpace(stamp))
                {
                    context.Fail("Sessão encerrada.");
                    return;
                }

                var authRepository = context.HttpContext.RequestServices.GetRequiredService<AuthRepository>();
                if (!await authRepository.ValidateSessionAsync(userId, stamp, context.HttpContext.RequestAborted))
                {
                    context.Fail("Sessão encerrada.");
                }
            }
        };
    });

// ============================================================================
// Forwarded Headers (Reverse Proxy)
// ============================================================================
var trustedNetworks = (builder.Configuration["Proxy:TrustedNetworks"] ?? string.Empty)
    .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(System.Net.IPNetwork.Parse)
    .ToArray();

if (trustedNetworks.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var network in trustedNetworks)
            options.KnownIPNetworks.Add(network);
    });
}

// ============================================================================
// CORS (Local Dev / Configured Origins)
// ============================================================================
var configuredCorsOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("LocalDev", policy =>
    {
        if (configuredCorsOrigins.Length > 0)
        {
            policy.WithOrigins(configuredCorsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy.SetIsOriginAllowed(origin =>
                Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.Equals("127.0.0.1", StringComparison.Ordinal)))
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

// ============================================================================
// Rate Limiter ("login" policy)
// ============================================================================
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:LoginPerMinute", 20),
            Window = TimeSpan.FromMinutes(1)
        }));
});

var app = builder.Build();

// ============================================================================
// Optional Startup Auto-Migration, Default Manager Sync & Auto-Ingestion
// ============================================================================
if (builder.Configuration.GetValue("Startup:AutoMigrate", false))
{
    var initDirectory = SchemaMigrator.LocateInitDirectory();
    var appliedMigrations = await SchemaMigrator.ApplyAsync(connectionString, initDirectory);
    app.Logger.LogInformation("Migrações SQL verificadas em {InitDir} ({Applied} nova(s) aplicada(s)).", initDirectory, appliedMigrations);
}

using (var scope = app.Services.CreateScope())
{
    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    await authService.EnsureDefaultManagerAsync(builder.Configuration);

    if (builder.Configuration.GetValue("Startup:AutoIngest", false))
    {
        var ingestionService = scope.ServiceProvider.GetRequiredService<DataIngestionService>();
        if (!await ingestionService.HasLoadedDataAsync())
        {
            var dataDirectory = DataIngestionService.LocateDataDirectory(builder.Configuration["Sauru:DataDirectory"]);
            if (Directory.EnumerateFiles(dataDirectory, "*.csv", SearchOption.AllDirectories).Any())
            {
                var summary = await ingestionService.IngestDirectoryAsync(dataDirectory);
                app.Logger.LogInformation(
                    "Ingestão automática concluída: {TotalRecords} registros carregados ({TablesLoaded} tabela(s)).",
                    summary.TotalRecords,
                    summary.TablesLoaded);
            }
            else
            {
                app.Logger.LogInformation("Nenhum CSV encontrado em {DataDirectory}. Ingestão automática adiada.", dataDirectory);
            }
        }
        else
        {
            app.Logger.LogInformation("Carga histórica SUS já presente no PostgreSQL; mantendo dados existentes.");
        }
    }
}

// ============================================================================
// HTTP Pipeline
// ============================================================================
if (trustedNetworks.Length > 0)
    app.UseForwardedHeaders();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || configuredCorsOrigins.Length > 0)
    app.UseCors("LocalDev");

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapCarter();

app.Run();

public partial class Program;
