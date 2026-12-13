using System.Security.Claims;
using Ganss.Xss;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Controllers;
[Authorize(Policy = "letters.view")]
public class LettersController(AppDbContext db, ReferenceNumberService numbering, AuditService audit,
    PdfService pdf, LetterAccessService access, IWebHostEnvironment environment, IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index(string? q, string? department, string? showroom, string? creator,
        string? status, DateTime? from, DateTime? to, int page = 1)
    {
        var query = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy), User);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => x.ReferenceNo.Contains(q) || x.Subject.Contains(q) || x.Department.Contains(q)
                || x.Showroom.Contains(q) || (x.CreatedBy != null && x.CreatedBy.Username.Contains(q)));
        if (!string.IsNullOrWhiteSpace(department)) query = query.Where(x => x.Department == department);
        if (!string.IsNullOrWhiteSpace(showroom)) query = query.Where(x => x.Showroom == showroom);
        if (!string.IsNullOrWhiteSpace(creator)) query = query.Where(x => x.CreatedBy != null && x.CreatedBy.Username.Contains(creator));
        if (status == "Archived") query = query.Where(x => x.Status == "Archived");
        else if (status != "All") query = query.Where(x => x.Status != "Archived");
        if (from.HasValue) query = query.Where(x => x.LetterDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(x => x.LetterDate < to.Value.Date.AddDays(1));
        const int pageSize = 25;
        var totalRecords = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        ViewBag.Query = q; ViewBag.Department = department; ViewBag.Showroom = showroom;
        ViewBag.Creator = creator; ViewBag.Status = status ?? "Active";
        ViewBag.From = from?.ToString("yyyy-MM-dd"); ViewBag.To = to?.ToString("yyyy-MM-dd");
        ViewBag.Page = page; ViewBag.TotalPages = totalPages; ViewBag.TotalRecords = totalRecords;
        return View(await query.OrderByDescending(x => x.CreatedDate).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync());
    }

    [HttpGet, Authorize(Policy = "letters.create")]
    public async Task<IActionResult> Create()
    {
        await SetPreviewBrandingAsync();
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        return View(new Letter { ReferenceNo = "Assigned on save", Department = departments.Count == 1 ? departments[0].Name : "",
            Showroom = showrooms.Count == 1 ? showrooms[0].Name : "", Subject = "", ContentHtml = "" });
    }

    [HttpPost, Authorize(Policy = "letters.create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Letter input)
    {
        ModelState.Remove(nameof(input.ReferenceNo));
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        if (string.IsNullOrWhiteSpace(input.Department) || !departments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (string.IsNullOrWhiteSpace(input.Showroom) || !showrooms.Any(x => x.Name == input.Showroom.Trim()))
            ModelState.AddModelError(nameof(input.Showroom), "Select a showroom assigned to your account.");
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = departments;
            ViewBag.Showrooms = showrooms;
            await SetPreviewBrandingAsync();
            return View(input);
        }
        var userId = CurrentUserId();
        var letter = new Letter { ReferenceNo = await numbering.NextAsync(input.LetterDate, input.Showroom.Trim(), input.Department.Trim()), LetterDate = input.LetterDate,
            Department = input.Department.Trim(), Showroom = input.Showroom.Trim(), Subject = input.Subject.Trim(),
            ContentHtml = new HtmlSanitizer().Sanitize(input.ContentHtml), CreatedById = userId };
        db.Letters.Add(letter);
        await db.SaveChangesAsync();
        await StorePdfAsync(letter);
        await audit.WriteAsync(userId, "Created", letter.Id.ToString(), letter.ReferenceNo);
        return RedirectToAction(nameof(Details), new { id = letter.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var query = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy).Include(x => x.ModifiedBy), User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        // Legacy records may predate write-time sanitization; sanitize again before Html.Raw rendering.
        letter.ContentHtml = new HtmlSanitizer().Sanitize(letter.ContentHtml);
        return View(letter);
    }

    [HttpGet, Authorize(Policy = "letters.edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        ViewBag.Departments = await GetAvailableDepartmentsAsync();
        ViewBag.Showrooms = await GetAvailableShowroomsAsync();
        return View(letter);
    }

    [HttpPost, Authorize(Policy = "letters.edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Letter input)
    {
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        ModelState.Remove(nameof(input.ReferenceNo));
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        if (string.IsNullOrWhiteSpace(input.Department) || !departments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (string.IsNullOrWhiteSpace(input.Showroom) || !showrooms.Any(x => x.Name == input.Showroom.Trim()))
            ModelState.AddModelError(nameof(input.Showroom), "Select a showroom assigned to your account.");
        if (!ModelState.IsValid) { ViewBag.Departments = departments; ViewBag.Showrooms = showrooms; return View(input); }
        letter.LetterDate = input.LetterDate; letter.Department = input.Department.Trim();
        letter.Showroom = input.Showroom.Trim(); letter.Subject = input.Subject.Trim();
        letter.ContentHtml = new HtmlSanitizer().Sanitize(input.ContentHtml);
        letter.ModifiedById = CurrentUserId(); letter.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await StorePdfAsync(letter);
        await audit.WriteAsync(letter.ModifiedById.Value, "Updated", letter.Id.ToString(), letter.ReferenceNo);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "letters.archive"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var scopedLetters = await access.ApplyAsync(db.Letters, User);
        var letter = await scopedLetters.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (letter.Status != "Archived") { letter.Status = "Archived"; await db.SaveChangesAsync(); await audit.WriteAsync(CurrentUserId(), "Archived", id.ToString(), letter.ReferenceNo); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "letters.archive"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var scopedLetters = await access.ApplyAsync(db.Letters, User);
        var letter = await scopedLetters.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (letter.Status == "Archived") { letter.Status = "Draft"; await db.SaveChangesAsync(); await audit.WriteAsync(CurrentUserId(), "Restored", id.ToString(), letter.ReferenceNo); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet, Authorize(Policy = "letters.pdf")]
    public async Task<IActionResult> Pdf(int id)
    {
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        var printer = await db.Users.AsNoTracking().Where(x => x.Id == CurrentUserId())
            .Select(x => x.DisplayName).SingleOrDefaultAsync();
        var bytes = await pdf.GenerateAsync(letter, printer);
        await audit.WriteAsync(CurrentUserId(), "PDF downloaded", id.ToString(), letter.ReferenceNo);
        return File(bytes, "application/pdf", $"{letter.ReferenceNo.Replace('/', '-')}.pdf");
    }

    private async Task<List<Department>> GetAvailableDepartmentsAsync()
    {
        var query = db.Departments.AsNoTracking().Where(x => x.IsActive);
        if (!User.IsInRole("Superadmin"))
        {
            var uid = CurrentUserId();
            query = query.Where(x => db.UserDepartments.Any(a => a.UserId == uid && a.DepartmentId == x.Id)
                || db.Users.Any(u => u.Id == uid && u.DepartmentId == x.Id));
        }
        return await query.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task<List<Showroom>> GetAvailableShowroomsAsync()
    {
        var query = db.Showrooms.AsNoTracking().Where(x => x.IsActive);
        if (!User.IsInRole("Superadmin"))
        {
            var uid = CurrentUserId();
            query = query.Where(x => db.UserShowrooms.Any(a => a.UserId == uid && a.ShowroomId == x.Id)
                || db.Users.Any(u => u.Id == uid && u.ShowroomId == x.Id));
        }
        return await query.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task SetPreviewBrandingAsync()
    {
        var head = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
        ViewBag.Departments = await GetAvailableDepartmentsAsync();
        ViewBag.Showrooms = await GetAvailableShowroomsAsync();
        ViewBag.PreviewCompanyName = string.IsNullOrWhiteSpace(head?.Name) ? (configuration["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd") : head.Name;
        ViewBag.PreviewHeader = ToPreviewText(head?.HeaderHtml ?? "");
        ViewBag.PreviewFooter = ToPreviewText(head?.FooterHtml ?? "");
    }

    private static string ToPreviewText(string html)
    {
        var safe = new HtmlSanitizer().Sanitize(html ?? "");
        safe = System.Text.RegularExpressions.Regex.Replace(safe, @"<(br|/p|/div|/li|/h[1-6]|/tr|/blockquote)\b[^>]*>", Environment.NewLine, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        safe = System.Text.RegularExpressions.Regex.Replace(safe, "<[^>]+>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(safe).Replace("\u00a0", " ");
        return System.Text.RegularExpressions.Regex.Replace(decoded, @"[ \t]+", " ").Replace(" \r\n", "\r\n").Trim();
    }

    private async Task<byte[]> StorePdfAsync(Letter letter)
    {
        var bytes = await pdf.GenerateAsync(letter);
        var directory = configuration["LETTERVAULT_STORAGE_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "letters");
        Directory.CreateDirectory(directory);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(directory, $"letter-{letter.Id}.pdf"), bytes);
        letter.PdfFilePath = Path.Combine(directory, $"letter-{letter.Id}.pdf");
        await db.SaveChangesAsync();
        return bytes;
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool CanEdit(Letter letter) => User.IsInRole("Superadmin") || letter.Status != "Archived";
}