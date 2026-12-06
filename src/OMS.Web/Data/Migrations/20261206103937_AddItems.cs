using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206103937_AddItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblItems",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: ""),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, defaultValue: ""),
                Barcode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: ""),
                Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                Brand = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                UnitOfMeasure = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: ""),
                Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                Cost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                WeightKg = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false, defaultValue: 0m),
                LengthCm = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                WidthCm = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                HeightCm = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                HasExpiry = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                ShelfLifeDays = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                ImageData = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                ImageContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: ""),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblItems", x => new { x.CompanyId, x.ItemId });
                table.ForeignKey(
                    name: "FK_tblItems_tblCompanies_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompanies",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "tblModules",
            columns: new[] { "ModuleId", "IsAdmin", "IsAvailable", "ModuleGroup", "Name" },
            values: new object[] { "ITM001", false, true, "Items", "Items" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblItems");

        migrationBuilder.DeleteData(
            table: "tblModules",
            keyColumn: "ModuleId",
            keyValue: "ITM001");
    }
}
