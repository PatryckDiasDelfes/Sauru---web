using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Tests.Unit;

public class PermissionsRulesTests
{
    // ========================================================================
    // PermissionsCatalog: 7 modules, 7 functions, zero duplicates, id <-> code
    // ========================================================================

    [Fact]
    public void AppModules_ContainsExactSevenModules_WithoutDuplicates_AndMapsIdAndCode()
    {
        Assert.Equal(7, AppModules.All.Count);
        Assert.Equal(7, AppModules.All.Select(m => m.Id).Distinct().Count());
        Assert.Equal(7, AppModules.All.Select(m => m.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var expected = new (long Id, string Code, bool InMenu)[]
        {
            (AppModules.Overview, "overview", true),
            (AppModules.Map, "map", true),
            (AppModules.Forecasts, "forecasts", true),
            (AppModules.Cities, "cities", true),
            (AppModules.Planning, "planning", true),
            (AppModules.Data, "data", true),
            (AppModules.Users, "users", false)
        };

        foreach (var (id, code, inMenu) in expected)
        {
            Assert.True(AppModules.IsValidId(id));
            Assert.True(AppModules.TryGetCode(id, out var resolvedCode));
            Assert.Equal(code, resolvedCode);
            Assert.Equal(code, AppModules.GetCode(id));

            Assert.True(AppModules.TryGetId(code, out var resolvedId));
            Assert.Equal(id, resolvedId);
            Assert.Equal(id, AppModules.GetId(code.ToUpperInvariant()));

            var def = Assert.Single(AppModules.All, m => m.Id == id);
            Assert.Equal(inMenu, def.InMenu);
        }

        Assert.False(AppModules.IsValidId(999));
        Assert.False(AppModules.TryGetCode(999, out _));
        Assert.False(AppModules.TryGetId("nonexistent", out _));
    }

    [Fact]
    public void AppFunctions_ContainsExactSevenFunctions_WithoutDuplicates_AndMapsIdCodeAndModule()
    {
        Assert.Equal(7, AppFunctions.All.Count);
        Assert.Equal(7, AppFunctions.All.Select(f => f.Id).Distinct().Count());
        Assert.Equal(7, AppFunctions.All.Select(f => f.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var expected = new (long Id, long ModuleId, string Code)[]
        {
            (AppFunctions.RunSimulation, AppModules.Planning, "simulation.run"),
            (AppFunctions.ApproveTransfer, AppModules.Planning, "transfer.approve"),
            (AppFunctions.RejectTransfer, AppModules.Planning, "transfer.reject"),
            (AppFunctions.ViewDecisionHistory, AppModules.Data, "transfer.history"),
            (AppFunctions.UseAssistantAgent, AppModules.Overview, "agent.chat"),
            (AppFunctions.ResetDemo, AppModules.Planning, "demo.reset"),
            (AppFunctions.ManagePermissions, AppModules.Users, "permissions.manage")
        };

        foreach (var (id, moduleId, code) in expected)
        {
            Assert.True(AppFunctions.IsValidId(id));
            Assert.True(AppModules.IsValidId(moduleId));
            Assert.Equal(moduleId, AppFunctions.GetModuleId(id));

            Assert.True(AppFunctions.TryGetCode(id, out var resolvedCode));
            Assert.Equal(code, resolvedCode);
            Assert.Equal(code, AppFunctions.GetCode(id));

            Assert.True(AppFunctions.TryGetId(code, out var resolvedId));
            Assert.Equal(id, resolvedId);
            Assert.Equal(id, AppFunctions.GetId(code.ToUpperInvariant()));
        }

        Assert.False(AppFunctions.IsValidId(999));
        Assert.False(AppFunctions.TryGetCode(999, out _));
        Assert.False(AppFunctions.TryGetId("unknown.fn", out _));
    }

    [Fact]
    public void UserRoles_ValidatesKnownRolesAndReturnsPtBrLabels()
    {
        Assert.Equal("RegionalManager", UserRoles.RegionalManager);
        Assert.Equal("StandardUser", UserRoles.StandardUser);
        Assert.True(UserRoles.IsValid(UserRoles.RegionalManager));
        Assert.True(UserRoles.IsValid(UserRoles.StandardUser));
        Assert.False(UserRoles.IsValid("SuperAdmin"));
        Assert.False(UserRoles.IsValid(" "));

        Assert.Equal("Gestor Regional", UserRoles.GetDisplayLabel(UserRoles.RegionalManager));
        Assert.Equal("Usuário Comum", UserRoles.GetDisplayLabel(UserRoles.StandardUser));
    }

    // ========================================================================
    // Pure Rules: Self-Protection, Region Scope, Diff, Copy (Merge/Replace), Bulk
    // ========================================================================

    [Fact]
    public void EnsureNotSelfPermissionEdit_ThrowsBusinessRuleException_WhenTargetIsEditor()
    {
        Assert.Throws<BusinessRuleException>(() =>
            PermissionsService.EnsureNotSelfPermissionEdit(editorUserId: 1, targetUserId: 1));

        PermissionsService.EnsureNotSelfPermissionEdit(editorUserId: 1, targetUserId: 2);
    }

    [Fact]
    public void EnsureNotSelfDeactivation_ThrowsBusinessRuleException_WhenDeactivatingOwnAccount()
    {
        Assert.Throws<BusinessRuleException>(() =>
            UsersService.EnsureNotSelfDeactivation(editorUserId: 1, targetUserId: 1, active: false));

        // Keeping self active or deactivating another user must be allowed
        UsersService.EnsureNotSelfDeactivation(editorUserId: 1, targetUserId: 1, active: true);
        UsersService.EnsureNotSelfDeactivation(editorUserId: 1, targetUserId: 2, active: false);
    }

    [Fact]
    public void EnsureNoSelfPrivilegeOrEmailChange_ThrowsBusinessRuleException_WhenChangingOwnPermissions()
    {
        var current = new UserPermissionsDto(
            Modules: [new ModulePermissionInput("42008", AppModules.Overview), new ModulePermissionInput("42008", AppModules.Users)],
            Functions: [AppFunctions.ManagePermissions]);

        var changedModules = new UserPermissionsDto(
            Modules: [new ModulePermissionInput("42008", AppModules.Overview), new ModulePermissionInput("42008", AppModules.Users), new ModulePermissionInput("42008", AppModules.Planning)],
            Functions: [AppFunctions.ManagePermissions]);

        var changedFunctions = new UserPermissionsDto(
            Modules: current.Modules,
            Functions: [AppFunctions.ManagePermissions, AppFunctions.RunSimulation]);

        var equivalentReordered = new UserPermissionsDto(
            Modules: [new ModulePermissionInput("42008", AppModules.Users), new ModulePermissionInput("42008", AppModules.Overview), new ModulePermissionInput("42008", AppModules.Overview)],
            Functions: [AppFunctions.ManagePermissions, AppFunctions.ManagePermissions]);

        Assert.Throws<BusinessRuleException>(() =>
            UsersService.EnsureNoSelfPrivilegeOrEmailChange(
                editorUserId: 1,
                targetUserId: 1,
                currentEmail: "gestor@saude.sc.gov.br",
                requestedEmail: "gestor@saude.sc.gov.br",
                currentPermissions: current,
                requestedPermissions: changedModules));

        Assert.Throws<BusinessRuleException>(() =>
            UsersService.EnsureNoSelfPrivilegeOrEmailChange(
                editorUserId: 1,
                targetUserId: 1,
                currentEmail: "gestor@saude.sc.gov.br",
                requestedEmail: "gestor@saude.sc.gov.br",
                currentPermissions: current,
                requestedPermissions: changedFunctions));

        // Same permissions (even reordered/duplicated) and same email must pass
        UsersService.EnsureNoSelfPrivilegeOrEmailChange(
            editorUserId: 1,
            targetUserId: 1,
            currentEmail: "gestor@saude.sc.gov.br",
            requestedEmail: "GESTOR@saude.sc.gov.br",
            currentPermissions: current,
            requestedPermissions: equivalentReordered);
    }

    [Fact]
    public void EnsureNoSelfPrivilegeOrEmailChange_ThrowsBusinessRuleException_WhenChangingOwnEmail()
    {
        var permissions = new UserPermissionsDto(
            Modules: [new ModulePermissionInput("42008", AppModules.Overview)],
            Functions: []);

        Assert.Throws<BusinessRuleException>(() =>
            UsersService.EnsureNoSelfPrivilegeOrEmailChange(
                editorUserId: 5,
                targetUserId: 5,
                currentEmail: "gestor@saude.sc.gov.br",
                requestedEmail: "novo.email@saude.sc.gov.br",
                currentPermissions: permissions,
                requestedPermissions: permissions));

        // Changing another user's email must be allowed
        UsersService.EnsureNoSelfPrivilegeOrEmailChange(
            editorUserId: 5,
            targetUserId: 8,
            currentEmail: "usuario@saude.sc.gov.br",
            requestedEmail: "novo.usuario@saude.sc.gov.br",
            currentPermissions: permissions,
            requestedPermissions: permissions);
    }

    [Fact]
    public void EnsureCanGrantPermissions_ThrowsAccessDeniedException_WhenGrantingOutsideManagedRegions()
    {
        string[] managedRegions = ["42008", "42009"];

        Assert.Throws<AccessDeniedException>(() =>
            AccessControlService.EnsureCanGrantPermissions(
                managedRegions,
                [
                    new ModulePermissionInput("42008", AppModules.Overview),
                    new ModulePermissionInput("42016", AppModules.Forecasts)
                ]));

        AccessControlService.EnsureCanGrantPermissions(
            managedRegions,
            [
                new ModulePermissionInput("42008", AppModules.Overview),
                new ModulePermissionInput("42009", AppModules.Forecasts)
            ]);
    }

    [Fact]
    public void ComputeDiff_CountsDistinctGrantedAndRevokedAccesses_AndBuildsSummary()
    {
        var current = new UserPermissionsDto(
            Modules:
            [
                new ModulePermissionInput("42008", AppModules.Overview),
                new ModulePermissionInput("42008", AppModules.Map)
            ],
            Functions: [AppFunctions.RunSimulation]);

        var updated = new UserPermissionsDto(
            Modules:
            [
                new ModulePermissionInput("42008", AppModules.Overview),
                new ModulePermissionInput("42008", AppModules.Forecasts),
                new ModulePermissionInput("42008", AppModules.Planning),
                new ModulePermissionInput("42008", AppModules.Planning) // duplicate must be ignored
            ],
            Functions: [AppFunctions.RunSimulation, AppFunctions.ApproveTransfer]);

        var diff = PermissionsService.ComputeDiff("Maria Oliveira", current, updated);

        Assert.Equal(3, diff.GrantedCount);
        Assert.Equal(1, diff.RevokedCount);
        Assert.Contains("Maria Oliveira", diff.Summary, StringComparison.Ordinal);
        Assert.Contains("3", diff.Summary, StringComparison.Ordinal);
        Assert.Contains("1", diff.Summary, StringComparison.Ordinal);

        var noChange = PermissionsService.ComputeDiff("Maria Oliveira", current, current);
        Assert.Equal(0, noChange.GrantedCount);
        Assert.Equal(0, noChange.RevokedCount);
    }

    [Fact]
    public void ComputeCopyResult_HandlesReplaceAndMergeModesWithoutDuplicates()
    {
        var currentTarget = new UserPermissionsDto(
            Modules: [new ModulePermissionInput("42008", AppModules.Map)],
            Functions: [AppFunctions.ViewDecisionHistory]);

        var source = new UserPermissionsDto(
            Modules:
            [
                new ModulePermissionInput("42008", AppModules.Overview),
                new ModulePermissionInput("42008", AppModules.Forecasts),
                new ModulePermissionInput("42008", AppModules.Overview)
            ],
            Functions: [AppFunctions.RunSimulation, AppFunctions.RunSimulation]);

        var replaced = PermissionsService.ComputeCopyResult(currentTarget, source, merge: false);
        Assert.Equal(2, replaced.Modules.Count);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Overview), replaced.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Forecasts), replaced.Modules);
        Assert.DoesNotContain(new ModulePermissionInput("42008", AppModules.Map), replaced.Modules);
        Assert.Equal([AppFunctions.RunSimulation], replaced.Functions);

        var merged = PermissionsService.ComputeCopyResult(currentTarget, source, merge: true);
        Assert.Equal(3, merged.Modules.Count);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Map), merged.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Overview), merged.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Forecasts), merged.Modules);
        Assert.Equal(2, merged.Functions.Count);
        Assert.Contains(AppFunctions.ViewDecisionHistory, merged.Functions);
        Assert.Contains(AppFunctions.RunSimulation, merged.Functions);
    }

    [Fact]
    public void ComputeBulkResult_GrantsAndRevokesModuleRegionPairsAndFunctions()
    {
        var current = new UserPermissionsDto(
            Modules:
            [
                new ModulePermissionInput("42008", AppModules.Overview),
                new ModulePermissionInput("42009", AppModules.Overview)
            ],
            Functions: [AppFunctions.ViewDecisionHistory]);

        var afterGrant = PermissionsService.ComputeBulkResult(
            current,
            moduleIds: [AppModules.Forecasts, AppModules.Planning],
            healthRegionCodes: ["42008"],
            functionIds: [AppFunctions.RunSimulation, AppFunctions.UseAssistantAgent],
            grant: true);

        Assert.Equal(4, afterGrant.Modules.Count);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Overview), afterGrant.Modules);
        Assert.Contains(new ModulePermissionInput("42009", AppModules.Overview), afterGrant.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Forecasts), afterGrant.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Planning), afterGrant.Modules);
        Assert.Equal(3, afterGrant.Functions.Count);
        Assert.Contains(AppFunctions.ViewDecisionHistory, afterGrant.Functions);
        Assert.Contains(AppFunctions.RunSimulation, afterGrant.Functions);
        Assert.Contains(AppFunctions.UseAssistantAgent, afterGrant.Functions);

        var afterRevoke = PermissionsService.ComputeBulkResult(
            afterGrant,
            moduleIds: [AppModules.Forecasts, AppModules.Overview],
            healthRegionCodes: ["42008"],
            functionIds: [AppFunctions.UseAssistantAgent],
            grant: false);

        Assert.Equal(2, afterRevoke.Modules.Count);
        Assert.Contains(new ModulePermissionInput("42009", AppModules.Overview), afterRevoke.Modules);
        Assert.Contains(new ModulePermissionInput("42008", AppModules.Planning), afterRevoke.Modules);
        Assert.DoesNotContain(new ModulePermissionInput("42008", AppModules.Overview), afterRevoke.Modules);
        Assert.DoesNotContain(new ModulePermissionInput("42008", AppModules.Forecasts), afterRevoke.Modules);
        Assert.Equal(2, afterRevoke.Functions.Count);
        Assert.Contains(AppFunctions.ViewDecisionHistory, afterRevoke.Functions);
        Assert.Contains(AppFunctions.RunSimulation, afterRevoke.Functions);
        Assert.DoesNotContain(AppFunctions.UseAssistantAgent, afterRevoke.Functions);
    }
}
