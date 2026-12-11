using System.Security.Claims;
using LetterVault.Web.Data;
using LetterVault.Web.Models;
namespace LetterVault.Web.Services;
public sealed class AuditService(LetterVaultDbContext db)
{
    public async Task WriteAsync(ClaimsPrincipal user, string action, string recordId, string? details = null, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog { Module = "Letters", Action = action, RecordId = recordId,
            PerformedById = user.FindFirstValue(ClaimTypes.NameIdentifier), PerformedByName = user.Identity?.Name ?? "Unknown",
            PerformedUtc = DateTime.UtcNow, Details = details });
        await db.SaveChangesAsync(ct);
    }
}
