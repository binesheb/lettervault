using LetterVault.Web.Data;
using LetterVault.Web.Models;
using LetterVault.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
builder.Services.AddDbContext<LetterVaultDbContext>(o => o.UseSqlServer(connectionString, s => s.EnableRetryOnFailure()));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
{
    o.Password.RequiredLength = 12; o.Password.RequireDigit = true; o.Password.RequireLowercase = true;
    o.Password.RequireUppercase = true; o.Password.RequireNonAlphanumeric = true;
    o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    o.User.RequireUniqueEmail = true;
}).AddEntityFrameworkStores<LetterVaultDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "__Host-LetterVault.Auth"; o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Strict;
    o.LoginPath = "/login"; o.SlidingExpiration = true; o.ExpireTimeSpan = TimeSpan.FromHours(8);
});
builder.Services.AddControllers(); builder.Services.AddAuthorization();
builder.Services.AddScoped<ReferenceNumberService>(); builder.Services.AddScoped<LetterPdfService>(); builder.Services.AddScoped<AuditService>();
// Confirm QuestPDF licence eligibility before production deployment.
QuestPDF.Settings.License = LicenseType.Community;
builder.Services.AddProblemDetails(); builder.Services.AddHealthChecks();
var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler(); app.UseHsts(); }
app.UseHttpsRedirection(); app.UseDefaultFiles(); app.UseStaticFiles();
app.UseAuthentication(); app.UseAuthorization();
app.MapControllers(); app.MapHealthChecks("/health"); app.MapFallbackToFile("index.html");
await Bootstrapper.SeedAsync(app.Services, app.Configuration);
app.Run();
public partial class Program { }
