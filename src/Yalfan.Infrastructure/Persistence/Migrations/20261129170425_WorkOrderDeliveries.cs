using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkOrderDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_order_deliveries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    accepted = table.Column<int>(type: "integer", nullable: false),
                    rework = table.Column<int>(type: "integer", nullable: false),
                    rejected = table.Column<int>(type: "integer", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_order_deliveries", x => x.id);
                    table.CheckConstraint("ck_work_order_deliveries_counts_not_negative", "accepted >= 0 AND rework >= 0 AND rejected >= 0");
                    table.CheckConstraint("ck_work_order_deliveries_counts_some", "accepted + rework + rejected > 0");
                    table.CheckConstraint("ck_work_order_deliveries_number_positive", "number > 0");
                    table.CheckConstraint("ck_work_order_deliveries_reason_on_reversal", "(reverses_id IS NULL) = (reason IS NULL)");
                    table.ForeignKey(
                        name: "fk_work_order_deliveries_work_order_deliveries_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "work_order_deliveries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_work_order_deliveries_work_orders_work_order_id",
                        column: x => x.work_order_id,
                        principalTable: "work_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_order_deliveries_reverses_id",
                table: "work_order_deliveries",
                column: "reverses_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_order_deliveries_work_order_id_number",
                table: "work_order_deliveries",
                columns: new[] { "work_order_id", "number" });

            // A delivery is never changed or deleted (ADR 0035): the checks are what a contractor
            // is paid for, so a wrong one is taken back by a reversal, as money is (ARCHITECTURE.md
            // 7.2). A reversal takes back one check of its own work order that is not taken back
            // yet, with that check's counts. The revision keeps two saves through the API apart;
            // this keeps a bug or a hand-written query from paying a check twice or taking it back
            // twice. A unique index could make the loser of two saves at the same moment fail with
            // a server error, because nothing makes EF raise the revision before it writes these rows.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_work_order_delivery() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed work_order_deliveries%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'work_order_deliveries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM work_order_deliveries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.work_order_id <> NEW.work_order_id
                           OR reversed.reverses_id IS NOT NULL
                           OR (reversed.accepted, reversed.rework, reversed.rejected)
                              IS DISTINCT FROM (NEW.accepted, NEW.rework, NEW.rejected)
                           OR EXISTS (SELECT 1 FROM work_order_deliveries WHERE reverses_id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a reversal takes back one check of its work order, once, with its counts';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER work_order_deliveries_append_only
                    BEFORE INSERT OR UPDATE OR DELETE ON work_order_deliveries
                    FOR EACH ROW EXECUTE FUNCTION guard_work_order_delivery();

                CREATE TRIGGER work_order_deliveries_no_truncate
                    BEFORE TRUNCATE ON work_order_deliveries
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_work_order_delivery();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER work_order_deliveries_no_truncate ON work_order_deliveries;
                DROP TRIGGER work_order_deliveries_append_only ON work_order_deliveries;
                DROP FUNCTION guard_work_order_delivery();
                """);

            migrationBuilder.DropTable(
                name: "work_order_deliveries");
        }
    }
}
