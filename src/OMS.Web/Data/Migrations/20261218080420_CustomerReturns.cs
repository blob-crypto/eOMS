using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class CustomerReturns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblRMAHeader",
            columns: table => new
            {
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                OrderDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                ExternalDocumentNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                SalesDocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                CustomerName1 = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                CustomerName2 = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                Address1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                Address2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false, defaultValue: ""),
                City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: ""),
                DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                PostingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'"),
                ActionTaken = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRMAHeader", x => x.DocumentNo);
                table.ForeignKey(
                    name: "FK_tblRMAHeader_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tblRMALine",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DocumentLineNo = table.Column<int>(type: "int", nullable: false),
                SalesLineNo = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                ItemNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: ""),
                Reason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                BinCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                LotNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                CustomerLotRef = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: ""),
                ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "'01-Jan-1900'")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblRMALine", x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
                table.ForeignKey(
                    name: "FK_tblRMALine_tblItem_CompanyId_ItemNo",
                    columns: x => new { x.CompanyId, x.ItemNo },
                    principalTable: "tblItem",
                    principalColumns: new[] { "CompanyId", "ItemNo" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblRMALine_tblRMAHeader_DocumentNo",
                    column: x => x.DocumentNo,
                    principalTable: "tblRMAHeader",
                    principalColumn: "DocumentNo",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "tblModule",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "RMA001", false, true, "Incoming", "Customer Returns (RMA)" });

        migrationBuilder.CreateIndex(
            name: "IX_tblRMAHeader_CompanyId_SalesDocumentNo",
            table: "tblRMAHeader",
            columns: new[] { "CompanyId", "SalesDocumentNo" });

        migrationBuilder.CreateIndex(
            name: "IX_tblRMALine_CompanyId_ItemNo",
            table: "tblRMALine",
            columns: new[] { "CompanyId", "ItemNo" });

        migrationBuilder.CreateIndex(
            name: "IX_tblRMALine_DocumentNo",
            table: "tblRMALine",
            column: "DocumentNo");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblRMALine");

        migrationBuilder.DropTable(
            name: "tblRMAHeader");

        migrationBuilder.DeleteData(
            table: "tblModule",
            keyColumn: "ModuleId",
            keyValue: "RMA001");
    }
}
