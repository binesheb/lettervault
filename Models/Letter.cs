using System.ComponentModel.DataAnnotations;
namespace LetterVault.Models;
public class Letter
{
    public int Id { get; set; }
    [Required] public required string ReferenceNo { get; set; }
    public DateTime LetterDate { get; set; } = DateTime.Today;
    public int? ShowroomId { get; set; }
    public Showroom? Showroom { get; set; }
    [Required, StringLength(100)] public required string Department { get; set; }
    [Required, StringLength(250)] public required string Subject { get; set; }
    [Required] public required string ContentHtml { get; set; }
    public string Status { get; set; } = "Draft";
    public string? PdfFilePath { get; set; }
    public int CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public int? ModifiedById { get; set; }
    public AppUser? ModifiedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
}