using System.Net;
using System.Net.Http.Json;
using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Tests.Integration;

[Collection("sauru-api")]
public class UsersAndPermissionsTests(ApiFixture fixture)
{
    private const string MeioOesteRegion = "42008";
    private const string RestrictedRegion = "42016";

    private static string UniqueSuffix() => Guid.NewGuid().ToString("N")[..8];

    private static async Task<UserDetailDto> CreateTestUserAsync(
        HttpClient managerClient,
        string prefix,
        string password,
        IReadOnlyList<ModulePermissionInput>? modules = null,
        IReadOnlyList<long>? functions = null)
    {
        var suffix = UniqueSuffix();
        var request = new CreateUserRequest(
            Name: $"{prefix} Teste {suffix}",
            Login: $"{prefix.ToLowerInvariant()}.{suffix}",
            Email: $"{prefix.ToLowerInvariant()}.{suffix}@saude.sc.gov.br",
            Role: UserRoles.StandardUser,
            Password: password,
            DefaultRegionCode: MeioOesteRegion,
            Modules: modules ?? [new ModulePermissionInput(MeioOesteRegion, AppModules.Overview)],
            Functions: functions ?? []);

        var response = await managerClient.PostAsJsonAsync("/users", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<UserDetailDto>();
        Assert.NotNull(created);
        return created!;
    }

    [Fact]
    public async Task AuthMe_ReturnsAll7ModulesAcross17RegionsAnd7FunctionsForManager_AndOnlyOverview42008ForStandardUser()
    {
        var managerClient = await fixture.AuthenticatedClientAsync();
        var managerMeResponse = await managerClient.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.OK, managerMeResponse.StatusCode);
        var managerProfile = await managerMeResponse.Content.ReadFromJsonAsync<ManagerProfileDto>();
        Assert.NotNull(managerProfile);
        Assert.Equal(UserRoles.RegionalManager, managerProfile!.Role);
        Assert.NotNull(managerProfile.Permissions);
        Assert.NotNull(managerProfile.Functions);

        var managerModuleIds = managerProfile.Permissions!.Select(p => p.ModuleId).Distinct().ToHashSet();
        var managerRegionCodes = managerProfile.Permissions.Select(p => p.HealthRegionId).Distinct().ToHashSet();
        Assert.Equal(7, managerModuleIds.Count);
        Assert.All(AppModules.AllIds, id => Assert.Contains(id, managerModuleIds));
        Assert.Equal(17, managerRegionCodes.Count);
        Assert.Equal(7 * 17, managerProfile.Permissions.Count);

        Assert.Equal(7, managerProfile.Functions!.Count);
        Assert.All(AppFunctions.AllIds, id => Assert.Contains(id, managerProfile.Functions));

        var standardClient = await fixture.StandardUserClientAsync();
        var standardMeResponse = await standardClient.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.OK, standardMeResponse.StatusCode);
        var standardProfile = await standardMeResponse.Content.ReadFromJsonAsync<ManagerProfileDto>();
        Assert.NotNull(standardProfile);
        Assert.Equal(ApiFixture.StandardUserLogin, standardProfile!.Login);
        Assert.Equal(UserRoles.StandardUser, standardProfile.Role);
        Assert.Equal(MeioOesteRegion, standardProfile.DefaultRegionCode);
        Assert.NotNull(standardProfile.Permissions);
        Assert.NotNull(standardProfile.Functions);

