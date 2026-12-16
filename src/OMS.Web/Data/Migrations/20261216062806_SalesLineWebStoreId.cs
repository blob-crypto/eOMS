using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261216062806_SalesLineWebStoreId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "WebStoreId",
            table: "tblSalesLine",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        // Lines saved before the column existed take their order's web store.
        migrationBuilder.Sql(@"UPDATE l SET l.WebStoreId = h.WebStoreId FROM tblSalesLine l
            JOIN tblSalesHeader h ON h.CompanyId = l.CompanyId AND h.DocumentNo = l.DocumentNo;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "WebStoreId",
            table: "tblSalesLine");
    }
}
