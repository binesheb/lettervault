using LetterVault.Data;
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
});
QuestPDF.Settings.License = LicenseType.Community;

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
            await db.Database.EnsureCreatedAsync();

            // Repair installations created by versions that incorrectly made Counters.Year
            // an IDENTITY column. Preserve existing counter values while rebuilding the table.
            await db.Database.ExecuteSqlRawAsync("""
                IF EXISTS (
                    SELECT 1
                    FROM sys.identity_columns
                    WHERE object_id = OBJECT_ID(N'dbo.Counters')
                      AND name = N'Year'
                )
                BEGIN
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;

                    CREATE TABLE dbo.Counters_Replacement
                    (
                        [Year] int NOT NULL,
                        [LastNumber] int NOT NULL,
                        [UpdatedDate] datetime2 NOT NULL
                    );

                    INSERT INTO dbo.Counters_Replacement ([Year], [LastNumber], [UpdatedDate])
                    SELECT [Year], [LastNumber], [UpdatedDate]
                    FROM dbo.Counters;

                    DROP TABLE dbo.Counters;
                    EXEC sp_rename N'dbo.Counters_Replacement', N'Counters';
                    ALTER TABLE dbo.Counters
                        ADD CONSTRAINT PK_Counters PRIMARY KEY ([Year]);

                    COMMIT TRANSACTION;
                END;
                """);

            // Safe additive upgrade for databases originally created before configurable numbering existed.
            // Double braces are required because ExecuteSqlRaw uses composite-format parsing.
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.LetterHeads', 'ReferenceFormat') IS NULL
                    ALTER TABLE dbo.LetterHeads ADD ReferenceFormat nvarchar(100) NOT NULL
                        CONSTRAINT DF_LetterHeads_ReferenceFormat DEFAULT '{{PREFIX}}/{{YEAR}}/{{SEQ}}';
                IF COL_LENGTH('dbo.LetterHeads', 'ReferencePrefix') IS NULL
                    ALTER TABLE dbo.LetterHeads ADD ReferencePrefix nvarchar(20) NOT NULL
                        CONSTRAINT DF_LetterHeads_ReferencePrefix DEFAULT 'JS';
                IF COL_LENGTH('dbo.LetterHeads', 'ReferenceSequencePadding') IS NULL
                    ALTER TABLE dbo.LetterHeads ADD ReferenceSequencePadding int NOT NULL
                        CONSTRAINT DF_LetterHeads_ReferenceSequencePadding DEFAULT 6;
                """);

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
