using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208120549_SOOverviewRights : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[,]
            {
                { "SOV001", false, true, "Outgoing", "SO Overview" },
                { "SOV002", false, true, "Outgoing", "SO Overview - Release" },
                { "SOV003", false, true, "Outgoing", "SO Overview - Re-Open" },
                { "SOV004", false, true, "Outgoing", "SO Overview - Scan" }
            });

        // SO Overview used to come with Sales Orders (ORD001): roles holding it keep the screen and all its actions.
        migrationBuilder.Sql("""
            INSERT INTO dbo.tblRoleModule (RoleId, ModuleId)
            SELECT rm.RoleId, m.ModuleId
            FROM dbo.tblRoleModule rm CROSS JOIN (VALUES (N'SOV001'), (N'SOV002'), (N'SOV003'), (N'SOV004')) m(ModuleId)
            WHERE rm.ModuleId = N'ORD001'
              AND NOT EXISTS (SELECT 1 FROM dbo.tblRoleModule x WHERE x.RoleId = rm.RoleId AND x.ModuleId = m.ModuleId);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM dbo.tblRoleModule WHERE ModuleId IN (N'SOV001', N'SOV002', N'SOV003', N'SOV004');");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SOV001");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SOV002");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SOV003");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SOV004");
    }
}
