using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class AuthEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
                LoginRequest request,
                AuthService authService,
                CancellationToken ct) =>
            Results.Ok(await authService.LoginAsync(request, ct)))
            .AllowAnonymous()
            .RequireRateLimiting("login")
            .WithTags("Auth")
            .WithSummary("Autentica o gestor regional por login ou e-mail e devolve o token JWT");

        app.MapPost("/auth/logout", async (
                CurrentUser currentUser,
                AuthService authService,
                CancellationToken ct) =>
            {
                await authService.LogoutAsync(currentUser.Id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Auth")
            .WithSummary("Encerra a sessão ativa no servidor e invalida imediatamente tokens anteriores");

        app.MapGet("/auth/me", async (
                CurrentUser currentUser,
                AuthService authService,
                CancellationToken ct) =>
            Results.Ok(await authService.GetProfileAsync(currentUser.Id, ct)))
            .RequireAuthorization()
            .WithTags("Auth")
            .WithSummary("Retorna o perfil do gestor regional autenticado");
    }
}
