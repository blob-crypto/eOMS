using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Market Place columns are now "Portal" columns (user request, 2026-12-16). The user renamed them, and dropped
/// tblSalesLine.MarketPlaceSLATimeStamp, by hand in the OMS database, so every step only runs where the old column is still there.</summary>
public partial class PortalColumnNames : Migration
{
    private static readonly (string Table, string Old, string New)[] Columns =
    [
        ("tblAPILog", "MarketPlaceOrderId", "PortalOrderId"),
        ("tblSalesHeader", "MarketPlace", "Portal"),
        ("tblSalesHeader", "MarketPlaceOrderId", "PortalOrderId"),
        ("tblSalesHeader", "MarketPlaceStatus", "PortalStatus"),
        ("tblSalesLine", "MarketPlaceOrderID", "PortalOrderId"),
        ("tblSalesLine", "MarketPlaceOrderLineID", "PortalOrderLineId"),
        ("tblSalesLine", "MarketPlaceLineItemId", "PortalLineItemId"),
        ("tblSalesLine", "MarketPlaceLineItemVariantId", "PortalLineItemVariantId"),
        ("tblSalesLine", "MarketPlacePackNo", "PortalPackNo"),
        ("tblSalesLine", "MarketPlaceOrderType", "PortalOrderType"),
        ("tblSalesLine", "MarketPlaceSLA", "PortalSLA")
    ];

    private static void Rename(MigrationBuilder migrationBuilder, string table, string from, string to) =>
        migrationBuilder.Sql($"IF COL_LENGTH(N'dbo.{table}', N'{from}') IS NOT NULL AND COL_LENGTH(N'dbo.{table}', N'{to}') IS NULL EXEC sp_rename N'dbo.{table}.{from}', N'{to}', N'COLUMN';");

    private static void ModuleName(MigrationBuilder migrationBuilder, string moduleId, string name) =>
        migrationBuilder.UpdateData(table: "tblModule", keyColumn: "ModuleId", keyValue: moduleId, column: "Name", value: name);

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, from, to) in Columns) Rename(migrationBuilder, table, from, to);

        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.tblSalesLine', N'MarketPlaceSLATimeStamp') IS NOT NULL
            BEGIN
                DECLARE @df sysname = (SELECT d.name FROM sys.default_constraints d
                    JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
                    WHERE d.parent_object_id = OBJECT_ID(N'dbo.tblSalesLine') AND c.name = N'MarketPlaceSLATimeStamp');
                IF @df IS NOT NULL EXEC(N'ALTER TABLE dbo.tblSalesLine DROP CONSTRAINT [' + @df + N']');
                ALTER TABLE dbo.tblSalesLine DROP COLUMN MarketPlaceSLATimeStamp;
            END
            """);

        ModuleName(migrationBuilder, "MKT001", "Portals");
        ModuleName(migrationBuilder, "SOV005", "SO Overview - Portals");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, from, to) in Columns) Rename(migrationBuilder, table, to, from);
        migrationBuilder.Sql("IF COL_LENGTH(N'dbo.tblSalesLine', N'MarketPlaceSLATimeStamp') IS NULL ALTER TABLE dbo.tblSalesLine ADD MarketPlaceSLATimeStamp nvarchar(50) NOT NULL DEFAULT N'';");
        ModuleName(migrationBuilder, "MKT001", "Marketplaces");
        ModuleName(migrationBuilder, "SOV005", "SO Overview - Marketplaces");
    }
}
