using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207082646_Transfers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "TRF001", false, true, "Warehouse", "Inventory Transfers" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "TRF001");
    }
}
