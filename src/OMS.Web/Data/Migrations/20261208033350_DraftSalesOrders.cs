using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208033350_DraftSalesOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblSalesHeaderDraft",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                SalesDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                WebStoreId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExternalOrderNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                ShipToId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: ""),
                IsAdHoc = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, defaultValue: ""),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: ""),
                Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, defaultValue: ""),
                Address1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true, defaultValue: ""),
                Address2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true, defaultValue: ""),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, defaultValue: ""),
                Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, defaultValue: ""),
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                CarrierName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                PackageTrackingNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                OrderNotes = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                MarketPlace = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                MarketPlaceOrderNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                MarketPlaceStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                PostingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ShipmentMethodCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                LocalExport = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                ShipmentDocID = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                IsAWBCreated = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                PickListPrintCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                TotalItemWeightKg = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                TotalShipWeight = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                TrackingURL = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                AWBPath = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                ActionTaken = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblSalesHeaderDraft", x => new { x.CompanyId, x.DocumentNo });
                table.ForeignKey(
                    name: "FK_tblSalesHeaderDraft_tblCompanyWebStore_WebStoreId",
                    column: x => x.WebStoreId,
                    principalTable: "tblCompanyWebStore",
                    principalColumn: "WebStoreId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblSalesHeaderDraft_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblSalesLineDraft",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentLineNo = table.Column<int>(type: "int", nullable: false),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, defaultValue: ""),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true, defaultValue: ""),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseQuantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseUOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true, defaultValue: ""),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                TotalPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblSalesLineDraft", x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
                table.ForeignKey(
                    name: "FK_tblSalesLineDraft_tblItem_CompanyId_ItemId",
                    columns: x => new { x.CompanyId, x.ItemId },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblSalesLineDraft_tblSalesHeaderDraft_CompanyId_DocumentNo",
                    columns: x => new { x.CompanyId, x.DocumentNo },
                    principalTable: "tblSalesHeaderDraft",
                    principalColumns: new[] { "CompanyId", "DocumentNo" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "DSO001", false, true, "Outgoing", "Draft Sales Orders" });

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesHeaderDraft_WebStoreId",
            table: "tblSalesHeaderDraft",
            column: "WebStoreId");

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesLineDraft_CompanyId_ItemId",
            table: "tblSalesLineDraft",
            columns: new[] { "CompanyId", "ItemId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblSalesLineDraft");

        migrationBuilder.DropTable(
            name: "tblSalesHeaderDraft");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "DSO001");
    }
}
