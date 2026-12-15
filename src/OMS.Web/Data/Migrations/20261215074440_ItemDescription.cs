using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>User decision, 2026-12-15: tblItem keeps one description. Description 2 is dropped (its text is lost) and Description 1 is renamed Description.</summary>
public partial class _20261215074440_ItemDescription : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Description2",
            table: "tblItem");

        migrationBuilder.RenameColumn(
            name: "Description1",
            table: "tblItem",
            newName: "Description");

        // Keep the default constraint named DF_<table>_<column>.
        migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_tblItem_Description1' AND parent_object_id = OBJECT_ID(N'tblItem'))
    EXEC sp_rename N'DF_tblItem_Description1', N'DF_tblItem_Description', N'OBJECT';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_tblItem_Description' AND parent_object_id = OBJECT_ID(N'tblItem'))
    EXEC sp_rename N'DF_tblItem_Description', N'DF_tblItem_Description1', N'OBJECT';");

        migrationBuilder.RenameColumn(
            name: "Description",
            table: "tblItem",
            newName: "Description1");

        migrationBuilder.AddColumn<string>(
            name: "Description2",
            table: "tblItem",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "");
    }
}
