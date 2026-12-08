using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OMS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261208035022_NoNullColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // FullAddress is computed from the address columns, so it has to go before they can be altered.
        migrationBuilder.DropColumn(name: "FullAddress", table: "tblCompany");

        // tblUser.RoleId becomes compulsory: Super Admins, who needed no role until now, get the built-in SUPERADMIN role.
        migrationBuilder.Sql("""
            IF NOT EXISTS (SELECT 1 FROM tblRole WHERE RoleId = N'SUPERADMIN')
                INSERT tblRole (RoleId, Description) VALUES (N'SUPERADMIN', N'Super Admin');
            UPDATE tblUser SET RoleId = N'SUPERADMIN' WHERE IsSuperAdmin = 1;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "Value",
            table: "tblUserToken",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ProviderDisplayName",
            table: "tblUserLogin",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblUser",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "SecurityStamp",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "RoleId",
            table: "tblUser",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "PhoneNumber",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PasswordHash",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblUser",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblUOM",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblUOM",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UOM",
            table: "tblSalesLineDraft",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ItemName",
            table: "tblSalesLineDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "BaseUOM",
            table: "tblSalesLineDraft",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UOM",
            table: "tblSalesLine",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ItemName",
            table: "tblSalesLine",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "BaseUOM",
            table: "tblSalesLine",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Remarks",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ExternalOrderNo",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CustomerName",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ShipToId",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Remarks",
            table: "tblSalesHeader",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblSalesHeader",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ExternalOrderNo",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblSalesHeader",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CustomerName",
            table: "tblSalesHeader",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblSalesHeader",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblSalesHeader",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblRole",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblLocation",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblItemUOM",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblItem",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ImagePath",
            table: "tblItem",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2000)",
            oldMaxLength: 2000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "HSCode",
            table: "tblItem",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description2",
            table: "tblItem",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description1",
            table: "tblItem",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryOfOrigin",
            table: "tblItem",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Category",
            table: "tblItem",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Brand",
            table: "tblItem",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Barcode",
            table: "tblItem",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CurrencyCode",
            table: "tblCountry",
            type: "nvarchar(3)",
            maxLength: 3,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(3)",
            oldMaxLength: 3,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "StoreId",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Portal",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CompanyId",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "StoreName",
            table: "tblCompanyStore",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompanyShipTo",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblCompanyShipTo",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblCompanyShipTo",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblCompanyShipTo",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "tblCompanyShipTo",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ContactPerson",
            table: "tblCompanyShipTo",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblCompanyShipTo",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblCompanyShipTo",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompany",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblCompany",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblCompany",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblCompany",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "tblCompany",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblCompany",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblCompany",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldNullable: true,
            oldDefaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "FullAddress",
            table: "tblCompany",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: false,
            computedColumnSql: "ISNULL(CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(City, ''), NULLIF(State, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500)), N'')");

        // Tables created by hand that the app does not use yet (tblCompanyMaster, tblCompanyWebStoreConfig), and anything else still nullable.
        // Computed columns are wrapped in ISNULL, which is what makes SQL Server treat them as non-null. Not reversed by Down.
        migrationBuilder.Sql("""
            DECLARE @sql nvarchar(max) = N'';
            DECLARE @computed TABLE (tbl sysname, col sysname, definition nvarchar(max));
            INSERT @computed SELECT t.name, c.name, c.definition FROM sys.computed_columns c JOIN sys.tables t ON t.object_id = c.object_id WHERE c.is_nullable = 1;
            SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(tbl) + N' DROP COLUMN ' + QUOTENAME(col) + N';' FROM @computed;
            EXEC (@sql);

            DECLARE @table sysname, @column sysname, @type nvarchar(100), @empty nvarchar(20), @hasDefault bit;
            DECLARE nullable_columns CURSOR LOCAL FAST_FORWARD FOR
                SELECT t.name, c.name,
                       ty.name + CASE WHEN ty.name IN (N'nvarchar', N'nchar') THEN N'(' + IIF(c.max_length = -1, N'max', CAST(c.max_length / 2 AS nvarchar(10))) + N')'
                                      WHEN ty.name IN (N'varchar', N'char', N'varbinary', N'binary') THEN N'(' + IIF(c.max_length = -1, N'max', CAST(c.max_length AS nvarchar(10))) + N')'
                                      WHEN ty.name IN (N'decimal', N'numeric') THEN N'(' + CAST(c.precision AS nvarchar(10)) + N',' + CAST(c.scale AS nvarchar(10)) + N')'
                                      ELSE N'' END,
                       CASE WHEN ty.name IN (N'nvarchar', N'nchar', N'varchar', N'char') THEN N'N'''''
                            WHEN ty.name IN (N'date', N'datetime', N'datetime2', N'smalldatetime') THEN N'''19000101'''
                            ELSE N'0' END,
                       IIF(c.default_object_id = 0, 0, 1)
                FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id JOIN sys.types ty ON ty.user_type_id = c.user_type_id
                WHERE c.is_nullable = 1 AND c.is_computed = 0;
            OPEN nullable_columns;
            FETCH NEXT FROM nullable_columns INTO @table, @column, @type, @empty, @hasDefault;
            WHILE @@FETCH_STATUS = 0
            BEGIN
                SET @sql = N'UPDATE ' + QUOTENAME(@table) + N' SET ' + QUOTENAME(@column) + N' = ' + @empty + N' WHERE ' + QUOTENAME(@column) + N' IS NULL;';
                EXEC (@sql);
                SET @sql = N'ALTER TABLE ' + QUOTENAME(@table) + N' ALTER COLUMN ' + QUOTENAME(@column) + N' ' + @type + N' NOT NULL;';
                EXEC (@sql);
                IF @hasDefault = 0
                BEGIN
                    SET @sql = N'ALTER TABLE ' + QUOTENAME(@table) + N' ADD CONSTRAINT ' + QUOTENAME(N'DF_' + @table + N'_' + @column) + N' DEFAULT ' + @empty + N' FOR ' + QUOTENAME(@column) + N';';
                    EXEC (@sql);
                END
                FETCH NEXT FROM nullable_columns INTO @table, @column, @type, @empty, @hasDefault;
            END
            CLOSE nullable_columns;
            DEALLOCATE nullable_columns;

            SET @sql = N'';
            SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(tbl) + N' ADD ' + QUOTENAME(col) + N' AS ISNULL(' + definition + N', N'''');' FROM @computed;
            EXEC (@sql);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The filtered barcode index blocks altering Barcode.
        migrationBuilder.DropIndex(name: "IX_tblItem_CompanyId_Barcode", table: "tblItem");

        // FullAddress is computed from the address columns, so it has to go before they can be altered.
        migrationBuilder.DropColumn(name: "FullAddress", table: "tblCompany");

        migrationBuilder.AlterColumn<string>(
            name: "Value",
            table: "tblUserToken",
            type: "nvarchar(max)",
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ProviderDisplayName",
            table: "tblUserLogin",
            type: "nvarchar(max)",
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblUser",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "SecurityStamp",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "RoleId",
            table: "tblUser",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100);

        migrationBuilder.AlterColumn<string>(
            name: "PhoneNumber",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PasswordHash",
            table: "tblUser",
            type: "nvarchar(max)",
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(max)",
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblUser",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblUOM",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblUOM",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UOM",
            table: "tblSalesLineDraft",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ItemName",
            table: "tblSalesLineDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "BaseUOM",
            table: "tblSalesLineDraft",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UOM",
            table: "tblSalesLine",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ItemName",
            table: "tblSalesLine",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "BaseUOM",
            table: "tblSalesLine",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(10)",
            oldMaxLength: 10,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Remarks",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ExternalOrderNo",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CustomerName",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblSalesHeaderDraft",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ShipToId",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Remarks",
            table: "tblSalesHeader",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblSalesHeader",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblSalesHeader",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ExternalOrderNo",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblSalesHeader",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CustomerName",
            table: "tblSalesHeader",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblSalesHeader",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblSalesHeader",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblSalesHeader",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblRole",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(200)",
            oldMaxLength: 200,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description",
            table: "tblLocation",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblItemUOM",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblItem",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ImagePath",
            table: "tblItem",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2000)",
            oldMaxLength: 2000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "HSCode",
            table: "tblItem",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description2",
            table: "tblItem",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Description1",
            table: "tblItem",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(1000)",
            oldMaxLength: 1000,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryOfOrigin",
            table: "tblItem",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Category",
            table: "tblItem",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Brand",
            table: "tblItem",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Barcode",
            table: "tblItem",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CurrencyCode",
            table: "tblCountry",
            type: "nvarchar(3)",
            maxLength: 3,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(3)",
            oldMaxLength: 3,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "StoreId",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Portal",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CompanyId",
            table: "tblCompanyWebStore",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "StoreName",
            table: "tblCompanyStore",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompanyShipTo",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblCompanyShipTo",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblCompanyShipTo",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblCompanyShipTo",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "tblCompanyShipTo",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "ContactPerson",
            table: "tblCompanyShipTo",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblCompanyShipTo",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblCompanyShipTo",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblCompanyShipTo",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "UpdatedBy",
            table: "tblCompany",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "State",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "PostalCode",
            table: "tblCompany",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldMaxLength: 20,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Phone",
            table: "tblCompany",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Email",
            table: "tblCompany",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "tblCompany",
            type: "nvarchar(2)",
            maxLength: 2,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(2)",
            oldMaxLength: 2,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Country",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "City",
            table: "tblCompany",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(100)",
            oldMaxLength: 100,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address2",
            table: "tblCompany",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AlterColumn<string>(
            name: "Address1",
            table: "tblCompany",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "nvarchar(300)",
            oldMaxLength: 300,
            oldDefaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "FullAddress",
            table: "tblCompany",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true,
            computedColumnSql: "CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(City, ''), NULLIF(State, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500))");

        migrationBuilder.CreateIndex(name: "IX_tblItem_CompanyId_Barcode", table: "tblItem", columns: new[] { "CompanyId", "Barcode" }, unique: true, filter: "[Barcode] <> N''");
    }
}
