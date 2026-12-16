using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Bundles on orders: tblSalesLine.BundleItemNo / BundleQuantity (added by the user by hand, so only made where missing), and draft
/// sales lines no longer have to name an item of tblItem (they may name a bundle).</summary>
public partial class BundleOrderLines : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.tblSalesLine', N'BundleItemNo') IS NULL
                ALTER TABLE dbo.tblSalesLine ADD BundleItemNo nvarchar(50) NOT NULL CONSTRAINT DF_tblSalesLine_BundleItemNo DEFAULT N'';
            IF COL_LENGTH(N'dbo.tblSalesLine', N'BundleQuantity') IS NULL
                ALTER TABLE dbo.tblSalesLine ADD BundleQuantity int NOT NULL CONSTRAINT DF_tblSalesLine_BundleQuantity DEFAULT 0;
            IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_tblSalesLineDraft_tblItem_CompanyId_ItemNo')
                ALTER TABLE dbo.tblSalesLineDraft DROP CONSTRAINT FK_tblSalesLineDraft_tblItem_CompanyId_ItemNo;
            IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tblSalesLineDraft_CompanyId_ItemNo' AND object_id = OBJECT_ID(N'dbo.tblSalesLineDraft'))
                DROP INDEX IX_tblSalesLineDraft_CompanyId_ItemNo ON dbo.tblSalesLineDraft;
            IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.tblSalesLineDraft')
                           AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.tblSalesLineDraft'), N'ItemNo', 'ColumnId'))
                ALTER TABLE dbo.tblSalesLineDraft ADD CONSTRAINT DF_tblSalesLineDraft_ItemNo DEFAULT N'' FOR ItemNo;
            """);
    }

    /// <summary>Nothing to undo: the columns are the user's and hold their data, and draft lines naming bundles could not be linked again.</summary>
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
