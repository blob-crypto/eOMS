using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206115856_ImagePath2000 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The named default has to be dropped to alter the column, then re-added under the same name.
        migrationBuilder.Sql("ALTER TABLE tblItems DROP CONSTRAINT DF_tblItems_ImagePath");
        migrationBuilder.Sql("ALTER TABLE tblItems ALTER COLUMN ImagePath nvarchar(2000) NULL");
        migrationBuilder.Sql("ALTER TABLE tblItems ADD CONSTRAINT DF_tblItems_ImagePath DEFAULT '' FOR ImagePath");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("This migration is not reversible.");
    }
}
