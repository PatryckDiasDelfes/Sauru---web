var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/db", async () =>
{
    var cs = builder.Configuration.GetConnectionString("Default");
    await using var conn = new Npgsql.NpgsqlConnection(cs);
    await conn.OpenAsync();
    return Results.Ok(new { banco = "conectado" });
});

app.Run();
