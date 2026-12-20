using LetterVault.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LetterVault.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("202612200001_AddPlaceholderLayout")]
public sealed class AddPlaceholderLayout : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "LetterHeads"
            ADD COLUMN "PlaceholderLayoutJson" text NOT NULL
            DEFAULT '{"SchemaVersion":1,"Elements":[]}';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""ALTER TABLE "LetterHeads" DROP COLUMN "PlaceholderLayoutJson";""");
    }
}
