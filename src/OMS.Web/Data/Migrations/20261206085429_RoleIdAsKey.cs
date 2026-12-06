using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblRoles: the role name becomes the primary key, column RoleId (nvarchar(100)); the GUID Id and the
/// separate Name column are removed. Hand-written so existing roles, their modules and user assignments
/// are kept: child rows are re-pointed from the old GUID to the role name.
/// </summary>
public partial class _20261206085429_RoleIdAsKey : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        // 1. Release keys/indexes that involve RoleId.
        mb.Sql("ALTER TABLE tblUserRoles DROP CONSTRAINT FK_tblUserRoles_tblRoles_RoleId;");
        mb.Sql("ALTER TABLE tblRoleModules DROP CONSTRAINT FK_tblRoleModules_tblRoles_RoleId;");
        mb.Sql("ALTER TABLE tblUserRoles DROP CONSTRAINT PK_tblUserRoles;");
        mb.Sql("ALTER TABLE tblRoleModules DROP CONSTRAINT PK_tblRoleModules;");
        mb.Sql("DROP INDEX IX_tblUserRoles_RoleId ON tblUserRoles;");

        // 2. Re-point child rows from the old GUID to the role name.
        mb.Sql("UPDATE c SET RoleId = r.Name FROM tblUserRoles c JOIN tblRoles r ON r.Id = c.RoleId;");
        mb.Sql("UPDATE c SET RoleId = r.Name FROM tblRoleModules c JOIN tblRoles r ON r.Id = c.RoleId;");

        // 3. tblRoles: Id := Name, drop Name, rename to RoleId, make it the key.
        mb.Sql("ALTER TABLE tblRoles DROP CONSTRAINT PK_tblRoles;");
        mb.Sql("UPDATE tblRoles SET Id = Name;");
        mb.Sql("ALTER TABLE tblRoles DROP COLUMN Name;");
        mb.Sql("ALTER TABLE tblRoles ALTER COLUMN Id nvarchar(100) NOT NULL;");
        mb.Sql("EXEC sp_rename 'tblRoles.Id', 'RoleId', 'COLUMN';");
        mb.Sql("ALTER TABLE tblRoles ADD CONSTRAINT PK_tblRoles PRIMARY KEY (RoleId);");

        // 4. Children: resize RoleId, then restore keys, index and cascading foreign keys.
        mb.Sql("ALTER TABLE tblUserRoles ALTER COLUMN RoleId nvarchar(100) NOT NULL;");
        mb.Sql("ALTER TABLE tblRoleModules ALTER COLUMN RoleId nvarchar(100) NOT NULL;");
        mb.Sql("ALTER TABLE tblUserRoles ADD CONSTRAINT PK_tblUserRoles PRIMARY KEY (UserId, RoleId);");
        mb.Sql("ALTER TABLE tblRoleModules ADD CONSTRAINT PK_tblRoleModules PRIMARY KEY (RoleId, ModuleId);");
        mb.Sql("CREATE INDEX IX_tblUserRoles_RoleId ON tblUserRoles (RoleId);");
        mb.Sql("ALTER TABLE tblUserRoles ADD CONSTRAINT FK_tblUserRoles_tblRoles_RoleId FOREIGN KEY (RoleId) REFERENCES tblRoles (RoleId) ON DELETE CASCADE;");
        mb.Sql("ALTER TABLE tblRoleModules ADD CONSTRAINT FK_tblRoleModules_tblRoles_RoleId FOREIGN KEY (RoleId) REFERENCES tblRoles (RoleId) ON DELETE CASCADE;");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration replaces GUID role ids with role names and cannot be reversed automatically.");
}
