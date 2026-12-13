namespace LetterVault.Models;
public class Department
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>Short identifier used in newly issued letter references. Existing references are immutable.</summary>
    public string? ShortCode { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}