using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208042904_SalesDraftReference : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DraftDocumentLineNo",
            table: "tblSalesLine",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "DraftDocumentNo",
            table: "tblSalesLine",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "DraftDocumentNo",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        // Orders finalized before these columns existed: take the reference from the draft that records the order number.
        // A line is matched on its number and item, so lines changed since the finalize are left blank.
        migrationBuilder.Sql("""
            UPDATE h SET DraftDocumentNo = d.DocumentNo
            FROM tblSalesHeader h
            JOIN tblSalesHeaderDraft d ON d.CompanyId = h.CompanyId AND d.SalesDocumentNo = h.DocumentNo;

            UPDATE l SET DraftDocumentNo = dl.DocumentNo, DraftDocumentLineNo = CAST(dl.DocumentLineNo AS nvarchar(50))
            FROM tblSalesLine l
            JOIN tblSalesHeaderDraft d ON d.CompanyId = l.CompanyId AND d.SalesDocumentNo = l.DocumentNo
            JOIN tblSalesLineDraft dl ON dl.CompanyId = d.CompanyId AND dl.DocumentNo = d.DocumentNo AND dl.DocumentLineNo = l.DocumentLineNo AND dl.ItemId = l.ItemId;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DraftDocumentLineNo",
            table: "tblSalesLine");

        migrationBuilder.DropColumn(
            name: "DraftDocumentNo",
            table: "tblSalesLine");

        migrationBuilder.DropColumn(
            name: "DraftDocumentNo",
            table: "tblSalesHeader");
    }
}
