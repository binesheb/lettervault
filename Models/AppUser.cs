namespace LetterVault.Models;
public class AppUser
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public string DisplayName { get; set; } = "";
    public required string PasswordHash { get; set; }
    // Stores the selected role name. The permission profile is resolved at sign-in.
    public required string Role { get; set; } = "User";
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? ShowroomId { get; set; }
    public Showroom? Showroom { get; set; }
    public ICollection<UserDepartment> DepartmentAssignments { get; set; } = new List<UserDepartment>();
    public ICollection<UserShowroom> ShowroomAssignments { get; set; } = new List<UserShowroom>();
    public bool IsActive { get; set; } = true;
    public bool IsSuperAdmin { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}