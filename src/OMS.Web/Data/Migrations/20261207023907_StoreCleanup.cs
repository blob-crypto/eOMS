using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207023907_StoreCleanup : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblLocationCompanyStore -> tblLocationStore, keeping its rows; constraint and index names follow the table.
        migrationBuilder.RenameTable(name: "tblLocationCompanyStore", newName: "tblLocationStore");
        migrationBuilder.Sql("EXEC sp_rename N'PK_tblLocationCompanyStore', N'PK_tblLocationStore', N'OBJECT'");
        migrationBuilder.Sql("EXEC sp_rename N'FK_tblLocationCompanyStore_tblCompanyStore_StoreId', N'FK_tblLocationStore_tblCompanyStore_StoreId', N'OBJECT'");
        migrationBuilder.Sql("EXEC sp_rename N'FK_tblLocationCompanyStore_tblLocation_LocationId', N'FK_tblLocationStore_tblLocation_LocationId', N'OBJECT'");
        migrationBuilder.Sql("EXEC sp_rename N'tblLocationStore.IX_tblLocationCompanyStore_StoreId', N'IX_tblLocationStore_StoreId', N'INDEX'");

        // tblCompanyStore.BusinessType is no longer used.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_tblCompanyStore_BusinessType') ALTER TABLE tblCompanyStore DROP CONSTRAINT DF_tblCompanyStore_BusinessType");
        migrationBuilder.Sql("IF COL_LENGTH('tblCompanyStore', 'BusinessType') IS NOT NULL ALTER TABLE tblCompanyStore DROP COLUMN BusinessType");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE tblCompanyStore ADD BusinessType nvarchar(50) NOT NULL CONSTRAINT DF_tblCompanyStore_BusinessType DEFAULT 'CONSIGN'");

        migrationBuilder.Sql("EXEC sp_rename N'tblLocationStore.IX_tblLocationStore_StoreId', N'IX_tblLocationCompanyStore_StoreId', N'INDEX'");
        migrationBuilder.Sql("EXEC sp_rename N'FK_tblLocationStore_tblLocation_LocationId', N'FK_tblLocationCompanyStore_tblLocation_LocationId', N'OBJECT'");
        migrationBuilder.Sql("EXEC sp_rename N'FK_tblLocationStore_tblCompanyStore_StoreId', N'FK_tblLocationCompanyStore_tblCompanyStore_StoreId', N'OBJECT'");
        migrationBuilder.Sql("EXEC sp_rename N'PK_tblLocationStore', N'PK_tblLocationCompanyStore', N'OBJECT'");
        migrationBuilder.RenameTable(name: "tblLocationStore", newName: "tblLocationCompanyStore");
    }
}
