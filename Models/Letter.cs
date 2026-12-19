using System.ComponentModel.DataAnnotations;
namespace LetterVault.Models;
public class Letter
{
    public int Id { get; set; }
    // Null until approval; existing issued letters retain their current reference.
    [StringLength(450)] public string? ReferenceNo { get; set; }
    public DateTime LetterDate { get; set; } = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Unspecified);
    [Required, StringLength(100)] public required string Department { get; set; }
    [Required, StringLength(150)] public required string Showroom { get; set; }
    [Required, StringLength(250)] public required string Subject { get; set; }
    [Required] public required string ContentHtml { get; set; }
    public string Status { get; set; } = "Draft";
    // Snapshot of the approver chosen at submission; creator is stored here for self-approval.
    public int? ApproverUserId { get; set; }
    public AppUser? ApproverUser { get; set; }
    public DateTime? SubmittedDate { get; set; }
    public int? DecisionById { get; set; }
    public DateTime? DecisionDate { get; set; }
    [StringLength(2000)] public string? RejectionReason { get; set; }
    public string? PdfFilePath { get; set; }
    /// <summary>Immutable corporate letterhead settings and asset version captured when approved.</summary>
    public string? LetterheadSnapshotJson { get; set; }
    public int CreatedById { get; set; }
    public AppUser? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public int? ModifiedById { get; set; }
    public AppUser? ModifiedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
}