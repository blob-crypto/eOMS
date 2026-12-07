using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207152554_RenameSalesOrderNo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLine_tblSalesHeader_CompanyId_OrderNo",
            table: "tblSalesLine");

        migrationBuilder.RenameColumn(
            name: "OrderNo",
            table: "tblSalesLine",
            newName: "DocumentNo");

        migrationBuilder.RenameColumn(
            name: "OrderNo",
            table: "tblSalesHeader",
            newName: "DocumentNo");

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLine_tblSalesHeader_CompanyId_DocumentNo",
            table: "tblSalesLine",
            columns: new[] { "CompanyId", "DocumentNo" },
            principalTable: "tblSalesHeader",
            principalColumns: new[] { "CompanyId", "DocumentNo" },
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLine_tblSalesHeader_CompanyId_DocumentNo",
            table: "tblSalesLine");

        migrationBuilder.RenameColumn(
            name: "DocumentNo",
            table: "tblSalesLine",
            newName: "OrderNo");

        migrationBuilder.RenameColumn(
            name: "DocumentNo",
            table: "tblSalesHeader",
            newName: "OrderNo");

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLine_tblSalesHeader_CompanyId_OrderNo",
            table: "tblSalesLine",
            columns: new[] { "CompanyId", "OrderNo" },
            principalTable: "tblSalesHeader",
            principalColumns: new[] { "CompanyId", "OrderNo" },
            onDelete: ReferentialAction.Cascade);
    }
}
