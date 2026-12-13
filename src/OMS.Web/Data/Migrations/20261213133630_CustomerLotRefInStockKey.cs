using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213133630_CustomerLotRefInStockKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropPrimaryKey(
            name: "PK_tblQuantityRemaining",
            table: "tblQuantityRemaining");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblQuantityRemaining",
            table: "tblQuantityRemaining",
            columns: new[] { "CompanyId", "ItemId", "LocationId", "BinCode", "LotNo", "CustomerLotRef" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropPrimaryKey(
            name: "PK_tblQuantityRemaining",
            table: "tblQuantityRemaining");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblQuantityRemaining",
            table: "tblQuantityRemaining",
            columns: new[] { "CompanyId", "ItemId", "LocationId", "BinCode", "LotNo" });
    }
}
