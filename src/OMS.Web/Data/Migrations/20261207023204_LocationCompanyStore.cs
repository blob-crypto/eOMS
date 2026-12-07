using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207023204_LocationCompanyStore : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Grants move from company to store. Old rows are keyed by CompanyId and cannot be mapped to stores
        // (which did not exist), so they are dropped; assign locations per store on the Stores page.
        migrationBuilder.DropTable(
            name: "tblLocationCompany");

        migrationBuilder.CreateTable(
            name: "tblLocationCompanyStore",
            columns: table => new
            {
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                StoreId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblLocationCompanyStore", x => new { x.LocationId, x.StoreId });
                table.ForeignKey(
                    name: "FK_tblLocationCompanyStore_tblCompanyStore_StoreId",
                    column: x => x.StoreId,
                    principalTable: "tblCompanyStore",
                    principalColumn: "StoreId",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_tblLocationCompanyStore_tblLocation_LocationId",
                    column: x => x.LocationId,
                    principalTable: "tblLocation",
                    principalColumn: "LocationId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblLocationCompanyStore_StoreId",
            table: "tblLocationCompanyStore",
            column: "StoreId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblLocationCompanyStore");

        migrationBuilder.CreateTable(
            name: "tblLocationCompany",
            columns: table => new
            {
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CompanyId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblLocationCompany", x => new { x.LocationId, x.CompanyId });
                table.ForeignKey(
                    name: "FK_tblLocationCompany_tblCompany_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompany",
                    principalColumn: "CompanyId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_tblLocationCompany_tblLocation_LocationId",
                    column: x => x.LocationId,
                    principalTable: "tblLocation",
                    principalColumn: "LocationId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_tblLocationCompany_CompanyId",
            table: "tblLocationCompany",
            column: "CompanyId");
    }
}
