namespace LetterVault.Models;

public sealed class SetupState
{
    public int Id { get; set; } = 1;
    public bool IsComplete { get; set; }
    public DateTime? CompletedDate { get; set; }
}
