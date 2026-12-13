namespace LetterVault.Models;
public class AppRole
{
    public int Id { get; set; }
    public required string Name { get; set; }
    // Maps this named role to the application's permission profile.
    public required string PermissionProfile { get; set; }
    public string PermissionsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
}