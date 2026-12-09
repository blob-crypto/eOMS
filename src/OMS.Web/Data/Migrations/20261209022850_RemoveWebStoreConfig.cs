using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Removes the Web Store Config screen (user decision, 2026-12-09): drops tblCompanyWebStoreConfig and the WSC001 module with its role grants.
/// Down restores the empty table (same columns and DF_ names as before) and the module, granted to no role.</summary>
public partial class _20261209022850_RemoveWebStoreConfig : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF OBJECT_ID(N'tblCompanyWebStoreConfig', N'U') IS NOT NULL DROP TABLE [tblCompanyWebStoreConfig];");
        migrationBuilder.Sql("DELETE FROM [tblRoleModule] WHERE [ModuleId] = N'WSC001';");
        migrationBuilder.DeleteData(table: "tblModule", keyColumn: "ModuleId", keyValue: "WSC001");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        var pairs = string.Concat(Enumerable.Range(1, 10).Select(i =>
            $",\n    [Field{i:00}] nvarchar(50) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_Field{i:00}] DEFAULT N''" +
            $",\n    [Value{i:00}] nvarchar(300) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_Value{i:00}] DEFAULT N''"));
        migrationBuilder.Sql($"""
            IF OBJECT_ID(N'tblCompanyWebStoreConfig', N'U') IS NULL
            CREATE TABLE [tblCompanyWebStoreConfig] (
                [WebStoreId] nvarchar(50) NOT NULL CONSTRAINT [PK_tblCompanyWebStoreConfig] PRIMARY KEY,
                [APIInfo] nvarchar(3000) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_APIInfo] DEFAULT N'',
                [AccessToken] nvarchar(500) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_AccessToken] DEFAULT N'',
                [AccessTokenExpiry] datetime2 NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_AccessTokenExpiry] DEFAULT '19000101',
                [RefreshToken] nvarchar(500) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_RefreshToken] DEFAULT N'',
                [RefreshTokenExpiry] datetime2 NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_RefreshTokenExpiry] DEFAULT '19000101',
                [Warehouse] nvarchar(50) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_Warehouse] DEFAULT N'',
                [HostURL] nchar(10) NOT NULL CONSTRAINT [DF_tblCompanyWebStoreConfig_HostURL] DEFAULT N''{pairs}
            );
            """);

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "WSC001", false, true, "Setup", "Web Store Config" });
    }
}
