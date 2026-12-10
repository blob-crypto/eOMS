using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class _20261210052626_SalesLineMarketPlaceFields : Migration
    {
        // The user added these columns to tblSalesLine by hand (nullable): add any that are missing, turn NULL into '' and make them NOT NULL
        // like every other column.
        private static readonly string[] Columns =
        {
            "MarketPlaceOrderID", "MarketPlaceOrderLineID", "MarketPlaceLineItemId", "MarketPlaceLineItemVariantId",
            "MarketPlacePackNo", "MarketPlaceOrderType", "MarketPlaceSLA"
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var c in Columns)
            {
                migrationBuilder.Sql($"IF COL_LENGTH(N'tblSalesLine', N'{c}') IS NULL ALTER TABLE [tblSalesLine] ADD [{c}] nvarchar(50) NOT NULL CONSTRAINT [DF_tblSalesLine_{c}] DEFAULT N'';");
                migrationBuilder.Sql($"EXEC(N'UPDATE [tblSalesLine] SET [{c}] = N'''' WHERE [{c}] IS NULL; ALTER TABLE [tblSalesLine] ALTER COLUMN [{c}] nvarchar(50) NOT NULL;');");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The columns and their data are the user's: they are only made nullable again, not dropped.
            foreach (var c in Columns)
                migrationBuilder.Sql($"ALTER TABLE [tblSalesLine] ALTER COLUMN [{c}] nvarchar(50) NULL;");
        }
    }
}
