using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class DraftOrderNumberKeys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var header in new[] { "tblSalesHeaderDraft", "tblPurchaseHeaderDraft" })
            migrationBuilder.Sql($"""
                -- Two companies may already hold the same number; renumbering documents is not for a migration to decide, so say which to fix.
                DECLARE @no nvarchar(50) = (SELECT TOP 1 DocumentNo FROM dbo.{header} GROUP BY DocumentNo HAVING COUNT(*) > 1);
                DECLARE @message nvarchar(300) = CONCAT(N'{header}: DocumentNo ', @no, N' is used by more than one company. Renumber or delete the duplicates, then start again.');
                IF @no IS NOT NULL THROW 50000, @message, 1;
                """);

        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLineDraft_tblPurchaseHeaderDraft_CompanyId_DocumentNo",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLineDraft_tblSalesHeaderDraft_CompanyId_DocumentNo",
            table: "tblSalesLineDraft");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblSalesHeaderDraft",
            table: "tblSalesHeaderDraft");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblPurchaseHeaderDraft",
            table: "tblPurchaseHeaderDraft");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblSalesHeaderDraft",
            table: "tblSalesHeaderDraft",
            column: "DocumentNo");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblPurchaseHeaderDraft",
            table: "tblPurchaseHeaderDraft",
            column: "DocumentNo");

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesLineDraft_DocumentNo",
            table: "tblSalesLineDraft",
            column: "DocumentNo");

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesHeaderDraft_CompanyId",
            table: "tblSalesHeaderDraft",
            column: "CompanyId");

        migrationBuilder.CreateIndex(
            name: "IX_tblPurchaseLineDraft_DocumentNo",
            table: "tblPurchaseLineDraft",
            column: "DocumentNo");

        migrationBuilder.CreateIndex(
            name: "IX_tblPurchaseHeaderDraft_CompanyId",
            table: "tblPurchaseHeaderDraft",
            column: "CompanyId");

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLineDraft_tblPurchaseHeaderDraft_DocumentNo",
            table: "tblPurchaseLineDraft",
            column: "DocumentNo",
            principalTable: "tblPurchaseHeaderDraft",
            principalColumn: "DocumentNo",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLineDraft_tblSalesHeaderDraft_DocumentNo",
            table: "tblSalesLineDraft",
            column: "DocumentNo",
            principalTable: "tblSalesHeaderDraft",
            principalColumn: "DocumentNo",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLineDraft_tblPurchaseHeaderDraft_DocumentNo",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLineDraft_tblSalesHeaderDraft_DocumentNo",
            table: "tblSalesLineDraft");

        migrationBuilder.DropIndex(
            name: "IX_tblSalesLineDraft_DocumentNo",
            table: "tblSalesLineDraft");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblSalesHeaderDraft",
            table: "tblSalesHeaderDraft");

        migrationBuilder.DropIndex(
            name: "IX_tblSalesHeaderDraft_CompanyId",
            table: "tblSalesHeaderDraft");

        migrationBuilder.DropIndex(
            name: "IX_tblPurchaseLineDraft_DocumentNo",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropPrimaryKey(
            name: "PK_tblPurchaseHeaderDraft",
            table: "tblPurchaseHeaderDraft");

        migrationBuilder.DropIndex(
            name: "IX_tblPurchaseHeaderDraft_CompanyId",
            table: "tblPurchaseHeaderDraft");

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblSalesHeaderDraft",
            table: "tblSalesHeaderDraft",
            columns: new[] { "CompanyId", "DocumentNo" });

        migrationBuilder.AddPrimaryKey(
            name: "PK_tblPurchaseHeaderDraft",
            table: "tblPurchaseHeaderDraft",
            columns: new[] { "CompanyId", "DocumentNo" });

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLineDraft_tblPurchaseHeaderDraft_CompanyId_DocumentNo",
            table: "tblPurchaseLineDraft",
            columns: new[] { "CompanyId", "DocumentNo" },
            principalTable: "tblPurchaseHeaderDraft",
            principalColumns: new[] { "CompanyId", "DocumentNo" },
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLineDraft_tblSalesHeaderDraft_CompanyId_DocumentNo",
            table: "tblSalesLineDraft",
            columns: new[] { "CompanyId", "DocumentNo" },
            principalTable: "tblSalesHeaderDraft",
            principalColumns: new[] { "CompanyId", "DocumentNo" },
            onDelete: ReferentialAction.Cascade);
    }
}
