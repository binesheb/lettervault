using LetterVault.Services;
using Xunit;

namespace LetterVault.Tests;

public class PermissionCatalogTests
{
    [Fact]
    public void AdministratorProfileReceivesEveryModulePermission()
    {
        Assert.Equal(PermissionCatalog.All.OrderBy(x => x), PermissionCatalog.Defaults("Administrator").OrderBy(x => x));
    }

    [Fact]
    public void UserAndReadOnlyProfilesHaveExpectedLeastPrivilegeDefaults()
    {
        Assert.Contains("letters.create", PermissionCatalog.Defaults("User"));
        Assert.DoesNotContain("users.manage", PermissionCatalog.Defaults("User"));
        Assert.Contains("letters.view", PermissionCatalog.Defaults("ReadOnly"));
        Assert.DoesNotContain("letters.create", PermissionCatalog.Defaults("ReadOnly"));
        Assert.DoesNotContain("settings.manage", PermissionCatalog.Defaults("ReadOnly"));
    }

    [Fact]
    public void PasswordVersionChangesWhenStoredPasswordHashChanges()
    {
        var first = PasswordVersion.ForHash("bcrypt-hash-one");
        var second = PasswordVersion.ForHash("bcrypt-hash-two");

        Assert.NotEqual(first, second);
        Assert.Equal(64, first.Length);
        Assert.Equal(first, PasswordVersion.ForHash("bcrypt-hash-one"));
    }

    [Fact]
    public void OrganizationScopeIsMandatoryForUserReadOnlyAndCustomProfilesButOptionalForAdministrator()
    {
        Assert.False(PermissionCatalog.RequiresOrganizationScope("Administrator"));
        Assert.True(PermissionCatalog.RequiresOrganizationScope("User"));
        Assert.True(PermissionCatalog.RequiresOrganizationScope("ReadOnly"));
        Assert.True(PermissionCatalog.RequiresOrganizationScope("Custom", ["letters.view"]));
        Assert.False(PermissionCatalog.RequiresOrganizationScope("Custom", ["audit.view"]));
        Assert.False(PermissionCatalog.RequiresOrganizationScope("Custom", []));
        Assert.False(PermissionCatalog.RequiresOrganizationScope(null));
    }

    [Fact]
    public void CustomPermissionSetMustBeNonEmptyAndKnown()
    {
        Assert.True(PermissionCatalog.IsValid(["dashboard.view"]));
        Assert.False(PermissionCatalog.IsValid([]));
        Assert.False(PermissionCatalog.IsValid(["unknown.permission"]));
    }

    [Fact]
    public void CorrespondenceActionsRequireCorrespondenceViewPermission()
    {
        Assert.False(PermissionCatalog.IsValid(["letters.create"]));
        Assert.False(PermissionCatalog.IsValid(["letters.edit", "letters.pdf"]));
        Assert.False(PermissionCatalog.IsValid(["letters.view", "letters.create"]));
        Assert.True(PermissionCatalog.IsValid(["letters.view", "letters.create", "letters.approve"]));
    }

    [Fact]
    public void PermissionJsonRoundTripsAndUnknownKeysAreDiscarded()
    {
        var json = PermissionCatalog.Serialize(["letters.view", "letters.create", "letters.view", "not.real"]);
        Assert.Equal(new[] { "letters.view", "letters.create" }, PermissionCatalog.Parse(json));
    }
}
