using LetterVault.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Web.Data;
public static class Bootstrapper
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LetterVaultDbContext>();
        if (!await db.Database.CanConnectAsync()) return;
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in LetterRoles.All)
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
        if (!await db.Departments.AnyAsync())
        {
            db.Departments.AddRange(new Department { Name = "Administration" }, new Department { Name = "Accounts" },
                new Department { Name = "Human Resources" }, new Department { Name = "Operations" }, new Department { Name = "Management" });
            await db.SaveChangesAsync();
        }
        if (!await db.LetterHeads.AnyAsync())
        {
            db.LetterHeads.Add(new LetterHead { Name = "Default Letterhead", CompanyName = "Jayalakshmi Silks Pvt Ltd",
                FooterText = "This correspondence is intended for its addressed recipient." });
            await db.SaveChangesAsync();
        }
        var username = config["Admin:Username"]; var email = config["Admin:Email"]; var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password) || password.StartsWith("Replace-", StringComparison.Ordinal)) return;
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await manager.FindByNameAsync(username) is null)
        {
            var admin = new ApplicationUser { UserName = username, Email = email, FullName = "LetterVault Administrator", EmailConfirmed = true };
            var result = await manager.CreateAsync(admin, password);
            if (result.Succeeded) await manager.AddToRoleAsync(admin, LetterRoles.Administrator);
        }
    }
}
