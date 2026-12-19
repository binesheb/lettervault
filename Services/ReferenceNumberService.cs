using System.Data;
using System.Text;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Services;

public class ReferenceNumberService(AppDbContext db)
{
    public async Task<string> NextAsync(DateTime letterDate, string showroom, string department,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(showroom))
            throw new ArgumentException("A showroom is required to generate a letter reference.", nameof(showroom));
        if (string.IsNullOrWhiteSpace(department))
            throw new ArgumentException("A department is required to generate a letter reference.", nameof(department));

        var showroomRecord = await db.Showrooms.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Name == showroom, ct);
        var departmentRecord = await db.Departments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Name == department, ct);
        var showroomCode = NormalizeConfiguredCode(showroomRecord?.ShortCode, showroom);
        var departmentCode = NormalizeConfiguredCode(departmentRecord?.ShortCode, department);
        var scopeKey = BuildScopeKeyFromCodes(showroomCode, departmentCode);
        if (scopeKey.Length > 300)
            throw new InvalidOperationException("The showroom and department codes exceed the supported reference scope length.");

        var financialYearStart = GetFinancialYearStart(letterDate);
        var financialYear = $"{financialYearStart}-{(financialYearStart + 1) % 100:00}";

        // Serializable isolation plus the composite primary key protects the sequence
        // against concurrent requests for the same scope while allowing other scopes
        // and financial years to advance independently.
        // Reuse an enclosing approval transaction when present so the counter,
        // reference assignment, state transition and audit event commit atomically.
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        var counter = await db.LetterReferenceCounters
            .FromSqlInterpolated($"SELECT * FROM dbo.LetterReferenceCounters WITH (UPDLOCK, HOLDLOCK) WHERE ScopeKey = {scopeKey} AND FinancialYearStart = {financialYearStart}")
            .SingleOrDefaultAsync(ct);

        if (counter is null)
        {
            counter = new LetterReferenceCounter
            {
                ScopeKey = scopeKey,
                FinancialYearStart = financialYearStart,
                LastNumber = 1
            };
            db.LetterReferenceCounters.Add(counter);
        }
        else
        {
            if (counter.LastNumber >= 999999)
                throw new InvalidOperationException($"The six-digit letter sequence is exhausted for {showroomCode}/{departmentCode}/{financialYear}.");
            counter.LastNumber++;
            counter.UpdatedDate = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        var letterhead = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive, ct);
        var format = string.IsNullOrWhiteSpace(letterhead?.ReferenceFormat)
            ? "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}" : letterhead.ReferenceFormat;
        var prefix = string.IsNullOrWhiteSpace(letterhead?.ReferencePrefix) ? "JSPL" : letterhead.ReferencePrefix.Trim();
        var padding = letterhead?.ReferenceSequencePadding is >= 1 and <= 12 ? letterhead.ReferenceSequencePadding : 6;
        return FormatConfiguredReference(format, prefix, showroomCode, departmentCode, financialYear, counter.LastNumber, padding);
    }


    public static string FormatConfiguredReference(string format, string prefix, string showroom,
        string department, string financialYear, int sequence, int padding)
    {
        if (sequence < 1 || padding is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(sequence));
        if (!IsValidFormat(format))
            throw new InvalidOperationException("The configured reference format must contain each supported token exactly once.");
        var result = format
            .Replace("{PREFIX}", prefix.Trim(), StringComparison.Ordinal)
            .Replace("{SHOWROOM}", ToCode(showroom), StringComparison.Ordinal)
            .Replace("{DEPARTMENT}", ToCode(department), StringComparison.Ordinal)
            .Replace("{YEAR}", financialYear, StringComparison.Ordinal)
            .Replace("{SEQ}", sequence.ToString($"D{padding}"), StringComparison.Ordinal);
        if (result.Contains('{') || result.Contains('}') || string.IsNullOrWhiteSpace(result))
            throw new InvalidOperationException("The configured reference format contains unsupported placeholders.");
        return result;
    }

    public static bool IsValidFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format) || format.Length > 100) return false;
        var tokens = new[] { "{PREFIX}", "{SHOWROOM}", "{DEPARTMENT}", "{YEAR}", "{SEQ}" };
        // Every required token must occur exactly once. Repeated tokens can create
        // ambiguous or misleading references (for example, duplicated sequence IDs).
        if (tokens.Any(token => format.Split(token, StringSplitOptions.None).Length - 1 != 1))
            return false;
        var remainder = tokens.Aggregate(format, (value, token) => value.Replace(token, "", StringComparison.Ordinal));
        return !remainder.Contains('{') && !remainder.Contains('}');
    }

    public static string BuildScopeKey(string showroom, string department) => $"{ToCode(showroom)}|{ToCode(department)}";

    public static string BuildScopeKeyFromCodes(string showroomCode, string departmentCode) =>
        $"{ToCode(showroomCode)}|{ToCode(departmentCode)}";

    private static string NormalizeConfiguredCode(string? configuredCode, string fallbackName) =>
        string.IsNullOrWhiteSpace(configuredCode) ? ToCode(fallbackName) : ToCode(configuredCode);

    public static string FormatReference(string showroom, string department, int financialYearStart, int sequence)
    {
        if (sequence is < 1 or > 999999)
            throw new ArgumentOutOfRangeException(nameof(sequence), "Reference sequence must be between 1 and 999999.");
        var financialYear = $"{financialYearStart}-{(financialYearStart + 1) % 100:00}";
        // Compatibility wrapper for callers using the historical default format.
        // All actual token substitution is performed by the canonical formatter.
        return FormatConfiguredReference(
            "{PREFIX}/{SHOWROOM}/{DEPARTMENT}/{YEAR}/{SEQ}",
            "JSPL", showroom, department, financialYear, sequence, 6);
    }

    public static int GetFinancialYearStart(DateTime date) =>
        date.Month >= 4 ? date.Year : date.Year - 1;

    public static string ToCode(string value)
    {
        var code = new string(value.Trim().Normalize(NormalizationForm.FormKC)
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Showroom and department names must contain letters or numbers.", nameof(value));

        return code;
    }
}
