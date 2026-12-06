using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206080953_RenameIdentityTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetRoleClaims_tblAspNetRoles_RoleId",
            table: "tblAspNetRoleClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetUserClaims_tblAspNetUsers_UserId",
            table: "tblAspNetUserClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetUserLogins_tblAspNetUsers_UserId",
            table: "tblAspNetUserLogins");

        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetUserRoles_tblAspNetRoles_RoleId",
            table: "tblAspNetUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetUserRoles_tblAspNetUsers_UserId",
            table: "tblAspNetUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_tblAspNetUserTokens_tblAspNetUsers_UserId",
            table: "tblAspNetUserTokens");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompanies_tblAspNetUsers_UserId",
            table: "tblUserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserModules_tblAspNetUsers_UserId",
            table: "tblUserModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetUserTokens",
            table: "tblAspNetUserTokens");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetUsers",
            table: "tblAspNetUsers");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetUserRoles",
            table: "tblAspNetUserRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetUserLogins",
            table: "tblAspNetUserLogins");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetUserClaims",
            table: "tblAspNetUserClaims");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetRoles",
            table: "tblAspNetRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblAspNetRoleClaims",
            table: "tblAspNetRoleClaims");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserTokens",
            newName: "tblUserTokens");

        migrationBuilder.RenameTable(
            name: "tblAspNetUsers",
            newName: "tblUsers");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserRoles",
            newName: "tblUserRoles");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserLogins",
            newName: "tblUserLogins");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserClaims",
            newName: "tblUserClaims");

        migrationBuilder.RenameTable(
            name: "tblAspNetRoles",
            newName: "tblRoles");

        migrationBuilder.RenameTable(
            name: "tblAspNetRoleClaims",
            newName: "tblRoleClaims");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserRoles_RoleId",
            table: "tblUserRoles",
            newName: "IX_tblUserRoles_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserLogins_UserId",
            table: "tblUserLogins",
            newName: "IX_tblUserLogins_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserClaims_UserId",
            table: "tblUserClaims",
            newName: "IX_tblUserClaims_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetRoleClaims_RoleId",
            table: "tblRoleClaims",
            newName: "IX_tblRoleClaims_RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserTokens",
            table: "tblUserTokens",
            columns: new[] { "UserId", "LoginProvider", "Name" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUsers",
            table: "tblUsers",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserRoles",
            table: "tblUserRoles",
            columns: new[] { "UserId", "RoleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserLogins",
            table: "tblUserLogins",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserClaims",
            table: "tblUserClaims",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRoles",
            table: "tblRoles",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRoleClaims",
            table: "tblRoleClaims",
            column: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_tblRoleClaims_tblRoles_RoleId",
            table: "tblRoleClaims",
            column: "RoleId",
            principalTable: "tblRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserClaims_tblUsers_UserId",
            table: "tblUserClaims",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompanies_tblUsers_UserId",
            table: "tblUserCompanies",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserLogins_tblUsers_UserId",
            table: "tblUserLogins",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserModules_tblUsers_UserId",
            table: "tblUserModules",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserRoles_tblRoles_RoleId",
            table: "tblUserRoles",
            column: "RoleId",
            principalTable: "tblRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserRoles_tblUsers_UserId",
            table: "tblUserRoles",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserTokens_tblUsers_UserId",
            table: "tblUserTokens",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblRoleClaims_tblRoles_RoleId",
            table: "tblRoleClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserClaims_tblUsers_UserId",
            table: "tblUserClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompanies_tblUsers_UserId",
            table: "tblUserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserLogins_tblUsers_UserId",
            table: "tblUserLogins");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserModules_tblUsers_UserId",
            table: "tblUserModules");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserRoles_tblRoles_RoleId",
            table: "tblUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserRoles_tblUsers_UserId",
            table: "tblUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserTokens_tblUsers_UserId",
            table: "tblUserTokens");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserTokens",
            table: "tblUserTokens");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUsers",
            table: "tblUsers");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserRoles",
            table: "tblUserRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserLogins",
            table: "tblUserLogins");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserClaims",
            table: "tblUserClaims");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRoles",
            table: "tblRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRoleClaims",
            table: "tblRoleClaims");

        migrationBuilder.RenameTable(
            name: "tblUserTokens",
            newName: "tblAspNetUserTokens");

        migrationBuilder.RenameTable(
            name: "tblUsers",
            newName: "tblAspNetUsers");

        migrationBuilder.RenameTable(
            name: "tblUserRoles",
            newName: "tblAspNetUserRoles");

        migrationBuilder.RenameTable(
            name: "tblUserLogins",
            newName: "tblAspNetUserLogins");

        migrationBuilder.RenameTable(
            name: "tblUserClaims",
            newName: "tblAspNetUserClaims");

        migrationBuilder.RenameTable(
            name: "tblRoles",
            newName: "tblAspNetRoles");

        migrationBuilder.RenameTable(
            name: "tblRoleClaims",
            newName: "tblAspNetRoleClaims");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserRoles_RoleId",
            table: "tblAspNetUserRoles",
            newName: "IX_tblAspNetUserRoles_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserLogins_UserId",
            table: "tblAspNetUserLogins",
            newName: "IX_tblAspNetUserLogins_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserClaims_UserId",
            table: "tblAspNetUserClaims",
            newName: "IX_tblAspNetUserClaims_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblRoleClaims_RoleId",
            table: "tblAspNetRoleClaims",
            newName: "IX_tblAspNetRoleClaims_RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetUserTokens",
            table: "tblAspNetUserTokens",
            columns: new[] { "UserId", "LoginProvider", "Name" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetUsers",
            table: "tblAspNetUsers",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetUserRoles",
            table: "tblAspNetUserRoles",
            columns: new[] { "UserId", "RoleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetUserLogins",
            table: "tblAspNetUserLogins",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetUserClaims",
            table: "tblAspNetUserClaims",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetRoles",
            table: "tblAspNetRoles",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblAspNetRoleClaims",
            table: "tblAspNetRoleClaims",
            column: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetRoleClaims_tblAspNetRoles_RoleId",
            table: "tblAspNetRoleClaims",
            column: "RoleId",
            principalTable: "tblAspNetRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetUserClaims_tblAspNetUsers_UserId",
            table: "tblAspNetUserClaims",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetUserLogins_tblAspNetUsers_UserId",
            table: "tblAspNetUserLogins",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetUserRoles_tblAspNetRoles_RoleId",
            table: "tblAspNetUserRoles",
            column: "RoleId",
            principalTable: "tblAspNetRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetUserRoles_tblAspNetUsers_UserId",
            table: "tblAspNetUserRoles",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblAspNetUserTokens_tblAspNetUsers_UserId",
            table: "tblAspNetUserTokens",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompanies_tblAspNetUsers_UserId",
            table: "tblUserCompanies",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserModules_tblAspNetUsers_UserId",
            table: "tblUserModules",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
