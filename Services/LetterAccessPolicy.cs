using System.Linq.Expressions;
using LetterVault.Models;
namespace LetterVault.Services;
public static class LetterAccessPolicy
{
    public static Expression<Func<Letter, bool>> BuildPredicate(int userId, bool canViewLegacyUnassigned,
        IReadOnlyCollection<string> departmentNames, IReadOnlyCollection<string> showroomNames)
    {
        var departments = departmentNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var showrooms = showroomNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return letter => letter.CreatedById == userId ||
            (canViewLegacyUnassigned && letter.Showroom == null) ||
            (letter.Showroom != null && departments.Contains(letter.Department) && showrooms.Contains(letter.Showroom));
    }
}