using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207064921_SalesOrderShipTo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsAdHoc",
            table: "tblSalesHeader",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "ShipToId",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "");

        // Sales orders are now OPEN (not NEW) until they move on.
        migrationBuilder.Sql("UPDATE tblSalesHeader SET Status = N'OPEN' WHERE Status = N'NEW'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsAdHoc",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "ShipToId",
            table: "tblSalesHeader");
    }
}
