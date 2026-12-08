using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Renames the customer/supplier name columns to *Name1 nvarchar(100) (data kept) and adds an optional *Name2 nvarchar(100):
/// tblCompanyShipTo.Name → CustomerName1, tblSalesHeader(Draft).CustomerName → CustomerName1, tblPurchaseHeader(Draft).SupplierName → SupplierName1.
/// Hand-written because EF scaffolded a drop and add, which would lose the names.</summary>
public partial class _20261208142746_CustomerSupplierName12 : Migration
{
    private static readonly (string Table, string Old, string New1, string New2)[] Columns =
    [
        ("tblCompanyShipTo", "Name", "CustomerName1", "CustomerName2"),
        ("tblSalesHeaderDraft", "CustomerName", "CustomerName1", "CustomerName2"),
        ("tblSalesHeader", "CustomerName", "CustomerName1", "CustomerName2"),
        ("tblPurchaseHeaderDraft", "SupplierName", "SupplierName1", "SupplierName2"),
        ("tblPurchaseHeader", "SupplierName", "SupplierName1", "SupplierName2"),
    ];

    /// <summary>Drops the default constraint on a column whatever it is called (some are SQL-generated DF__ names).</summary>
    private static string DropDefault(string table, string column) => $"""
        DECLARE @df sysname = (SELECT dc.name FROM sys.default_constraints dc
            JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
            WHERE dc.parent_object_id = OBJECT_ID(N'{table}') AND c.name = N'{column}');
        IF @df IS NOT NULL EXEC(N'ALTER TABLE [{table}] DROP CONSTRAINT [' + @df + N']');
        """;

    private static void Rename(MigrationBuilder mb, string table, string from, string to, int length)
    {
        mb.Sql(DropDefault(table, from));
        mb.Sql($"EXEC sp_rename N'[{table}].[{from}]', N'{to}', N'COLUMN';");
        mb.Sql($"ALTER TABLE [{table}] ALTER COLUMN [{to}] nvarchar({length}) NOT NULL;");
        mb.Sql($"ALTER TABLE [{table}] ADD CONSTRAINT [DF_{table}_{to}] DEFAULT N'' FOR [{to}];");
    }

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, old, new1, new2) in Columns)
        {
            Rename(migrationBuilder, table, old, new1, 100);
            migrationBuilder.Sql($"ALTER TABLE [{table}] ADD [{new2}] nvarchar(100) NOT NULL CONSTRAINT [DF_{table}_{new2}] DEFAULT N'';");
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, old, new1, new2) in Columns)
        {
            migrationBuilder.Sql(DropDefault(table, new2));
            migrationBuilder.Sql($"ALTER TABLE [{table}] DROP COLUMN [{new2}];");
            Rename(migrationBuilder, table, new1, old, 200);
        }
    }
}
