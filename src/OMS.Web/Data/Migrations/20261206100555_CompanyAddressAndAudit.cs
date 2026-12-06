using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// tblCompanies: Address becomes Address1; adds Address2, PostalCode, Country, CountryCode and the computed
/// FullAddress; CreatedAt becomes CreatedOn; adds CreatedBy (empty for existing rows).
/// </summary>
public partial class _20261206100555_CompanyAddressAndAudit : Migration
{
    protected override void Up(MigrationBuilder mb)
    {
        mb.Sql("EXEC sp_rename 'tblCompanies.CreatedAt', 'CreatedOn', 'COLUMN';");
        mb.Sql("EXEC sp_rename 'tblCompanies.Address', 'Address1', 'COLUMN';");
        mb.Sql("ALTER TABLE tblCompanies ADD Address2 nvarchar(300) NULL, PostalCode nvarchar(20) NULL, Country nvarchar(100) NULL, CountryCode nvarchar(2) NULL, CreatedBy nvarchar(50) NULL;");
        mb.Sql("ALTER TABLE tblCompanies ADD FullAddress AS (CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')));");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration cannot be reversed automatically.");
}
