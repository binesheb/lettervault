namespace LetterVault.Services;

/// <summary>
/// Enforces the one-step approval routing invariant. The approver is snapshotted
/// at submission so later manager changes cannot redirect an in-flight decision.
/// </summary>
public static class ApprovalPolicy
{
    public static int ResolveApproverId(int creatorUserId, int? reportingManagerId)
    {
        if (creatorUserId <= 0) throw new ArgumentOutOfRangeException(nameof(creatorUserId));
        if (reportingManagerId is <= 0) throw new ArgumentOutOfRangeException(nameof(reportingManagerId));
        return reportingManagerId ?? creatorUserId;
    }

    public static bool CanDecide(int currentUserId, int? assignedApproverId, string status) =>
        currentUserId > 0 &&
        status == "Pending Approval" &&
        assignedApproverId.HasValue &&
        assignedApproverId.Value == currentUserId;
}
