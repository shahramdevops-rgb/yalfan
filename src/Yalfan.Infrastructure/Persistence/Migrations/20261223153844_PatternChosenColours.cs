using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A bag's colours as the operator put them right where the guess of its first photo was wrong (task
    /// 11.4j, ADR 0071): null for none, the guess then being its colours, so every bag stored keeps the
    /// colours it shows now.
    /// </summary>
    public partial class PatternChosenColours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "chosen_colours",
                table: "product_patterns",
                type: "text[]",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "chosen_colours",
                table: "product_patterns");
        }
    }
}
