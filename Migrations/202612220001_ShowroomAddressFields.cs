using LetterVault.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LetterVault.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261222000000_ShowroomAddressFields")]
public sealed class ShowroomAddressFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "AddressLine2", table: "Showrooms", type: "character varying(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<string>(name: "PinCode", table: "Showrooms", type: "character varying(6)", maxLength: 6, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Website", table: "Showrooms", type: "character varying(254)", maxLength: 254, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Website", table: "Showrooms");
        migrationBuilder.DropColumn(name: "PinCode", table: "Showrooms");
        migrationBuilder.DropColumn(name: "AddressLine2", table: "Showrooms");
    }
}
