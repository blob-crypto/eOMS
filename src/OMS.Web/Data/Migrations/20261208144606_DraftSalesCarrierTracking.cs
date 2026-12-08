using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208144606_DraftSalesCarrierTracking : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Named DF_<table>_<column> like the other hand-written migrations (EF would leave SQL-generated names).
        foreach (var column in new[] { "CarrierName", "PackageTrackingNo" })
            migrationBuilder.Sql($"ALTER TABLE [tblSalesHeaderDraft] ADD [{column}] nvarchar(50) NOT NULL CONSTRAINT [DF_tblSalesHeaderDraft_{column}] DEFAULT N'';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CarrierName",
            table: "tblSalesHeaderDraft");

        migrationBuilder.DropColumn(
            name: "PackageTrackingNo",
            table: "tblSalesHeaderDraft");
    }
}
