using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207025010_CityState : Migration
{
    private const string OldFull = "CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500))";
    private const string NewFull = "CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(City, ''), NULLIF(State, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500))";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var t in new[] { "tblCompanyShipTo", "tblCompany" })
            foreach (var c in new[] { "City", "State" })
                migrationBuilder.Sql($"IF COL_LENGTH('{t}', '{c}') IS NULL ALTER TABLE [{t}] ADD [{c}] nvarchar(100) NULL CONSTRAINT [DF_{t}_{c}] DEFAULT N'' WITH VALUES;");

        // A computed column cannot be altered: drop it and add it back with the new expression.
        migrationBuilder.DropColumn(name: "FullAddress", table: "tblCompany");
        migrationBuilder.AddColumn<string>(name: "FullAddress", table: "tblCompany", type: "nvarchar(500)", maxLength: 500,
            nullable: true, computedColumnSql: NewFull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "FullAddress", table: "tblCompany");
        migrationBuilder.AddColumn<string>(name: "FullAddress", table: "tblCompany", type: "nvarchar(500)", maxLength: 500,
            nullable: true, computedColumnSql: OldFull);

        foreach (var t in new[] { "tblCompanyShipTo", "tblCompany" })
            foreach (var c in new[] { "City", "State" })
            {
                migrationBuilder.Sql($"IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_{t}_{c}') ALTER TABLE [{t}] DROP CONSTRAINT [DF_{t}_{c}];");
                migrationBuilder.DropColumn(name: c, table: t);
            }
    }
}
