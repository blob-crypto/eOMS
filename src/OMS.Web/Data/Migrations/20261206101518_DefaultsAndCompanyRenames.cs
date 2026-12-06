using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <summary>
/// - tblCompanies: CreatedOn/CreatedBy become UpdatedOn/UpdatedBy, Currency becomes CurrencyCode,
///   FullAddress is recreated as nvarchar(500).
/// - Adds database defaults to every non-key, non-foreign-key column: text '', bit 1, dates GETDATE()
///   (the schema has no int/decimal columns). Existing NULL text values are set to ''.
/// </summary>
public partial class _20261206101518_DefaultsAndCompanyRenames : Migration
{
    private static readonly (string Table, string[] Columns)[] TextColumns =
    [
        ("tblUsers", ["FullName", "Email", "PasswordHash", "SecurityStamp", "PhoneNumber", "UpdatedBy"]),
        ("tblRoles", ["Description"]),
        ("tblModules", ["ModuleGroup", "Name"]),
        ("tblCompanies", ["Name", "Email", "Phone", "Address1", "Address2", "PostalCode", "Country", "CountryCode", "CurrencyCode", "UpdatedBy"]),
        ("tblUserLogins", ["ProviderDisplayName"]),
        ("tblUserTokens", ["Value"]),
    ];

    private static readonly (string Table, string Column)[] BitColumns =
    [
        ("tblUsers", "IsActive"), ("tblUsers", "IsSuperAdmin"), ("tblCompanies", "IsActive"),
        ("tblUserCompanies", "IsCompanyAdmin"), ("tblModules", "IsAdmin"), ("tblModules", "IsAvailable"),
    ];

    private static readonly (string Table, string Column)[] DateColumns =
    [
        ("tblUsers", "UpdatedOn"), ("tblCompanies", "UpdatedOn"),
    ];

    protected override void Up(MigrationBuilder mb)
    {
        // tblCompanies renames and the resized computed column.
        mb.Sql("EXEC sp_rename 'tblCompanies.CreatedOn', 'UpdatedOn', 'COLUMN';");
        mb.Sql("EXEC sp_rename 'tblCompanies.CreatedBy', 'UpdatedBy', 'COLUMN';");
        mb.Sql("EXEC sp_rename 'tblCompanies.Currency', 'CurrencyCode', 'COLUMN';");
        mb.Sql("ALTER TABLE tblCompanies DROP COLUMN FullAddress;");
        mb.Sql("ALTER TABLE tblCompanies ADD FullAddress AS (CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500)));");

        // Text columns: replace NULL with '' and add the default.
        foreach (var (table, columns) in TextColumns)
            foreach (var c in columns)
            {
                mb.Sql($"UPDATE {table} SET [{c}] = '' WHERE [{c}] IS NULL;");
                mb.Sql($"ALTER TABLE {table} ADD CONSTRAINT DF_{table}_{c} DEFAULT ('') FOR [{c}];");
            }
        foreach (var (table, c) in BitColumns)
            mb.Sql($"ALTER TABLE {table} ADD CONSTRAINT DF_{table}_{c} DEFAULT CAST(1 AS bit) FOR [{c}];");
        foreach (var (table, c) in DateColumns)
            mb.Sql($"ALTER TABLE {table} ADD CONSTRAINT DF_{table}_{c} DEFAULT (GETDATE()) FOR [{c}];");
    }

    protected override void Down(MigrationBuilder mb) =>
        throw new NotSupportedException("This migration cannot be reversed automatically.");
}
