using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NatureParadise.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CatalogEditing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DescriptionOverride",
                table: "CatalogItems",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IconVersion",
                table: "CatalogItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NameOverride",
                table: "CatalogItems",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShopDailyLimit",
                table: "CatalogItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "ShopHidden",
                table: "CatalogItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CatalogIcons",
                columns: table => new
                {
                    ItemId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Png = table.Column<byte[]>(type: "bytea", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogIcons", x => x.ItemId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogIcons");

            migrationBuilder.DropColumn(
                name: "DescriptionOverride",
                table: "CatalogItems");

            migrationBuilder.DropColumn(
                name: "IconVersion",
                table: "CatalogItems");

            migrationBuilder.DropColumn(
                name: "NameOverride",
                table: "CatalogItems");

            migrationBuilder.DropColumn(
                name: "ShopDailyLimit",
                table: "CatalogItems");

            migrationBuilder.DropColumn(
                name: "ShopHidden",
                table: "CatalogItems");
        }
    }
}
