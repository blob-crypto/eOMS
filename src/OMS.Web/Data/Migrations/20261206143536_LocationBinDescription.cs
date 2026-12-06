using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206143536_LocationBinDescription : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Description may already exist (added by hand in the live DB): add it only when missing.
        migrationBuilder.Sql(@"IF COL_LENGTH('tblLocationBin','Description') IS NULL
    ALTER TABLE tblLocationBin ADD Description nvarchar(50) NOT NULL CONSTRAINT DF_tblLocationBin_Description DEFAULT ''");

        // IsActiveBin is the one bit that defaults to false.
        migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_tblLocationBin_IsActiveBin')
    ALTER TABLE tblLocationBin DROP CONSTRAINT DF_tblLocationBin_IsActiveBin");
        migrationBuilder.Sql("ALTER TABLE tblLocationBin ADD CONSTRAINT DF_tblLocationBin_IsActiveBin DEFAULT 0 FOR IsActiveBin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE tblLocationBin DROP CONSTRAINT DF_tblLocationBin_IsActiveBin");
        migrationBuilder.Sql("ALTER TABLE tblLocationBin ADD CONSTRAINT DF_tblLocationBin_IsActiveBin DEFAULT 1 FOR IsActiveBin");
        migrationBuilder.Sql("ALTER TABLE tblLocationBin DROP CONSTRAINT DF_tblLocationBin_Description");
        migrationBuilder.DropColumn(name: "Description", table: "tblLocationBin");
    }
}
