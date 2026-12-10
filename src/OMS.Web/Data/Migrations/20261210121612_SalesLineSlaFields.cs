using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261210121612_SalesLineSlaFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The user added the two new columns to tblSalesLine by hand: create them only where missing, and widen MarketPlaceSLA.
        migrationBuilder.Sql("""
            IF COL_LENGTH('dbo.tblSalesLine', 'ShippingProviderType') IS NULL
                ALTER TABLE dbo.tblSalesLine ADD ShippingProviderType nvarchar(50) NOT NULL CONSTRAINT DF_tblSalesLine_ShippingProviderType DEFAULT N'';
            IF COL_LENGTH('dbo.tblSalesLine', 'MarketPlaceSLATimeStamp') IS NULL
                ALTER TABLE dbo.tblSalesLine ADD MarketPlaceSLATimeStamp nvarchar(50) NOT NULL CONSTRAINT DF_tblSalesLine_MarketPlaceSLATimeStamp DEFAULT N'';
            IF COL_LENGTH('dbo.tblSalesLine', 'MarketPlaceSLA') BETWEEN 0 AND 398   -- bytes: under nvarchar(200)
                ALTER TABLE dbo.tblSalesLine ALTER COLUMN MarketPlaceSLA nvarchar(200) NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Nothing to undo safely: the columns were the user's own, and narrowing MarketPlaceSLA would cut stored text.
    }
}
