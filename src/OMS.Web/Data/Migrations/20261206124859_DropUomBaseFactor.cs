using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206124859_DropUomBaseFactor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Conversions are now per item (tblItemUOM); the global factor is gone. Its default constraint has a generated name: drop it by lookup.
        migrationBuilder.Sql(@"
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'ALTER TABLE tblUOM DROP CONSTRAINT ' + QUOTENAME(d.name) + N';'
FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
WHERE d.parent_object_id = OBJECT_ID('tblUOM') AND c.name = 'BaseFactor';
EXEC sp_executesql @sql;");
        migrationBuilder.DropColumn(name: "BaseFactor", table: "tblUOM");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("This migration is not reversible.");
    }
}
