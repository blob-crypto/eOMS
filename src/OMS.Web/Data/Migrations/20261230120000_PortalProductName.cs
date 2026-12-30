using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Corrects the misspelt tblItemPortal.ProtalProductName (the user's own table, not in the EF model; skipped where it does not exist).</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261230120000_PortalProductName")]
public partial class PortalProductName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Rename("ProtalProductName", "PortalProductName"));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Rename("PortalProductName", "ProtalProductName"));

    // The column's default constraint is renamed with it, when it has the usual name.
    static string Rename(string from, string to) => $"""
        IF COL_LENGTH(N'dbo.tblItemPortal', N'{from}') IS NOT NULL AND COL_LENGTH(N'dbo.tblItemPortal', N'{to}') IS NULL
        BEGIN
            EXEC sp_rename N'dbo.tblItemPortal.{from}', N'{to}', N'COLUMN';
            IF OBJECT_ID(N'dbo.DF_tblItemPortal_{from}', N'D') IS NOT NULL
                EXEC sp_rename N'dbo.DF_tblItemPortal_{from}', N'DF_tblItemPortal_{to}', N'OBJECT';
        END
        """;
}
