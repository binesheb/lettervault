using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[AllowAnonymous]
public sealed class SetupController(AppDbContext db, ILogger<SetupController> logger, IConfiguration config) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await IsCompleteAsync()) return RedirectToAction("Login", "Account");
        if (await db.Users.AnyAsync()) return RedirectToAction("Login", "Account");
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Index(string? setupToken, string? companyName, string? username, string? password, string? confirmPassword)
    {
        if (await IsCompleteAsync()) return RedirectToAction("Login", "Account");
        var expectedSetupToken = config["LETTERVAULT_SETUP_TOKEN"];
        var suppliedTokenBytes = Encoding.UTF8.GetBytes(setupToken ?? "");
        var expectedTokenBytes = Encoding.UTF8.GetBytes(expectedSetupToken ?? "");
        if (expectedTokenBytes.Length == 0 ||
            !CryptographicOperations.FixedTimeEquals(suppliedTokenBytes, expectedTokenBytes))
            ModelState.AddModelError(nameof(setupToken), "Enter the one-time setup token printed by the installer.");

        var expectedSetupToken = config["LETTERVAULT_SETUP_TOKEN"];
        var suppliedTokenBytes = Encoding.UTF8.GetBytes(setupToken ?? "");
        var expectedTokenBytes = Encoding.UTF8.GetBytes(expectedSetupToken ?? "");
        if (expectedTokenBytes.Length == 0 ||
            !CryptographicOperations.FixedTimeEquals(suppliedTokenBytes, expectedTokenBytes))
            ModelState.AddModelError(nameof(setupToken), "Enter the one-time setup token printed by the installer.");

        companyName = (companyName ?? "").Trim();
        username = (username ?? "").Trim();

        if (companyName.Length is < 2 or > 150)
            ModelState.AddModelError(nameof(companyName), "Company name must be between 2 and 150 characters.");
        if (username.Length is < 3 or > 50 || !System.Text.RegularExpressions.Regex.IsMatch(username, @"^[A-Za-z0-9._-]+$"))
            ModelState.AddModelError(nameof(username), "Use 3–50 letters, numbers, dots, underscores or hyphens.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit) ||
            !password.Any(c => !char.IsLetterOrDigit(c)))
            ModelState.AddModelError(nameof(password), "Use at least 12 characters with uppercase, lowercase, number and symbol.");
        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            ModelState.AddModelError(nameof(confirmPassword), "Passwords do not match.");

        if (!ModelState.IsValid) return View();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = 'LetterVault_FirstRunSetup',
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 15000;
                IF @result < 0 THROW 51000, 'Could not acquire first-run setup lock.', 1;
                """);

            if (await db.SetupStates.AnyAsync(x => x.Id == 1 && x.IsComplete) || await db.Users.AnyAsync())
            {
                await transaction.RollbackAsync();
                return RedirectToAction("Login", "Account");
            }

            var adminRole = await db.Roles.SingleOrDefaultAsync(x => x.Name == "Administrator");
            if (adminRole is null)
            {
                adminRole = new AppRole { Name = "Administrator", PermissionProfile = "Administrator", PermissionsJson = PermissionCatalog.Serialize(PermissionCatalog.Defaults("Administrator")), IsActive = true };
                db.Roles.Add(adminRole);
            }
            adminRole.IsActive = true;
            adminRole.PermissionProfile = "Administrator";
            adminRole.PermissionsJson = PermissionCatalog.Serialize(PermissionCatalog.Defaults("Administrator"));

            var user = new AppUser
            {
                Username = username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = adminRole.Name,
                IsSuperAdmin = true,
                IsActive = true
            };
            db.Users.Add(user);

            var head = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
            var safeCompany = HtmlEncoder.Default.Encode(companyName);
            if (head is null)
            {
                db.LetterHeads.Add(new LetterHead
                {
                    Name = companyName,
                    HeaderHtml = "<div style='text-align:center'><p>Official Correspondence</p></div>",
                    FooterHtml = $"<div style='text-align:center;font-size:9pt'>{safeCompany}</div>",
                    IsActive = true
                });
            }
            else
            {
                head.Name = companyName;
                head.HeaderHtml = "<div style='text-align:center'><p>Official Correspondence</p></div>";
                head.FooterHtml = $"<div style='text-align:center;font-size:9pt'>{safeCompany}</div>";
            }

            var state = await db.SetupStates.SingleOrDefaultAsync(x => x.Id == 1);
            if (state is null)
            {
                state = new SetupState { Id = 1, IsComplete = true, CompletedDate = DateTime.UtcNow };
                db.SetupStates.Add(state);
            }
            else
            {
                state.IsComplete = true;
                state.CompletedDate = DateTime.UtcNow;
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction("Login", "Account");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LetterVault first-run setup transaction failed.");
            try { await transaction.RollbackAsync(); } catch (Exception rollbackError) { logger.LogError(rollbackError, "First-run setup rollback failed."); }
            ModelState.AddModelError("", "Setup could not be completed. No account was created. Please retry.");
            return View();
        }
    }

    private Task<bool> IsCompleteAsync() =>
        db.SetupStates.AnyAsync(x => x.Id == 1 && x.IsComplete);
}
