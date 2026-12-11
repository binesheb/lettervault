using LetterVault.Data;
using LetterVault.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<ReferenceNumberService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<PdfService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Denied";
        o.Cookie.Name = "LetterVault.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();
QuestPDF.Settings.License = LicenseType.Community;

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseBootstrap");
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var ready = false;
    for (var attempt = 1; attempt <= 30 && !ready; attempt++)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
            await DbSeeder.SeedAsync(db, app.Configuration);
            ready = true;
        }
        catch (Exception ex) when (attempt < 30)
        {
            logger.LogWarning(ex, "Database not ready (attempt {Attempt}/30). Retrying in 2 seconds.", attempt);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
    if (!ready) throw new InvalidOperationException("LetterVault could not initialise its database.");
}
app.MapControllerRoute(name: "default", pattern: "{controller=Dashboard}/{action=Index}/{id?}");
app.Run();