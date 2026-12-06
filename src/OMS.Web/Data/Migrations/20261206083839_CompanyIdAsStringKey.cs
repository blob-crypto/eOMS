using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblCompanies: Code (nvarchar(20)) becomes the primary key CompanyId (nvarchar(50)); the int Id is removed.
/// Hand-written (instead of the scaffolded drop/add) so existing companies, user links and
/// last-selected-company values are carried over by mapping the old int Id to the old Code.
/// </summary>
public partial class _20261206083839_CompanyIdAsStringKey : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        // 1. Stage the new string keys next to the old int keys.
        mb.Sql("ALTER TABLE tblUserCompanies ADD CompanyKey nvarchar(50) NULL;");
        mb.Sql("ALTER TABLE tblUsers ADD LastCompanyKey nvarchar(50) NULL;");
        mb.Sql("UPDATE uc SET CompanyKey = c.Code FROM tblUserCompanies uc JOIN tblCompanies c ON c.Id = uc.CompanyId;");
        mb.Sql("UPDATE u SET LastCompanyKey = c.Code FROM tblUsers u JOIN tblCompanies c ON c.Id = u.LastSelectedCompanyId;");

        // 2. tblUserCompanies: swap CompanyId (int) for the string key.
        mb.Sql("ALTER TABLE tblUserCompanies DROP CONSTRAINT FK_tblUserCompanies_tblCompanies_CompanyId;");
        mb.Sql("ALTER TABLE tblUserCompanies DROP CONSTRAINT PK_tblUserCompanies;");
        mb.Sql("DROP INDEX IX_tblUserCompanies_CompanyId ON tblUserCompanies;");
        mb.Sql("ALTER TABLE tblUserCompanies DROP COLUMN CompanyId;");
        mb.Sql("EXEC sp_rename 'tblUserCompanies.CompanyKey', 'CompanyId', 'COLUMN';");
        mb.Sql("ALTER TABLE tblUserCompanies ALTER COLUMN CompanyId nvarchar(50) NOT NULL;");

        // 3. tblUsers: LastSelectedCompanyId becomes the string key.
        mb.Sql("ALTER TABLE tblUsers DROP COLUMN LastSelectedCompanyId;");
        mb.Sql("EXEC sp_rename 'tblUsers.LastCompanyKey', 'LastSelectedCompanyId', 'COLUMN';");

        // 4. tblCompanies: Code -> CompanyId (PK), drop Id.
        mb.Sql("ALTER TABLE tblCompanies DROP CONSTRAINT PK_tblCompanies;");
        mb.Sql("DROP INDEX IX_tblCompanies_Code ON tblCompanies;");
        mb.Sql("ALTER TABLE tblCompanies DROP COLUMN Id;");
        mb.Sql("ALTER TABLE tblCompanies ALTER COLUMN Code nvarchar(50) NOT NULL;");
        mb.Sql("EXEC sp_rename 'tblCompanies.Code', 'CompanyId', 'COLUMN';");
        mb.Sql("ALTER TABLE tblCompanies ADD CONSTRAINT PK_tblCompanies PRIMARY KEY (CompanyId);");

        // 5. Restore keys and relationships on tblUserCompanies.
        mb.Sql("ALTER TABLE tblUserCompanies ADD CONSTRAINT PK_tblUserCompanies PRIMARY KEY (UserId, CompanyId);");
        mb.Sql("CREATE INDEX IX_tblUserCompanies_CompanyId ON tblUserCompanies (CompanyId);");
        mb.Sql("ALTER TABLE tblUserCompanies ADD CONSTRAINT FK_tblUserCompanies_tblCompanies_CompanyId FOREIGN KEY (CompanyId) REFERENCES tblCompanies (CompanyId);");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration converts int company ids to string keys and cannot be reversed automatically.");
}
