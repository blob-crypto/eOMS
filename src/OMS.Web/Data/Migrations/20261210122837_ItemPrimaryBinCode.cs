using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261210122837_ItemPrimaryBinCode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The user added the column to tblItem by hand: create it only where it is missing.
        migrationBuilder.Sql("""
            IF COL_LENGTH('dbo.tblItem', 'PrimaryBinCode') IS NULL
                ALTER TABLE dbo.tblItem ADD PrimaryBinCode nvarchar(50) NOT NULL CONSTRAINT DF_tblItem_PrimaryBinCode DEFAULT N'';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The column was the user's own: it is left in place.
    }
}
