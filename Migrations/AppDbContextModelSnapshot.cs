using LetterVault.Data;
using LetterVault.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LetterVault.Migrations;

[DbContext(typeof(AppDbContext))]
public sealed class AppDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder b)
    {
        b.HasAnnotation("ProductVersion", "10.0.16");
        b.HasAnnotation("Relational:MaxIdentifierLength", 63);
        Microsoft.EntityFrameworkCore.NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(b);

        b.Entity<Department>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<bool>("IsActive").HasColumnType("boolean");
            e.Property<string>("Name").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            e.Property<string>("ShortCode").HasMaxLength(12).HasColumnType("character varying(12)");
            e.HasKey("Id");
            e.HasIndex("Name").IsUnique();
            e.HasIndex("ShortCode").IsUnique().HasFilter("\"ShortCode\" IS NOT NULL");
            e.ToTable("Departments");
        });

        b.Entity<Showroom>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<string>("Address").HasMaxLength(500).HasColumnType("character varying(500)");
            e.Property<string>("AddressLine2").HasMaxLength(500).HasColumnType("character varying(500)");
            e.Property<string>("PinCode").HasMaxLength(6).HasColumnType("character varying(6)");
            e.Property<string>("Website").HasMaxLength(254).HasColumnType("character varying(254)");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<string>("Email").HasMaxLength(254).HasColumnType("character varying(254)");
            e.Property<string>("GSTIN").HasMaxLength(15).HasColumnType("character varying(15)");
            e.Property<bool>("IsActive").HasColumnType("boolean");
            e.Property<string>("Location").HasMaxLength(200).HasColumnType("character varying(200)");
            e.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("character varying(150)");
            e.Property<string>("Phone").HasMaxLength(30).HasColumnType("character varying(30)");
            e.Property<string>("ShortCode").HasMaxLength(12).HasColumnType("character varying(12)");
            e.Property<string>("State").HasMaxLength(100).HasColumnType("character varying(100)");
            e.HasKey("Id");
            e.HasIndex("Name").IsUnique();
            e.HasIndex("ShortCode").IsUnique().HasFilter("\"ShortCode\" IS NOT NULL");
            e.ToTable("Showrooms");
        });

        b.Entity<AppRole>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<bool>("IsActive").HasColumnType("boolean");
            e.Property<string>("Name").IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            e.Property<string>("PermissionProfile").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            e.Property<string>("PermissionsJson").IsRequired().HasColumnType("text");
            e.HasKey("Id");
            e.HasIndex("Name").IsUnique();
            e.ToTable("Roles");
        });

        b.Entity<AppUser>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<int?>("DepartmentId").HasColumnType("integer");
            e.Property<string>("DisplayName").IsRequired().HasMaxLength(150).HasColumnType("character varying(150)");
            e.Property<bool>("IsActive").HasColumnType("boolean");
            e.Property<bool>("IsSuperAdmin").HasColumnType("boolean");
            e.Property<string>("PasswordHash").IsRequired().HasColumnType("text");
            e.Property<int?>("ReportingManagerId").HasColumnType("integer");
            e.Property<string>("Role").IsRequired().HasColumnType("text");
            e.Property<int?>("ShowroomId").HasColumnType("integer");
            e.Property<string>("Username").IsRequired().HasColumnType("text");
            e.HasKey("Id");
            e.HasIndex("DepartmentId");
            e.HasIndex("ReportingManagerId");
            e.HasIndex("ShowroomId");
            e.HasIndex("Username").IsUnique();
            e.ToTable("Users", t => t.HasCheckConstraint("CK_Users_NoSelfReporting", "\"ReportingManagerId\" IS NULL OR \"ReportingManagerId\" <> \"Id\""));
        });

        b.Entity<LetterHead>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<string>("CompanyCIN").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            e.Property<string>("CompanyGSTIN").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<double>("BodyBottomMarginMm").HasColumnType("double precision");
            e.Property<double>("BodyTopMarginMm").HasColumnType("double precision");
            e.Property<string>("FooterHtml").IsRequired().HasColumnType("text");
            e.Property<string>("HeaderDetailsAlignment").IsRequired().HasMaxLength(10).HasColumnType("character varying(10)");
            e.Property<string>("HeaderDetailsColor").IsRequired().HasMaxLength(8).HasColumnType("character varying(8)");
            e.Property<double>("HeaderDetailsFontSizePt").HasColumnType("double precision");
            e.Property<double>("HeaderDetailsHeightPercent").HasColumnType("double precision");
            e.Property<double>("HeaderDetailsLeftPercent").HasColumnType("double precision");
            e.Property<double>("HeaderDetailsTopPercent").HasColumnType("double precision");
            e.Property<double>("HeaderDetailsWidthPercent").HasColumnType("double precision");
            e.Property<string>("FooterLocations").IsRequired().HasMaxLength(250).HasColumnType("character varying(250)");
            e.Property<string>("HeaderHtml").IsRequired().HasColumnType("text");
            e.Property<bool>("IsActive").HasColumnType("boolean");
            e.Property<string>("Name").IsRequired().HasColumnType("text");
            e.Property<string>("PlaceholderLayoutJson").IsRequired().HasColumnType("text");
            e.Property<string>("ReferenceFormat").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            e.Property<string>("ReferencePrefix").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            e.Property<string>("TemplateArtworkPath").HasMaxLength(500).HasColumnType("character varying(500)");
            e.Property<int>("ReferenceSequencePadding").HasColumnType("integer");
            e.HasKey("Id");
            e.ToTable("LetterHeads");
        });

        b.Entity<Letter>(e =>
        {
            e.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("integer");
            e.Property<int?>("ApproverUserId").HasColumnType("integer");
            e.Property<string>("ContentHtml").IsRequired().HasColumnType("text");
            e.Property<DateTime>("CreatedDate").HasColumnType("timestamp with time zone");
            e.Property<int>("CreatedById").HasColumnType("integer");
            e.Property<string>("Department").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            e.Property<DateTime?>("DecisionDate").HasColumnType("timestamp with time zone");
            e.Property<int?>("DecisionById").HasColumnType("integer");
            e.Property<DateTime>("LetterDate").HasColumnType("timestamp without time zone");
            e.Property<int?>("ModifiedById").HasColumnType("integer");
            e.Property<DateTime?>("ModifiedDate").HasColumnType("timestamp with time zone");
            e.Property<string>("PdfFilePath").HasColumnType("text");
            e.Property<string>("LetterheadSnapshotJson").HasColumnType("text");
            e.Property<string>("ReferenceNo").HasMaxLength(450).HasColumnType("character varying(450)");
            e.Property<string>("RejectionReason").HasMaxLength(2000).HasColumnType("character varying(2000)");
            e.Property<DateTime?>("SubmittedDate").HasColumnType("timestamp with time zone");
            e.Property<string>("Showroom").IsRequired().HasMaxLength(150).HasColumnType("character varying(150)");
            e.Property<string>("Status").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            e.Property<string>("Subject").IsRequired().HasMaxLength(250).HasColumnType("character varying(250)");
            e.HasKey("Id");
            e.HasIndex("ApproverUserId", "Status", "SubmittedDate");
            e.HasIndex("CreatedById");
            e.HasIndex("DecisionById");
            e.HasIndex("LetterDate", "Department", "Showroom");
            e.HasIndex("ModifiedById");
            e.HasIndex("ReferenceNo").IsUnique().HasFilter("\"ReferenceNo\" IS NOT NULL");
            e.ToTable("Letters", t => t.HasCheckConstraint("CK_Letters_ReferenceMatchesWorkflowStatus",
                "(\"Status\" IN ('Draft', 'Pending Approval', 'Rejected') AND \"ReferenceNo\" IS NULL) OR (\"Status\" IN ('Approved', 'Archived') AND \"ReferenceNo\" IS NOT NULL)"));
        });

        b.Entity<LetterCounter>(e =>
        {
            e.Property<int>("Year").ValueGeneratedNever().HasColumnType("integer");
            e.Property<int>("LastNumber").HasColumnType("integer");
            e.Property<DateTime>("UpdatedDate").HasColumnType("timestamp with time zone");
            e.HasKey("Year");
            e.ToTable("Counters");
        });

        b.Entity<LetterReferenceCounter>(e =>
        {
            e.Property<string>("ScopeKey").IsRequired().HasMaxLength(300).HasColumnType("character varying(300)");
            e.Property<int>("FinancialYearStart").ValueGeneratedNever().HasColumnType("integer");
            e.Property<int>("LastNumber").HasColumnType("integer");
            e.Property<DateTime>("UpdatedDate").HasColumnType("timestamp with time zone");
            e.HasKey("ScopeKey", "FinancialYearStart");
            e.ToTable("LetterReferenceCounters");
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint");
            e.Property<string>("Action").IsRequired().HasColumnType("text");
            e.Property<string>("Details").HasColumnType("text");
            e.Property<string>("Module").IsRequired().HasColumnType("text");
            e.Property<DateTime>("PerformedDate").HasColumnType("timestamp with time zone");
            e.Property<int?>("PerformedById").HasColumnType("integer");
            e.Property<string>("RecordId").HasColumnType("text");
            e.HasKey("Id");
            e.HasIndex("PerformedDate");
            e.ToTable("AuditLogs");
        });

        b.Entity<SetupState>(e =>
        {
            e.Property<int>("Id").ValueGeneratedNever().HasColumnType("integer");
            e.Property<DateTime?>("CompletedDate").HasColumnType("timestamp with time zone");
            e.Property<bool>("IsComplete").HasColumnType("boolean");
            e.HasKey("Id");
            e.ToTable("SetupStates");
        });

        b.Entity<UserDepartment>(e =>
        {
            e.Property<int>("UserId").HasColumnType("integer");
            e.Property<int>("DepartmentId").HasColumnType("integer");
            e.HasKey("UserId", "DepartmentId");
            e.HasIndex("DepartmentId");
            e.ToTable("UserDepartments");
        });

        b.Entity<UserShowroom>(e =>
        {
            e.Property<int>("UserId").HasColumnType("integer");
            e.Property<int>("ShowroomId").HasColumnType("integer");
            e.HasKey("UserId", "ShowroomId");
            e.HasIndex("ShowroomId");
            e.ToTable("UserShowrooms");
        });

        b.Entity<AppUser>().HasOne(x => x.Department).WithMany().HasForeignKey("DepartmentId").OnDelete(DeleteBehavior.SetNull);
        b.Entity<AppUser>().HasOne(x => x.Showroom).WithMany().HasForeignKey("ShowroomId").OnDelete(DeleteBehavior.SetNull);
        b.Entity<AppUser>().HasOne(x => x.ReportingManager).WithMany(x => x.DirectReports).HasForeignKey("ReportingManagerId").OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.ApproverUser).WithMany().HasForeignKey("ApproverUserId").OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne<AppUser>().WithMany().HasForeignKey("DecisionById").OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.CreatedBy).WithMany().HasForeignKey("CreatedById").OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.ModifiedBy).WithMany().HasForeignKey("ModifiedById").OnDelete(DeleteBehavior.Restrict);
        b.Entity<UserDepartment>().HasOne(x => x.User).WithMany(x => x.DepartmentAssignments).HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserDepartment>().HasOne(x => x.Department).WithMany().HasForeignKey("DepartmentId").OnDelete(DeleteBehavior.Restrict);
        b.Entity<UserShowroom>().HasOne(x => x.User).WithMany(x => x.ShowroomAssignments).HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserShowroom>().HasOne(x => x.Showroom).WithMany().HasForeignKey("ShowroomId").OnDelete(DeleteBehavior.Restrict);
    }
}
