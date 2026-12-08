using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208061938_RemovePurchasePrices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TotalPrice",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropColumn(
            name: "UnitPrice",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropColumn(
            name: "TotalPrice",
            table: "tblPurchaseLine");

        migrationBuilder.DropColumn(
            name: "UnitPrice",
            table: "tblPurchaseLine");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "TotalPrice",
            table: "tblPurchaseLineDraft",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "UnitPrice",
            table: "tblPurchaseLineDraft",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "TotalPrice",
            table: "tblPurchaseLine",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "UnitPrice",
            table: "tblPurchaseLine",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);
    }
}
