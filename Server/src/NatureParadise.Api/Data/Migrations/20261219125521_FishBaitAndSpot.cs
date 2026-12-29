using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NatureParadise.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class FishBaitAndSpot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RequiredBaitId",
                table: "Fish",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RequiredSpotId",
                table: "Fish",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequiredBaitId",
                table: "Fish");

            migrationBuilder.DropColumn(
                name: "RequiredSpotId",
                table: "Fish");
        }
    }
}
