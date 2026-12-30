using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Every datetime2 column becomes datetime, the user's own unmapped tables included.</summary>
public partial class DateTimeColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change("datetime2", "datetime"));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change("datetime", "datetime2(7)"));

    // Drops each column's default (whatever its name), changes the type and puts the default back as DF_<table>_<column>.
    static string Change(string from, string to) => $"""
        DECLARE @sql nvarchar(max) = N'';
        SELECT @sql += CAST(N'' AS nvarchar(max))
            + CASE WHEN d.name IS NOT NULL THEN N'ALTER TABLE ' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; ' ELSE N'' END
            + N'ALTER TABLE ' + QUOTENAME(t.name) + N' ALTER COLUMN ' + QUOTENAME(c.name) + N' {to} '
            + CASE WHEN c.is_nullable = 1 THEN N'NULL; ' ELSE N'NOT NULL; ' END
            + CASE WHEN d.name IS NOT NULL THEN N'ALTER TABLE ' + QUOTENAME(t.name) + N' ADD CONSTRAINT ' + QUOTENAME(N'DF_' + t.name + N'_' + c.name)
                + N' DEFAULT ' + d.definition + N' FOR ' + QUOTENAME(c.name) + N'; ' ELSE N'' END
        FROM sys.tables t
        JOIN sys.columns c ON c.object_id = t.object_id
        JOIN sys.types ty ON ty.user_type_id = c.user_type_id AND ty.name = N'{from}'
        LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
        WHERE t.schema_id = SCHEMA_ID(N'dbo') AND t.name LIKE N'tbl%' AND t.name <> N'tblEFMigrationsHistory';
        EXEC sp_executesql @sql;
        """;
}
