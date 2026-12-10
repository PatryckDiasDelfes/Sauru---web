using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class UsersEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/users", async (
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            Results.Ok(await usersService.ListAsync(currentUser.Id, ct)))
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Lista usuários visíveis nas Regiões de Saúde administradas pelo gestor");

        app.MapGet("/users/support", async (
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            Results.Ok(await usersService.GetSupportAsync(currentUser.Id, ct)))
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Retorna catálogo de módulos, funções, CIRs administradas e perfis para gestão de usuários");

        app.MapGet("/users/{id:long}", async (
                long id,
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            Results.Ok(await usersService.GetByIdAsync(currentUser.Id, id, ct)))
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Retorna o cadastro detalhado do usuário com seus módulos por CIR e funções");

        app.MapPost("/users", async (
                CreateUserRequest request,
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            {
                var created = await usersService.CreateAsync(currentUser.Id, request, ct);
                return Results.Created($"/users/{created.Id}", created);
            })
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Cria novo usuário com senha inicial e permissões granulares");

        app.MapPut("/users/{id:long}", async (
                long id,
                UpdateUserRequest request,
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            {
                await usersService.UpdateAsync(currentUser.Id, id, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Atualiza dados cadastrais e permissões do usuário");

        app.MapPut("/users/{id:long}/status", async (
                long id,
                UpdateUserStatusRequest request,
                CurrentUser currentUser,
                UsersService usersService,
                CancellationToken ct) =>
            {
                await usersService.UpdateStatusAsync(currentUser.Id, id, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Users")
            .WithSummary("Ativa ou inativa o usuário e revoga imediatamente sua sessão ativa");
    }
}
