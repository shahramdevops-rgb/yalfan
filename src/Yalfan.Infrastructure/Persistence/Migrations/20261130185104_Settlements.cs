using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Settlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "settlement_numbers");

            migrationBuilder.AddColumn<Guid>(
                name: "settlement_id",
                table: "work_orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "settlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settlements", x => x.id);
                    table.CheckConstraint("ck_settlements_number_positive", "number > 0");
                    table.ForeignKey(
                        name: "fk_settlements_contractors_contractor_id",
                        column: x => x.contractor_id,
                        principalTable: "contractors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_work_orders_settlement_id",
                table: "work_orders",
                column: "settlement_id");

            migrationBuilder.CreateIndex(
                name: "ix_settlements_contractor_id",
                table: "settlements",
                column: "contractor_id");

            migrationBuilder.CreateIndex(
                name: "ix_settlements_number",
                table: "settlements",
                column: "number",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_work_orders_settlements_settlement_id",
                table: "work_orders",
                column: "settlement_id",
                principalTable: "settlements",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // A settlement is never changed, deleted or taken back (decided on the plan of 2.7,
            // ADR 0040). A plain TRUNCATE is refused first by the work orders' foreign key.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_settlement() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'settlements are never changed or deleted: % is not allowed', TG_OP;
                END;
                $$;

                CREATE TRIGGER settlements_append_only
                    BEFORE UPDATE OR DELETE ON settlements
                    FOR EACH ROW EXECUTE FUNCTION guard_settlement();

                CREATE TRIGGER settlements_no_truncate
                    BEFORE TRUNCATE ON settlements
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_settlement();
                """);

            // What a work order was issued with never changes (ADR 0003), and now its settlement is
            // set once (ADR 0040): never changed or cleared, and only into a settlement of its own
            // contractor, for a work order not cancelled, with no piece still with him (rework
            // included) and at least one piece back, counted from the rows that stand (every check
            // no reversal takes back, and every take-back). So a bug or a hand-written query cannot
            // close a work order that is not finished, nor open a settled one again.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION reject_issued_work_order_change() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    settled_for uuid;
                    back RECORD;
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

                    IF OLD.settlement_id IS NOT NULL AND NEW.settlement_id IS DISTINCT FROM OLD.settlement_id THEN
                        RAISE EXCEPTION 'work_orders: a settled work order stays in its settlement';
                    END IF;

                    IF OLD.settlement_id IS NULL AND NEW.settlement_id IS NOT NULL THEN
                        SELECT contractor_id INTO settled_for FROM settlements WHERE id = NEW.settlement_id;

                        SELECT COALESCE(sum(d.accepted), 0) AS accepted,
                               COALESCE(sum(d.rejected), 0) AS rejected,
                               COALESCE(sum(d.taken_back), 0) AS taken_back,
                               COALESCE(bool_or(d.taken_back > 0 AND d.moved_to_work_order_id IS NULL), FALSE) AS cancelled
                          INTO back
                          FROM work_order_deliveries d
                         WHERE d.work_order_id = NEW.id
                           AND d.reverses_id IS NULL
                           AND NOT EXISTS (SELECT 1 FROM work_order_deliveries r WHERE r.reverses_id = d.id);

                        IF settled_for IS DISTINCT FROM NEW.contractor_id
                           OR back.cancelled
                           OR NEW.quantity - back.accepted - back.rejected - back.taken_back <> 0
                           OR back.accepted + back.rejected = 0 THEN
                            RAISE EXCEPTION 'work_orders: a work order is settled into a settlement of its contractor, not cancelled, with nothing out and something back';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            // The guard of ADR 0035 and ADR 0036, and a settled work order takes no row at all
            // (ADR 0040): no delivery, correction, move or cancellation, so no pay line is posted or
            // taken back on it either (ADR 0038).
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_work_order_delivery() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed work_order_deliveries%ROWTYPE;
                    taken_from work_orders%ROWTYPE;
                    moved_to work_orders%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'work_order_deliveries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF EXISTS (SELECT 1 FROM work_orders WHERE id = NEW.work_order_id AND settlement_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'work_order_deliveries: a settled work order takes no more rows';
                    END IF;

                    IF EXISTS (SELECT 1 FROM work_order_deliveries
                               WHERE work_order_id = NEW.work_order_id
                                 AND taken_back > 0 AND moved_to_work_order_id IS NULL) THEN
                        RAISE EXCEPTION 'work_order_deliveries: a cancelled work order takes no more rows';
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM work_order_deliveries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.work_order_id <> NEW.work_order_id
                           OR reversed.reverses_id IS NOT NULL
                           OR reversed.taken_back <> 0
                           OR (reversed.accepted, reversed.rework, reversed.rejected)
                              IS DISTINCT FROM (NEW.accepted, NEW.rework, NEW.rejected)
                           OR EXISTS (SELECT 1 FROM work_order_deliveries WHERE reverses_id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a reversal takes back one check of its work order, once, with its counts';
                        END IF;
                    END IF;

                    IF NEW.moved_to_work_order_id IS NOT NULL THEN
                        SELECT * INTO taken_from FROM work_orders WHERE id = NEW.work_order_id;
                        SELECT * INTO moved_to FROM work_orders WHERE id = NEW.moved_to_work_order_id;
                        IF NOT FOUND
                           OR moved_to.production_order_id <> taken_from.production_order_id
                           OR moved_to.part_id <> taken_from.part_id
                           OR moved_to.contractor_id = taken_from.contractor_id
                           OR moved_to.quantity <> NEW.taken_back
                           OR EXISTS (SELECT 1 FROM work_order_deliveries
                                      WHERE moved_to_work_order_id = NEW.moved_to_work_order_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a move gives the pieces taken back to one new work order of its order and part, to another contractor';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A settlement closed its work orders for good: rolling back must never open them
            // again in silence.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM settlements) THEN
                        RAISE EXCEPTION 'Settlements cannot be rolled back: settlements holds settlements';
                    END IF;
                END;
                $$;

                DROP TRIGGER settlements_no_truncate ON settlements;
                DROP TRIGGER settlements_append_only ON settlements;
                DROP FUNCTION guard_settlement();
                """);

            // The guards as ADR 0003 and ADR 0036 left them, before settlements.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION reject_issued_work_order_change() RETURNS trigger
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
                """);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_work_order_delivery() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed work_order_deliveries%ROWTYPE;
                    taken_from work_orders%ROWTYPE;
                    moved_to work_orders%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'work_order_deliveries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF EXISTS (SELECT 1 FROM work_order_deliveries
                               WHERE work_order_id = NEW.work_order_id
                                 AND taken_back > 0 AND moved_to_work_order_id IS NULL) THEN
                        RAISE EXCEPTION 'work_order_deliveries: a cancelled work order takes no more rows';
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM work_order_deliveries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.work_order_id <> NEW.work_order_id
                           OR reversed.reverses_id IS NOT NULL
                           OR reversed.taken_back <> 0
                           OR (reversed.accepted, reversed.rework, reversed.rejected)
                              IS DISTINCT FROM (NEW.accepted, NEW.rework, NEW.rejected)
                           OR EXISTS (SELECT 1 FROM work_order_deliveries WHERE reverses_id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a reversal takes back one check of its work order, once, with its counts';
                        END IF;
                    END IF;

                    IF NEW.moved_to_work_order_id IS NOT NULL THEN
                        SELECT * INTO taken_from FROM work_orders WHERE id = NEW.work_order_id;
                        SELECT * INTO moved_to FROM work_orders WHERE id = NEW.moved_to_work_order_id;
                        IF NOT FOUND
                           OR moved_to.production_order_id <> taken_from.production_order_id
                           OR moved_to.part_id <> taken_from.part_id
                           OR moved_to.contractor_id = taken_from.contractor_id
                           OR moved_to.quantity <> NEW.taken_back
                           OR EXISTS (SELECT 1 FROM work_order_deliveries
                                      WHERE moved_to_work_order_id = NEW.moved_to_work_order_id) THEN
                            RAISE EXCEPTION 'work_order_deliveries: a move gives the pieces taken back to one new work order of its order and part, to another contractor';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_work_orders_settlements_settlement_id",
                table: "work_orders");

            migrationBuilder.DropTable(
                name: "settlements");

            migrationBuilder.DropIndex(
                name: "ix_work_orders_settlement_id",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "settlement_id",
                table: "work_orders");

            migrationBuilder.DropSequence(
                name: "settlement_numbers");
        }
    }
}
