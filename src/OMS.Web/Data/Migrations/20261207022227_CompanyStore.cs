using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207022227_CompanyStore : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblCompanyStore may already exist (created by hand in the live database): create it only when missing.
        migrationBuilder.Sql(@"IF OBJECT_ID(N'tblCompanyStore', N'U') IS NULL
CREATE TABLE tblCompanyStore (
    StoreId nvarchar(50) NOT NULL,
    CompanyId nvarchar(50) NOT NULL CONSTRAINT DF_tblCompanyStore_CompanyId DEFAULT '',
    StoreName nvarchar(100) NULL CONSTRAINT DF_tblCompanyStore_StoreName DEFAULT '',
    BusinessType nvarchar(50) NOT NULL CONSTRAINT DF_tblCompanyStore_BusinessType DEFAULT 'CONSIGN',
    UpdatedOn datetime2 NOT NULL CONSTRAINT DF_tblCompanyStore_UpdatedOn DEFAULT GETDATE(),
    UpdatedBy nvarchar(50) NOT NULL CONSTRAINT DF_tblCompanyStore_UpdatedBy DEFAULT '',
    CONSTRAINT PK_tblCompanyStore PRIMARY KEY (StoreId)
)");

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "STR001", false, true, "Stores", "Stores" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblCompanyStore");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "STR001");
    }
}
