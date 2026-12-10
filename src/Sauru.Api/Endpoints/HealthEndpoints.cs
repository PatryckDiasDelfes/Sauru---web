using Carter;
using Sauru.Api.Data;

namespace Sauru.Api.Endpoints;

public class HealthEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (HealthRepository healthRepository, CancellationToken ct) =>
            {
                var status = await healthRepository.CheckHealthAsync(ct);
                return string.Equals(status.Database, "ok", StringComparison.OrdinalIgnoreCase)
                    ? Results.Ok(status)
                    : Results.Json(status, statusCode: StatusCodes.Status503ServiceUnavailable);
            })
            .AllowAnonymous()
            .WithTags("Health")
            .WithSummary("Verifica conectividade com o PostgreSQL e status da carga de dados SUS");

        app.MapGet("/health/live", () =>
            Results.Ok(new { status = "ok", checked_at = DateTime.UtcNow }))
            .AllowAnonymous()
            .WithTags("Health")
            .WithSummary("Verifica se o processo da API está ativo");
    }
}
