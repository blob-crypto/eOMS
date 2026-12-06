using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206091326_RenameModuleGroup : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "Group",
            table: "tblModules",
            newName: "ModuleGroup");

        migrationBuilder.RenameIndex(
            name: "IX_tblModules_Group_SubGroup",
            table: "tblModules",
            newName: "IX_tblModules_ModuleGroup_SubGroup");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "ModuleGroup",
            table: "tblModules",
            newName: "Group");

        migrationBuilder.RenameIndex(
            name: "IX_tblModules_ModuleGroup_SubGroup",
            table: "tblModules",
            newName: "IX_tblModules_Group_SubGroup");
    }
}
