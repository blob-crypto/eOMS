using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206105121_UomAndItemChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblItems was created by AddItems, so its default constraints have generated names: drop them by column lookup.
        migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'ALTER TABLE tblItems DROP CONSTRAINT ' + QUOTENAME(d.name) + N';'
FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
WHERE d.parent_object_id = OBJECT_ID('tblItems') AND c.name IN ('UnitOfMeasure','Cost','ShelfLifeDays','ImageContentType','HasExpiry','WeightKg');
EXEC sp_executesql @sql;");
        migrationBuilder.DropColumn(name: "Cost", table: "tblItems");
        migrationBuilder.DropColumn(name: "ShelfLifeDays", table: "tblItems");
        migrationBuilder.DropColumn(name: "ImageContentType", table: "tblItems");
        migrationBuilder.RenameColumn(name: "HasExpiry", table: "tblItems", newName: "IsExpiry");
        migrationBuilder.RenameColumn(name: "UnitOfMeasure", table: "tblItems", newName: "UOM");
        migrationBuilder.Sql("ALTER TABLE tblItems ADD CONSTRAINT DF_tblItems_IsExpiry DEFAULT 1 FOR IsExpiry");
        // Weight: decimal(18,2). Rounds existing values to 2 decimals (the table was empty when this was written).
        migrationBuilder.Sql("ALTER TABLE tblItems ALTER COLUMN WeightKg decimal(18,2) NOT NULL");
        migrationBuilder.Sql("ALTER TABLE tblItems ADD CONSTRAINT DF_tblItems_WeightKg DEFAULT 0 FOR WeightKg");
        // UOM: nvarchar(10), a foreign key (no default). Existing values not in tblUOM become PCS.
        migrationBuilder.Sql("UPDATE tblItems SET UOM = LEFT(UPPER(LTRIM(RTRIM(UOM))), 10)");
        migrationBuilder.Sql("ALTER TABLE tblItems ALTER COLUMN UOM nvarchar(10) NOT NULL");

        migrationBuilder.CreateTable(
            name: "tblUOM",
            columns: table => new
            {
                UOM = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: ""),
                UomGroup = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: ""),
                BaseFactor = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false, defaultValue: 0m),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETDATE()"),
                UpdatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, defaultValue: "")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblUOM", x => x.UOM);
            });

        migrationBuilder.InsertData(
            table: "tblUOM",
            columns: new[] { "UOM", "BaseFactor", "Description", "IsActive", "UomGroup", "UpdatedBy", "UpdatedOn" },
            values: new object[,]
            {
                { "CM", 0.01m, "Centimetre", true, "Length", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "DOZ", 12m, "Dozen", true, "Count", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "G", 0.001m, "Gram", true, "Weight", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "KG", 1m, "Kilogram", true, "Weight", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "L", 1m, "Litre", true, "Volume", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "LB", 0.45359237m, "Pound", true, "Weight", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "M", 1m, "Metre", true, "Length", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "ML", 0.001m, "Millilitre", true, "Volume", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) },
                { "PCS", 1m, "Piece", true, "Count", "system", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified) }
            });

        // Items whose old free-text unit is not in tblUOM fall back to PCS before the foreign key is added.
        migrationBuilder.Sql("UPDATE tblItems SET UOM = 'PCS' WHERE UOM NOT IN (SELECT UOM FROM tblUOM)");

        migrationBuilder.CreateIndex(
            name: "IX_tblItems_UOM",
            table: "tblItems",
            column: "UOM");

        migrationBuilder.AddForeignKey(
            name: "FK_tblItems_tblUOM_UOM",
            table: "tblItems",
            column: "UOM",
            principalTable: "tblUOM",
            principalColumn: "UOM",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("This migration drops columns and cannot be reversed.");
    }
}
