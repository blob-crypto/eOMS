using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207070358_SalesLineBaseQuantity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BaseQuantity",
            table: "tblSalesLine",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "BaseUOM",
            table: "tblSalesLine",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true,
            defaultValue: "");
        // Existing lines were entered in the base unit.
        migrationBuilder.Sql("UPDATE tblSalesLine SET BaseQuantity = Quantity, BaseUOM = UOM");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BaseQuantity",
            table: "tblSalesLine");

        migrationBuilder.DropColumn(
            name: "BaseUOM",
            table: "tblSalesLine");
    }
}
