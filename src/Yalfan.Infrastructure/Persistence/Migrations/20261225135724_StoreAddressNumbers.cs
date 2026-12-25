using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The groups and the prints get the number that names them in the store's addresses, in place of their id
    /// (ADR 0090): those there are, in the order they were added, and the sequences go on after them.
    /// </summary>
    public partial class StoreAddressNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "category_numbers");

            migrationBuilder.CreateSequence<int>(
                name: "print_numbers");

            migrationBuilder.AddColumn<int>(
                name: "number",
                table: "prints",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "number",
                table: "categories",
                type: "integer",
                nullable: true);

            // By their ids, which are time-ordered. Done by the migration, not the API, so it writes no audit entry.
            migrationBuilder.Sql("""
                UPDATE categories
                SET number = ordered.place
                FROM (SELECT id, row_number() OVER (ORDER BY id) AS place FROM categories) AS ordered
                WHERE categories.id = ordered.id;
                SELECT setval('category_numbers', COALESCE(MAX(number), 0) + 1, false) FROM categories;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "number",
                table: "categories",
                type: "integer",
                nullable: false,
                oldNullable: true);

            migrationBuilder.Sql("""
                UPDATE prints
                SET number = ordered.place
                FROM (SELECT id, row_number() OVER (ORDER BY id) AS place FROM prints) AS ordered
                WHERE prints.id = ordered.id;
                SELECT setval('print_numbers', COALESCE(MAX(number), 0) + 1, false) FROM prints;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "number",
                table: "prints",
                type: "integer",
                nullable: false,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_prints_number",
                table: "prints",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categories_number",
                table: "categories",
                column: "number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_prints_number",
                table: "prints");

            migrationBuilder.DropIndex(
                name: "ix_categories_number",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "number",
                table: "prints");

            migrationBuilder.DropColumn(
                name: "number",
                table: "categories");

            migrationBuilder.DropSequence(
                name: "category_numbers");

            migrationBuilder.DropSequence(
                name: "print_numbers");
        }
    }
}
