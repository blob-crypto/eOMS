using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261207121317_SalesHeaderShippingFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AWBPath",
            table: "tblSalesHeader",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ActionTaken",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTime>(
            name: "DocumentDate",
            table: "tblSalesHeader",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "GETDATE()");

        migrationBuilder.AddColumn<bool>(
            name: "IsAWBCreated",
            table: "tblSalesHeader",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "LocalExport",
            table: "tblSalesHeader",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "LocationId",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlace",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlaceOrderNo",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "MarketPlaceStatus",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "OrderNotes",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "PackageTrackingNo",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "PickListPrintCount",
            table: "tblSalesHeader",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "PostingDate",
            table: "tblSalesHeader",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "'01-Jan-1900'");

        migrationBuilder.AddColumn<string>(
            name: "ShipmentCarrier",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ShipmentDocID",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "ShipmentMethodCode",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "TrackingURL",
            table: "tblSalesHeader",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AWBPath",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "ActionTaken",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "DocumentDate",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "IsAWBCreated",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "LocalExport",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "LocationId",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "MarketPlace",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "MarketPlaceOrderNo",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "MarketPlaceStatus",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "OrderNotes",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "PackageTrackingNo",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "PickListPrintCount",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "PostingDate",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "ShipmentCarrier",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "ShipmentDocID",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "ShipmentMethodCode",
            table: "tblSalesHeader");

        migrationBuilder.DropColumn(
            name: "TrackingURL",
            table: "tblSalesHeader");
    }
}
