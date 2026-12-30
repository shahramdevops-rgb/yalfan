using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SalesOrders : Migration
    {
        /// <summary>
        /// What the text on delivery said of the post's cost, word for word as <c>StoreNotes</c> put it in. From here on the
        /// store writes it itself, from the amounts in <c>post_charges</c> (ADR 0100).
        /// </summary>
        private const string PostSentence =
            "هزینهٔ پست ۲٬۰۰۰٬۰۰۰ ریال است و هنگام خرید پرداخت می‌شود؛ برای خرید ۶۰٬۰۰۰٬۰۰۰ ریال و بیشتر، پست رایگان است.";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "sales_order_numbers",
                startValue: 1001L);

            migrationBuilder.AddColumn<Guid>(
                name: "customer_id",
                table: "audit_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "post_charges",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    free_from = table.Column<long>(type: "bigint", nullable: true),
                    free_from_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    price = table.Column<long>(type: "bigint", nullable: false),
                    price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_charges", x => x.id);
                    table.CheckConstraint("ck_post_charges_free_from", "(free_from IS NULL) = (free_from_currency IS NULL) AND (free_from IS NULL OR (free_from > 0 AND free_from_currency = 'IRR'))");
                    table.CheckConstraint("ck_post_charges_one", "id = 1");
                    table.CheckConstraint("ck_post_charges_price", "price > 0 AND price_currency = 'IRR'");
                });

            migrationBuilder.CreateTable(
                name: "sales_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    form_key = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    placed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    buyer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    receiver_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    receiver_mobile = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    city = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    house_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    is_gift = table.Column<bool>(type: "boolean", nullable: false),
                    gift_message = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    post_cost = table.Column<long>(type: "bigint", nullable: true),
                    post_cost_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sales_orders", x => x.id);
                    table.CheckConstraint("ck_sales_orders_gift_by_post", "NOT is_gift OR method = 'Post'");
                    table.CheckConstraint("ck_sales_orders_number", "number >= 1001");
                    table.CheckConstraint("ck_sales_orders_post_cost", "(method = 'Post') = (post_cost IS NOT NULL) AND (post_cost IS NULL) = (post_cost_currency IS NULL) AND (post_cost IS NULL OR (post_cost >= 0 AND post_cost_currency = 'IRR'))");
                    table.ForeignKey(
                        name: "fk_sales_orders_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sales_order_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    pattern_id = table.Column<Guid>(type: "uuid", nullable: false),
                    size_id = table.Column<Guid>(type: "uuid", nullable: true),
                    model_number = table.Column<int>(type: "integer", nullable: false),
                    pattern_number = table.Column<int>(type: "integer", nullable: false),
                    model_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    size_name = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    count = table.Column<int>(type: "integer", nullable: false),
                    sales_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_price = table.Column<long>(type: "bigint", nullable: false),
                    unit_price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sales_order_lines", x => x.id);
                    table.CheckConstraint("ck_sales_order_lines_count", "count BETWEEN 1 AND 99");
                    table.CheckConstraint("ck_sales_order_lines_unit_price", "unit_price > 0 AND unit_price_currency = 'IRR'");
                    table.ForeignKey(
                        name: "fk_sales_order_lines_product_patterns_pattern_id",
                        column: x => x.pattern_id,
                        principalTable: "product_patterns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sales_order_lines_product_sizes_size_id",
                        column: x => x.size_id,
                        principalTable: "product_sizes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sales_order_lines_sales_orders_sales_order_id",
                        column: x => x.sales_order_id,
                        principalTable: "sales_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sales_order_lines_pattern_id",
                table: "sales_order_lines",
                column: "pattern_id");

            migrationBuilder.CreateIndex(
                name: "ix_sales_order_lines_sales_order_id_pattern_id_size_id",
                table: "sales_order_lines",
                columns: new[] { "sales_order_id", "pattern_id", "size_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_sales_order_lines_size_id",
                table: "sales_order_lines",
                column: "size_id");

            migrationBuilder.CreateIndex(
                name: "ix_sales_orders_customer_id_form_key",
                table: "sales_orders",
                columns: new[] { "customer_id", "form_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sales_orders_number",
                table: "sales_orders",
                column: "number",
                unique: true);

            // Written by hand (ADR 0100). What an order was left with is never changed, in the database too: whose it is, how it is
            // sent and what that cost, and every bag of it at its price. What may change is where it stands and, when a buyer asks
            // for it, his own details.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_sales_order() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP IN ('DELETE', 'TRUNCATE') THEN
                        RAISE EXCEPTION 'sales_orders are never deleted: % is not allowed', TG_OP;
                    END IF;

                    IF (NEW.id, NEW.number, NEW.channel, NEW.customer_id, NEW.form_key, NEW.placed_at,
                        NEW.is_gift, NEW.method, NEW.post_cost, NEW.post_cost_currency)
                       IS DISTINCT FROM
                       (OLD.id, OLD.number, OLD.channel, OLD.customer_id, OLD.form_key, OLD.placed_at,
                        OLD.is_gift, OLD.method, OLD.post_cost, OLD.post_cost_currency) THEN
                        RAISE EXCEPTION 'sales_orders: what an order was left with is never changed';
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER sales_orders_left_unchanged
                    BEFORE UPDATE OR DELETE ON sales_orders
                    FOR EACH ROW EXECUTE FUNCTION guard_sales_order();

                CREATE TRIGGER sales_orders_no_truncate
                    BEFORE TRUNCATE ON sales_orders
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_sales_order();

                CREATE TRIGGER sales_order_lines_append_only
                    BEFORE UPDATE OR DELETE ON sales_order_lines
                    FOR EACH ROW EXECUTE FUNCTION reject_append_only_change();

                CREATE TRIGGER sales_order_lines_no_truncate
                    BEFORE TRUNCATE ON sales_order_lines
                    FOR EACH STATEMENT EXECUTE FUNCTION reject_append_only_change();
                """);

            // The developer's two amounts (1405/10/08, ADR 0095), as the text on delivery had them.
            migrationBuilder.InsertData(
                table: "post_charges",
                columns: ["id", "price", "price_currency", "free_from", "free_from_currency", "revision"],
                values: new object[] { 1, 2_000_000L, "IRR", 60_000_000L, "IRR", 1 });

            // Its sentence taken out of that text, or the store would say it twice. A text the workshop has put in other words
            // since stays as it is.
            migrationBuilder.Sql($"""
                UPDATE store_notes
                SET text = replace(replace(text, '{PostSentence}' || E'\n', ''), E'\n' || '{PostSentence}', '')
                WHERE kind = 'Delivery' AND locale = 'fa';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE store_notes SET text = text || E'\n' || '{PostSentence}' WHERE kind = 'Delivery' AND locale = 'fa';

                DROP TRIGGER sales_order_lines_no_truncate ON sales_order_lines;
                DROP TRIGGER sales_order_lines_append_only ON sales_order_lines;
                DROP TRIGGER sales_orders_no_truncate ON sales_orders;
                DROP TRIGGER sales_orders_left_unchanged ON sales_orders;
                DROP FUNCTION guard_sales_order();
                """);

            migrationBuilder.DropTable(
                name: "post_charges");

            migrationBuilder.DropTable(
                name: "sales_order_lines");

            migrationBuilder.DropTable(
                name: "sales_orders");

            migrationBuilder.DropColumn(
                name: "customer_id",
                table: "audit_entries");

            migrationBuilder.DropSequence(
                name: "sales_order_numbers");
        }
    }
}
