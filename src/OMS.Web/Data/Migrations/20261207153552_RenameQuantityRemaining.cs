using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207153552_RenameQuantityRemaining : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "tblRemainingQuantity", "tblQuantityRemaining");

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "tblQuantityRemaining", "tblRemainingQuantity");

    // Renames in place. The table was created by hand, so the primary key name differs between databases
    // (PK_tblRemainingQuantity_1 or PK_tblRemainingQuantity): constraint names are looked up, not assumed.
    private static void Rename(MigrationBuilder migrationBuilder, string from, string to) => migrationBuilder.Sql($@"
EXEC sp_rename N'dbo.{from}', N'{to}';
DECLARE @sql nvarchar(max) = N'';
SELECT @sql += N'EXEC sp_rename N''dbo.' + name + N''', N''' +
    CASE WHEN type = 'PK' THEN N'PK_{to}' ELSE REPLACE(name, N'{from}', N'{to}') END + N''', N''OBJECT'';'
FROM sys.objects
WHERE parent_object_id = OBJECT_ID(N'dbo.{to}') AND (type = 'PK' OR (type = 'D' AND name LIKE N'DF[_]{from}[_]%'));
EXEC sp_executesql @sql;");
}
