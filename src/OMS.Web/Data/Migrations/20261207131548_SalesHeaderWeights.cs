using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207131548_SalesHeaderWeights : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "TotalItemWeightKg",
            table: "tblSalesHeader",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "TotalShipWeight",
            table: "tblSalesHeader",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        // Orders saved before these columns existed: weigh them from the current item weights.
        migrationBuilder.Sql(@"UPDATE h SET TotalItemWeightKg = w.ItemKg, TotalShipWeight = w.ShipKg
FROM tblSalesHeader h
JOIN (SELECT l.CompanyId, l.OrderNo, SUM(i.WeightKg * l.BaseQuantity) AS ItemKg, SUM(i.ShipmentWeightKg * l.BaseQuantity) AS ShipKg
      FROM tblSalesLine l JOIN tblItem i ON i.CompanyId = l.CompanyId AND i.ItemId = l.ItemId
      GROUP BY l.CompanyId, l.OrderNo) w ON w.CompanyId = h.CompanyId AND w.OrderNo = h.OrderNo;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TotalItemWeightKg",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "TotalShipWeight",
            table: "tblSalesHeader");
    }
}
