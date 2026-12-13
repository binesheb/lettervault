using LetterVault.Data;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Controllers;
[Authorize(Policy = "dashboard.view")]
public class DashboardController(AppDbContext db, LetterAccessService access) : Controller
{
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var scoped = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy), User);
        ViewBag.Total = await scoped.CountAsync();
        ViewBag.Today = await scoped.CountAsync(x => x.CreatedDate.Date == today);
        ViewBag.Month = await scoped.CountAsync(x => x.CreatedDate.Month == today.Month && x.CreatedDate.Year == today.Year);
        ViewBag.Year = await scoped.CountAsync(x => x.CreatedDate.Year == today.Year);
        return View(await scoped.OrderByDescending(x => x.CreatedDate).Take(20).ToListAsync());
    }
}