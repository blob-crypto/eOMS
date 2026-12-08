using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208050136_PurchaseOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblCompanySupplier",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                SupplierId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                ContactPerson = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Address1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                Address2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblCompanySupplier", x => new { x.CompanyId, x.SupplierId });
                table.ForeignKey(
                    name: "FK_tblCompanySupplier_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblPurchaseHeader",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DraftDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExpectedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ExternalDocumentNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                SupplierId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                IsAdHoc = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                SupplierName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                ContactPerson = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Address1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                Address2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                OrderNotes = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                PostingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ActionTaken = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblPurchaseHeader", x => new { x.CompanyId, x.DocumentNo });
                table.ForeignKey(
                    name: "FK_tblPurchaseHeader_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblPurchaseHeaderDraft",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                PurchaseDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExpectedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ExternalDocumentNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                SupplierId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                IsAdHoc = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                SupplierName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                ContactPerson = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: ""),
                Address1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                Address2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                OrderNotes = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                PostingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ActionTaken = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblPurchaseHeaderDraft", x => new { x.CompanyId, x.DocumentNo });
                table.ForeignKey(
                    name: "FK_tblPurchaseHeaderDraft_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblPurchaseLine",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentLineNo = table.Column<int>(type: "int", nullable: false),
                DraftDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                DraftDocumentLineNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                BinCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                LotNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                CustomerLotRef = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseQuantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseUOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                TotalPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblPurchaseLine", x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
                table.ForeignKey(
                    name: "FK_tblPurchaseLine_tblItem_CompanyId_ItemId",
                    columns: x => new { x.CompanyId, x.ItemId },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblPurchaseLine_tblPurchaseHeader_CompanyId_DocumentNo",
                    columns: x => new { x.CompanyId, x.DocumentNo },
                    principalTable: "tblPurchaseHeader",
                    principalColumns: new[] { "CompanyId", "DocumentNo" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "tblPurchaseLineDraft",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentLineNo = table.Column<int>(type: "int", nullable: false),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseQuantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                BaseUOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                TotalPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblPurchaseLineDraft", x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
                table.ForeignKey(
                    name: "FK_tblPurchaseLineDraft_tblItem_CompanyId_ItemId",
                    columns: x => new { x.CompanyId, x.ItemId },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblPurchaseLineDraft_tblPurchaseHeaderDraft_CompanyId_DocumentNo",
                    columns: x => new { x.CompanyId, x.DocumentNo },
                    principalTable: "tblPurchaseHeaderDraft",
                    principalColumns: new[] { "CompanyId", "DocumentNo" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[,]
            {
                { "DPO001", false, true, "Incoming", "Draft Purchase Orders" },
                { "PUR001", false, true, "Incoming", "Purchase Orders" },
                { "SUP001", false, true, "Setup", "Suppliers" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblPurchaseLine_CompanyId_ItemId",
            table: "tblPurchaseLine",
            columns: new[] { "CompanyId", "ItemId" });

        migrationBuilder.CreateIndex(
            name: "IX_tblPurchaseLineDraft_CompanyId_ItemId",
            table: "tblPurchaseLineDraft",
            columns: new[] { "CompanyId", "ItemId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblCompanySupplier");

        migrationBuilder.DropTable(
            name: "tblPurchaseLine");

        migrationBuilder.DropTable(
            name: "tblPurchaseLineDraft");

        migrationBuilder.DropTable(
            name: "tblPurchaseHeader");

        migrationBuilder.DropTable(
            name: "tblPurchaseHeaderDraft");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "DPO001");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "PUR001");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "SUP001");
    }
}
