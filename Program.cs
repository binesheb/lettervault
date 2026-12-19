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
            // Additive branding-profile fields for dynamic showroom letterheads and the
            // company-wide CDR-approved footer. Existing showroom and letterhead data is preserved.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Showrooms', N'U') IS NOT NULL
                   AND COL_LENGTH('dbo.Showrooms', 'Email') IS NULL
                    ALTER TABLE dbo.Showrooms ADD Email nvarchar(254) NULL;
                IF OBJECT_ID(N'dbo.LetterHeads', N'U') IS NOT NULL
                BEGIN
                    IF COL_LENGTH('dbo.LetterHeads', 'FooterLocations') IS NULL
                        ALTER TABLE dbo.LetterHeads ADD FooterLocations nvarchar(250) NOT NULL
                            CONSTRAINT DF_LetterHeads_FooterLocations DEFAULT N'KOCHI | TRIVANDRUM | THRISSUR | CALICUT | MANGALORE';
                    IF COL_LENGTH('dbo.LetterHeads', 'CompanyGSTIN') IS NULL
                        ALTER TABLE dbo.LetterHeads ADD CompanyGSTIN nvarchar(30) NOT NULL
                            CONSTRAINT DF_LetterHeads_CompanyGSTIN DEFAULT N'32AABCJ9829N1Z3';
                    IF COL_LENGTH('dbo.LetterHeads', 'CompanyCIN') IS NULL
                        ALTER TABLE dbo.LetterHeads ADD CompanyCIN nvarchar(30) NOT NULL
                            CONSTRAINT DF_LetterHeads_CompanyCIN DEFAULT N'U52321KL1994PTC007763';
                END;
                """);

            // First-run state and Superadmin flag are additive. Existing users are
            // recognised as a legacy installation and are never redirected into setup.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.SetupStates', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.SetupStates (
                        Id int NOT NULL CONSTRAINT PK_SetupStates PRIMARY KEY,
                        IsComplete bit NOT NULL,
                        CompletedDate datetime2 NULL
                    );
                END;
                """);
            // A pre-release build briefly created SetupStates.Id as IDENTITY. Convert
            // that singleton table to a fixed key while preserving any completion row.
            await db.Database.ExecuteSqlRawAsync("""
                IF EXISTS (
                    SELECT 1 FROM sys.identity_columns
                    WHERE object_id = OBJECT_ID(N'dbo.SetupStates') AND name = N'Id'
                )
                BEGIN
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;
                    CREATE TABLE dbo.SetupStates_Replacement (
                        Id int NOT NULL CONSTRAINT PK_SetupStates_Replacement PRIMARY KEY,
                        IsComplete bit NOT NULL,
                        CompletedDate datetime2 NULL
                    );
                    INSERT INTO dbo.SetupStates_Replacement (Id, IsComplete, CompletedDate)
                    SELECT Id, IsComplete, CompletedDate FROM dbo.SetupStates;
                    DROP TABLE dbo.SetupStates;
                    EXEC sp_rename N'dbo.SetupStates_Replacement', N'SetupStates';
                    COMMIT TRANSACTION;
                END;
                """);
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Users', 'IsSuperAdmin') IS NULL
                    ALTER TABLE dbo.Users ADD IsSuperAdmin bit NOT NULL
                        CONSTRAINT DF_Users_IsSuperAdmin DEFAULT 0;
                IF COL_LENGTH('dbo.Users', 'DisplayName') IS NULL
                    ALTER TABLE dbo.Users ADD DisplayName nvarchar(150) NOT NULL
                        CONSTRAINT DF_Users_DisplayName DEFAULT '';
                UPDATE dbo.Users SET DisplayName = Username
                WHERE DisplayName IS NULL OR LTRIM(RTRIM(DisplayName)) = '';
                """);
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
                   AND COL_LENGTH('dbo.Roles', 'PermissionsJson') IS NULL
                    ALTER TABLE dbo.Roles ADD PermissionsJson nvarchar(max) NOT NULL
                        CONSTRAINT DF_Roles_PermissionsJson DEFAULT '[]';
                """);
            await db.Database.ExecuteSqlRawAsync("""
                -- Promote the first existing active Administrator on legacy installs.
                -- This preserves access while establishing the new Superadmin governance role.
                IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE IsSuperAdmin = 1)
                    UPDATE dbo.Users
                    SET IsSuperAdmin = 1
                    WHERE Id = (
                        SELECT TOP (1) Id FROM dbo.Users
                        WHERE IsActive = 1 AND Role = N'Administrator'
                        ORDER BY Id
                    );
                IF EXISTS (SELECT 1 FROM dbo.Users)
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM dbo.SetupStates WHERE Id = 1)
                        INSERT INTO dbo.SetupStates (Id, IsComplete, CompletedDate)
                        VALUES (1, 1, SYSUTCDATETIME());
                    ELSE
                        UPDATE dbo.SetupStates
                        SET IsComplete = 1, CompletedDate = COALESCE(CompletedDate, SYSUTCDATETIME())
                        WHERE Id = 1;
                END;
                """);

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
                UPDATE dbo.LetterHeads
                SET ReferenceFormat = '{{PREFIX}}/{{SHOWROOM}}/{{DEPARTMENT}}/{{YEAR}}/{{SEQ}}',
                    ReferencePrefix = 'JSPL',
                    ReferenceSequencePadding = 6
                WHERE ReferenceFormat IN ('{{PREFIX}}/{{YEAR}}/{{SEQ}}', 'JS/{{PREFIX}}/{{YEAR}}/{{SEQ}}');
                """);

            // Additive organization-management upgrade. Existing users and letters are retained.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Departments (
                        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
                        Name nvarchar(100) NOT NULL,
                        IsActive bit NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT 1,
                        CreatedDate datetime2 NOT NULL CONSTRAINT DF_Departments_CreatedDate DEFAULT SYSUTCDATETIME()
                    );
                    CREATE UNIQUE INDEX IX_Departments_Name ON dbo.Departments(Name);
                END;
                IF OBJECT_ID(N'dbo.Showrooms', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Showrooms (
                        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Showrooms PRIMARY KEY,
                        Name nvarchar(150) NOT NULL,
                        Location nvarchar(200) NULL,
                        IsActive bit NOT NULL CONSTRAINT DF_Showrooms_IsActive DEFAULT 1,
                        CreatedDate datetime2 NOT NULL CONSTRAINT DF_Showrooms_CreatedDate DEFAULT SYSUTCDATETIME()
                    );
                    CREATE UNIQUE INDEX IX_Showrooms_Name ON dbo.Showrooms(Name);
                END;
                IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Roles (
                        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
                        Name nvarchar(80) NOT NULL,
                        PermissionProfile nvarchar(30) NOT NULL,
                        IsActive bit NOT NULL CONSTRAINT DF_Roles_IsActive DEFAULT 1,
                        CreatedDate datetime2 NOT NULL CONSTRAINT DF_Roles_CreatedDate DEFAULT SYSUTCDATETIME()
                    );
                    CREATE UNIQUE INDEX IX_Roles_Name ON dbo.Roles(Name);
                END;
                IF COL_LENGTH('dbo.Users', 'DepartmentId') IS NULL
                    ALTER TABLE dbo.Users ADD DepartmentId int NULL;
                IF COL_LENGTH('dbo.Users', 'ShowroomId') IS NULL
                    ALTER TABLE dbo.Users ADD ShowroomId int NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.Users') AND referenced_object_id = OBJECT_ID(N'dbo.Departments'))
                    ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_Departments_DepartmentId
                        FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(Id) ON DELETE SET NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.Users') AND referenced_object_id = OBJECT_ID(N'dbo.Showrooms'))
                    ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_Showrooms_ShowroomId
                        FOREIGN KEY (ShowroomId) REFERENCES dbo.Showrooms(Id) ON DELETE SET NULL;
                """);

            // Roles may have been created by the organization upgrade above; ensure
            // the explicit permission payload exists before DbSeeder reads role records.
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Roles', 'PermissionsJson') IS NULL
                    ALTER TABLE dbo.Roles ADD PermissionsJson nvarchar(max) NOT NULL
                        CONSTRAINT DF_Roles_PermissionsJson DEFAULT '[]';
                """);

            // Additive many-to-many user assignments. Migrate existing single assignments once.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.UserDepartments', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.UserDepartments (
                        UserId int NOT NULL,
                        DepartmentId int NOT NULL,
                        CONSTRAINT PK_UserDepartments PRIMARY KEY (UserId, DepartmentId),
                        CONSTRAINT FK_UserDepartments_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE,
                        CONSTRAINT FK_UserDepartments_Departments_DepartmentId FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(Id)
                    );
                    CREATE INDEX IX_UserDepartments_DepartmentId ON dbo.UserDepartments(DepartmentId);
                END;
                IF OBJECT_ID(N'dbo.UserShowrooms', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.UserShowrooms (
                        UserId int NOT NULL,
                        ShowroomId int NOT NULL,
                        CONSTRAINT PK_UserShowrooms PRIMARY KEY (UserId, ShowroomId),
                        CONSTRAINT FK_UserShowrooms_Users_UserId FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE,
                        CONSTRAINT FK_UserShowrooms_Showrooms_ShowroomId FOREIGN KEY (ShowroomId) REFERENCES dbo.Showrooms(Id)
                    );
                    CREATE INDEX IX_UserShowrooms_ShowroomId ON dbo.UserShowrooms(ShowroomId);
                END;
                INSERT INTO dbo.UserDepartments (UserId, DepartmentId)
                SELECT u.Id, u.DepartmentId FROM dbo.Users u
                WHERE u.DepartmentId IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM dbo.UserDepartments ud WHERE ud.UserId = u.Id AND ud.DepartmentId = u.DepartmentId);
                INSERT INTO dbo.UserShowrooms (UserId, ShowroomId)
                SELECT u.Id, u.ShowroomId FROM dbo.Users u
                WHERE u.ShowroomId IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM dbo.UserShowrooms us WHERE us.UserId = u.Id AND us.ShowroomId = u.ShowroomId);
                """);
            // Existing letters are not assigned a guessed showroom. They remain visible
            // only to their creator and Administrators until reviewed and classified.
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Letters', 'Showroom') IS NULL
                    ALTER TABLE dbo.Letters ADD Showroom nvarchar(150) NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Letters')
                    AND name = N'IX_Letters_LetterDate_Department_Showroom')
                    CREATE INDEX IX_Letters_LetterDate_Department_Showroom
                    ON dbo.Letters(LetterDate, Department, Showroom);
                """);
            // Add optional shortcodes to existing organization records without rewriting old letters.
            // Keep column additions and index creation in separate SQL commands.
            // SQL Server may compile CREATE INDEX against the pre-ALTER schema when both
            // statements are submitted in one batch, producing "Invalid column name".
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Departments', 'ShortCode') IS NULL
                    ALTER TABLE dbo.Departments ADD ShortCode nvarchar(12) NULL;
                IF COL_LENGTH('dbo.Showrooms', 'ShortCode') IS NULL
                    ALTER TABLE dbo.Showrooms ADD ShortCode nvarchar(12) NULL;
                """);
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Departments') AND name = N'IX_Departments_ShortCode')
                    CREATE UNIQUE INDEX IX_Departments_ShortCode ON dbo.Departments(ShortCode) WHERE ShortCode IS NOT NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Showrooms') AND name = N'IX_Showrooms_ShortCode')
                    CREATE UNIQUE INDEX IX_Showrooms_ShortCode ON dbo.Showrooms(ShortCode) WHERE ShortCode IS NOT NULL;
                """);

            // Add showroom letterhead metadata. Nullable additions preserve existing records.
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Showrooms', 'Address') IS NULL
                    ALTER TABLE dbo.Showrooms ADD Address nvarchar(500) NULL;
                IF COL_LENGTH('dbo.Showrooms', 'State') IS NULL
                    ALTER TABLE dbo.Showrooms ADD State nvarchar(100) NULL;
                IF COL_LENGTH('dbo.Showrooms', 'GSTIN') IS NULL
                    ALTER TABLE dbo.Showrooms ADD GSTIN nvarchar(15) NULL;
                IF COL_LENGTH('dbo.Showrooms', 'Phone') IS NULL
                    ALTER TABLE dbo.Showrooms ADD Phone nvarchar(30) NULL;
                """);

            // Additive, non-destructive table for showroom + department + financial-year sequences.
            // Existing yearly Counters and issued Letter.ReferenceNo values remain untouched.
            await db.Database.ExecuteSqlRawAsync("""
                IF OBJECT_ID(N'dbo.LetterReferenceCounters', N'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.LetterReferenceCounters
                    (
                        ScopeKey nvarchar(300) NOT NULL,
                        FinancialYearStart int NOT NULL,
                        LastNumber int NOT NULL,
                        UpdatedDate datetime2 NOT NULL CONSTRAINT DF_LetterReferenceCounters_UpdatedDate DEFAULT SYSUTCDATETIME(),
                        CONSTRAINT PK_LetterReferenceCounters PRIMARY KEY (ScopeKey, FinancialYearStart)
                    );
                END;
                """);

            // Optional Reporting Manager and approval workflow upgrade.
            // Keep column creation, constraints/alterations, and index creation in
            // separate SQL batches. SQL Server may bind index statements against
            // the pre-ALTER schema when DDL is combined in one batch.
            await db.Database.ExecuteSqlRawAsync("""
                IF COL_LENGTH('dbo.Users', 'ReportingManagerId') IS NULL
                    ALTER TABLE dbo.Users ADD ReportingManagerId int NULL;
                IF COL_LENGTH('dbo.Letters', 'ApproverUserId') IS NULL
                    ALTER TABLE dbo.Letters ADD ApproverUserId int NULL;
                IF COL_LENGTH('dbo.Letters', 'SubmittedDate') IS NULL
                    ALTER TABLE dbo.Letters ADD SubmittedDate datetime2 NULL;
                IF COL_LENGTH('dbo.Letters', 'DecisionById') IS NULL
                    ALTER TABLE dbo.Letters ADD DecisionById int NULL;
                IF COL_LENGTH('dbo.Letters', 'DecisionDate') IS NULL
                    ALTER TABLE dbo.Letters ADD DecisionDate datetime2 NULL;
                IF COL_LENGTH('dbo.Letters', 'RejectionReason') IS NULL
                    ALTER TABLE dbo.Letters ADD RejectionReason nvarchar(2000) NULL;
                """);

            // Add constraints and normalize legacy data only after all new columns exist.
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM sys.foreign_key_columns fkc
                    JOIN sys.foreign_keys fk ON fk.object_id = fkc.constraint_object_id
                    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.Users')
                      AND COL_NAME(fkc.parent_object_id, fkc.parent_column_id) = N'ReportingManagerId'
                )
                    ALTER TABLE dbo.Users ADD CONSTRAINT FK_Users_ReportingManager
                        FOREIGN KEY (ReportingManagerId) REFERENCES dbo.Users(Id);
                IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Users_NoSelfReporting')
                    ALTER TABLE dbo.Users ADD CONSTRAINT CK_Users_NoSelfReporting
                        CHECK (ReportingManagerId IS NULL OR ReportingManagerId <> Id);

                IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Letters') AND name = N'IX_Letters_ReferenceNo'
                    AND filter_definition IS NULL)
                    DROP INDEX IX_Letters_ReferenceNo ON dbo.Letters;
                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Letters') AND name = N'ReferenceNo'
                      AND (is_nullable = 0 OR max_length <> 900)
                )
                    ALTER TABLE dbo.Letters ALTER COLUMN ReferenceNo nvarchar(450) NULL;

                IF NOT EXISTS (
                    SELECT 1 FROM sys.foreign_key_columns fkc
                    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.Letters')
                      AND COL_NAME(fkc.parent_object_id, fkc.parent_column_id) = N'ApproverUserId'
                )
                    ALTER TABLE dbo.Letters ADD CONSTRAINT FK_Letters_ApproverUser
                        FOREIGN KEY (ApproverUserId) REFERENCES dbo.Users(Id);
                IF NOT EXISTS (
                    SELECT 1 FROM sys.foreign_key_columns fkc
                    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.Letters')
                      AND COL_NAME(fkc.parent_object_id, fkc.parent_column_id) = N'DecisionById'
                )
                    ALTER TABLE dbo.Letters ADD CONSTRAINT FK_Letters_DecisionBy
                        FOREIGN KEY (DecisionById) REFERENCES dbo.Users(Id);

                UPDATE dbo.Letters SET Status = N'Draft' WHERE Status IS NULL OR LTRIM(RTRIM(Status)) = N'';
                UPDATE dbo.Letters
                SET Status = N'Approved'
                WHERE ReferenceNo IS NOT NULL AND Status NOT IN (N'Archived', N'Approved');
                UPDATE dbo.Letters
                SET Status = N'Draft'
                WHERE ReferenceNo IS NULL AND Status NOT IN (N'Draft', N'Pending Approval', N'Rejected');

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID(N'dbo.Letters') AND name = N'Status'
                      AND (is_nullable = 1 OR max_length <> 60)
                )
                    ALTER TABLE dbo.Letters ALTER COLUMN Status nvarchar(30) NOT NULL;

                IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
                    WHERE parent_object_id = OBJECT_ID(N'dbo.Letters')
                      AND name = N'CK_Letters_ReferenceMatchesWorkflowStatus')
                    ALTER TABLE dbo.Letters WITH CHECK ADD CONSTRAINT CK_Letters_ReferenceMatchesWorkflowStatus
                        CHECK ((Status IN (N'Draft', N'Pending Approval', N'Rejected') AND ReferenceNo IS NULL)
                            OR (Status IN (N'Approved', N'Archived') AND ReferenceNo IS NOT NULL));
                """);

            // Indexes are created in a later batch so SQL Server compiles them
            // against the updated table definitions.
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Users')
                    AND name = N'IX_Users_ReportingManagerId')
                    CREATE INDEX IX_Users_ReportingManagerId ON dbo.Users(ReportingManagerId);

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Letters') AND name = N'IX_Letters_ReferenceNo')
                    CREATE UNIQUE INDEX IX_Letters_ReferenceNo ON dbo.Letters(ReferenceNo)
                        WHERE ReferenceNo IS NOT NULL;

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Letters')
                    AND name = N'IX_Letters_ApproverUserId_Status_SubmittedDate')
                    CREATE INDEX IX_Letters_ApproverUserId_Status_SubmittedDate
                        ON dbo.Letters(ApproverUserId, Status, SubmittedDate);
                """);

            await DbSeeder.SeedAsync(db);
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
