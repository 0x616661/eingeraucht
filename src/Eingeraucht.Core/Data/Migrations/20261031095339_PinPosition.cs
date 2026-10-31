using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingeraucht.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PinPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Lat",
                table: "SmokedCities",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "Lon",
                table: "SmokedCities",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "SmokedCities",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Gps");

            // Pins created before positions were stored are placed at their city center.
            migrationBuilder.Sql("""
                UPDATE SmokedCities
                SET Lat = (SELECT CenterLat FROM Cities WHERE Cities.Id = SmokedCities.CityId),
                    Lon = (SELECT CenterLon FROM Cities WHERE Cities.Id = SmokedCities.CityId);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Lat",
                table: "SmokedCities");

            migrationBuilder.DropColumn(
                name: "Lon",
                table: "SmokedCities");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "SmokedCities");
        }
    }
}
