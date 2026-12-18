using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class StoreDescriptionOfGoods : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The user added this column to tblCompanyStore by hand (first spelled DescriprionOfGoods, later renamed by the user),
        // so it is only created where it is missing, and the misspelt name is corrected where it is still there.
        migrationBuilder.Sql(@"
            IF COL_LENGTH(N'tblCompanyStore', N'DescriptionOfGoods') IS NULL AND COL_LENGTH(N'tblCompanyStore', N'DescriprionOfGoods') IS NOT NULL
                EXEC sp_rename N'tblCompanyStore.DescriprionOfGoods', N'DescriptionOfGoods', N'COLUMN';
            IF COL_LENGTH(N'tblCompanyStore', N'DescriptionOfGoods') IS NULL
                ALTER TABLE [tblCompanyStore] ADD [DescriptionOfGoods] nvarchar(100) NOT NULL CONSTRAINT [DF_tblCompanyStore_DescriptionOfGoods] DEFAULT N'';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DescriptionOfGoods",
            table: "tblCompanyStore");
    }
}
