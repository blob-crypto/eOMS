using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215123840_BrandsAndItemBrand50 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Brand",
            table: "tblItem",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        // tblBrand may already exist (created by hand in the live database): create it only when missing.
        migrationBuilder.Sql(@"IF OBJECT_ID(N'tblBrand', N'U') IS NULL
CREATE TABLE tblBrand (
    CompanyId nvarchar(100) NOT NULL,
    Brand nvarchar(100) NOT NULL,
    CONSTRAINT PK_tblBrand PRIMARY KEY (CompanyId, Brand)
);");
        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "BRD001", false, true, "Setup", "Brands" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblBrand");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "BRD001");

        migrationBuilder.AlterColumn<string>(
            name: "Brand",
            table: "tblItem",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");
    }
}
