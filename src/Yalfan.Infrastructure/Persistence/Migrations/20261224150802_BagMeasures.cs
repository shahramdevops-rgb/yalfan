using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BagMeasures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "depth_cm",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "height_cm",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "strap_cm",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "width_cm",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "depth_cm",
                table: "product_sizes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "height_cm",
                table: "product_sizes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "strap_cm",
                table: "product_sizes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "width_cm",
                table: "product_sizes",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_measures",
                table: "products",
                sql: "width_cm BETWEEN 1 AND 300 AND height_cm BETWEEN 1 AND 300 AND depth_cm BETWEEN 1 AND 300 AND strap_cm BETWEEN 1 AND 300");

            migrationBuilder.AddCheckConstraint(
                name: "ck_product_sizes_measures",
                table: "product_sizes",
                sql: "width_cm BETWEEN 1 AND 300 AND height_cm BETWEEN 1 AND 300 AND depth_cm BETWEEN 1 AND 300 AND strap_cm BETWEEN 1 AND 300");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_products_measures",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_product_sizes_measures",
                table: "product_sizes");

            migrationBuilder.DropColumn(
                name: "depth_cm",
                table: "products");

            migrationBuilder.DropColumn(
                name: "height_cm",
                table: "products");

            migrationBuilder.DropColumn(
                name: "strap_cm",
                table: "products");

            migrationBuilder.DropColumn(
                name: "width_cm",
                table: "products");

            migrationBuilder.DropColumn(
                name: "depth_cm",
                table: "product_sizes");

            migrationBuilder.DropColumn(
                name: "height_cm",
                table: "product_sizes");

            migrationBuilder.DropColumn(
                name: "strap_cm",
                table: "product_sizes");

            migrationBuilder.DropColumn(
                name: "width_cm",
                table: "product_sizes");
        }
    }
}
