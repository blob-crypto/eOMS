using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207075242_ItemLedger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblItemLedger may already exist (created by hand in the live database): create it only when missing.
        migrationBuilder.Sql(@"IF OBJECT_ID(N'tblItemLedger', N'U') IS NULL
CREATE TABLE tblItemLedger (
    LedgerId bigint IDENTITY(1,1) NOT NULL,
    EntryType nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_EntryType DEFAULT '',
    DocumentNo nvarchar(20) NOT NULL CONSTRAINT DF_tblItemLedger_DocumentNo DEFAULT '',
    DocumentLineNo nvarchar(20) NOT NULL CONSTRAINT DF_tblItemLedger_DocumentLineNo DEFAULT '',
    RefDocumentNo nvarchar(20) NOT NULL CONSTRAINT DF_tblItemLedger_RefDocumentNo DEFAULT '',
    RefDocumentLineNo nvarchar(20) NOT NULL CONSTRAINT DF_tblItemLedger_RefDocumentLineNo DEFAULT '',
    ItemId nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_ItemId DEFAULT '',
    CompanyId nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_CompanyId DEFAULT '',
    StoreId nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_StoreId DEFAULT '',
    WebStoreId nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_WebStoreId DEFAULT '',
    LocationId nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_LocationId DEFAULT '',
    BinCode nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_BinCode DEFAULT '',
    LotNo nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_LotNo DEFAULT '',
    Quantity int NOT NULL CONSTRAINT DF_tblItemLedger_Quantity DEFAULT 0,
    UOM nvarchar(10) NOT NULL CONSTRAINT DF_tblItemLedger_UOM DEFAULT '',
    ExpirationDate datetime2 NOT NULL CONSTRAINT DF_tblItemLedger_ExpirationDate DEFAULT '01-Jan-1900',
    CustomerLotRef nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_CustomerLotRef DEFAULT '',
    Remarks nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_Remarks DEFAULT '',
    UpdatedBy nvarchar(50) NOT NULL CONSTRAINT DF_tblItemLedger_UpdatedBy DEFAULT '',
    UpdatedOn datetime2 NOT NULL CONSTRAINT DF_tblItemLedger_UpdatedOn DEFAULT GETDATE(),
    CONSTRAINT PK_tblItemLedger PRIMARY KEY (LedgerId)
)");

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "ADJ001", false, true, "Inventory", "Inventory Adjustments" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblItemLedger");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ADJ001");
    }
}
