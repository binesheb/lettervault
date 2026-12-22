namespace LetterVault.Models;
public class Showroom
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>Short identifier used in newly issued letter references. Existing references are immutable.</summary>
    public string? ShortCode { get; set; }
    /// <summary>Postal address printed on the showroom letterhead.</summary>
    public string? Address { get; set; } // Address line 1; existing values are retained.
    public string? AddressLine2 { get; set; }
    public string? PinCode { get; set; }
    public string? Website { get; set; }
    public string? State { get; set; }
    public string? GSTIN { get; set; }
    /// <summary>Showroom-specific telephone number.</summary>
    public string? Phone { get; set; }
    /// <summary>Showroom-specific correspondence email printed in the letterhead.</summary>
    public string? Email { get; set; }
    public string? Location { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public const string LetterheadCompanyName = "JAYALAKSHMI SILKS PRIVATE LIMITED";

    public static string FormatLetterheadAddress(Showroom? showroom, string? showroomName = null)
    {
        var stateAndPin = string.Join(", ", new[] { showroom?.State, showroom?.PinCode }
            .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
        return string.Join("\n", new[] { LetterheadCompanyName, showroom?.Name ?? showroomName,
            showroom?.Address, showroom?.AddressLine2, stateAndPin,
            showroom?.Phone, showroom?.Email, showroom?.Website }
            .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
    }
}
