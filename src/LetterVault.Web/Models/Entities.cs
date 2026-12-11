using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
namespace LetterVault.Web.Models;
public static class LetterRoles
{
    public const string Administrator = "Administrator";
    public const string User = "User";
    public const string ReadOnly = "ReadOnly";
    public static readonly string[] All = [Administrator, User, ReadOnly];
}
public sealed class ApplicationUser : IdentityUser
{
    [MaxLength(160)] public string FullName { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
}
public sealed class Department
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
public sealed class LetterHead
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "Default";
    [MaxLength(300)] public string CompanyName { get; set; } = "Jayalakshmi Silks Pvt Ltd";
    [MaxLength(1000)] public string Address { get; set; } = string.Empty;
    [MaxLength(500)] public string ContactInformation { get; set; } = string.Empty;
    [MaxLength(1000)] public string FooterText { get; set; } = string.Empty;
    [MaxLength(500)] public string? LogoPath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
public sealed class LetterCounter
{
    public int Id { get; set; }
    public int Year { get; set; }
    public long LastNumber { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
public sealed class Letter
{
    public long Id { get; set; }
    [MaxLength(32)] public string ReferenceNo { get; set; } = string.Empty;
    public DateOnly LetterDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    [MaxLength(300)] public string Subject { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;
    [MaxLength(20)] public string Status { get; set; } = "Draft";
    [MaxLength(1000)] public string? PdfFilePath { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    public ApplicationUser CreatedBy { get; set; } = null!;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public string? ModifiedById { get; set; }
    public DateTime? ModifiedUtc { get; set; }
}
public sealed class AuditLog
{
    public long Id { get; set; }
    [MaxLength(80)] public string Module { get; set; } = "Letters";
    [MaxLength(80)] public string Action { get; set; } = string.Empty;
    [MaxLength(100)] public string RecordId { get; set; } = string.Empty;
    public string? PerformedById { get; set; }
    [MaxLength(160)] public string PerformedByName { get; set; } = string.Empty;
    public DateTime PerformedUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(1000)] public string? Details { get; set; }
}
public sealed record CreateLetterRequest(int DepartmentId, string Subject, string ContentHtml, DateOnly? LetterDate);
public sealed record UpdateLetterRequest(int DepartmentId, string Subject, string ContentHtml, DateOnly? LetterDate);
public sealed record LoginRequest(string Username, string Password);
