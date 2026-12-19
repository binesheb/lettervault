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
        var issued = scoped.Where(x => x.Status == "Approved" || x.Status == "Archived");
        ViewBag.Total = await issued.CountAsync();
        ViewBag.Today = await issued.CountAsync(x => x.CreatedDate.Date == today);
        ViewBag.Month = await issued.CountAsync(x => x.CreatedDate.Month == today.Month && x.CreatedDate.Year == today.Year);
        ViewBag.Year = await issued.CountAsync(x => x.CreatedDate.Year == today.Year);
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        ViewBag.PendingApprovals = await db.Letters.CountAsync(x => x.Status == "Pending Approval" && x.ApproverUserId == userId);
        return View(await issued.OrderByDescending(x => x.CreatedDate).Take(20).ToListAsync());
    }
}