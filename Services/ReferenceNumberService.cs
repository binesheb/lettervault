using System.Data;
using System.Text.RegularExpressions;
using LetterVault.Data;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Services;

public class ReferenceNumberService(AppDbContext db)
{
    public static (int Start, string Label) GetFinancialYear(DateTime date)
    {
        var start = date.Month >= 4 ? date.Year : date.Year - 1;
        return (start, $"{start}-{(start + 1) % 100:00}");
    }

    public async Task<string> NextAsync(int showroomId, int departmentId, DateTime letterDate, CancellationToken ct = default)
    {
        var (fyStart, fyLabel) = GetFinancialYear(letterDate);
        var settings = await db.LetterHeads.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        var company = string.IsNullOrWhiteSpace(settings?.CompanyCode) ? "JSPL" : settings.CompanyCode.Trim().ToUpperInvariant();
        var format = string.IsNullOrWhiteSpace(settings?.ReferenceFormat)
            ? "{COMPANY}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}" : settings.ReferenceFormat;
        var padding = Math.Clamp(settings?.ReferenceSequencePadding ?? 6, 1, 12);

        var showroom = await db.Showrooms.AsNoTracking().SingleAsync(x => x.Id == showroomId && x.IsActive, ct);
        var department = await db.Departments.AsNoTracking().SingleAsync(x => x.Id == departmentId && x.IsActive, ct);
        ValidateCode(showroom.ShortCode, "showroom");
        ValidateCode(department.ShortCode, "department");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // The composite primary key and serializable range lock prevent duplicate allocation under concurrent requests.
        var counter = await db.Counters.SingleOrDefaultAsync(x =>
            x.FinancialYearStart == fyStart && x.ShowroomId == showroomId && x.DepartmentId == departmentId, ct);
        if (counter is null)
        {
            counter = new LetterVault.Models.LetterCounter
            {
                FinancialYearStart = fyStart, ShowroomId = showroomId, DepartmentId = departmentId, LastNumber = 1
            };
            db.Counters.Add(counter);
        }
        else
        {
            checked { counter.LastNumber++; }
            counter.UpdatedDate = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var result = format.Replace("{COMPANY}", company, StringComparison.Ordinal)
            .Replace("{SHOWROOM}", showroom.ShortCode.Trim().ToUpperInvariant(), StringComparison.Ordinal)
            .Replace("{DEPARTMENT}", department.ShortCode.Trim().ToUpperInvariant(), StringComparison.Ordinal)
            .Replace("{YEAR}", fyLabel, StringComparison.Ordinal)
            .Replace("{SEQ}", counter.LastNumber.ToString($"D{padding}"), StringComparison.Ordinal);
        return result;
    }

    private static void ValidateCode(string? code, string kind)
    {
        if (string.IsNullOrWhiteSpace(code) || !Regex.IsMatch(code, "^[A-Z0-9-]{2,20}$"))
            throw new InvalidOperationException($"Configure a valid {kind} shortcode before issuing correspondence.");
    }
}
