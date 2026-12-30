using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Every ItemNo and BundleItemNo column becomes nvarchar(100) (user request, 2026-12-30).</summary>
public partial class ItemNo100 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change(100));

    // Fails, changing nothing, if a number longer than 50 characters has been stored by then.
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Change(50));

    // The primary keys holding these columns, and the foreign keys pointing at those keys, are dropped and put back exactly as they were
    // (their names and delete rules are read from the database). The other indexes can stay while a column only gets longer.
    static string Change(int length) => $"""
        DECLARE @columns TABLE (object_id int, column_id int);
        INSERT @columns SELECT c.object_id, c.column_id FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id
            WHERE t.schema_id = SCHEMA_ID(N'dbo') AND c.name IN (N'ItemNo', N'BundleItemNo');

        DECLARE @keys TABLE (object_id int, index_id int);
        INSERT @keys SELECT DISTINCT i.object_id, i.index_id FROM sys.indexes i
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            JOIN @columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE i.is_primary_key = 1 OR i.is_unique_constraint = 1;

        DECLARE @dropFk nvarchar(max), @addFk nvarchar(max), @dropKey nvarchar(max), @addKey nvarchar(max), @alter nvarchar(max);

        SELECT @dropFk = STRING_AGG(CAST(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_NAME(f.parent_object_id)), N' DROP CONSTRAINT ', QUOTENAME(f.name), N';') AS nvarchar(max)), N' '),
               @addFk = STRING_AGG(CAST(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_NAME(f.parent_object_id)), N' WITH CHECK ADD CONSTRAINT ', QUOTENAME(f.name),
                    N' FOREIGN KEY (', p.cols, N') REFERENCES ', QUOTENAME(OBJECT_NAME(f.referenced_object_id)), N' (', p.refs, N') ON DELETE ',
                    REPLACE(f.delete_referential_action_desc COLLATE DATABASE_DEFAULT, N'_', N' '), N' ON UPDATE ', REPLACE(f.update_referential_action_desc COLLATE DATABASE_DEFAULT, N'_', N' '), N';') AS nvarchar(max)), N' ')
        FROM sys.foreign_keys f
        CROSS APPLY (SELECT STRING_AGG(QUOTENAME(COL_NAME(k.parent_object_id, k.parent_column_id)), N', ') WITHIN GROUP (ORDER BY k.constraint_column_id) AS cols,
                            STRING_AGG(QUOTENAME(COL_NAME(k.referenced_object_id, k.referenced_column_id)), N', ') WITHIN GROUP (ORDER BY k.constraint_column_id) AS refs
                     FROM sys.foreign_key_columns k WHERE k.constraint_object_id = f.object_id) p
        WHERE EXISTS (SELECT 1 FROM @keys x WHERE x.object_id = f.referenced_object_id AND x.index_id = f.key_index_id);

        SELECT @dropKey = STRING_AGG(CAST(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_NAME(i.object_id)), N' DROP CONSTRAINT ', QUOTENAME(i.name), N';') AS nvarchar(max)), N' '),
               @addKey = STRING_AGG(CAST(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_NAME(i.object_id)), N' ADD CONSTRAINT ', QUOTENAME(i.name),
                    CASE WHEN i.is_primary_key = 1 THEN N' PRIMARY KEY ' ELSE N' UNIQUE ' END, i.type_desc COLLATE DATABASE_DEFAULT, N' (', p.cols, N');') AS nvarchar(max)), N' ')
        FROM @keys x JOIN sys.indexes i ON i.object_id = x.object_id AND i.index_id = x.index_id
        CROSS APPLY (SELECT STRING_AGG(CONCAT(QUOTENAME(COL_NAME(ic.object_id, ic.column_id)), CASE WHEN ic.is_descending_key = 1 THEN N' DESC' END), N', ')
                            WITHIN GROUP (ORDER BY ic.key_ordinal) AS cols
                     FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0) p;

        SELECT @alter = STRING_AGG(CAST(CONCAT(N'ALTER TABLE ', QUOTENAME(OBJECT_NAME(x.object_id)), N' ALTER COLUMN ', QUOTENAME(c.name), N' nvarchar({length}) ',
                    CASE WHEN c.is_nullable = 1 THEN N'NULL;' ELSE N'NOT NULL;' END) AS nvarchar(max)), N' ')
        FROM @columns x JOIN sys.columns c ON c.object_id = x.object_id AND c.column_id = x.column_id;

        EXEC sp_executesql @dropFk;
        EXEC sp_executesql @dropKey;
        EXEC sp_executesql @alter;
        EXEC sp_executesql @addKey;
        EXEC sp_executesql @addFk;
        """;
}
