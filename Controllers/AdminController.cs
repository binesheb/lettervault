using System.Security.Claims;
using Ganss.Xss;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminController(AppDbContext db, AuditService audit, IWebHostEnvironment env, IConfiguration config) : Controller
{
    private string BrandingPath => Path.Combine(config["LETTERVAULT_BRANDING_PATH"] ?? Path.Combine(env.ContentRootPath, "App_Data", "branding"), "company-logo");

    public async Task<IActionResult> Users()
    {
        ViewBag.Users = await db.Users.OrderBy(x => x.Username).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(string? username, string? password, string? role)
    {
        username = (username ?? "").Trim();
        if (username.Length < 3 || string.IsNullOrWhiteSpace(password) || password.Length < 12 || !new[] { "Administrator", "User", "ReadOnly" }.Contains(role ?? ""))
        {
            TempData["Error"] = "Username must be at least 3 characters, password at least 12 characters, and role must be valid.";
            return RedirectToAction(nameof(Users));
        }
        if (await db.Users.AnyAsync(x => x.Username == username))
        {
            TempData["Error"] = "That username already exists.";
            return RedirectToAction(nameof(Users));
        }
        var user = new AppUser { Username = username, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password), Role = role! };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "User created", user.Id.ToString(), $"{username} ({role})");
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            TempData["Error"] = "You cannot disable your own account.";
            return RedirectToAction(nameof(Users));
        }
        user.IsActive = !user.IsActive;
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), user.IsActive ? "User enabled" : "User disabled", user.Id.ToString(), user.Username);
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, string? newPassword)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            TempData["Error"] = "Password must contain at least 12 characters.";
            return RedirectToAction(nameof(Users));
        }
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Password reset", user.Id.ToString(), user.Username);
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> Letterhead()
    {
        var model = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive)
            ?? new LetterHead { Name = "Default", HeaderHtml = "", FooterHtml = "" };
        ViewBag.HasCompanyLogo = LogoExists();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> UploadCompanyLogo(IFormFile? logo)
    {
        if (logo is null || logo.Length == 0 || logo.Length > 2 * 1024 * 1024)
        {
            TempData["Error"] = "Choose a logo file smaller than 2 MB.";
            return RedirectToAction(nameof(Letterhead));
        }

        var header = new byte[12];
        await using (var input = logo.OpenReadStream())
        {
            var read = await input.ReadAsync(header);
            var png = read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var jpeg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            var webp = read >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8);
            if (!png && !jpeg && !webp)
            {
                TempData["Error"] = "Logo must be a valid PNG, JPEG or WebP image.";
                return RedirectToAction(nameof(Letterhead));
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(BrandingPath)!);
        await using (var output = System.IO.File.Create(BrandingPath))
        await using (var input = logo.OpenReadStream())
            await input.CopyToAsync(output);

        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Company logo updated", "branding");
        TempData["Success"] = "Company logo uploaded successfully.";
        return RedirectToAction(nameof(Letterhead));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCompanyLogo()
    {
        if (LogoExists()) System.IO.File.Delete(BrandingPath);
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Company logo removed", "branding");
        TempData["Success"] = "Company logo removed.";
        return RedirectToAction(nameof(Letterhead));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult CompanyLogo()
    {
        if (!LogoExists()) return NotFound();
        var bytes = System.IO.File.ReadAllBytes(BrandingPath);
        var mime = bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) ? "image/webp"
            : bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? "image/jpeg" : "image/png";
        return File(bytes, mime);
    }

    private bool LogoExists() => System.IO.File.Exists(BrandingPath);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Letterhead(LetterHead input)
    {
        var sanitizer = new HtmlSanitizer();
        var current = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        if (current is null)
        {
            current = new LetterHead { Name = "Jayalakshmi Silks — Default" };
            db.LetterHeads.Add(current);
        }
        var format = (input.ReferenceFormat ?? "").Trim();
        var prefix = (input.ReferencePrefix ?? "").Trim();
        var padding = input.ReferenceSequencePadding;
        var allowedTokens = new[] { "{PREFIX}", "{YEAR}", "{SEQ}" };
        var validFormat = !string.IsNullOrWhiteSpace(format) && format.Length <= 100
            && allowedTokens.All(token => format.Split(token, StringSplitOptions.None).Length == 2)
            && !format.Replace("{PREFIX}", "").Replace("{YEAR}", "").Replace("{SEQ}", "")
                .Contains('{') && !format.Replace("{PREFIX}", "").Replace("{YEAR}", "").Replace("{SEQ}", "").Contains('}');
        if (!validFormat || string.IsNullOrWhiteSpace(prefix) || prefix.Length > 20
            || !System.Text.RegularExpressions.Regex.IsMatch(prefix, "^[A-Za-z0-9-]+$")
            || padding is < 1 or > 12)
        {
            TempData["Error"] = "Invalid numbering settings. Use each token {PREFIX}, {YEAR} and {SEQ} exactly once; prefix may contain letters, numbers and hyphens; sequence padding must be 1–12.";
            return RedirectToAction(nameof(Letterhead));
        }

        current.HeaderHtml = sanitizer.Sanitize(input.HeaderHtml ?? "");
        current.FooterHtml = sanitizer.Sanitize(input.FooterHtml ?? "");
        current.ReferenceFormat = format;
        current.ReferencePrefix = prefix;
        current.ReferenceSequencePadding = padding;
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Letterhead updated", current.Id.ToString());
        TempData["Success"] = "Letterhead settings saved.";
        return RedirectToAction(nameof(Letterhead));
    }

    public async Task<IActionResult> Audit()
    {
        return View(await db.AuditLogs.OrderByDescending(x => x.PerformedDate).Take(500).ToListAsync());
    }
}
