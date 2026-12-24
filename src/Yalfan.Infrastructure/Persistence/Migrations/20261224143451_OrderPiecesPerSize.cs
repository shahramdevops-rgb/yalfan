using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A production order counts pieces per size, no longer per fabric and colour, and has no due date
    /// (task 2.12, ADR 0080). The bags of one size on an order become one line with their pieces added up,
    /// so each order's total, which its work orders were counted against, stays as it was. Its due date is
    /// dropped: a work order has its own.
    /// </summary>
    public partial class OrderPiecesPerSize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "size_id",
                table: "production_order_lines",
                type: "uuid",
                nullable: true);

            // One line is kept for each size (or for none) of an order, with the pieces of them all.
            migrationBuilder.Sql("""
                UPDATE production_order_lines AS line
                SET size_id = bag.size_id
                FROM product_variants AS bag
                WHERE bag.id = line.variant_id;

                CREATE TEMPORARY TABLE order_sizes ON COMMIT DROP AS
                SELECT (ARRAY_AGG(id ORDER BY id))[1] AS id, SUM(quantity) AS quantity
                FROM production_order_lines
                GROUP BY production_order_id, size_id;

                DELETE FROM production_order_lines WHERE id NOT IN (SELECT id FROM order_sizes);

                UPDATE production_order_lines AS line
                SET quantity = size.quantity
                FROM order_sizes AS size
                WHERE size.id = line.id;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_production_order_lines_variant_variant_id",
                table: "production_order_lines");

            migrationBuilder.DropIndex(
                name: "ix_production_order_lines_production_order_id_variant_id",
                table: "production_order_lines");

            migrationBuilder.DropIndex(
                name: "ix_production_order_lines_variant_id",
                table: "production_order_lines");

            migrationBuilder.DropColumn(
                name: "due_on",
                table: "production_orders");

            migrationBuilder.DropColumn(
                name: "variant_id",
                table: "production_order_lines");

            migrationBuilder.CreateIndex(
                name: "ix_production_order_lines_production_order_id_size_id",
                table: "production_order_lines",
                columns: new[] { "production_order_id", "size_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_production_order_lines_size_id",
                table: "production_order_lines",
                column: "size_id");

            migrationBuilder.AddForeignKey(
                name: "fk_production_order_lines_product_size_size_id",
                table: "production_order_lines",
                column: "size_id",
                principalTable: "product_sizes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <summary>
        /// Refused while there is an order: its pieces no longer say which fabric and colour they were, and
        /// one would be made up for them. A database that must go back with its orders is restored from its
        /// backup instead. With none, as in a test that rolls back over it, the old columns come back.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM production_order_lines) THEN
                        RAISE EXCEPTION 'OrderPiecesPerSize cannot be rolled back: production_order_lines holds pieces, which have no fabric and colour to go back to';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_production_order_lines_product_size_size_id",
                table: "production_order_lines");

            migrationBuilder.DropIndex(
                name: "ix_production_order_lines_production_order_id_size_id",
                table: "production_order_lines");

            migrationBuilder.DropIndex(
                name: "ix_production_order_lines_size_id",
                table: "production_order_lines");

            migrationBuilder.DropColumn(
                name: "size_id",
                table: "production_order_lines");

            migrationBuilder.AddColumn<DateOnly>(
                name: "due_on",
                table: "production_orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "variant_id",
                table: "production_order_lines",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ix_production_order_lines_production_order_id_variant_id",
                table: "production_order_lines",
                columns: new[] { "production_order_id", "variant_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_production_order_lines_variant_id",
                table: "production_order_lines",
                column: "variant_id");

            migrationBuilder.AddForeignKey(
                name: "fk_production_order_lines_variant_variant_id",
                table: "production_order_lines",
                column: "variant_id",
                principalTable: "product_variants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
