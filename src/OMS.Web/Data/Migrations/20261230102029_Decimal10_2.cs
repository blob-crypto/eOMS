using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Every decimal(18,2) column becomes decimal(10,2), the user's own unmapped tables included.</summary>
public partial class Decimal10_2 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change(10));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change(18));

    // Drops each column's default (whatever its name), changes the type and puts the default back as DF_<table>_<column>.
    // A table or column that does not exist (the user's own tables in a new database) is skipped.
    static string Change(int precision) => $"""
        DECLARE @sql nvarchar(max) = N'';
        SELECT @sql += CONCAT(
            CASE WHEN d.name IS NOT NULL THEN N'ALTER TABLE ' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(d.name) + N'; ' END,
            N'ALTER TABLE ', QUOTENAME(t.name), N' ALTER COLUMN ', QUOTENAME(c.name), N' decimal({precision},2) ',
            CASE WHEN c.is_nullable = 1 THEN N'NULL; ' ELSE N'NOT NULL; ' END,
            CASE WHEN d.name IS NOT NULL THEN N'ALTER TABLE ' + QUOTENAME(t.name) + N' ADD CONSTRAINT ' + QUOTENAME(N'DF_' + t.name + N'_' + c.name)
                + N' DEFAULT ' + d.definition + N' FOR ' + QUOTENAME(c.name) + N'; ' END)
        FROM (VALUES
            (N'tblCarrierDimensions', N'LengthCm'), (N'tblCarrierDimensions', N'WidthCm'), (N'tblCarrierDimensions', N'HeightCm'), (N'tblCarrierDimensions', N'WeightKg'),
            (N'tblCarrierOrder', N'LengthCm'), (N'tblCarrierOrder', N'WidthCm'), (N'tblCarrierOrder', N'HeightCm'), (N'tblCarrierOrder', N'WeightKg'),
            (N'tblCarrierOrder', N'DeclaredValue'), (N'tblCarrierOrder', N'InsuredAmount'),
            (N'tblItem', N'RSP'), (N'tblItem', N'WeightKg'), (N'tblItem', N'ShipmentWeightKg'), (N'tblItem', N'LengthCm'), (N'tblItem', N'WidthCm'), (N'tblItem', N'HeightCm'),
            (N'tblItemPortal', N'PortalPrice'),
            (N'tblSalesHeader', N'TotalItemWeightKg'), (N'tblSalesHeader', N'TotalShipWeight'),
            (N'tblSalesLine', N'UnitPrice'), (N'tblSalesLine', N'TotalPrice'),
            (N'tblSalesLineDraft', N'UnitPrice'), (N'tblSalesLineDraft', N'TotalPrice')
        ) AS v(TableName, ColumnName)
        JOIN sys.tables t ON t.name = v.TableName AND t.schema_id = SCHEMA_ID(N'dbo')
        JOIN sys.columns c ON c.object_id = t.object_id AND c.name = v.ColumnName
        LEFT JOIN sys.default_constraints d ON d.parent_object_id = c.object_id AND d.parent_column_id = c.column_id;
        EXEC sp_executesql @sql;
        """;
}
