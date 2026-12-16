using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>tblItemBundle and tblItem.MEQ / MEQPortal (the user created them by hand, so each is only made where it is missing)
/// and the Item Bundles module (BDL001, granted to no role).</summary>
public partial class ItemBundlesAndMeq : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.tblItem', N'MEQ') IS NULL
                ALTER TABLE dbo.tblItem ADD MEQ int NOT NULL CONSTRAINT DF_tblItem_MEQ DEFAULT 0;
            IF COL_LENGTH(N'dbo.tblItem', N'MEQPortal') IS NULL
                ALTER TABLE dbo.tblItem ADD MEQPortal nvarchar(50) NOT NULL CONSTRAINT DF_tblItem_MEQPortal DEFAULT N'';
            IF OBJECT_ID(N'dbo.tblItemBundle') IS NULL
                CREATE TABLE dbo.tblItemBundle (
                    StoreId nvarchar(50) NOT NULL,
                    WebStoreId nvarchar(50) NOT NULL,
                    BundleItemNo nvarchar(50) NOT NULL,
                    ItemNo nvarchar(50) NOT NULL CONSTRAINT DF_tblItemBundle_ItemNo DEFAULT N'',
                    Portal nvarchar(50) NOT NULL CONSTRAINT DF_tblItemBundle_Portal DEFAULT N'',
                    Quantity int NOT NULL CONSTRAINT DF_tblItemBundle_Quantity DEFAULT 0,
                    IsPrimary bit NOT NULL CONSTRAINT DF_tblItemBundle_IsPrimary DEFAULT 0,
                    MEQ int NOT NULL CONSTRAINT DF_tblItemBundle_MEQ DEFAULT 0,
                    MEQPortal nvarchar(50) NOT NULL CONSTRAINT DF_tblItemBundle_MEQPortal DEFAULT N'',
                    UpdatedBy nvarchar(50) NOT NULL CONSTRAINT DF_tblItemBundle_UpdatedBy DEFAULT N'',
                    UpdatedOn datetime2 NOT NULL CONSTRAINT DF_tblItemBundle_UpdatedOn DEFAULT GETDATE(),
                    CONSTRAINT PK_tblItemBundle_1 PRIMARY KEY (StoreId, WebStoreId, BundleItemNo, ItemNo));
            """);
        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "BDL001", false, true, "Inventory", "Item Bundles" });
    }

    /// <summary>Removes only the module: the table and columns are the user's and hold their data.</summary>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM [tblRoleModule] WHERE [ModuleId] = N'BDL001';");
        migrationBuilder.DeleteData(table: "tblModule", keyColumn: "ModuleId", keyValue: "BDL001");
    }
}
