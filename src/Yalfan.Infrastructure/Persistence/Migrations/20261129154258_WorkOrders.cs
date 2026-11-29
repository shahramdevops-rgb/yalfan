using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "work_order_numbers");

            migrationBuilder.CreateTable(
                name: "work_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    production_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    part_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    due_on = table.Column<DateOnly>(type: "date", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    model_rate = table.Column<long>(type: "bigint", nullable: false),
                    model_rate_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    rate = table.Column<long>(type: "bigint", nullable: false),
                    rate_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_orders", x => x.id);
                    table.CheckConstraint("ck_work_orders_model_rate_positive", "model_rate > 0");
                    table.CheckConstraint("ck_work_orders_quantity_positive", "quantity > 0");
                    table.CheckConstraint("ck_work_orders_rate_positive", "rate > 0");
                    table.CheckConstraint("ck_work_orders_revision_positive", "revision > 0");
                    table.ForeignKey(
                        name: "fk_work_orders_contractors_contractor_id",
                        column: x => x.contractor_id,
                        principalTable: "contractors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_orders_product_parts_part_id",
                        column: x => x.part_id,
                        principalTable: "product_parts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_orders_production_orders_production_order_id",
                        column: x => x.production_order_id,
                        principalTable: "production_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_contractor_id",
                table: "work_orders",
                column: "contractor_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_number",
                table: "work_orders",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_part_id",
                table: "work_orders",
                column: "part_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_production_order_id_part_id",
                table: "work_orders",
                columns: new[] { "production_order_id", "part_id" });

            // What a work order was issued with never changes, and a work order is never deleted
            // (ADR 0003): the rate copied onto it is the point of the copy, so it is kept even
            // from a bug or a hand-written query, as the rate card is (ADR 0021). Only the columns
            // a later step changes (the revision; the due date) may be updated.
            migrationBuilder.Sql("""
                CREATE FUNCTION reject_issued_work_order_change() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP IN ('DELETE', 'TRUNCATE') THEN
                        RAISE EXCEPTION 'work_orders are never deleted: % is not allowed', TG_OP;
                    END IF;

                    IF (NEW.id, NEW.number, NEW.production_order_id, NEW.part_id, NEW.contractor_id,
                        NEW.quantity, NEW.rate, NEW.rate_currency, NEW.model_rate, NEW.model_rate_currency,
                        NEW.issued_at)
                       IS DISTINCT FROM
                       (OLD.id, OLD.number, OLD.production_order_id, OLD.part_id, OLD.contractor_id,
                        OLD.quantity, OLD.rate, OLD.rate_currency, OLD.model_rate, OLD.model_rate_currency,
                        OLD.issued_at) THEN
                        RAISE EXCEPTION 'work_orders: what a work order was issued with is never changed';
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER work_orders_issued_unchanged
                    BEFORE UPDATE OR DELETE ON work_orders
                    FOR EACH ROW EXECUTE FUNCTION reject_issued_work_order_change();

                CREATE TRIGGER work_orders_no_truncate
                    BEFORE TRUNCATE ON work_orders
                    FOR EACH STATEMENT EXECUTE FUNCTION reject_issued_work_order_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER work_orders_no_truncate ON work_orders;
                DROP TRIGGER work_orders_issued_unchanged ON work_orders;
                DROP FUNCTION reject_issued_work_order_change();
                """);

            migrationBuilder.DropTable(
                name: "work_orders");

            migrationBuilder.DropSequence(
                name: "work_order_numbers");
        }
    }
}
