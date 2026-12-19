using LetterVault.Services;
using Xunit;

namespace LetterVault.Tests;

public class ApprovalPolicyTests
{
    [Fact]
    public void No_reporting_manager_routes_approval_to_creator()
    {
        Assert.Equal(42, ApprovalPolicy.ResolveApproverId(42, null));
    }

    [Fact]
    public void Assigned_reporting_manager_is_the_only_approver()
    {
        Assert.Equal(17, ApprovalPolicy.ResolveApproverId(42, 17));
        Assert.True(ApprovalPolicy.CanDecide(17, 17, "Pending Approval"));
        Assert.False(ApprovalPolicy.CanDecide(42, 17, "Pending Approval"));
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Rejected")]
    [InlineData("Approved")]
    [InlineData("Archived")]
    public void Non_pending_letters_cannot_be_decided(string status)
    {
        Assert.False(ApprovalPolicy.CanDecide(17, 17, status));
    }

    [Fact]
    public void Missing_or_different_approver_cannot_decide()
    {
        Assert.False(ApprovalPolicy.CanDecide(17, null, "Pending Approval"));
        Assert.False(ApprovalPolicy.CanDecide(18, 17, "Pending Approval"));
        Assert.False(ApprovalPolicy.CanDecide(0, 17, "Pending Approval"));
    }

    [Fact]
    public void Invalid_user_identifiers_are_rejected_when_routing()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ApprovalPolicy.ResolveApproverId(0, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => ApprovalPolicy.ResolveApproverId(42, 0));
    }
}
