using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>Sales and purchase order numbers are shared by all companies: the key of tblSalesHeader and tblPurchaseHeader becomes DocumentNo
/// alone, and their lines point to it by DocumentNo.</summary>
public partial class OrderNumberKeys : Migration
{
    private static readonly (string Header, string Line)[] Tables = [("tblSalesHeader", "tblSalesLine"), ("tblPurchaseHeader", "tblPurchaseLine")];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (header, line) in Tables)
            migrationBuilder.Sql($"""
                -- Two companies may already hold the same number; renumbering documents is not for a migration to decide, so say which to fix.
                DECLARE @no nvarchar(50) = (SELECT TOP 1 DocumentNo FROM dbo.{header} GROUP BY DocumentNo HAVING COUNT(*) > 1);
                DECLARE @message nvarchar(300) = CONCAT(N'{header}: DocumentNo ', @no, N' is used by more than one company. Renumber or delete the duplicates, then start again.');
                IF @no IS NOT NULL THROW 50000, @message, 1;

                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_{line}_{header}_CompanyId_DocumentNo')
                    ALTER TABLE dbo.{line} DROP CONSTRAINT FK_{line}_{header}_CompanyId_DocumentNo;
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_{header}_DocumentNo' AND object_id = OBJECT_ID(N'dbo.{header}'))
                    DROP INDEX IX_{header}_DocumentNo ON dbo.{header};
                ALTER TABLE dbo.{header} DROP CONSTRAINT PK_{header};
                ALTER TABLE dbo.{header} ADD CONSTRAINT PK_{header} PRIMARY KEY (DocumentNo);
                CREATE INDEX IX_{header}_CompanyId ON dbo.{header} (CompanyId);
                CREATE INDEX IX_{line}_DocumentNo ON dbo.{line} (DocumentNo);
                ALTER TABLE dbo.{line} ADD CONSTRAINT FK_{line}_{header}_DocumentNo FOREIGN KEY (DocumentNo) REFERENCES dbo.{header} (DocumentNo) ON DELETE CASCADE;
                """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (header, line) in Tables)
            migrationBuilder.Sql($"""
                ALTER TABLE dbo.{line} DROP CONSTRAINT FK_{line}_{header}_DocumentNo;
                DROP INDEX IX_{line}_DocumentNo ON dbo.{line};
                DROP INDEX IX_{header}_CompanyId ON dbo.{header};
                ALTER TABLE dbo.{header} DROP CONSTRAINT PK_{header};
                ALTER TABLE dbo.{header} ADD CONSTRAINT PK_{header} PRIMARY KEY (CompanyId, DocumentNo);
                ALTER TABLE dbo.{line} ADD CONSTRAINT FK_{line}_{header}_CompanyId_DocumentNo FOREIGN KEY (CompanyId, DocumentNo) REFERENCES dbo.{header} (CompanyId, DocumentNo) ON DELETE CASCADE;
                """);
    }
}
