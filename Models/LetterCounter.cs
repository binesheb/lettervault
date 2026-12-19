namespace LetterVault.Models;

/// <summary>
/// Legacy calendar-year counter retained for existing database/schema compatibility.
/// Active reference allocation uses <see cref="LetterReferenceCounter"/> per showroom,
/// department and financial year; do not use this entity for new references.
/// </summary>
public class LetterCounter
{
    public int Year { get; set; }
    public int LastNumber { get; set; }
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}
