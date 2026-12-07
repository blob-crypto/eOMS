using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207094720_AdjustmentsToWarehouse : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ADJ001",
            column: "ModuleGroup",
            value: "Warehouse");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ADJ001",
            column: "ModuleGroup",
            value: "Inventory");
    }
}
