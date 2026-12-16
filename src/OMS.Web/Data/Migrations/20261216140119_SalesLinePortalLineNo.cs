using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>tblSalesLine.PortalLineNo (added by the user by hand, so only made where it is missing), numbered 1, 2, 3 ... for existing orders.</summary>
public partial class SalesLinePortalLineNo : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.tblSalesLine', N'PortalLineNo') IS NULL
                ALTER TABLE dbo.tblSalesLine ADD PortalLineNo int NOT NULL CONSTRAINT DF_tblSalesLine_PortalLineNo DEFAULT 0;
            """);
        // A second batch: the column must exist before this one is compiled.
        migrationBuilder.Sql("""
            WITH numbered AS (
                SELECT PortalLineNo, ROW_NUMBER() OVER (PARTITION BY CompanyId, DocumentNo ORDER BY DocumentLineNo) AS n FROM dbo.tblSalesLine)
            UPDATE numbered SET PortalLineNo = n WHERE PortalLineNo <> n;
            """);
    }

    /// <summary>Nothing to undo: the column is the user's and holds their data.</summary>
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