        var onlyGrant = Assert.Single(standardProfile.Permissions!);
        Assert.Equal(MeioOesteRegion, onlyGrant.HealthRegionId);
        Assert.Equal(AppModules.Overview, onlyGrant.ModuleId);
        Assert.Equal("overview", onlyGrant.ModuleCode);
        Assert.Empty(standardProfile.Functions!);
    }

    [Fact]
    public async Task GetRegions_ForStandardUser_ReturnsOnlyRegion42008()
    {
        var standardClient = await fixture.StandardUserClientAsync();

        var response = await standardClient.GetAsync("/regions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var regions = await response.Content.ReadFromJsonAsync<List<RegionSummaryDto>>();
        Assert.NotNull(regions);
        var onlyRegion = Assert.Single(regions!);
        Assert.Equal(MeioOesteRegion, onlyRegion.RegionId);
    }

    [Fact]
    public async Task StandardUser_CanAccessOverview42008_ButReceives403OnUnauthorizedRegionsModulesAndActions()
    {
        var standardClient = await fixture.StandardUserClientAsync();

        var allowedOverview = await standardClient.GetAsync(
            $"/regions/{MeioOesteRegion}/overview?bedType=uti_adulto&month=2026-06");
        Assert.Equal(HttpStatusCode.OK, allowedOverview.StatusCode);

        // Unauthorized region
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync($"/regions/{RestrictedRegion}/overview?bedType=uti_adulto&month=2026-06")).StatusCode);

        // Unauthorized modules / screens
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync($"/regions/{MeioOesteRegion}/forecasts?municipalityId=420360&bedType=uti_adulto&month=2026-06")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync("/municipalities/420360?bedType=uti_adulto&month=2026-06")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync("/municipalities/420360/receivers?bedType=uti_adulto&month=2026-06")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync("/data/governance")).StatusCode);

        // Unauthorized operational functions
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.PostAsJsonAsync(
                "/simulations/transfer",
                new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 2, "2026-06"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "approved", "2026-06", "Teste"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.GetAsync("/transfers/decisions")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.PostAsync("/demo/reset", content: null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await standardClient.PostAsJsonAsync(
                "/agent/chat",
                new AgentChatRequest("Qual a situação da região 42008?", MeioOesteRegion, "2026-06", BedTypes.AdultIcu))).StatusCode);

        // Unauthorized user/permission management endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await standardClient.GetAsync("/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await standardClient.GetAsync("/permissions/catalog")).StatusCode);
    }

    [Fact]
    public async Task Manager_UserLifecycle_SelfProtectionReturns422_AndDeactivationImmediatelyRevokesJwt()
    {
        var managerClient = await fixture.AuthenticatedClientAsync();

        var meResponse = await managerClient.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var managerProfile = await meResponse.Content.ReadFromJsonAsync<ManagerProfileDto>();
        Assert.NotNull(managerProfile);
        var managerId = managerProfile!.Id;

        // 1. Create new user (201 Created)
        const string initialPassword = "Usuario@2026";
        var created = await CreateTestUserAsync(managerClient, "analista", initialPassword);
        Assert.True(created.Id > 0);
        Assert.True(created.Active);
        Assert.Equal(MeioOesteRegion, created.DefaultRegionCode);
        Assert.Single(created.Modules);
        Assert.Empty(created.Functions);

        // 2. List users (GET /users)
        var listResponse = await managerClient.GetAsync("/users");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var users = await listResponse.Content.ReadFromJsonAsync<List<UserSummaryDto>>();
        Assert.NotNull(users);
        Assert.Contains(users!, u => u.Id == created.Id && u.Login == created.Login);

        // 3. Get user detail (GET /users/{id})
        var detailResponse = await managerClient.GetAsync($"/users/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var detail = await detailResponse.Content.ReadFromJsonAsync<UserDetailDto>();
        Assert.NotNull(detail);
        Assert.Equal(created.Email, detail!.Email);

        // 4. Edit user (PUT /users/{id})
        var updatedModules = new[]
        {
            new ModulePermissionInput(MeioOesteRegion, AppModules.Overview),
            new ModulePermissionInput(MeioOesteRegion, AppModules.Map)
        };
        var updateResponse = await managerClient.PutAsJsonAsync(
            $"/users/{created.Id}",
            new UpdateUserRequest(
                Name: "Analista Regional Editado",
                Login: created.Login,
                Email: created.Email,
                Role: UserRoles.StandardUser,
                DefaultRegionCode: MeioOesteRegion,
                Password: null,
                Modules: updatedModules,
                Functions: []));
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var afterEdit = await managerClient.GetFromJsonAsync<UserDetailDto>($"/users/{created.Id}");
        Assert.NotNull(afterEdit);
        Assert.Equal("Analista Regional Editado", afterEdit!.Name);
        Assert.Equal(2, afterEdit.Modules.Count);

        // 5. Self-protection: cannot edit own permissions (422) or deactivate self (422)
        var selfPermissionsResponse = await managerClient.PutAsJsonAsync(
            $"/permissions/users/{managerId}",
            new UserPermissionsDto(Modules: [], Functions: []));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfPermissionsResponse.StatusCode);

        var selfDeactivateResponse = await managerClient.PutAsJsonAsync(
            $"/users/{managerId}/status",
            new UpdateUserStatusRequest(Active: false));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfDeactivateResponse.StatusCode);

        // 6. Created user logs in, receives valid JWT, then gets deactivated -> JWT rejected immediately (401)
        var userClient = await fixture.LoginFreshClientAsync(created.Login, initialPassword);
        Assert.Equal(HttpStatusCode.OK, (await userClient.GetAsync("/auth/me")).StatusCode);

        var deactivateResponse = await managerClient.PutAsJsonAsync(
            $"/users/{created.Id}/status",
            new UpdateUserStatusRequest(Active: false));
        Assert.Equal(HttpStatusCode.NoContent, deactivateResponse.StatusCode);

        var afterDeactivate = await userClient.GetAsync("/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterDeactivate.StatusCode);

        var loginAfterDeactivate = await fixture.CreateAnonymousClient().PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(created.Login, initialPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, loginAfterDeactivate.StatusCode);
    }

    [Fact]
    public async Task Manager_GrantingForecastsPlanningAndRunSimulation_ImmediatelyEnablesEndpointsForStandardUser()
    {
        var managerClient = await fixture.AuthenticatedClientAsync();

        var usersResponse = await managerClient.GetAsync("/users");
        Assert.Equal(HttpStatusCode.OK, usersResponse.StatusCode);
        var users = await usersResponse.Content.ReadFromJsonAsync<List<UserSummaryDto>>();
        Assert.NotNull(users);

        var standardUser = Assert.Single(users!, u => u.Login == ApiFixture.StandardUserLogin);
        var originalPermissionsResponse = await managerClient.GetAsync($"/permissions/users/{standardUser.Id}");
        Assert.Equal(HttpStatusCode.OK, originalPermissionsResponse.StatusCode);
        var originalPermissions = await originalPermissionsResponse.Content.ReadFromJsonAsync<UserPermissionsDto>();
        Assert.NotNull(originalPermissions);

        var standardClient = await fixture.StandardUserClientAsync();

        try
        {
            var grantResponse = await managerClient.PutAsJsonAsync(
                $"/permissions/users/{standardUser.Id}",
                new UserPermissionsDto(
                    Modules:
                    [
                        new ModulePermissionInput(MeioOesteRegion, AppModules.Overview),
                        new ModulePermissionInput(MeioOesteRegion, AppModules.Forecasts),
                        new ModulePermissionInput(MeioOesteRegion, AppModules.Planning)
                    ],
                    Functions: [AppFunctions.RunSimulation]));
            Assert.Equal(HttpStatusCode.NoContent, grantResponse.StatusCode);

            // Newly granted endpoints work immediately with the existing token
            var forecastsResponse = await standardClient.GetAsync(
                $"/regions/{MeioOesteRegion}/forecasts?municipalityId=420360&bedType=uti_adulto&month=2026-06");
            Assert.Equal(HttpStatusCode.OK, forecastsResponse.StatusCode);

            var simulationResponse = await standardClient.PostAsJsonAsync(
                "/simulations/transfer",
                new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 2, "2026-06"));
            Assert.Equal(HttpStatusCode.OK, simulationResponse.StatusCode);

            // Still forbidden where the specific function was not granted
            var approveResponse = await standardClient.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "approved", "2026-06", "Sem função"));
            Assert.Equal(HttpStatusCode.Forbidden, approveResponse.StatusCode);

            var agentResponse = await standardClient.PostAsJsonAsync(
                "/agent/chat",
                new AgentChatRequest("Analise a região 42008", MeioOesteRegion, "2026-06", BedTypes.AdultIcu));
            Assert.Equal(HttpStatusCode.Forbidden, agentResponse.StatusCode);
        }
        finally
        {
            await managerClient.PutAsJsonAsync($"/permissions/users/{standardUser.Id}", originalPermissions);
        }
    }

    [Fact]
    public async Task Manager_CopyAndBulkPermissions_SupportMergeReplaceGrantRevoke_AndRecordAuditLog()
    {
        var managerClient = await fixture.AuthenticatedClientAsync();

        var catalogResponse = await managerClient.GetAsync("/permissions/catalog");
        Assert.Equal(HttpStatusCode.OK, catalogResponse.StatusCode);
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<PermissionsCatalogResponse>();
        Assert.NotNull(catalog);
        Assert.Equal(7, catalog!.Modules.Count);
        Assert.Equal(7, catalog.Functions.Count);
        Assert.Equal(17, catalog.Regions.Count);
        Assert.Equal(17, catalog.ManagedRegionCodes.Count);

        var sourceUser = await CreateTestUserAsync(
            managerClient,
            "origem",
            "Origem@2026",
            modules:
            [
                new ModulePermissionInput(MeioOesteRegion, AppModules.Overview),
                new ModulePermissionInput(MeioOesteRegion, AppModules.Forecasts)
            ],
            functions: [AppFunctions.RunSimulation]);

        var mergeTarget = await CreateTestUserAsync(
            managerClient,
            "destino_somar",
            "Destino@2026",
            modules: [new ModulePermissionInput(MeioOesteRegion, AppModules.Map)],
            functions: [AppFunctions.ViewDecisionHistory]);

        var replaceTarget = await CreateTestUserAsync(
            managerClient,
            "destino_igualar",
            "Destino@2026",
            modules: [new ModulePermissionInput(MeioOesteRegion, AppModules.Cities)],
            functions: []);

        // 1. Copy with somar = true (merge)
        var copyMergeResponse = await managerClient.PostAsJsonAsync(
            "/permissions/copy",
            new CopyPermissionsRequest(
                SourceUserId: sourceUser.Id,
                TargetUserIds: [mergeTarget.Id],
                Merge: true));
        Assert.Equal(HttpStatusCode.NoContent, copyMergeResponse.StatusCode);

        var mergedPerms = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{mergeTarget.Id}");
        Assert.NotNull(mergedPerms);
        Assert.Equal(3, mergedPerms!.Modules.Count);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Overview), mergedPerms.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Forecasts), mergedPerms.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Map), mergedPerms.Modules);
        Assert.Equal(2, mergedPerms.Functions.Count);
        Assert.Contains(AppFunctions.RunSimulation, mergedPerms.Functions);
        Assert.Contains(AppFunctions.ViewDecisionHistory, mergedPerms.Functions);

        // 2. Copy with somar = false (replace)
        var copyReplaceResponse = await managerClient.PostAsJsonAsync(
            "/permissions/copy",
            new CopyPermissionsRequest(
                SourceUserId: sourceUser.Id,
                TargetUserIds: [replaceTarget.Id],
                Merge: false));
        Assert.Equal(HttpStatusCode.NoContent, copyReplaceResponse.StatusCode);

        var replacedPerms = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{replaceTarget.Id}");
        Assert.NotNull(replacedPerms);
        Assert.Equal(2, replacedPerms!.Modules.Count);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Overview), replacedPerms.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Forecasts), replacedPerms.Modules);
        Assert.DoesNotContain(new ModulePermissionInput(MeioOesteRegion, AppModules.Cities), replacedPerms.Modules);
        Assert.Equal([AppFunctions.RunSimulation], replacedPerms.Functions);

        // 3. Bulk grant (liberar = true)
        var bulkGrantResponse = await managerClient.PostAsJsonAsync(
            "/permissions/bulk",
            new BulkPermissionsRequest(
                UserIds: [mergeTarget.Id, replaceTarget.Id],
                ModuleIds: [AppModules.Planning],
                HealthRegionCodes: [MeioOesteRegion],
                FunctionIds: [AppFunctions.UseAssistantAgent],
                Grant: true));
        Assert.Equal(HttpStatusCode.NoContent, bulkGrantResponse.StatusCode);

        var mergeAfterBulkGrant = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{mergeTarget.Id}");
        var replaceAfterBulkGrant = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{replaceTarget.Id}");
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Planning), mergeAfterBulkGrant!.Modules);
        Assert.Contains(AppFunctions.UseAssistantAgent, mergeAfterBulkGrant.Functions);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Planning), replaceAfterBulkGrant!.Modules);
        Assert.Contains(AppFunctions.UseAssistantAgent, replaceAfterBulkGrant.Functions);

        // 4. Bulk revoke (liberar = false)
        var bulkRevokeResponse = await managerClient.PostAsJsonAsync(
            "/permissions/bulk",
            new BulkPermissionsRequest(
                UserIds: [mergeTarget.Id, replaceTarget.Id],
                ModuleIds: [AppModules.Forecasts, AppModules.Planning],
                HealthRegionCodes: [MeioOesteRegion],
                FunctionIds: [AppFunctions.RunSimulation, AppFunctions.UseAssistantAgent],
                Grant: false));
        Assert.Equal(HttpStatusCode.NoContent, bulkRevokeResponse.StatusCode);

        var mergeAfterBulkRevoke = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{mergeTarget.Id}");
        var replaceAfterBulkRevoke = await managerClient.GetFromJsonAsync<UserPermissionsDto>($"/permissions/users/{replaceTarget.Id}");

        Assert.DoesNotContain(new ModulePermissionInput(MeioOesteRegion, AppModules.Forecasts), mergeAfterBulkRevoke!.Modules);
        Assert.DoesNotContain(new ModulePermissionInput(MeioOesteRegion, AppModules.Planning), mergeAfterBulkRevoke.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Overview), mergeAfterBulkRevoke.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Map), mergeAfterBulkRevoke.Modules);
        Assert.Equal([AppFunctions.ViewDecisionHistory], mergeAfterBulkRevoke.Functions);

        Assert.Single(replaceAfterBulkRevoke!.Modules);
        Assert.Contains(new ModulePermissionInput(MeioOesteRegion, AppModules.Overview), replaceAfterBulkRevoke.Modules);
        Assert.Empty(replaceAfterBulkRevoke.Functions);

        // 5. Audit log recorded permission changes in sauru.audit_log
        var latestAction = await fixture.SqlAsync<string>(
            """
            SELECT action
              FROM sauru.audit_log
             WHERE entity = @entity
               AND record_id = @recordId
             ORDER BY id DESC
             LIMIT 1
            """,
            new { entity = AuditEntities.User, recordId = mergeTarget.Id });
        Assert.Equal(AuditActions.Permissions, latestAction);

        var auditEntriesCount = await fixture.SqlAsync<long>(
            """
            SELECT COUNT(*)
              FROM sauru.audit_log
             WHERE entity = @entity
               AND record_id IN (@mergeTargetId, @replaceTargetId)
               AND action = @action
            """,
            new
            {
                entity = AuditEntities.User,
                mergeTargetId = mergeTarget.Id,
                replaceTargetId = replaceTarget.Id,
                action = AuditActions.Permissions
            });
        Assert.True(auditEntriesCount >= 4);
    }
}
