using LetterVault.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LetterVault.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("202612200001_ShowroomLetterheadContact")]
public sealed class ShowroomLetterheadContact : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Country", table: "Showrooms", type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "PostalCode", table: "Showrooms", type: "character varying(20)", maxLength: 20, nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "Website", table: "Showrooms", type: "character varying(200)", maxLength: 200, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Country", table: "Showrooms");
        migrationBuilder.DropColumn(name: "PostalCode", table: "Showrooms");
        migrationBuilder.DropColumn(name: "Website", table: "Showrooms");
    }
}
