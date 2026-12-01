using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductionOrderCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "cut_count",
                table: "production_orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ready_count",
                table: "production_orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_production_orders_cut_count_not_negative",
                table: "production_orders",
                sql: "cut_count >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_production_orders_ready_count_not_negative",
                table: "production_orders",
                sql: "ready_count >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_production_orders_cut_count_not_negative",
                table: "production_orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_production_orders_ready_count_not_negative",
                table: "production_orders");

            migrationBuilder.DropColumn(
                name: "cut_count",
                table: "production_orders");

            migrationBuilder.DropColumn(
                name: "ready_count",
                table: "production_orders");
        }
    }
}
