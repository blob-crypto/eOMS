using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Maps tblCompanyWebStoreConfig (a table the user created by hand) and adds the Web Store Config module (WSC001, granted to no role).
/// The table is created only if it is missing, with the same columns and DF_ names as the hand-made one; Down never drops it.</summary>
public partial class _20261208154724_WebStoreConfig : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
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

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The table is the user's own: leave it. Only the module (and any role grants of it) go.
        migrationBuilder.Sql("DELETE FROM [tblRoleModule] WHERE [ModuleId] = N'WSC001';");
        migrationBuilder.DeleteData(table: "tblModule", keyColumn: "ModuleId", keyValue: "WSC001");
    }
}
