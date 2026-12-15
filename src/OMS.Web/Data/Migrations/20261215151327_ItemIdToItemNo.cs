using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215151327_ItemIdToItemNo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemId",
            table: "tblItemUOM");

        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLine_tblItem_CompanyId_ItemId",
            table: "tblPurchaseLine");

        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLineDraft_tblItem_CompanyId_ItemId",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLine_tblItem_CompanyId_ItemId",
            table: "tblSalesLine");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLineDraft_tblItem_CompanyId_ItemId",
            table: "tblSalesLineDraft");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblSalesLineDraft",
            newName: "ItemNo");

        migrationBuilder.RenameIndex(
            name: "IX_tblSalesLineDraft_CompanyId_ItemId",
            table: "tblSalesLineDraft",
            newName: "IX_tblSalesLineDraft_CompanyId_ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblSalesLine",
            newName: "ItemNo");

        migrationBuilder.RenameIndex(
            name: "IX_tblSalesLine_CompanyId_ItemId",
            table: "tblSalesLine",
            newName: "IX_tblSalesLine_CompanyId_ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblQuantityReserved",
            newName: "ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblQuantityRemaining",
            newName: "ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblQuantityIssued",
            newName: "ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblPurchaseLineDraft",
            newName: "ItemNo");

        migrationBuilder.RenameIndex(
            name: "IX_tblPurchaseLineDraft_CompanyId_ItemId",
            table: "tblPurchaseLineDraft",
            newName: "IX_tblPurchaseLineDraft_CompanyId_ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblPurchaseLine",
            newName: "ItemNo");

        migrationBuilder.RenameIndex(
            name: "IX_tblPurchaseLine_CompanyId_ItemId",
            table: "tblPurchaseLine",
            newName: "IX_tblPurchaseLine_CompanyId_ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblItemUOM",
            newName: "ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblItemLedger",
            newName: "ItemNo");

        migrationBuilder.RenameColumn(
            name: "ItemId",
            table: "tblItem",
            newName: "ItemNo");

        migrationBuilder.AddForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemNo",
            table: "tblItemUOM",
            columns: new[] { "CompanyId", "ItemNo" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemNo" },
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLine_tblItem_CompanyId_ItemNo",
            table: "tblPurchaseLine",
            columns: new[] { "CompanyId", "ItemNo" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemNo" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLineDraft_tblItem_CompanyId_ItemNo",
            table: "tblPurchaseLineDraft",
            columns: new[] { "CompanyId", "ItemNo" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemNo" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLine_tblItem_CompanyId_ItemNo",
            table: "tblSalesLine",
            columns: new[] { "CompanyId", "ItemNo" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemNo" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLineDraft_tblItem_CompanyId_ItemNo",
            table: "tblSalesLineDraft",
            columns: new[] { "CompanyId", "ItemNo" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemNo" },
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemNo",
            table: "tblItemUOM");

        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLine_tblItem_CompanyId_ItemNo",
            table: "tblPurchaseLine");

        migrationBuilder.DropForeignKey(
            name: "FK_tblPurchaseLineDraft_tblItem_CompanyId_ItemNo",
            table: "tblPurchaseLineDraft");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLine_tblItem_CompanyId_ItemNo",
            table: "tblSalesLine");

        migrationBuilder.DropForeignKey(
            name: "FK_tblSalesLineDraft_tblItem_CompanyId_ItemNo",
            table: "tblSalesLineDraft");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblSalesLineDraft",
            newName: "ItemId");

        migrationBuilder.RenameIndex(
            name: "IX_tblSalesLineDraft_CompanyId_ItemNo",
            table: "tblSalesLineDraft",
            newName: "IX_tblSalesLineDraft_CompanyId_ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblSalesLine",
            newName: "ItemId");

        migrationBuilder.RenameIndex(
            name: "IX_tblSalesLine_CompanyId_ItemNo",
            table: "tblSalesLine",
            newName: "IX_tblSalesLine_CompanyId_ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblQuantityReserved",
            newName: "ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblQuantityRemaining",
            newName: "ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblQuantityIssued",
            newName: "ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblPurchaseLineDraft",
            newName: "ItemId");

        migrationBuilder.RenameIndex(
            name: "IX_tblPurchaseLineDraft_CompanyId_ItemNo",
            table: "tblPurchaseLineDraft",
            newName: "IX_tblPurchaseLineDraft_CompanyId_ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblPurchaseLine",
            newName: "ItemId");

        migrationBuilder.RenameIndex(
            name: "IX_tblPurchaseLine_CompanyId_ItemNo",
            table: "tblPurchaseLine",
            newName: "IX_tblPurchaseLine_CompanyId_ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblItemUOM",
            newName: "ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblItemLedger",
            newName: "ItemId");

        migrationBuilder.RenameColumn(
            name: "ItemNo",
            table: "tblItem",
            newName: "ItemId");

        migrationBuilder.AddForeignKey(
            name: "FK_tblItemUOM_tblItem_CompanyId_ItemId",
            table: "tblItemUOM",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLine_tblItem_CompanyId_ItemId",
            table: "tblPurchaseLine",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblPurchaseLineDraft_tblItem_CompanyId_ItemId",
            table: "tblPurchaseLineDraft",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLine_tblItem_CompanyId_ItemId",
            table: "tblSalesLine",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_tblSalesLineDraft_tblItem_CompanyId_ItemId",
            table: "tblSalesLineDraft",
            columns: new[] { "CompanyId", "ItemId" },
            principalTable: "tblItem",
            principalColumns: new[] { "CompanyId", "ItemId" },
            onDelete: ReferentialAction.Restrict);
    }
}
