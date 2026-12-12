namespace LetterVault.Models;
public class UserDepartment
{
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
}
