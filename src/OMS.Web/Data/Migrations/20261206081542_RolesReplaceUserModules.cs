using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206081542_RolesReplaceUserModules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblRoleClaims");

        migrationBuilder.DropTable(
            name: "tblUserClaims");

        migrationBuilder.DropTable(
            name: "tblUserModules");

        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "tblRoles",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsActive",
            table: "tblRoles",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "tblRoleModules",
            columns: table => new
            {
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ModuleId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRoleModules", x => new { x.RoleId, x.ModuleId });
                table.ForeignKey(
                    name: "FK_tblRoleModules_tblModules_ModuleId",
                    column: x => x.ModuleId,
                    principalTable: "tblModules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_tblRoleModules_tblRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "tblRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblRoleModules_ModuleId",
            table: "tblRoleModules",
            column: "ModuleId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblRoleModules");

        migrationBuilder.DropColumn(
            name: "Description",
            table: "tblRoles");

        migrationBuilder.DropColumn(
            name: "IsActive",
            table: "tblRoles");

        migrationBuilder.CreateTable(
            name: "tblRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_tblRoleClaims_tblRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "tblRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "tblUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_tblUserClaims_tblUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "tblUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "tblUserModules",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ModuleId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblUserModules", x => new { x.UserId, x.ModuleId });
                table.ForeignKey(
                    name: "FK_tblUserModules_tblModules_ModuleId",
                    column: x => x.ModuleId,
                    principalTable: "tblModules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_tblUserModules_tblUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "tblUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblRoleClaims_RoleId",
            table: "tblRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_tblUserClaims_UserId",
            table: "tblUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_tblUserModules_ModuleId",
            table: "tblUserModules",
            column: "ModuleId");
    }
}
