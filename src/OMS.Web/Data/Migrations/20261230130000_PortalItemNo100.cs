using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Widens tblItemPortal.ItemNoPortal, the seller SKU and part of the primary key, to nvarchar(100) (user request, 2026-12-30).
/// The user's own table, not in the EF model; skipped where it does not exist.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261230130000_PortalItemNo100")]
public partial class PortalItemNo100 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Width(100));

    // Fails, changing nothing, if a SKU longer than 50 characters has been stored by then.
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Width(50));

    static string Width(int length) => $"""
        IF COL_LENGTH(N'dbo.tblItemPortal', N'ItemNoPortal') IS NOT NULL
        BEGIN
            ALTER TABLE dbo.tblItemPortal DROP CONSTRAINT PK_tblItemPortal;
            ALTER TABLE dbo.tblItemPortal ALTER COLUMN ItemNoPortal nvarchar({length}) NOT NULL;
            ALTER TABLE dbo.tblItemPortal ADD CONSTRAINT PK_tblItemPortal PRIMARY KEY (CompanyId, WebStoreId, ItemNoPortal);
        END
        """;
}
