using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206155646_RenameShipToToCompanyShipTo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblShipTo_tblCompany_CompanyId",
            table: "tblShipTo");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblShipTo",
            table: "tblShipTo");

        migrationBuilder.DropColumn(
            name: "IsActive",
            table: "tblShipTo");

        migrationBuilder.RenameTable(
            name: "tblShipTo",
            newName: "tblCompanyShipTo");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCompanyShipTo",
            table: "tblCompanyShipTo",
            columns: new[] { "CompanyId", "ShipToId" });

        migrationBuilder.AddForeignKey(
            name: "FK_tblCompanyShipTo_tblCompany_CompanyId",
            table: "tblCompanyShipTo",
            column: "CompanyId",
            principalTable: "tblCompany",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        // Name every default constraint DF_tblCompanyShipTo_<column> (CreateTable left SQL Server's generated names).
        migrationBuilder.Sql(RenameDefaults("DF_tblCompanyShipTo_"));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblCompanyShipTo_tblCompany_CompanyId",
            table: "tblCompanyShipTo");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCompanyShipTo",
            table: "tblCompanyShipTo");

        migrationBuilder.RenameTable(
            name: "tblCompanyShipTo",
            newName: "tblShipTo");

        migrationBuilder.AddColumn<bool>(
            name: "IsActive",
            table: "tblShipTo",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblShipTo",
            table: "tblShipTo",
            columns: new[] { "CompanyId", "ShipToId" });

        migrationBuilder.AddForeignKey(
            name: "FK_tblShipTo_tblCompany_CompanyId",
            table: "tblShipTo",
            column: "CompanyId",
            principalTable: "tblCompany",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.Sql(RenameDefaults("DF_tblShipTo_"));
    }

    static string RenameDefaults(string prefix) => @"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'EXEC sp_rename N''' + dc.name + N''', N''" + prefix + @"' + c.name + N''', N''OBJECT'';'
FROM sys.default_constraints dc
JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'" + (prefix == "DF_tblCompanyShipTo_" ? "tblCompanyShipTo" : "tblShipTo") + @"') AND dc.name <> N'" + prefix + @"' + c.name;
EXEC(@sql);";
}
