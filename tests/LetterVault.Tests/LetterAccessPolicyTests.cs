using LetterVault.Models;
using LetterVault.Services;
using Xunit;
namespace LetterVault.Tests;
public class LetterAccessPolicyTests
{
    private static Letter MakeLetter(int creator, string department, string? showroom) =>
        new() { ReferenceNo = "JS/2026/000001", Department = department, Showroom = showroom!,
            Subject = "Test", ContentHtml = "<p>Test</p>", CreatedById = creator };
    [Fact] public void CreatorCanSeeOwnLetterWithoutScopeAssignments()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, false, [], []).Compile();
        Assert.True(p(MakeLetter(10, "HR", null))); Assert.False(p(MakeLetter(11, "HR", "Kochi")));
    }
    [Fact] public void SharedScopeRequiresBothDepartmentAndShowroom()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, false, ["HR"], ["Kochi"]).Compile();
        Assert.True(p(MakeLetter(11, "HR", "Kochi")));
        Assert.False(p(MakeLetter(11, "HR", "Thrissur")));
        Assert.False(p(MakeLetter(11, "Finance", "Kochi")));
        Assert.False(p(MakeLetter(11, "Finance", "Thrissur")));
    }
    [Fact] public void MultipleAssignmentsAreSupported()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, false, ["HR", "Finance"], ["Kochi", "Thrissur"]).Compile();
        Assert.True(p(MakeLetter(11, "Finance", "Thrissur")));
        Assert.False(p(MakeLetter(11, "Finance", "Calicut")));
    }
    [Fact] public void AdministratorHasNoGlobalBypassButCanSeeLegacyLettersWithoutShowroom()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, true, ["HR"], ["Kochi"]).Compile();
        Assert.True(p(MakeLetter(10, "Finance", "Thrissur")));
        Assert.True(p(MakeLetter(11, "HR", "Kochi")));
        Assert.False(p(MakeLetter(11, "Finance", "Thrissur")));
        Assert.True(p(MakeLetter(12, "HR", null)));
    }
    [Fact] public void OtherNonSuperadminCannotSeeAnotherUsersLegacyLetterWithoutShowroom()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, false, ["HR"], ["Kochi"]).Compile();
        Assert.False(p(MakeLetter(11, "HR", null)));
    }
    [Fact] public void UnassignedLegacyLetterIsNotVisibleToAnotherUser()
    {
        var p = LetterAccessPolicy.BuildPredicate(10, false, ["HR"], ["Kochi"]).Compile();
        Assert.False(p(MakeLetter(11, "HR", null)));
    }
}