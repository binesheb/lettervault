namespace LetterVault.Models;
public class UserShowroom
{
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int ShowroomId { get; set; }
    public Showroom Showroom { get; set; } = null!;
}
