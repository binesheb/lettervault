using System.Data;
using LetterVault.Data;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Services;

public class ReferenceNumberService(AppDbContext db)
{
    public async Task<string> NextAsync(CancellationToken ct = default)
    {
        var year = DateTime.Today.Year;
        var settings = await db.LetterHeads.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(ct);

        var format = string.IsNullOrWhiteSpace(settings?.ReferenceFormat)
            ? "{PREFIX}/{YEAR}/{SEQ}" : settings.ReferenceFormat;
        var prefix = string.IsNullOrWhiteSpace(settings?.ReferencePrefix)
            ? "JS" : settings.ReferencePrefix;
        var padding = Math.Clamp(settings?.ReferenceSequencePadding ?? 6, 1, 12);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var counter = await db.Counters.SingleOrDefaultAsync(x => x.Year == year, ct);
        if (counter is null)
        {
            counter = new LetterVault.Models.LetterCounter { Year = year, LastNumber = 1 };
            db.Counters.Add(counter);
        }
        else
        {
            counter.LastNumber++;
            counter.UpdatedDate = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return format
            .Replace("{PREFIX}", prefix, StringComparison.Ordinal)
            .Replace("{YEAR}", year.ToString(), StringComparison.Ordinal)
            .Replace("{SEQ}", counter.LastNumber.ToString($"D{padding}"), StringComparison.Ordinal);
    }
}
