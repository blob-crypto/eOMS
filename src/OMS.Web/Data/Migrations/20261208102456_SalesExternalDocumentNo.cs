using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208102456_SalesExternalDocumentNo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Same column, new name, in both sales order tables (data and default constraints stay).
        migrationBuilder.RenameColumn(
            name: "ExternalOrderNo",
            table: "tblSalesHeaderDraft",
            newName: "ExternalDocumentNo");

        migrationBuilder.RenameColumn(
            name: "ExternalOrderNo",
            table: "tblSalesHeader",
            newName: "ExternalDocumentNo");

        // Existing orders without a LocalExport get one: Local when the customer country (name or code, via tblCountry) has the
        // company master's country code, otherwise Export. tblCompanyMaster is the user's own table, so only when it exists.
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'dbo.tblCompanyMaster') IS NOT NULL
EXEC(N'
UPDATE h SET LocalExport = CASE WHEN c.CountryCode = m.CountryCode THEN N''Local'' ELSE N''Export'' END
FROM dbo.tblSalesHeader h
CROSS JOIN (SELECT TOP (1) CountryCode FROM dbo.tblCompanyMaster WHERE CountryCode <> N'''') m
CROSS APPLY (SELECT TOP (1) CountryCode FROM dbo.tblCountry WHERE Country = h.Country OR CountryCode = h.Country) c
WHERE h.LocalExport = N'''';');");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "ExternalDocumentNo",
            table: "tblSalesHeaderDraft",
            newName: "ExternalOrderNo");

        migrationBuilder.RenameColumn(
            name: "ExternalDocumentNo",
            table: "tblSalesHeader",
            newName: "ExternalOrderNo");
    }
}
