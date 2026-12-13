using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213140911_RemoveSalesPickListPrintCount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PickListPrintCount",
            table: "tblSalesHeader");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "PickListPrintCount",
            table: "tblSalesHeader",
            type: "int",
            nullable: false,
            defaultValue: 0);
    }
}
