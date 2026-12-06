using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// - tblUsers gets RoleId (one role per user, FK to tblRoles); tblUserRoles is copied across and dropped.
///   If a user had several roles, the alphabetically first one is kept.
/// - tblRoles loses NormalizedName, ConcurrencyStamp and IsActive.
/// - tblModules loses SubGroup; ModuleGroup becomes unique.
/// </summary>
public partial class _20261206092004_SingleRolePerUser : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        // 1. One role per user: add the column, copy from tblUserRoles, then drop that table.
        mb.Sql("ALTER TABLE tblUsers ADD RoleId nvarchar(100) NULL;");
        mb.Sql("UPDATE u SET RoleId = (SELECT TOP 1 ur.RoleId FROM tblUserRoles ur WHERE ur.UserId = u.UserId ORDER BY ur.RoleId) FROM tblUsers u;");
        mb.Sql("CREATE INDEX IX_tblUsers_RoleId ON tblUsers (RoleId);");
        mb.Sql("ALTER TABLE tblUsers ADD CONSTRAINT FK_tblUsers_tblRoles_RoleId FOREIGN KEY (RoleId) REFERENCES tblRoles (RoleId);");
        mb.Sql("DROP TABLE tblUserRoles;");

        // 2. tblRoles: remove the unused columns (IsActive has a default constraint that must go first).
        mb.Sql("DROP INDEX RoleNameIndex ON tblRoles;");
        mb.Sql(@"DECLARE @dc sysname = (SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.default_object_id = d.object_id
                                        WHERE d.parent_object_id = OBJECT_ID('tblRoles') AND c.name = 'IsActive');
                 IF @dc IS NOT NULL EXEC('ALTER TABLE tblRoles DROP CONSTRAINT [' + @dc + ']');");
        mb.Sql("ALTER TABLE tblRoles DROP COLUMN NormalizedName, ConcurrencyStamp, IsActive;");

        // 3. tblModules: drop SubGroup; ModuleGroup alone is unique again.
        mb.Sql("DROP INDEX IX_tblModules_ModuleGroup_SubGroup ON tblModules;");
        mb.Sql("ALTER TABLE tblModules DROP COLUMN SubGroup;");
        mb.Sql("CREATE UNIQUE INDEX IX_tblModules_ModuleGroup ON tblModules (ModuleGroup);");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration drops tables/columns and cannot be reversed automatically.");
}
