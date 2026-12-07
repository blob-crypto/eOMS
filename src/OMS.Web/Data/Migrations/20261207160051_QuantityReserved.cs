using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207160051_QuantityReserved : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblQuantityReserved was created by hand (without CompanyId and ItemId): create it only where it is missing.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.tblQuantityReserved') IS NULL
CREATE TABLE dbo.tblQuantityReserved (
    ReservedId bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_tblReservedQuantity PRIMARY KEY,
    DocumentNo nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_DocumentNo DEFAULT (''),
    DocumentLineNo int NOT NULL CONSTRAINT DF_tblQuantityReserved_DocumentLineNo DEFAULT ((0)),
    LocationId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_LocationId DEFAULT (''),
    BinCode nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_BinCode DEFAULT (''),
    LotNo nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_LotNo DEFAULT (''),
    ExpirationDate datetime2(7) NOT NULL CONSTRAINT DF_tblReservedQuantity_ExpirationDate DEFAULT ('01-Jan-1900'),
    Quantity int NOT NULL CONSTRAINT DF_tblReservedQuantity_Quantity DEFAULT ((0)),
    CustomerLotRef nvarchar(50) NOT NULL CONSTRAINT DF_tblReservedQuantity_CustomerLotRef DEFAULT (''),
    UpdatedBy nvarchar(50) NOT NULL CONSTRAINT DF_tblReservedQuantity_UpdatedBy DEFAULT (N''),
    UpdatedOn datetime2(7) NOT NULL CONSTRAINT DF_tblReservedQuantity_UpdatedOn DEFAULT (getdate())
);");
        migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.tblQuantityReserved', N'CompanyId') IS NULL
    ALTER TABLE dbo.tblQuantityReserved ADD CompanyId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_CompanyId DEFAULT (N'');
IF COL_LENGTH(N'dbo.tblQuantityReserved', N'ItemId') IS NULL
    ALTER TABLE dbo.tblQuantityReserved ADD ItemId nvarchar(50) NOT NULL CONSTRAINT DF_tblQuantityReserved_ItemId DEFAULT (N'');");
        migrationBuilder.CreateIndex(
            name: "IX_tblQuantityReserved_CompanyId_DocumentNo",
            table: "tblQuantityReserved",
            columns: new[] { "CompanyId", "DocumentNo" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Back to the hand-made table; it is not dropped.
        migrationBuilder.DropIndex(name: "IX_tblQuantityReserved_CompanyId_DocumentNo", table: "tblQuantityReserved");
        migrationBuilder.Sql(@"
ALTER TABLE dbo.tblQuantityReserved DROP CONSTRAINT DF_tblQuantityReserved_CompanyId, DF_tblQuantityReserved_ItemId;
ALTER TABLE dbo.tblQuantityReserved DROP COLUMN CompanyId, ItemId;");
    }
}
