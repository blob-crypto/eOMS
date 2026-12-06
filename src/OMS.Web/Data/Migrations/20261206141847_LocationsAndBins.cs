using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261206141847_LocationsAndBins : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tblLocation",
            columns: table => new
            {
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                LocationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblLocation", x => x.LocationId);
            });

        migrationBuilder.CreateTable(
            name: "tblLocationBin",
            columns: table => new
            {
                LocationId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                BinCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                IsActiveBin = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tblLocationBin", x => new { x.LocationId, x.BinCode });
                table.ForeignKey(
                    name: "FK_tblLocationBin_tblLocation_LocationId",
                    column: x => x.LocationId,
                    principalTable: "tblLocation",
                    principalColumn: "LocationId",
                    onDelete: ReferentialAction.Restrict);
            });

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
                    name: "FK_tblLocationCompany_tblCompanies_CompanyId",
                    column: x => x.CompanyId,
                    principalTable: "tblCompanies",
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

        // Column defaults, named like the rest of the schema.
        migrationBuilder.Sql("ALTER TABLE tblLocation ADD CONSTRAINT DF_tblLocation_LocationName DEFAULT '' FOR LocationName");
        migrationBuilder.Sql("ALTER TABLE tblLocation ADD CONSTRAINT DF_tblLocation_Description DEFAULT '' FOR Description");
        migrationBuilder.Sql("ALTER TABLE tblLocationBin ADD CONSTRAINT DF_tblLocationBin_IsActiveBin DEFAULT 1 FOR IsActiveBin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "tblLocationBin");

        migrationBuilder.DropTable(
            name: "tblLocationCompany");

        migrationBuilder.DropTable(
            name: "tblLocation");
    }
}
