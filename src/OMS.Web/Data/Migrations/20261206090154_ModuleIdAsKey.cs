using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblModules: int Id becomes ModuleId nvarchar(10) (DSH001, ORD001, ...), Key is renamed Group and a
/// SubGroup column is added. Hand-written so existing role-module assignments are kept: the old int ids
/// are mapped to the new codes by the module's Key.
/// </summary>
public partial class _20261206090154_ModuleIdAsKey : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        // 1. Assign the new codes next to the old int ids.
        mb.Sql("ALTER TABLE tblModules ADD NewId nvarchar(10) NULL;");
        mb.Sql(@"UPDATE tblModules SET NewId = CASE [Key]
                    WHEN 'Dashboard' THEN 'DSH001' WHEN 'Orders' THEN 'ORD001' WHEN 'Picklists' THEN 'PCK001'
                    WHEN 'Shipping' THEN 'SHP001' WHEN 'Marketplaces' THEN 'MKT001'
                    WHEN 'Companies' THEN 'CMP001' WHEN 'Users' THEN 'USR001' END;");
        mb.Sql("ALTER TABLE tblRoleModules ADD ModuleCode nvarchar(10) NULL;");
        mb.Sql("UPDATE rm SET ModuleCode = m.NewId FROM tblRoleModules rm JOIN tblModules m ON m.Id = rm.ModuleId;");

        // 2. tblRoleModules: swap ModuleId (int) for the code.
        mb.Sql("ALTER TABLE tblRoleModules DROP CONSTRAINT FK_tblRoleModules_tblModules_ModuleId;");
        mb.Sql("ALTER TABLE tblRoleModules DROP CONSTRAINT PK_tblRoleModules;");
        mb.Sql("DROP INDEX IX_tblRoleModules_ModuleId ON tblRoleModules;");
        mb.Sql("ALTER TABLE tblRoleModules DROP COLUMN ModuleId;");
        mb.Sql("EXEC sp_rename 'tblRoleModules.ModuleCode', 'ModuleId', 'COLUMN';");
        mb.Sql("ALTER TABLE tblRoleModules ALTER COLUMN ModuleId nvarchar(10) NOT NULL;");

        // 3. tblModules: new key, Key -> Group, add SubGroup.
        mb.Sql("ALTER TABLE tblModules DROP CONSTRAINT PK_tblModules;");
        mb.Sql("DROP INDEX IX_tblModules_Key ON tblModules;");
        mb.Sql("ALTER TABLE tblModules DROP COLUMN Id;");
        mb.Sql("ALTER TABLE tblModules ALTER COLUMN NewId nvarchar(10) NOT NULL;");
        mb.Sql("EXEC sp_rename 'tblModules.NewId', 'ModuleId', 'COLUMN';");
        mb.Sql("EXEC sp_rename 'tblModules.Key', 'Group', 'COLUMN';");
        mb.Sql("ALTER TABLE tblModules ADD SubGroup nvarchar(60) NULL;");
        mb.Sql("ALTER TABLE tblModules ADD CONSTRAINT PK_tblModules PRIMARY KEY (ModuleId);");
        mb.Sql("CREATE UNIQUE INDEX IX_tblModules_Group_SubGroup ON tblModules ([Group], SubGroup);");

        // 4. Restore keys, index and foreign key on tblRoleModules.
        mb.Sql("ALTER TABLE tblRoleModules ADD CONSTRAINT PK_tblRoleModules PRIMARY KEY (RoleId, ModuleId);");
        mb.Sql("CREATE INDEX IX_tblRoleModules_ModuleId ON tblRoleModules (ModuleId);");
        mb.Sql("ALTER TABLE tblRoleModules ADD CONSTRAINT FK_tblRoleModules_tblModules_ModuleId FOREIGN KEY (ModuleId) REFERENCES tblModules (ModuleId) ON DELETE CASCADE;");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration replaces int module ids with codes and cannot be reversed automatically.");
}
