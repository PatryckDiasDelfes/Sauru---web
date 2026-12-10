using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class PermissionsEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/permissions/catalog", async (
                CurrentUser currentUser,
                PermissionsService permissionsService,
                CancellationToken ct) =>
            Results.Ok(await permissionsService.GetCatalogAsync(currentUser.Id, ct)))
            .RequireAuthorization()
            .WithTags("Permissions")
            .WithSummary("Retorna o catálogo oficial de módulos, funções e CIRs administradas pelo gestor");

        app.MapGet("/permissions/users/{id:long}", async (
                long id,
                CurrentUser currentUser,
                PermissionsService permissionsService,
                CancellationToken ct) =>
            Results.Ok(await permissionsService.GetUserPermissionsAsync(currentUser.Id, id, ct)))
            .RequireAuthorization()
            .WithTags("Permissions")
            .WithSummary("Retorna a matriz atual de módulos por CIR e funções de um usuário");

        app.MapPut("/permissions/users/{id:long}", async (
                long id,
                UserPermissionsDto request,
                CurrentUser currentUser,
                PermissionsService permissionsService,
                CancellationToken ct) =>
            {
                await permissionsService.SaveUserPermissionsAsync(currentUser.Id, id, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Permissions")
            .WithSummary("Substitui a matriz de módulos por CIR e funções de um usuário com registro em auditoria");

        app.MapPost("/permissions/copy", async (
                CopyPermissionsRequest request,
                CurrentUser currentUser,
                PermissionsService permissionsService,
                CancellationToken ct) =>
            {
                await permissionsService.CopyPermissionsAsync(currentUser.Id, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Permissions")
            .WithSummary("Copia permissões de um usuário de origem para um ou mais destinos (igualar ou somar)");

        app.MapPost("/permissions/bulk", async (
                BulkPermissionsRequest request,
                CurrentUser currentUser,
                PermissionsService permissionsService,
                CancellationToken ct) =>
            {
                await permissionsService.ApplyBulkPermissionsAsync(currentUser.Id, request, ct);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithTags("Permissions")
            .WithSummary("Libera ou retira módulos/CIRs e funções para múltiplos usuários em lote");
    }
}
