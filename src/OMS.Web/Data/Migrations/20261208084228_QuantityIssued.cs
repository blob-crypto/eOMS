using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208084228_QuantityIssued : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblQuantityIssued was created by hand (same columns as tblQuantityReserved, ReservedId not an identity, no key):
        // create it only where it is missing, then give it a primary key on ReservedId if it has none.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.tblQuantityIssued') IS NULL
CREATE TABLE dbo.tblQuantityIssued (
    ReservedId bigint NOT NULL,
    CompanyId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_CompanyId DEFAULT (N''),
    DocumentNo nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_DocumentNo DEFAULT (N''),
    DocumentLineNo int NOT NULL CONSTRAINT DF_tblQuantityIssued_DocumentLineNo DEFAULT ((0)),
    ItemId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_ItemId DEFAULT (N''),
    LocationId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_LocationId DEFAULT (N''),
    BinCode nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_BinCode DEFAULT (N''),
    LotNo nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_LotNo DEFAULT (N''),
    ExpirationDate datetime2(7) NOT NULL CONSTRAINT DF_tblQuantityIssued_ExpirationDate DEFAULT ('01-Jan-1900'),
    Quantity int NOT NULL CONSTRAINT DF_tblQuantityIssued_Quantity DEFAULT ((0)),
    CustomerLotRef nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_CustomerLotRef DEFAULT (N''),
    UpdatedBy nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityIssued_UpdatedBy DEFAULT (N''),
    UpdatedOn datetime2(7) NOT NULL CONSTRAINT DF_tblQuantityIssued_UpdatedOn DEFAULT (getdate())
);");
        migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.tblQuantityIssued') AND type = 'PK')
    ALTER TABLE dbo.tblQuantityIssued ADD CONSTRAINT PK_tblQuantityIssued PRIMARY KEY (ReservedId);");
        migrationBuilder.CreateIndex(
            name: "IX_tblQuantityIssued_CompanyId_DocumentNo",
            table: "tblQuantityIssued",
            columns: new[] { "CompanyId", "DocumentNo" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Back to the hand-made table; it is not dropped.
        migrationBuilder.DropIndex(name: "IX_tblQuantityIssued_CompanyId_DocumentNo", table: "tblQuantityIssued");
        migrationBuilder.Sql("ALTER TABLE dbo.tblQuantityIssued DROP CONSTRAINT PK_tblQuantityIssued;");
    }
}
