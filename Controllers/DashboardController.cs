using System.Security.Claims;
using LetterVault.Data;
using LetterVault.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[Authorize]
public class DashboardController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var letters = ApplyLetterScope(db.Letters);
        ViewBag.Total = await letters.CountAsync();
        ViewBag.Today = await letters.CountAsync(x => x.CreatedDate.Date == today);
        ViewBag.Month = await letters.CountAsync(x => x.CreatedDate.Month == today.Month && x.CreatedDate.Year == today.Year);
        ViewBag.Year = await letters.CountAsync(x => x.CreatedDate.Year == today.Year);
        return View(await letters.Include(x => x.CreatedBy)
            .OrderByDescending(x => x.CreatedDate).Take(20).ToListAsync());
    }

    private IQueryable<Letter> ApplyLetterScope(IQueryable<Letter> query)
    {
        if (User.IsInRole("Administrator")) return query;
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return query.Where(letter =>
            letter.ShowroomId.HasValue &&
            (db.UserShowrooms.Any(a => a.UserId == userId && a.ShowroomId == letter.ShowroomId.Value)
                || db.Users.Any(u => u.Id == userId && u.ShowroomId == letter.ShowroomId.Value)) &&
            db.Departments.Any(d => d.Name == letter.Department &&
                (db.UserDepartments.Any(a => a.UserId == userId && a.DepartmentId == d.Id)
                    || db.Users.Any(u => u.Id == userId && u.DepartmentId == d.Id))));
    }
}
