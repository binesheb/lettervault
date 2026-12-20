using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using System.Net;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    var trustedProxy = builder.Configuration["LETTERVAULT_TRUSTED_PROXY"];
    if (IPAddress.TryParse(trustedProxy, out var proxyAddress))
        options.KnownProxies.Add(proxyAddress);
});
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<ReferenceNumberService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<PdfService>();
builder.Services.AddScoped<LetterAccessService>();
builder.Services.AddScoped<ActiveUserCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.EventsType = typeof(ActiveUserCookieEvents);
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Denied";
        o.Cookie.Name = "LetterVault.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        // Explicit trusted-LAN HTTP opt-in. SameAsRequest allows LAN HTTP,
        // while forwarded HTTPS requests from the trusted Nginx proxy still get
        // Secure cookies because UseForwardedHeaders runs before authentication.
        // Without the opt-in, the secure default remains CookieSecurePolicy.Always.
        var allowInsecureLanHttp = builder.Configuration.GetValue<bool>("LETTERVAULT_ALLOW_INSECURE_HTTP");
        o.Cookie.SecurePolicy = allowInsecureLanHttp
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization(LetterVault.Services.PermissionCatalog.Register);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.AddPolicy("setup", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
var questPdfLicense = builder.Configuration["LETTERVAULT_QUESTPDF_LICENSE"]?.Trim().ToLowerInvariant();
QuestPDF.Settings.License = questPdfLicense switch
{
    "community" => LicenseType.Community,
    "professional" => LicenseType.Professional,
    "enterprise" => LicenseType.Enterprise,
    _ => throw new InvalidOperationException(
        "Set LETTERVAULT_QUESTPDF_LICENSE to Community, Professional or Enterprise after confirming the applicable QuestPDF licence for the deploying legal entity.")
};

var app = builder.Build();
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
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
            // This release is a clean-install baseline. The migration creates the complete
            // current PostgreSQL schema; no SQL Server schema-repair statements are run.
            await db.Database.MigrateAsync();
            // Upgrade installations that already recorded the single PostgreSQL baseline
            // before semantic placeholder storage was added. Fresh installs already have
            // this column from the baseline migration, so IF NOT EXISTS is a no-op.
            await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE IF EXISTS "LetterHeads"
                ADD COLUMN IF NOT EXISTS "PlaceholderLayoutJson" text NOT NULL
                DEFAULT '';
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "LetterHeads"
                SET "PlaceholderLayoutJson" = {LetterheadPlaceholderLayout.DefaultJson}
                WHERE CASE
                    WHEN "PlaceholderLayoutJson" IS NULL OR "PlaceholderLayoutJson" = '' THEN true
                    ELSE jsonb_array_length("PlaceholderLayoutJson"::jsonb -> 'Elements') = 0
                END;
                """);
            await DbSeeder.SeedAsync(db);
            ready = true;
        }
        catch (Exception ex) when (attempt < 30)
        {
            logger.LogWarning(ex, "PostgreSQL is not ready (attempt {Attempt}/30). Retrying in 2 seconds.", attempt);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
    if (!ready) throw new InvalidOperationException("LetterVault could not initialise PostgreSQL.");
}
app.MapControllerRoute(name: "default", pattern: "{controller=Dashboard}/{action=Index}/{id?}");
app.Run();
