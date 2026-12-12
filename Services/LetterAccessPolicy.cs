using System.Linq.Expressions;
using LetterVault.Models;
namespace LetterVault.Services;
public static class LetterAccessPolicy
{
    public static Expression<Func<Letter, bool>> BuildPredicate(int userId, bool isAdministrator,
        IReadOnlyCollection<string> departmentNames, IReadOnlyCollection<string> showroomNames)
    {
        if (isAdministrator) return _ => true;
        var departments = departmentNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var showrooms = showroomNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return letter => letter.CreatedById == userId ||
            (letter.Showroom != null && departments.Contains(letter.Department) && showrooms.Contains(letter.Showroom));
    }
}