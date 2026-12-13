using LetterVault.Models;
using LetterVault.Services;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, IConfiguration config)
    {
        if (!await db.LetterHeads.AnyAsync())
            db.LetterHeads.Add(new LetterHead
            {
                Name = "Jayalakshmi Silks — Default",
                HeaderHtml = "<div style='text-align:center'><h2>JAYALAKSHMI SILKS PVT LTD</h2><p>Official Correspondence</p></div>",
                FooterHtml = "<div style='text-align:center;font-size:9pt'>Jayalakshmi Silks Pvt Ltd</div>"
            });

        var profiles = new[] { ("Administrator", "Administrator"), ("User", "User"), ("ReadOnly", "ReadOnly") };
        foreach (var (name, profile) in profiles)
        {
            var existingRole = await db.Roles.SingleOrDefaultAsync(x => x.Name == name);
            if (existingRole is null)
                db.Roles.Add(new AppRole { Name = name, PermissionProfile = profile, PermissionsJson = PermissionCatalog.Serialize(PermissionCatalog.Defaults(profile)) });
            else if (string.IsNullOrWhiteSpace(existingRole.PermissionsJson) || existingRole.PermissionsJson == "[]")
                existingRole.PermissionsJson = PermissionCatalog.Serialize(PermissionCatalog.Defaults(profile));
        }

        var departments = new[] { "Administration", "Accounts", "Human Resources", "Operations", "Marketing" };
        foreach (var name in departments)
            if (!await db.Departments.AnyAsync(x => x.Name == name))
                db.Departments.Add(new Department { Name = name });

        var username = config["LETTERVAULT_ADMIN_USERNAME"];
        var password = config["LETTERVAULT_ADMIN_PASSWORD"];
        // A fresh install must be completed through the browser setup wizard.
        // Existing installations already have a user and are preserved as-is.
        if (await db.Users.AnyAsync() && !string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password) &&
            !await db.Users.AnyAsync(x => x.Username == username))
            db.Users.Add(new AppUser
            {
                Username = username.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = "Administrator"
            });

        await db.SaveChangesAsync();

        // Backfill suggested shortcodes for existing organization rows. Codes are
        // unique within their own entity type; suffix collisions deterministically.
        var departmentsInDb = await db.Departments.OrderBy(x => x.Id).ToListAsync();
        var usedDepartmentCodes = departmentsInDb.Where(x => !string.IsNullOrWhiteSpace(x.ShortCode))
            .Select(x => x.ShortCode!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in departmentsInDb.Where(x => string.IsNullOrWhiteSpace(x.ShortCode)))
        {
            item.ShortCode = MakeUniqueCode(OrganizationShortCode.Suggest(item.Name), usedDepartmentCodes);
            usedDepartmentCodes.Add(item.ShortCode);
        }

        var showroomsInDb = await db.Showrooms.OrderBy(x => x.Id).ToListAsync();
        var usedShowroomCodes = showroomsInDb.Where(x => !string.IsNullOrWhiteSpace(x.ShortCode))
            .Select(x => x.ShortCode!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in showroomsInDb.Where(x => string.IsNullOrWhiteSpace(x.ShortCode)))
        {
            item.ShortCode = MakeUniqueCode(OrganizationShortCode.Suggest(item.Name), usedShowroomCodes);
            usedShowroomCodes.Add(item.ShortCode);
        }
        await db.SaveChangesAsync();
    }

    private static string MakeUniqueCode(string suggested, HashSet<string> used)
    {
        var candidate = suggested;
        var suffix = 2;
        while (used.Contains(candidate))
        {
            var digits = suffix.ToString();
            candidate = suggested[..Math.Min(suggested.Length, 12 - digits.Length)] + digits;
            suffix++;
        }
        return candidate;
    }
}