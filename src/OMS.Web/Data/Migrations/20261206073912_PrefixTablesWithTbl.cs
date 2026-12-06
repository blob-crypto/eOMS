using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206073912_PrefixTablesWithTbl : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
            table: "AspNetRoleClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUserClaims_AspNetUsers_UserId",
            table: "AspNetUserClaims");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUserLogins_AspNetUsers_UserId",
            table: "AspNetUserLogins");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
            table: "AspNetUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUserRoles_AspNetUsers_UserId",
            table: "AspNetUserRoles");

        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUserTokens_AspNetUsers_UserId",
            table: "AspNetUserTokens");

        migrationBuilder.DropForeignKey(
            name: "FK_UserCompanies_AspNetUsers_UserId",
            table: "UserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_UserCompanies_Companies_CompanyId",
            table: "UserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_UserModules_AspNetUsers_UserId",
            table: "UserModules");

        migrationBuilder.DropForeignKey(
            name: "FK_UserModules_Modules_ModuleId",
            table: "UserModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_UserModules",
            table: "UserModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_UserCompanies",
            table: "UserCompanies");

        migrationBuilder.DropPrimaryKey(
            name: "PK_Modules",
            table: "Modules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_Companies",
            table: "Companies");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetUserTokens",
            table: "AspNetUserTokens");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetUsers",
            table: "AspNetUsers");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetUserRoles",
            table: "AspNetUserRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetUserLogins",
            table: "AspNetUserLogins");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetUserClaims",
            table: "AspNetUserClaims");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetRoles",
            table: "AspNetRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_AspNetRoleClaims",
            table: "AspNetRoleClaims");

        migrationBuilder.RenameTable(
            name: "UserModules",
            newName: "tblUserModules");

        migrationBuilder.RenameTable(
            name: "UserCompanies",
            newName: "tblUserCompanies");

        migrationBuilder.RenameTable(
            name: "Modules",
            newName: "tblModules");

        migrationBuilder.RenameTable(
            name: "Companies",
            newName: "tblCompanies");

        migrationBuilder.RenameTable(
            name: "AspNetUserTokens",
            newName: "tblAspNetUserTokens");

        migrationBuilder.RenameTable(
            name: "AspNetUsers",
            newName: "tblAspNetUsers");

        migrationBuilder.RenameTable(
            name: "AspNetUserRoles",
            newName: "tblAspNetUserRoles");

        migrationBuilder.RenameTable(
            name: "AspNetUserLogins",
            newName: "tblAspNetUserLogins");

        migrationBuilder.RenameTable(
            name: "AspNetUserClaims",
            newName: "tblAspNetUserClaims");

        migrationBuilder.RenameTable(
            name: "AspNetRoles",
            newName: "tblAspNetRoles");

        migrationBuilder.RenameTable(
            name: "AspNetRoleClaims",
            newName: "tblAspNetRoleClaims");

        migrationBuilder.RenameIndex(
            name: "IX_UserModules_ModuleId",
            table: "tblUserModules",
            newName: "IX_tblUserModules_ModuleId");

        migrationBuilder.RenameIndex(
            name: "IX_UserCompanies_CompanyId",
            table: "tblUserCompanies",
            newName: "IX_tblUserCompanies_CompanyId");

        migrationBuilder.RenameIndex(
            name: "IX_Modules_Key",
            table: "tblModules",
            newName: "IX_tblModules_Key");

        migrationBuilder.RenameIndex(
            name: "IX_Companies_Code",
            table: "tblCompanies",
            newName: "IX_tblCompanies_Code");

        migrationBuilder.RenameIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "tblAspNetUserRoles",
            newName: "IX_tblAspNetUserRoles_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "tblAspNetUserLogins",
            newName: "IX_tblAspNetUserLogins_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "tblAspNetUserClaims",
            newName: "IX_tblAspNetUserClaims_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "tblAspNetRoleClaims",
            newName: "IX_tblAspNetRoleClaims_RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserModules",
            table: "tblUserModules",
            columns: new[] { "UserId", "ModuleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserCompanies",
            table: "tblUserCompanies",
            columns: new[] { "UserId", "CompanyId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblModules",
            table: "tblModules",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCompanies",
            table: "tblCompanies",
            column: "Id");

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
            name: "FK_tblUserCompanies_tblCompanies_CompanyId",
            table: "tblUserCompanies",
            column: "CompanyId",
            principalTable: "tblCompanies",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserModules_tblAspNetUsers_UserId",
            table: "tblUserModules",
            column: "UserId",
            principalTable: "tblAspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserModules_tblModules_ModuleId",
            table: "tblUserModules",
            column: "ModuleId",
            principalTable: "tblModules",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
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
            name: "FK_tblUserCompanies_tblCompanies_CompanyId",
            table: "tblUserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserModules_tblAspNetUsers_UserId",
            table: "tblUserModules");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserModules_tblModules_ModuleId",
            table: "tblUserModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserModules",
            table: "tblUserModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserCompanies",
            table: "tblUserCompanies");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblModules",
            table: "tblModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCompanies",
            table: "tblCompanies");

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
            name: "tblUserModules",
            newName: "UserModules");

        migrationBuilder.RenameTable(
            name: "tblUserCompanies",
            newName: "UserCompanies");

        migrationBuilder.RenameTable(
            name: "tblModules",
            newName: "Modules");

        migrationBuilder.RenameTable(
            name: "tblCompanies",
            newName: "Companies");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserTokens",
            newName: "AspNetUserTokens");

        migrationBuilder.RenameTable(
            name: "tblAspNetUsers",
            newName: "AspNetUsers");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserRoles",
            newName: "AspNetUserRoles");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserLogins",
            newName: "AspNetUserLogins");

        migrationBuilder.RenameTable(
            name: "tblAspNetUserClaims",
            newName: "AspNetUserClaims");

        migrationBuilder.RenameTable(
            name: "tblAspNetRoles",
            newName: "AspNetRoles");

        migrationBuilder.RenameTable(
            name: "tblAspNetRoleClaims",
            newName: "AspNetRoleClaims");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserModules_ModuleId",
            table: "UserModules",
            newName: "IX_UserModules_ModuleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserCompanies_CompanyId",
            table: "UserCompanies",
            newName: "IX_UserCompanies_CompanyId");

        migrationBuilder.RenameIndex(
            name: "IX_tblModules_Key",
            table: "Modules",
            newName: "IX_Modules_Key");

        migrationBuilder.RenameIndex(
            name: "IX_tblCompanies_Code",
            table: "Companies",
            newName: "IX_Companies_Code");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            newName: "IX_AspNetUserRoles_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            newName: "IX_AspNetUserLogins_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            newName: "IX_AspNetUserClaims_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblAspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            newName: "IX_AspNetRoleClaims_RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_UserModules",
            table: "UserModules",
            columns: new[] { "UserId", "ModuleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_UserCompanies",
            table: "UserCompanies",
            columns: new[] { "UserId", "CompanyId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_Modules",
            table: "Modules",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_Companies",
            table: "Companies",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetUserTokens",
            table: "AspNetUserTokens",
            columns: new[] { "UserId", "LoginProvider", "Name" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetUsers",
            table: "AspNetUsers",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetUserRoles",
            table: "AspNetUserRoles",
            columns: new[] { "UserId", "RoleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetUserLogins",
            table: "AspNetUserLogins",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetUserClaims",
            table: "AspNetUserClaims",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetRoles",
            table: "AspNetRoles",
            column: "Id");

        migrationBuilder.AddPrimaryKey(
            name: "PK_AspNetRoleClaims",
            table: "AspNetRoleClaims",
            column: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId",
            principalTable: "AspNetRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUserClaims_AspNetUsers_UserId",
            table: "AspNetUserClaims",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUserLogins_AspNetUsers_UserId",
            table: "AspNetUserLogins",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId",
            principalTable: "AspNetRoles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUserRoles_AspNetUsers_UserId",
            table: "AspNetUserRoles",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AspNetUserTokens_AspNetUsers_UserId",
            table: "AspNetUserTokens",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_UserCompanies_AspNetUsers_UserId",
            table: "UserCompanies",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_UserCompanies_Companies_CompanyId",
            table: "UserCompanies",
            column: "CompanyId",
            principalTable: "Companies",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_UserModules_AspNetUsers_UserId",
            table: "UserModules",
            column: "UserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_UserModules_Modules_ModuleId",
            table: "UserModules",
            column: "ModuleId",
            principalTable: "Modules",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }
}
