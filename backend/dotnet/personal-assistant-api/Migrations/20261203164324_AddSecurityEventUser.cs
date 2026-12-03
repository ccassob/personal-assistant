using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalAssistant.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSecurityEventUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "SecurityEvents",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserName",
                table: "SecurityEvents",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            // Fill the events recorded before these columns existed.
            migrationBuilder.Sql(@"
                UPDATE e
                SET e.Email = u.Email,
                    e.UserName = LEFT(COALESCE(
                        (SELECT TOP 1 c.ClaimValue FROM AspNetUserClaims c
                         WHERE c.UserId = u.Id AND c.ClaimType = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'),
                        u.Email), 256)
                FROM SecurityEvents e
                INNER JOIN AspNetUsers u ON u.Id = e.UserId;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Email",
                table: "SecurityEvents");

            migrationBuilder.DropColumn(
                name: "UserName",
                table: "SecurityEvents");
        }
    }
}
