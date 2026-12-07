using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207060926_SalesOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblSalesHeader",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                WebStoreId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExternalOrderNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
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
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblSalesHeader", x => new { x.CompanyId, x.OrderNo });
                table.ForeignKey(
                    name: "FK_tblSalesHeader_tblCompanyWebStore_WebStoreId",
                    column: x => x.WebStoreId,
                    principalTable: "tblCompanyWebStore",
                    principalColumn: "WebStoreId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblSalesHeader_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblSalesLine",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                LineNumber = table.Column<int>(type: "int", nullable: false),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, defaultValue: ""),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true, defaultValue: ""),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblSalesLine", x => new { x.CompanyId, x.OrderNo, x.LineNumber });
                table.ForeignKey(
                    name: "FK_tblSalesLine_tblItem_CompanyId_ItemId",
                    columns: x => new { x.CompanyId, x.ItemId },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblSalesLine_tblSalesHeader_CompanyId_OrderNo",
                    columns: x => new { x.CompanyId, x.OrderNo },
                    principalTable: "tblSalesHeader",
                    principalColumns: new[] { "CompanyId", "OrderNo" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ORD001",
            columns: new[] { "IsAvailable", "Name" },
            values: new object[] { true, "Sales Orders" });

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesHeader_WebStoreId",
            table: "tblSalesHeader",
            column: "WebStoreId");

        migrationBuilder.CreateIndex(
            name: "IX_tblSalesLine_CompanyId_ItemId",
            table: "tblSalesLine",
            columns: new[] { "CompanyId", "ItemId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblSalesLine");

        migrationBuilder.DropTable(
            name: "tblSalesHeader");

        migrationBuilder.UpdateData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "ORD001",
            columns: new[] { "IsAvailable", "Name" },
            values: new object[] { false, "Orders" });
    }
}
