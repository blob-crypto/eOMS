using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261209034556_SOOverviewMarketplaces : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "SOV005", false, true, "Outgoing", "SO Overview - Marketplaces" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SOV005");
    }
}
