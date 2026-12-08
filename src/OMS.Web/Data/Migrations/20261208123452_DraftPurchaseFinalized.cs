using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208123452_DraftPurchaseFinalized : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Finalized draft purchase orders are FINALIZED too, like draft sales orders.
        migrationBuilder.Sql("UPDATE dbo.tblPurchaseHeaderDraft SET Status = N'FINALIZED' WHERE Status = N'FINALIZE';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE dbo.tblPurchaseHeaderDraft SET Status = N'FINALIZE' WHERE Status = N'FINALIZED';");
    }
}
