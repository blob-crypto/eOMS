using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206125700_UomCleanupAndRsp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // tblUOM.UomGroup is no longer used. Its default constraint has a generated name: drop it by lookup.
        migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'ALTER TABLE tblUOM DROP CONSTRAINT ' + QUOTENAME(d.name) + N';'
FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
WHERE d.parent_object_id = OBJECT_ID('tblUOM') AND c.name = 'UomGroup';
EXEC sp_executesql @sql;");
        migrationBuilder.DropColumn(name: "UomGroup", table: "tblUOM");

        // tblItemUOM.Factor: decimal(18,6) -> int. Existing values are rounded to a whole number of at least 1.
        migrationBuilder.Sql("ALTER TABLE tblItemUOM DROP CONSTRAINT DF_tblItemUOM_Factor");
        migrationBuilder.Sql("UPDATE tblItemUOM SET Factor = CASE WHEN ROUND(Factor, 0) < 1 THEN 1 ELSE ROUND(Factor, 0) END");
        migrationBuilder.Sql("ALTER TABLE tblItemUOM ALTER COLUMN Factor int NOT NULL");
        migrationBuilder.Sql("ALTER TABLE tblItemUOM ADD CONSTRAINT DF_tblItemUOM_Factor DEFAULT 0 FOR Factor");

        // tblItems.Price -> RSP (same type); the default constraint is renamed to follow the convention.
        migrationBuilder.RenameColumn(name: "Price", table: "tblItems", newName: "RSP");
        migrationBuilder.Sql(@"
DECLARE @old sysname = (SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
    WHERE d.parent_object_id = OBJECT_ID('tblItems') AND c.name = 'RSP');
IF @old IS NOT NULL AND @old <> 'DF_tblItems_RSP' EXEC sp_rename @old, 'DF_tblItems_RSP', 'OBJECT';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("This migration is not reversible.");
    }
}
