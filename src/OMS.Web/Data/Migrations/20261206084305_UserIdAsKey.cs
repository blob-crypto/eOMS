using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblUsers: the User ID (old UserName) becomes the primary key, column UserId (nvarchar(50));
/// the GUID Id and the separate UserName column are removed. Hand-written so existing users and
/// their company/role links are kept: every child row is re-pointed from the old GUID to the user name.
/// </summary>
public partial class _20261206084305_UserIdAsKey : Migration
{
    private static readonly string[] Children = ["tblUserCompanies", "tblUserRoles", "tblUserLogins", "tblUserTokens"];

    protected override void Up(MigrationBuilder mb)
    {
        // 1. Release keys/indexes that involve UserId.
        foreach (var t in Children) mb.Sql($"ALTER TABLE {t} DROP CONSTRAINT FK_{t}_tblUsers_UserId;");
        mb.Sql("ALTER TABLE tblUserCompanies DROP CONSTRAINT PK_tblUserCompanies;");
        mb.Sql("ALTER TABLE tblUserRoles DROP CONSTRAINT PK_tblUserRoles;");
        mb.Sql("ALTER TABLE tblUserTokens DROP CONSTRAINT PK_tblUserTokens;");
        mb.Sql("DROP INDEX IX_tblUserLogins_UserId ON tblUserLogins;");

        // 2. Re-point child rows from the old GUID to the user name (while tblUsers.Id is still the GUID).
        foreach (var t in Children)
            mb.Sql($"UPDATE c SET UserId = u.UserName FROM {t} c JOIN tblUsers u ON u.Id = c.UserId;");

        // 3. tblUsers: Id := UserName, drop UserName, rename to UserId, make it the key.
        mb.Sql("ALTER TABLE tblUsers DROP CONSTRAINT PK_tblUsers;");
        mb.Sql("UPDATE tblUsers SET Id = UserName;");
        mb.Sql("ALTER TABLE tblUsers DROP COLUMN UserName;");
        mb.Sql("ALTER TABLE tblUsers ALTER COLUMN Id nvarchar(50) NOT NULL;");
        mb.Sql("EXEC sp_rename 'tblUsers.Id', 'UserId', 'COLUMN';");
        mb.Sql("ALTER TABLE tblUsers ADD CONSTRAINT PK_tblUsers PRIMARY KEY (UserId);");

        // 4. Children: shrink UserId to match, then restore keys, index and cascading foreign keys.
        foreach (var t in Children) mb.Sql($"ALTER TABLE {t} ALTER COLUMN UserId nvarchar(50) NOT NULL;");
        mb.Sql("ALTER TABLE tblUserCompanies ADD CONSTRAINT PK_tblUserCompanies PRIMARY KEY (UserId, CompanyId);");
        mb.Sql("ALTER TABLE tblUserRoles ADD CONSTRAINT PK_tblUserRoles PRIMARY KEY (UserId, RoleId);");
        mb.Sql("ALTER TABLE tblUserTokens ADD CONSTRAINT PK_tblUserTokens PRIMARY KEY (UserId, LoginProvider, Name);");
        mb.Sql("CREATE INDEX IX_tblUserLogins_UserId ON tblUserLogins (UserId);");
        foreach (var t in Children)
            mb.Sql($"ALTER TABLE {t} ADD CONSTRAINT FK_{t}_tblUsers_UserId FOREIGN KEY (UserId) REFERENCES tblUsers (UserId) ON DELETE CASCADE;");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration replaces GUID user ids with user names and cannot be reversed automatically.");
}
