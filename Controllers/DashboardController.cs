using LetterVault.Data;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[Authorize(Policy = "dashboard.view")]
public class DashboardController(AppDbContext db, LetterAccessService access, IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index()
    {
        var zoneId = configuration["LETTERVAULT_TIME_ZONE"] ?? "Asia/Kolkata";
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { zone = TimeZoneInfo.Utc; }

        var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        var localToday = new DateTime(localNow.Year, localNow.Month, localNow.Day, 0, 0, 0, DateTimeKind.Unspecified);
        var localTomorrow = localToday.AddDays(1);
        var localMonthStart = new DateTime(localNow.Year, localNow.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var localNextMonth = localMonthStart.AddMonths(1);
        var localYearStart = new DateTime(localNow.Year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var localNextYear = localYearStart.AddYears(1);

        var todayStartUtc = TimeZoneInfo.ConvertTimeToUtc(localToday, zone);
        var tomorrowStartUtc = TimeZoneInfo.ConvertTimeToUtc(localTomorrow, zone);
        var monthStartUtc = TimeZoneInfo.ConvertTimeToUtc(localMonthStart, zone);
        var nextMonthStartUtc = TimeZoneInfo.ConvertTimeToUtc(localNextMonth, zone);
        var yearStartUtc = TimeZoneInfo.ConvertTimeToUtc(localYearStart, zone);
        var nextYearStartUtc = TimeZoneInfo.ConvertTimeToUtc(localNextYear, zone);

        var scoped = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy), User);
        var issued = scoped.Where(x => x.Status == "Approved" || x.Status == "Archived");
        ViewBag.Total = await issued.CountAsync();
        ViewBag.Today = await issued.CountAsync(x => x.CreatedDate >= todayStartUtc && x.CreatedDate < tomorrowStartUtc);
        ViewBag.Month = await issued.CountAsync(x => x.CreatedDate >= monthStartUtc && x.CreatedDate < nextMonthStartUtc);
        ViewBag.Year = await issued.CountAsync(x => x.CreatedDate >= yearStartUtc && x.CreatedDate < nextYearStartUtc);
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        ViewBag.PendingApprovals = await db.Letters.CountAsync(x => x.Status == "Pending Approval" && x.ApproverUserId == userId);
        return View(await issued.OrderByDescending(x => x.CreatedDate).Take(20).ToListAsync());
    }
}
