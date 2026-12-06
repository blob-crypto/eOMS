using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206120625_ItemUomConversions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblItemUOM",
            columns: table => new
            {
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ItemId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                Factor = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblItemUOM", x => new { x.CompanyId, x.ItemId, x.UOM });
                table.ForeignKey(
                    name: "FK_tblItemUOM_tblItems_CompanyId_ItemId",
                    columns: x => new { x.CompanyId, x.ItemId },
                    principalTable: "tblItems",
                    principalColumns: new[] { "CompanyId", "ItemId" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_tblItemUOM_tblUOM_UOM",
                    column: x => x.UOM,
                    principalTable: "tblUOM",
                    principalColumn: "UOM",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblItemUOM_UOM",
            table: "tblItemUOM",
            column: "UOM");

        // Column defaults, named like the rest of the schema.
        migrationBuilder.Sql("ALTER TABLE tblItemUOM ADD CONSTRAINT DF_tblItemUOM_Factor DEFAULT 0 FOR Factor");
        migrationBuilder.Sql("ALTER TABLE tblItemUOM ADD CONSTRAINT DF_tblItemUOM_UpdatedOn DEFAULT GETDATE() FOR UpdatedOn");
        migrationBuilder.Sql("ALTER TABLE tblItemUOM ADD CONSTRAINT DF_tblItemUOM_UpdatedBy DEFAULT '' FOR UpdatedBy");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblItemUOM");
    }
}
