using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207032839_ModuleGroupNotUnique : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tblModule_ModuleGroup' AND object_id = OBJECT_ID(N'tblModule')) DROP INDEX [IX_tblModule_ModuleGroup] ON [tblModule];");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "BIN001",
            column: "ModuleGroup",
            value: "Admin");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "CMP001",
            column: "ModuleGroup",
            value: "Admin");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ITM001",
            column: "ModuleGroup",
            value: "Inventory");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "LOC001",
            column: "ModuleGroup",
            value: "Admin");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "MKT001",
            column: "ModuleGroup",
            value: "Outgoing");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ORD001",
            column: "ModuleGroup",
            value: "Outgoing");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "PCK001",
            column: "ModuleGroup",
            value: "Outgoing");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ROL001",
            column: "ModuleGroup",
            value: "Admin");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SHP001",
            column: "ModuleGroup",
            value: "Outgoing");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SHT001",
            column: "ModuleGroup",
            value: "Setup");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "STR001",
            column: "ModuleGroup",
            value: "Setup");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "UOM001",
            column: "ModuleGroup",
            value: "Admin");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "USR001",
            column: "ModuleGroup",
            value: "Admin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "BIN001",
            column: "ModuleGroup",
            value: "Bins");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "CMP001",
            column: "ModuleGroup",
            value: "Companies");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ITM001",
            column: "ModuleGroup",
            value: "Items");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "LOC001",
            column: "ModuleGroup",
            value: "Locations");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "MKT001",
            column: "ModuleGroup",
            value: "Marketplaces");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ORD001",
            column: "ModuleGroup",
            value: "Orders");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "PCK001",
            column: "ModuleGroup",
            value: "Picklists");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ROL001",
            column: "ModuleGroup",
            value: "Roles");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SHP001",
            column: "ModuleGroup",
            value: "Shipping");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SHT001",
            column: "ModuleGroup",
            value: "ShipTo");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "STR001",
            column: "ModuleGroup",
            value: "Stores");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "UOM001",
            column: "ModuleGroup",
            value: "Uom");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "USR001",
            column: "ModuleGroup",
            value: "Users");

        migrationBuilder.CreateIndex(
            name: "IX_tblModule_ModuleGroup",
            table: "tblModule",
            column: "ModuleGroup",
            unique: true);
    }
}
