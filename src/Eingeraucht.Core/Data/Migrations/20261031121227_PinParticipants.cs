using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Eingeraucht.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class PinParticipants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PinParticipants",
                columns: table => new
                {
                    SmokedCityId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<int>(type: "INTEGER", nullable: false),
                    AddedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PinParticipants", x => new { x.SmokedCityId, x.UserId });
                    table.ForeignKey(
                        name: "FK_PinParticipants_SmokedCities_SmokedCityId",
                        column: x => x.SmokedCityId,
                        principalTable: "SmokedCities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PinParticipants_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PinParticipants_UserId",
                table: "PinParticipants",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PinParticipants");
        }
    }
}
