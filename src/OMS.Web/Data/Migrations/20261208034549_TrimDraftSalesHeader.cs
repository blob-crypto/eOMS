using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208034549_TrimDraftSalesHeader : Migration
{
    // The columns were already removed from tblSalesHeaderDraft by hand on the live database, so each is dropped only where it still exists.
    private static readonly string[] Removed =
    [
        "AWBPath", "CarrierName", "IsAWBCreated", "IsAdHoc", "LocalExport", "MarketPlace", "MarketPlaceOrderNo", "MarketPlaceStatus",
        "PackageTrackingNo", "PickListPrintCount", "ShipToId", "ShipmentDocID", "ShipmentMethodCode", "TotalItemWeightKg", "TotalShipWeight", "TrackingURL"
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var column in Removed)
            migrationBuilder.Sql($"""
                IF COL_LENGTH(N'tblSalesHeaderDraft', N'{column}') IS NOT NULL
                BEGIN
                    DECLARE @default sysname = (SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
                                                WHERE d.parent_object_id = OBJECT_ID(N'tblSalesHeaderDraft') AND c.name = N'{column}');
                    IF @default IS NOT NULL EXEC(N'ALTER TABLE tblSalesHeaderDraft DROP CONSTRAINT [' + @default + N']');
                    ALTER TABLE tblSalesHeaderDraft DROP COLUMN [{column}];
                END
                """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AWBPath",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "CarrierName",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<bool>(
            name: "IsAWBCreated",
            table: "tblSalesHeaderDraft",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "IsAdHoc",
            table: "tblSalesHeaderDraft",
            type: "bit",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "LocalExport",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlace",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlaceOrderNo",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlaceStatus",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "PackageTrackingNo",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "PickListPrintCount",
            table: "tblSalesHeaderDraft",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "ShipToId",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ShipmentDocID",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ShipmentMethodCode",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<decimal>(
            name: "TotalItemWeightKg",
            table: "tblSalesHeaderDraft",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "TotalShipWeight",
            table: "tblSalesHeaderDraft",
            type: "decimal(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "TrackingURL",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "");
    }
}
