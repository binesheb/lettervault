using System.Security.Claims;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Services;
public sealed class LetterAccessService(AppDbContext db)
{
    public async Task<IQueryable<Letter>> ApplyAsync(IQueryable<Letter> query, ClaimsPrincipal principal)
    {
        if (principal.IsInRole("Superadmin")) return query;
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return query.Where(_ => false);
        var departments = await db.UserDepartments.AsNoTracking()
            .Where(x => x.UserId == userId && x.Department.IsActive).Select(x => x.Department.Name).ToListAsync();
        departments.AddRange(await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.DepartmentId != null && x.Department!.IsActive)
            .Select(x => x.Department!.Name).ToListAsync());
        var showrooms = await db.UserShowrooms.AsNoTracking()
            .Where(x => x.UserId == userId && x.Showroom.IsActive).Select(x => x.Showroom.Name).ToListAsync();
        showrooms.AddRange(await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.ShowroomId != null && x.Showroom!.IsActive)
            .Select(x => x.Showroom!.Name).ToListAsync());
        return query.Where(LetterAccessPolicy.BuildPredicate(userId, principal.IsInRole("Administrator"), departments, showrooms));
    }
}