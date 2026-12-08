using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208122919_DraftSalesFinalized : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Finalized draft sales orders are now FINALIZED (draft purchase orders keep FINALIZE).
        migrationBuilder.Sql("UPDATE dbo.tblSalesHeaderDraft SET Status = N'FINALIZED' WHERE Status = N'FINALIZE';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE dbo.tblSalesHeaderDraft SET Status = N'FINALIZE' WHERE Status = N'FINALIZED';");
    }
}
