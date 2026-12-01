using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SeatFinder.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAvoidAisles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvoidAisles",
                table: "SeatPreferences");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AvoidAisles",
                table: "SeatPreferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
