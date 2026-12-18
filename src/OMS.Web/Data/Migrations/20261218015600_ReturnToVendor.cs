using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class ReturnToVendor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblRTVHeader",
            columns: table => new
            {
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExternalDocumentNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                PurchaseDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                SupplierId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                IsAdHoc = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                SupplierName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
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
                CarrierName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                PackageTrackingNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                PostingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ActionTaken = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRTVHeader", x => x.DocumentNo);
                table.ForeignKey(
                    name: "FK_tblRTVHeader_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblRTVLine",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentLineNo = table.Column<int>(type: "int", nullable: false),
                ItemNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                BinCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                LotNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                CustomerLotRef = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                Reason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRTVLine", x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
                table.ForeignKey(
                    name: "FK_tblRTVLine_tblItem_CompanyId_ItemNo",
                    columns: x => new { x.CompanyId, x.ItemNo },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemNo" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblRTVLine_tblRTVHeader_DocumentNo",
                    column: x => x.DocumentNo,
                    principalTable: "tblRTVHeader",
                    principalColumn: "DocumentNo",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "RTV001", false, true, "Outgoing", "Return to Vendor" });

        migrationBuilder.CreateIndex(
            name: "IX_tblRTVHeader_CompanyId",
            table: "tblRTVHeader",
            column: "CompanyId");

        migrationBuilder.CreateIndex(
            name: "IX_tblRTVLine_CompanyId_ItemNo",
            table: "tblRTVLine",
            columns: new[] { "CompanyId", "ItemNo" });

        migrationBuilder.CreateIndex(
            name: "IX_tblRTVLine_DocumentNo",
            table: "tblRTVLine",
            column: "DocumentNo");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblRTVLine");

        migrationBuilder.DropTable(
            name: "tblRTVHeader");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "RTV001");
    }
}
