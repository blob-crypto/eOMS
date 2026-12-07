using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207043301_RemainingQuantity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblRemainingQuantity may already exist (created by hand in the live database): create it only when missing.
        migrationBuilder.Sql(@"IF OBJECT_ID(N'tblRemainingQuantity', N'U') IS NULL
CREATE TABLE tblRemainingQuantity (
    CompanyId nvarchar(100) NOT NULL,
    ItemId nvarchar(100) NOT NULL,
    LocationId nvarchar(100) NOT NULL,
    BinCode nvarchar(100) NOT NULL,
    LotNo nvarchar(100) NOT NULL,
    ExpirationDate datetime2 NOT NULL CONSTRAINT DF_tblRemainingQuantity_ExpirationDate DEFAULT '01-Jan-1900',
    Quantity int NOT NULL CONSTRAINT DF_tblRemainingQuantity_Quantity DEFAULT 0,
    CustomerLotRef nvarchar(100) NOT NULL CONSTRAINT DF_tblRemainingQuantity_CustomerLotRef DEFAULT '',
    UpdatedBy nvarchar(100) NOT NULL CONSTRAINT DF_tblRemainingQuantity_UpdatedBy DEFAULT '',
    UpdatedOn datetime2 NOT NULL CONSTRAINT DF_tblRemainingQuantity_UpdatedOn DEFAULT GETDATE(),
    CONSTRAINT PK_tblRemainingQuantity PRIMARY KEY (CompanyId, ItemId, LocationId, BinCode, LotNo)
)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblRemainingQuantity");
    }
}
