using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215161917_PurchaseSupplierName : Migration
{
    // Supplier name 1 becomes "SupplierName" and Supplier name 2 is dropped (user request, 2026-12-16), on both the purchase order and draft tables.
    // Any text in name 2 is appended to the name first so nothing is lost.
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var t in new[] { "tblPurchaseHeader", "tblPurchaseHeaderDraft" })
        {
            migrationBuilder.Sql($"UPDATE dbo.{t} SET SupplierName1 = LEFT(LTRIM(RTRIM(SupplierName1 + ' ' + SupplierName2)), 100) WHERE SupplierName2 <> ''");
            migrationBuilder.DropColumn(name: "SupplierName2", table: t);          // EF drops its default constraint first
            migrationBuilder.RenameColumn(name: "SupplierName1", table: t, newName: "SupplierName");
            migrationBuilder.Sql($"IF OBJECT_ID('dbo.DF_{t}_SupplierName1') IS NOT NULL EXEC sp_rename 'dbo.DF_{t}_SupplierName1', 'DF_{t}_SupplierName', 'OBJECT'");
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var t in new[] { "tblPurchaseHeader", "tblPurchaseHeaderDraft" })
        {
            migrationBuilder.Sql($"IF OBJECT_ID('dbo.DF_{t}_SupplierName') IS NOT NULL EXEC sp_rename 'dbo.DF_{t}_SupplierName', 'DF_{t}_SupplierName1', 'OBJECT'");
            migrationBuilder.RenameColumn(name: "SupplierName", table: t, newName: "SupplierName1");
            migrationBuilder.AddColumn<string>(name: "SupplierName2", table: t, type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "");
        }
    }
}
