using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261215072303_RemoveItemName : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Description 1 is now the compulsory item text: keep the old name where it is blank.
        migrationBuilder.Sql("UPDATE tblItem SET Description1 = Name WHERE LTRIM(RTRIM(Description1)) = N''");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "tblItem");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "tblItem",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "");
    }
}
