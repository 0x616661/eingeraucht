using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingeraucht.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class Locations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SmokedCities_Cities_CityId",
                table: "SmokedCities");

            migrationBuilder.RenameColumn(
                name: "CityId",
                table: "SmokedCities",
                newName: "LocationId");

            migrationBuilder.RenameIndex(
                name: "IX_SmokedCities_UserId_CityId",
                table: "SmokedCities",
                newName: "IX_SmokedCities_UserId_LocationId");

            migrationBuilder.RenameIndex(
                name: "IX_SmokedCities_CityId",
                table: "SmokedCities",
                newName: "IX_SmokedCities_LocationId");

            migrationBuilder.CreateTable(
                name: "Locations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Key = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Bez = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    CountryCode = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    Region = table.Column<string>(type: "TEXT", nullable: false),
                    CenterLat = table.Column<double>(type: "REAL", nullable: false),
                    CenterLon = table.Column<double>(type: "REAL", nullable: false),
                    Geometry = table.Column<byte[]>(type: "BLOB", nullable: true),
                    Population = table.Column<int>(type: "INTEGER", nullable: true),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Locations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Locations_Key",
                table: "Locations",
                column: "Key",
                unique: true);

            // Carry over the cities with their ids so existing pins keep pointing at them.
            migrationBuilder.Sql("""
                INSERT INTO Locations (Id, Key, Name, Bez, Kind, CountryCode, Region, CenterLat, CenterLon, Geometry, Population, Active)
                SELECT Id, 'DE:' || Ags, Name, Bez, 'City', 'DE', State, CenterLat, CenterLon, Geometry, NULL, Active FROM Cities;
                DELETE FROM Meta WHERE Key = 'CitySeedVersion';
                """);

            // "Cities" is dropped in the next migration: SQLite rebuilds SmokedCities (switching its
            // foreign key to Locations) only at the end of this one.
            migrationBuilder.AddForeignKey(
                name: "FK_SmokedCities_Locations_LocationId",
                table: "SmokedCities",
                column: "LocationId",
                principalTable: "Locations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SmokedCities_Locations_LocationId",
                table: "SmokedCities");

            migrationBuilder.DropTable(
                name: "Locations");

            migrationBuilder.RenameColumn(
                name: "LocationId",
                table: "SmokedCities",
                newName: "CityId");

            migrationBuilder.RenameIndex(
                name: "IX_SmokedCities_UserId_LocationId",
                table: "SmokedCities",
                newName: "IX_SmokedCities_UserId_CityId");

            migrationBuilder.RenameIndex(
                name: "IX_SmokedCities_LocationId",
                table: "SmokedCities",
                newName: "IX_SmokedCities_CityId");

            migrationBuilder.AddForeignKey(
                name: "FK_SmokedCities_Cities_CityId",
                table: "SmokedCities",
                column: "CityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
