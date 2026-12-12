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

[Authorize]
public class LettersController(
    AppDbContext db,
    ReferenceNumberService numbering,
    AuditService audit,
    PdfService pdf,
    IWebHostEnvironment environment,
    IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index(string? q, string? department, string? creator, string? status, DateTime? from, DateTime? to, int page = 1)
    {
        var query = ApplyLetterScope(db.Letters.Include(x => x.CreatedBy));
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => x.ReferenceNo.Contains(q) || x.Subject.Contains(q) ||
                x.Department.Contains(q) || (x.CreatedBy != null && x.CreatedBy.Username.Contains(q)));
        if (!string.IsNullOrWhiteSpace(department)) query = query.Where(x => x.Department == department);
        if (!string.IsNullOrWhiteSpace(creator)) query = query.Where(x => x.CreatedBy != null && x.CreatedBy.Username.Contains(creator));
        if (status == "Archived") query = query.Where(x => x.Status == "Archived");
        else if (status != "All") query = query.Where(x => x.Status != "Archived");
        if (from.HasValue) query = query.Where(x => x.LetterDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(x => x.LetterDate < to.Value.Date.AddDays(1));

        const int pageSize = 25;
        var totalRecords = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        ViewBag.Query = q;
        ViewBag.Department = department;
        ViewBag.Creator = creator;
        ViewBag.Status = status ?? "Active";
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalRecords = totalRecords;

        return View(await query.OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync());
    }

    [HttpGet, Authorize(Roles = "Administrator,User")]
    public async Task<IActionResult> Create()
    {
        await SetPreviewBrandingAsync();
        var departments = await GetAvailableDepartmentsAsync();
        var department = departments.Count == 1 ? departments[0].Name : "";
        ViewBag.Showrooms = await GetAvailableShowroomsAsync();
        return View(new Letter { ReferenceNo = "Assigned on save", Department = department, Subject = "", ContentHtml = "" });
    }

    [HttpPost, Authorize(Roles = "Administrator,User"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Letter input)
    {
        ModelState.Remove(nameof(input.ReferenceNo));
        var allowedDepartments = await GetAvailableDepartmentsAsync();
        var allowedShowrooms = await GetAvailableShowroomsAsync();
        if (!input.ShowroomId.HasValue || !allowedShowrooms.Any(x => x.Id == input.ShowroomId.Value))
            ModelState.AddModelError(nameof(input.ShowroomId), "Select a showroom assigned to your account.");
        if (string.IsNullOrWhiteSpace(input.Department) || !allowedDepartments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (!ModelState.IsValid)
        {
            await SetPreviewBrandingAsync();
            ViewBag.Showrooms = await GetAvailableShowroomsAsync();
            return View(input);
        }
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var sanitizer = new HtmlSanitizer();
        var letter = new Letter
        {
            ReferenceNo = await numbering.NextAsync(input.ShowroomId!.Value, allowedDepartments.Single(x => x.Name == input.Department.Trim()).Id, input.LetterDate),
            LetterDate = input.LetterDate,
            ShowroomId = input.ShowroomId,
            Department = input.Department.Trim(),
            Subject = input.Subject.Trim(),
            ContentHtml = sanitizer.Sanitize(input.ContentHtml),
            CreatedById = userId
        };
        db.Letters.Add(letter);
        await db.SaveChangesAsync();
        await StorePdfAsync(letter);
        await audit.WriteAsync(userId, "Created", letter.Id.ToString(), letter.ReferenceNo);
        return RedirectToAction(nameof(Details), new { id = letter.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var letter = await ApplyLetterScope(db.Letters.Include(x => x.CreatedBy).Include(x => x.ModifiedBy))
            .FirstOrDefaultAsync(x => x.Id == id);
        return letter is null ? NotFound() : View(letter);
    }

    [HttpGet, Authorize(Roles = "Administrator,User")]
    public async Task<IActionResult> Edit(int id)
    {
        var letter = await ApplyLetterScope(db.Letters).FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        ViewBag.Departments = await GetAvailableDepartmentsAsync(letter.Department);
        return View(letter);
    }

    [HttpPost, Authorize(Roles = "Administrator,User"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Letter input)
    {
        var letter = await ApplyLetterScope(db.Letters).FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        ModelState.Remove(nameof(input.ReferenceNo));
        var allowedDepartments = await GetAvailableDepartmentsAsync(letter.Department);
        if (string.IsNullOrWhiteSpace(input.Department) || !allowedDepartments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = await GetAvailableDepartmentsAsync(letter.Department);
            return View(input);
        }
        var sanitizer = new HtmlSanitizer();
        letter.LetterDate = input.LetterDate;
        letter.Department = input.Department.Trim();
        letter.Subject = input.Subject.Trim();
        letter.ContentHtml = sanitizer.Sanitize(input.ContentHtml);
        letter.ModifiedById = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        letter.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await StorePdfAsync(letter);
        await audit.WriteAsync(letter.ModifiedById, "Updated", letter.Id.ToString(), letter.ReferenceNo);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = "Administrator"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var letter = await ApplyLetterScope(db.Letters).FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (letter.Status != "Archived")
        {
            letter.Status = "Archived";
            await db.SaveChangesAsync();
            await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Archived", id.ToString(), letter.ReferenceNo);
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = "Administrator"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var letter = await ApplyLetterScope(db.Letters).FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (letter.Status == "Archived")
        {
            letter.Status = "Draft";
            await db.SaveChangesAsync();
            await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Restored", id.ToString(), letter.ReferenceNo);
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Pdf(int id)
    {
        var letter = await ApplyLetterScope(db.Letters).FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        var bytes = await StorePdfAsync(letter);
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "PDF downloaded", id.ToString(), letter.ReferenceNo);
        return File(bytes, "application/pdf", $"{letter.ReferenceNo.Replace('/', '-')}.pdf");
    }

    // Every read path is constrained by both assigned dimensions. Administrators retain global access.
    private IQueryable<Letter> ApplyLetterScope(IQueryable<Letter> query)
    {
        if (User.IsInRole("Administrator")) return query;
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return query.Where(letter =>
            letter.ShowroomId.HasValue &&
            (db.UserShowrooms.Any(a => a.UserId == userId && a.ShowroomId == letter.ShowroomId.Value)
                || db.Users.Any(u => u.Id == userId && u.ShowroomId == letter.ShowroomId.Value)) &&
            (db.Departments.Any(d => d.Name == letter.Department &&
                (db.UserDepartments.Any(a => a.UserId == userId && a.DepartmentId == d.Id)
                    || db.Users.Any(u => u.Id == userId && u.DepartmentId == d.Id)))));
    }

    private async Task<List<Showroom>> GetAvailableShowroomsAsync()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await db.Showrooms.AsNoTracking().Where(x => x.IsActive && (User.IsInRole("Administrator")
            || db.UserShowrooms.Any(a => a.UserId == userId && a.ShowroomId == x.Id)
            || db.Users.Any(u => u.Id == userId && u.ShowroomId == x.Id)))
            .OrderBy(x => x.Name).ToListAsync();
    }

    private async Task<List<Department>> GetAvailableDepartmentsAsync(string? includeDepartment = null)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var query = db.Departments.AsNoTracking().Where(x =>
            (x.IsActive && (User.IsInRole("Administrator")
                || db.UserDepartments.Any(a => a.UserId == userId && a.DepartmentId == x.Id)
                || db.Users.Any(u => u.Id == userId && u.DepartmentId == x.Id)))
            || (!string.IsNullOrWhiteSpace(includeDepartment) && x.Name == includeDepartment));
        return await query.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task SetPreviewBrandingAsync()
    {
        var head = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
        ViewBag.Departments = await GetAvailableDepartmentsAsync();
        ViewBag.PreviewCompanyName = configuration["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd";
        ViewBag.PreviewHeader = ToPreviewText(head?.HeaderHtml ?? "");
        ViewBag.PreviewFooter = ToPreviewText(head?.FooterHtml ?? "");
    }

    private static string ToPreviewText(string html)
    {
        var safeHtml = new HtmlSanitizer().Sanitize(html ?? "");
        safeHtml = System.Text.RegularExpressions.Regex.Replace(
            safeHtml,
            @"<(br|/p|/div|/li|/h[1-6]|/tr|/blockquote)\b[^>]*>",
            Environment.NewLine,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        safeHtml = System.Text.RegularExpressions.Regex.Replace(safeHtml, "<[^>]+>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(safeHtml).Replace("\u00a0", " ");
        return System.Text.RegularExpressions.Regex.Replace(decoded, @"[ \t]+", " ")
            .Replace(" \r\n", "\r\n").Trim();
    }

    private async Task<byte[]> StorePdfAsync(Letter letter)
    {
        var bytes = await pdf.GenerateAsync(letter);
        var directory = configuration["LETTERVAULT_STORAGE_PATH"]
            ?? Path.Combine(environment.ContentRootPath, "App_Data", "letters");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"letter-{letter.Id}.pdf");
        await System.IO.File.WriteAllBytesAsync(path, bytes);
        letter.PdfFilePath = path;
        await db.SaveChangesAsync();
        return bytes;
    }

    private bool CanEdit(Letter letter) =>
        User.IsInRole("Administrator") ||
        (letter.Status != "Archived" &&
         letter.CreatedById == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
}