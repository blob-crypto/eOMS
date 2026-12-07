using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207034257_CompanyWebStore : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblCompanyWebStore may already exist (created by hand in the live database): create it only when missing.
        migrationBuilder.Sql(@"IF OBJECT_ID(N'tblCompanyWebStore', N'U') IS NULL
CREATE TABLE tblCompanyWebStore (
    WebStoreId nvarchar(100) NOT NULL,
    CompanyId nvarchar(100) NULL CONSTRAINT DF_tblCompanyWebStore_CompanyId DEFAULT '',
    StoreId nvarchar(100) NULL CONSTRAINT DF_tblCompanyWebStore_StoreId DEFAULT '',
    Portal nvarchar(100) NULL CONSTRAINT DF_tblCompanyWebStore_Portal DEFAULT '',
    UpdatedOn datetime2 NOT NULL CONSTRAINT DF_tblCompanyWebStore_UpdatedOn DEFAULT GETDATE(),
    UpdatedBy nvarchar(100) NULL CONSTRAINT DF_tblCompanyWebStore_UpdatedBy DEFAULT '',
    CONSTRAINT PK_tblCompanyWebStore PRIMARY KEY (WebStoreId)
)");
        // A hand-made table may lack some default constraints; add the missing ones.
        foreach (var c in new[] { "CompanyId", "StoreId", "Portal" })
            migrationBuilder.Sql($@"IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'tblCompanyWebStore') AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'tblCompanyWebStore'), N'{c}', 'ColumnId'))
ALTER TABLE tblCompanyWebStore ADD CONSTRAINT DF_tblCompanyWebStore_{c} DEFAULT '' FOR {c};");

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "WST001", false, true, "Setup", "Web Stores" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblCompanyWebStore");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "WST001");
    }
}
