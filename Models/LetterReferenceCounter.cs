namespace LetterVault.Models;

/// <summary>
/// Independent reference sequence for one showroom/department pair in one financial year.
/// </summary>
public class LetterReferenceCounter
{
    public string ScopeKey { get; set; } = "";
    public int FinancialYearStart { get; set; }
    public int LastNumber { get; set; }
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}
