using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblUsers: CreatedAt becomes UpdatedOn; UpdatedBy (new, empty for existing rows) records the acting UserId.
/// Drops the Identity columns this app does not use: NormalizedUserName, NormalizedEmail, EmailConfirmed,
/// ConcurrencyStamp, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnd, LockoutEnabled, AccessFailedCount
/// and LastSelectedCompanyId (the selected company now lives in a cookie).
/// </summary>
public partial class _20261206095717_UserAuditAndSlimUsers : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        mb.Sql("DROP INDEX EmailIndex ON tblUsers;");
        mb.Sql("DROP INDEX UserNameIndex ON tblUsers;");

        mb.Sql("EXEC sp_rename 'tblUsers.CreatedAt', 'UpdatedOn', 'COLUMN';");
        mb.Sql("ALTER TABLE tblUsers ADD UpdatedBy nvarchar(50) NULL;");

        // Remove any default constraints on the columns about to be dropped, then drop them.
        mb.Sql(@"DECLARE @sql nvarchar(max) = N'';
                 SELECT @sql += 'ALTER TABLE tblUsers DROP CONSTRAINT [' + d.name + '];'
                 FROM sys.default_constraints d JOIN sys.columns c ON c.default_object_id = d.object_id
                 WHERE d.parent_object_id = OBJECT_ID('tblUsers')
                   AND c.name IN ('NormalizedUserName','NormalizedEmail','EmailConfirmed','ConcurrencyStamp','PhoneNumberConfirmed',
                                  'TwoFactorEnabled','LockoutEnd','LockoutEnabled','AccessFailedCount','LastSelectedCompanyId');
                 EXEC(@sql);");
        mb.Sql(@"ALTER TABLE tblUsers DROP COLUMN NormalizedUserName, NormalizedEmail, EmailConfirmed, ConcurrencyStamp,
                     PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnd, LockoutEnabled, AccessFailedCount, LastSelectedCompanyId;");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration drops columns and cannot be reversed automatically.");
}
