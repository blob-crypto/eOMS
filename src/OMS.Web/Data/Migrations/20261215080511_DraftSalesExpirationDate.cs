using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215080511_DraftSalesExpirationDate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ExpirationDate",
            table: "tblSalesLineDraft",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "'01-Jan-1900'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExpirationDate",
            table: "tblSalesLineDraft");
    }
}
