using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingeraucht.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class MultiplePinsPerLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SmokedCities_UserId_LocationId",
                table: "SmokedCities");

            migrationBuilder.CreateIndex(
                name: "IX_SmokedCities_UserId_LocationId",
                table: "SmokedCities",
                columns: new[] { "UserId", "LocationId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SmokedCities_UserId_LocationId",
                table: "SmokedCities");

            migrationBuilder.CreateIndex(
                name: "IX_SmokedCities_UserId_LocationId",
                table: "SmokedCities",
                columns: new[] { "UserId", "LocationId" },
                unique: true);
        }
    }
}
