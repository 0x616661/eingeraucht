using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingeraucht.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PinActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Activity",
                table: "SmokedCities",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                // Every pin before this migration is a smoke pin.
                defaultValue: "Smoke");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Activity",
                table: "SmokedCities");
        }
    }
}
