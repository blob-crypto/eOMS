using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class StoreDescriptionOfGoods : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The user added this column to tblCompanyStore by hand (spelled DescriprionOfGoods), so it is only created where it is missing.
        migrationBuilder.Sql(@"
            IF COL_LENGTH(N'tblCompanyStore', N'DescriprionOfGoods') IS NULL
                ALTER TABLE [tblCompanyStore] ADD [DescriprionOfGoods] nvarchar(100) NOT NULL CONSTRAINT [DF_tblCompanyStore_DescriprionOfGoods] DEFAULT N'';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DescriprionOfGoods",
            table: "tblCompanyStore");
    }
}
