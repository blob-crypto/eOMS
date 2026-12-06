using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206153109_ItemBarcodeUnique : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_tblItem_CompanyId_Barcode",
            table: "tblItem",
            columns: new[] { "CompanyId", "Barcode" },
            unique: true,
            filter: "[Barcode] <> N''");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_tblItem_CompanyId_Barcode",
            table: "tblItem");
    }
}
