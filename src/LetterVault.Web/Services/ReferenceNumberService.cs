using System.Data;
using LetterVault.Web.Data;
using LetterVault.Web.Models;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Web.Services;
public sealed class ReferenceNumberService(LetterVaultDbContext db)
{
    public async Task<string> AllocateAsync(CancellationToken ct = default)
    {
        var year = DateTime.UtcNow.Year;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var counter = await db.LetterCounters.SingleOrDefaultAsync(x => x.Year == year, ct);
        if (counter is null) { counter = new LetterCounter { Year = year, LastNumber = 1, UpdatedUtc = DateTime.UtcNow }; db.LetterCounters.Add(counter); }
        else { counter.LastNumber++; counter.UpdatedUtc = DateTime.UtcNow; }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return $"JS/{year}/{counter.LastNumber:000000}";
    }
}
