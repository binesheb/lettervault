namespace LetterVault.Models;
public class Department
{
    public int Id { get; set; }
    public required string Name { get; set; }
    [System.ComponentModel.DataAnnotations.StringLength(20)] public string ShortCode { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}