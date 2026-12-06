using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206142124_SingularTableNames : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblItems_tblCompanies_CompanyId",
            table: "tblItems");

        migrationBuilder.DropForeignKey(
            name: "FK_tblItems_tblUOM_UOM",
            table: "tblItems");

        migrationBuilder.DropForeignKey(
            name: "FK_tblItemUOM_tblItems_CompanyId_ItemId",
            table: "tblItemUOM");

        migrationBuilder.DropForeignKey(
            name: "FK_tblLocationCompany_tblCompanies_CompanyId",
            table: "tblLocationCompany");

        migrationBuilder.DropForeignKey(
            name: "FK_tblRoleModules_tblModules_ModuleId",
            table: "tblRoleModules");

        migrationBuilder.DropForeignKey(
            name: "FK_tblRoleModules_tblRoles_RoleId",
            table: "tblRoleModules");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompanies_tblCompanies_CompanyId",
            table: "tblUserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompanies_tblUsers_UserId",
            table: "tblUserCompanies");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserLogins_tblUsers_UserId",
            table: "tblUserLogins");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUsers_tblRoles_RoleId",
            table: "tblUsers");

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
            name: "PK_tblUserLogins",
            table: "tblUserLogins");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserCompanies",
            table: "tblUserCompanies");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRoles",
            table: "tblRoles");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRoleModules",
            table: "tblRoleModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblModules",
            table: "tblModules");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblItems",
            table: "tblItems");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCountries",
            table: "tblCountries");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCompanies",
            table: "tblCompanies");

        migrationBuilder.RenameTable(
            name: "tblUserTokens",
            newName: "tblUserToken");

        migrationBuilder.RenameTable(
            name: "tblUsers",
            newName: "tblUser");

        migrationBuilder.RenameTable(
            name: "tblUserLogins",
            newName: "tblUserLogin");

        migrationBuilder.RenameTable(
            name: "tblUserCompanies",
            newName: "tblUserCompany");

        migrationBuilder.RenameTable(
            name: "tblRoles",
            newName: "tblRole");

        migrationBuilder.RenameTable(
            name: "tblRoleModules",
            newName: "tblRoleModule");

        migrationBuilder.RenameTable(
            name: "tblModules",
            newName: "tblModule");

        migrationBuilder.RenameTable(
            name: "tblItems",
            newName: "tblItem");

        migrationBuilder.RenameTable(
            name: "tblCountries",
            newName: "tblCountry");

        migrationBuilder.RenameTable(
            name: "tblCompanies",
            newName: "tblCompany");

        migrationBuilder.RenameIndex(
            name: "IX_tblUsers_RoleId",
            table: "tblUser",
            newName: "IX_tblUser_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserLogins_UserId",
            table: "tblUserLogin",
            newName: "IX_tblUserLogin_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserCompanies_CompanyId",
            table: "tblUserCompany",
            newName: "IX_tblUserCompany_CompanyId");

        migrationBuilder.RenameIndex(
            name: "IX_tblRoleModules_ModuleId",
            table: "tblRoleModule",
            newName: "IX_tblRoleModule_ModuleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblModules_ModuleGroup",
            table: "tblModule",
            newName: "IX_tblModule_ModuleGroup");

        migrationBuilder.RenameIndex(
            name: "IX_tblItems_UOM",
            table: "tblItem",
            newName: "IX_tblItem_UOM");

        migrationBuilder.RenameIndex(
            name: "IX_tblCountries_CountryCode",
            table: "tblCountry",
            newName: "IX_tblCountry_CountryCode");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserToken",
            table: "tblUserToken",
            columns: new[] { "UserId", "LoginProvider", "Name" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUser",
            table: "tblUser",
            column: "UserId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserLogin",
            table: "tblUserLogin",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserCompany",
            table: "tblUserCompany",
            columns: new[] { "UserId", "CompanyId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRole",
            table: "tblRole",
            column: "RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRoleModule",
            table: "tblRoleModule",
            columns: new[] { "RoleId", "ModuleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblModule",
            table: "tblModule",
            column: "ModuleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblItem",
            table: "tblItem",
            columns: new[] { "CompanyId", "ItemId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCountry",
            table: "tblCountry",
            columns: new[] { "Country", "CountryCode" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCompany",
            table: "tblCompany",
            column: "CompanyId");

        migrationBuilder.AddForeignKey(
            name: "FK_tblItem_tblCompany_CompanyId",
            table: "tblItem",
            column: "CompanyId",
            principalTable: "tblCompany",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblItem_tblUOM_UOM",
            table: "tblItem",
            column: "UOM",
            principalTable: "tblUOM",
            principalColumn: "UOM",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemId",
            table: "tblItemUOM",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblLocationCompany_tblCompany_CompanyId",
            table: "tblLocationCompany",
            column: "CompanyId",
            principalTable: "tblCompany",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblRoleModule_tblModule_ModuleId",
            table: "tblRoleModule",
            column: "ModuleId",
            principalTable: "tblModule",
            principalColumn: "ModuleId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblRoleModule_tblRole_RoleId",
            table: "tblRoleModule",
            column: "RoleId",
            principalTable: "tblRole",
            principalColumn: "RoleId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUser_tblRole_RoleId",
            table: "tblUser",
            column: "RoleId",
            principalTable: "tblRole",
            principalColumn: "RoleId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompany_tblCompany_CompanyId",
            table: "tblUserCompany",
            column: "CompanyId",
            principalTable: "tblCompany",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompany_tblUser_UserId",
            table: "tblUserCompany",
            column: "UserId",
            principalTable: "tblUser",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserLogin_tblUser_UserId",
            table: "tblUserLogin",
            column: "UserId",
            principalTable: "tblUser",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserToken_tblUser_UserId",
            table: "tblUserToken",
            column: "UserId",
            principalTable: "tblUser",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);
        // Every default constraint on the renamed tables gets the standard name DF_<table>_<column>
        // (this also replaces the generated DF__... names that tblItem still had from its scaffolded creation).
        migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'EXEC sp_rename N''' + d.name + N''', N''DF_' + t.name + N'_' + c.name + N''', N''OBJECT'';'
FROM sys.default_constraints d
JOIN sys.tables t ON t.object_id = d.parent_object_id
JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
WHERE t.name IN (N'tblCompany', N'tblCountry', N'tblItem', N'tblModule', N'tblRoleModule', N'tblRole', N'tblUserCompany', N'tblUser', N'tblUserLogin', N'tblUserToken')
  AND d.name <> N'DF_' + t.name + N'_' + c.name;
EXEC sp_executesql @sql;");

    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblItem_tblCompany_CompanyId",
            table: "tblItem");

        migrationBuilder.DropForeignKey(
            name: "FK_tblItem_tblUOM_UOM",
            table: "tblItem");

        migrationBuilder.DropForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemId",
            table: "tblItemUOM");

        migrationBuilder.DropForeignKey(
            name: "FK_tblLocationCompany_tblCompany_CompanyId",
            table: "tblLocationCompany");

        migrationBuilder.DropForeignKey(
            name: "FK_tblRoleModule_tblModule_ModuleId",
            table: "tblRoleModule");

        migrationBuilder.DropForeignKey(
            name: "FK_tblRoleModule_tblRole_RoleId",
            table: "tblRoleModule");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUser_tblRole_RoleId",
            table: "tblUser");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompany_tblCompany_CompanyId",
            table: "tblUserCompany");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserCompany_tblUser_UserId",
            table: "tblUserCompany");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserLogin_tblUser_UserId",
            table: "tblUserLogin");

        migrationBuilder.DropForeignKey(
            name: "FK_tblUserToken_tblUser_UserId",
            table: "tblUserToken");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserToken",
            table: "tblUserToken");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserLogin",
            table: "tblUserLogin");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUserCompany",
            table: "tblUserCompany");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblUser",
            table: "tblUser");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRoleModule",
            table: "tblRoleModule");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblRole",
            table: "tblRole");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblModule",
            table: "tblModule");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblItem",
            table: "tblItem");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCountry",
            table: "tblCountry");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblCompany",
            table: "tblCompany");

        migrationBuilder.RenameTable(
            name: "tblUserToken",
            newName: "tblUserTokens");

        migrationBuilder.RenameTable(
            name: "tblUserLogin",
            newName: "tblUserLogins");

        migrationBuilder.RenameTable(
            name: "tblUserCompany",
            newName: "tblUserCompanies");

        migrationBuilder.RenameTable(
            name: "tblUser",
            newName: "tblUsers");

        migrationBuilder.RenameTable(
            name: "tblRoleModule",
            newName: "tblRoleModules");

        migrationBuilder.RenameTable(
            name: "tblRole",
            newName: "tblRoles");

        migrationBuilder.RenameTable(
            name: "tblModule",
            newName: "tblModules");

        migrationBuilder.RenameTable(
            name: "tblItem",
            newName: "tblItems");

        migrationBuilder.RenameTable(
            name: "tblCountry",
            newName: "tblCountries");

        migrationBuilder.RenameTable(
            name: "tblCompany",
            newName: "tblCompanies");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserLogin_UserId",
            table: "tblUserLogins",
            newName: "IX_tblUserLogins_UserId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUserCompany_CompanyId",
            table: "tblUserCompanies",
            newName: "IX_tblUserCompanies_CompanyId");

        migrationBuilder.RenameIndex(
            name: "IX_tblUser_RoleId",
            table: "tblUsers",
            newName: "IX_tblUsers_RoleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblRoleModule_ModuleId",
            table: "tblRoleModules",
            newName: "IX_tblRoleModules_ModuleId");

        migrationBuilder.RenameIndex(
            name: "IX_tblModule_ModuleGroup",
            table: "tblModules",
            newName: "IX_tblModules_ModuleGroup");

        migrationBuilder.RenameIndex(
            name: "IX_tblItem_UOM",
            table: "tblItems",
            newName: "IX_tblItems_UOM");

        migrationBuilder.RenameIndex(
            name: "IX_tblCountry_CountryCode",
            table: "tblCountries",
            newName: "IX_tblCountries_CountryCode");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserTokens",
            table: "tblUserTokens",
            columns: new[] { "UserId", "LoginProvider", "Name" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserLogins",
            table: "tblUserLogins",
            columns: new[] { "LoginProvider", "ProviderKey" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUserCompanies",
            table: "tblUserCompanies",
            columns: new[] { "UserId", "CompanyId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblUsers",
            table: "tblUsers",
            column: "UserId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRoleModules",
            table: "tblRoleModules",
            columns: new[] { "RoleId", "ModuleId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblRoles",
            table: "tblRoles",
            column: "RoleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblModules",
            table: "tblModules",
            column: "ModuleId");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblItems",
            table: "tblItems",
            columns: new[] { "CompanyId", "ItemId" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCountries",
            table: "tblCountries",
            columns: new[] { "Country", "CountryCode" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblCompanies",
            table: "tblCompanies",
            column: "CompanyId");

        migrationBuilder.AddForeignKey(
            name: "FK_tblItems_tblCompanies_CompanyId",
            table: "tblItems",
            column: "CompanyId",
            principalTable: "tblCompanies",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblItems_tblUOM_UOM",
            table: "tblItems",
            column: "UOM",
            principalTable: "tblUOM",
            principalColumn: "UOM",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblItemUOM_tblItems_CompanyId_ItemId",
            table: "tblItemUOM",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItems",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblLocationCompany_tblCompanies_CompanyId",
            table: "tblLocationCompany",
            column: "CompanyId",
            principalTable: "tblCompanies",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblRoleModules_tblModules_ModuleId",
            table: "tblRoleModules",
            column: "ModuleId",
            principalTable: "tblModules",
            principalColumn: "ModuleId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblRoleModules_tblRoles_RoleId",
            table: "tblRoleModules",
            column: "RoleId",
            principalTable: "tblRoles",
            principalColumn: "RoleId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompanies_tblCompanies_CompanyId",
            table: "tblUserCompanies",
            column: "CompanyId",
            principalTable: "tblCompanies",
            principalColumn: "CompanyId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserCompanies_tblUsers_UserId",
            table: "tblUserCompanies",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserLogins_tblUsers_UserId",
            table: "tblUserLogins",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUsers_tblRoles_RoleId",
            table: "tblUsers",
            column: "RoleId",
            principalTable: "tblRoles",
            principalColumn: "RoleId",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblUserTokens_tblUsers_UserId",
            table: "tblUserTokens",
            column: "UserId",
            principalTable: "tblUsers",
            principalColumn: "UserId",
            onDelete: ReferentialAction.Cascade);
    }
}
