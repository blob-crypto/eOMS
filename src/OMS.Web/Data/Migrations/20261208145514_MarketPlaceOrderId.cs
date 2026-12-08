using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Renames tblSalesHeader.MarketPlaceOrderNo to MarketPlaceOrderId (data kept) and gives its default constraint the DF_ name.</summary>
public partial class _20261208145514_MarketPlaceOrderId : Migration
{
    /// <summary>Renames the column's default constraint (whatever it is called now) to DF_tblSalesHeader_{column}.</summary>
    private static string NameDefault(string column) => $"""
        DECLARE @df sysname = (SELECT dc.name FROM sys.default_constraints dc
            JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
            WHERE dc.parent_object_id = OBJECT_ID(N'tblSalesHeader') AND c.name = N'{column}');
        IF @df IS NOT NULL AND @df <> N'DF_tblSalesHeader_{column}' EXEC sp_rename @df, N'DF_tblSalesHeader_{column}', N'OBJECT';
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(name: "MarketPlaceOrderNo", table: "tblSalesHeader", newName: "MarketPlaceOrderId");
        migrationBuilder.Sql(NameDefault("MarketPlaceOrderId"));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(name: "MarketPlaceOrderId", table: "tblSalesHeader", newName: "MarketPlaceOrderNo");
        migrationBuilder.Sql(NameDefault("MarketPlaceOrderNo"));
    }
}
