namespace LetterVault.Models;

// One independent sequence for each financial year, showroom and department.
public class LetterCounter
{
    public int FinancialYearStart { get; set; }
    public int ShowroomId { get; set; }
    public int DepartmentId { get; set; }
    public int LastNumber { get; set; }
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}
