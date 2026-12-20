namespace LetterVault.Models;
public class Showroom
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>Short identifier used in newly issued letter references. Existing references are immutable.</summary>
    public string? ShortCode { get; set; }
    /// <summary>Postal address printed on the showroom letterhead.</summary>
    public string? Address { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }
    public string? Website { get; set; }
    public string? GSTIN { get; set; }
    /// <summary>Showroom-specific telephone number.</summary>
    public string? Phone { get; set; }
    /// <summary>Showroom-specific correspondence email printed in the letterhead.</summary>
    public string? Email { get; set; }
    public string? Location { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}
