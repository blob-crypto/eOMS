using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261210140331_DraftSalesCustomerLotRef : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The customer lot ref belongs on draft SALES lines. The column added by hand to draft PURCHASE lines was a mistake (user): drop it.
        // Its default constraint has no fixed name, so it is looked up.
        migrationBuilder.Sql("""
            IF COL_LENGTH('dbo.tblPurchaseLineDraft', 'CustomerLotRef') IS NOT NULL
            BEGIN
                DECLARE @df sysname = (SELECT d.name FROM sys.default_constraints d
                    JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
                    WHERE d.parent_object_id = OBJECT_ID('dbo.tblPurchaseLineDraft') AND c.name = 'CustomerLotRef');
                IF @df IS NOT NULL EXEC('ALTER TABLE dbo.tblPurchaseLineDraft DROP CONSTRAINT [' + @df + ']');
                ALTER TABLE dbo.tblPurchaseLineDraft DROP COLUMN CustomerLotRef;
            END
            """);
        migrationBuilder.Sql("""
            IF COL_LENGTH('dbo.tblSalesLineDraft', 'CustomerLotRef') IS NULL
                ALTER TABLE dbo.tblSalesLineDraft ADD CustomerLotRef nvarchar(50) NOT NULL CONSTRAINT DF_tblSalesLineDraft_CustomerLotRef DEFAULT N'';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE dbo.tblSalesLineDraft DROP CONSTRAINT DF_tblSalesLineDraft_CustomerLotRef;
            ALTER TABLE dbo.tblSalesLineDraft DROP COLUMN CustomerLotRef;
            """);
    }
}
