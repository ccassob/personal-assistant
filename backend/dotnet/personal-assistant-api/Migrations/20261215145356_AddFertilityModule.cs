using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalAssistant.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFertilityModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CycleDayLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Flow = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BreastTenderness = table.Column<int>(type: "int", nullable: false),
                    BasalTemp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    CervicalMucus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LhTest = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Intercourse = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CycleDayLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CycleDayLogs_UserId_Date",
                table: "CycleDayLogs",
                columns: new[] { "UserId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CycleDayLogs");
        }
    }
}
