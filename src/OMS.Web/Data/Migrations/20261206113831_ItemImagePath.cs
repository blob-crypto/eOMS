using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206113831_ItemImagePath : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Images move from the database (ImageData) to files under Images/{CompanyId}/ referenced by ImagePath.
        // The bytes cannot be turned into files in SQL, so refuse to drop the column while any image is still stored.
        migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM tblItems WHERE ImageData IS NOT NULL)
    THROW 50001, 'tblItems.ImageData still holds images: export them to Images/<CompanyId>/ and set ImagePath first.', 1;");
        migrationBuilder.DropColumn(name: "ImageData", table: "tblItems");
        migrationBuilder.Sql("ALTER TABLE tblItems ADD ImagePath nvarchar(260) NULL CONSTRAINT DF_tblItems_ImagePath DEFAULT ''");
        migrationBuilder.Sql("UPDATE tblItems SET ImagePath = ''");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new NotSupportedException("This migration is not reversible.");
    }
}
