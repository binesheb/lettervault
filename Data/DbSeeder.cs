using LetterVault.Models;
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

        var profiles = new[] { ("Administrator", "Administrator"), ("User", "User"), ("Read only", "ReadOnly") };
        foreach (var (name, profile) in profiles)
            if (!await db.Roles.AnyAsync(x => x.Name == name))
                db.Roles.Add(new AppRole { Name = name, PermissionProfile = profile });

        var departments = new[] { "Administration", "Accounts", "Human Resources", "Operations", "Marketing" };
        foreach (var name in departments)
            if (!await db.Departments.AnyAsync(x => x.Name == name))
                db.Departments.Add(new Department { Name = name });

        var username = config["LETTERVAULT_ADMIN_USERNAME"];
        var password = config["LETTERVAULT_ADMIN_PASSWORD"];
        if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password) &&
            !await db.Users.AnyAsync(x => x.Username == username))
            db.Users.Add(new AppUser
            {
                Username = username.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = "Administrator"
            });

        await db.SaveChangesAsync();
    }
}