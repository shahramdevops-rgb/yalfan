using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PayLines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "work_order_delivery_id",
                table: "ledger_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_work_order_delivery_id",
                table: "ledger_entries",
                column: "work_order_delivery_id",
                unique: true,
                filter: "work_order_delivery_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_work_names_delivery",
                table: "ledger_entries",
                sql: "(kind = 'Work') = (work_order_delivery_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_ledger_entries_work_order_delivery_work_order_delivery_id",
                table: "ledger_entries",
                column: "work_order_delivery_id",
                principalTable: "work_order_deliveries",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Pay lines (ADR 0038): the rules of 2.4 (ADR 0037), and a work entry is its delivery
            // row's good pieces × its work order's copied rate, for that work order's contractor,
            // at the row's moment; the reversal of a check's pay line names the row that takes the
            // check back, takes back exactly that check's pay line, and gives the correction's own
            // reason. So a pay line computed wrong by a bug or written by hand is refused where
            // the code cannot reach.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_ledger_entry() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed ledger_entries%ROWTYPE;
                    paid RECORD;
                    owed bigint;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'ledger_entries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM ledger_entries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.contractor_id <> NEW.contractor_id
                           OR reversed.kind <> NEW.kind
                           OR reversed.reverses_id IS NOT NULL
                           OR reversed.currency <> NEW.currency
                           OR reversed.amount <> -NEW.amount
                           OR NEW.recorded_at < reversed.recorded_at THEN
                            RAISE EXCEPTION 'ledger_entries: a reversal takes back an entry of the same contractor and kind that is not a reversal, with its amount negated, not before it';
                        END IF;
                    END IF;

                    IF NEW.work_order_delivery_id IS NOT NULL THEN
                        SELECT d.accepted, d.taken_back, d.reverses_id, d.recorded_at, d.reason,
                               w.contractor_id, w.rate, w.rate_currency
                          INTO paid
                          FROM work_order_deliveries d
                          JOIN work_orders w ON w.id = d.work_order_id
                         WHERE d.id = NEW.work_order_delivery_id;

                        -- What the row is worth: a check credits it, its reversal takes it back.
                        -- Worked out before the IF, whose condition PL/pgSQL ends at its first THEN.
                        owed := paid.accepted * paid.rate;
                        IF paid.reverses_id IS NOT NULL THEN
                            owed := -owed;
                        END IF;

                        IF NOT FOUND
                           OR paid.taken_back <> 0
                           OR paid.contractor_id <> NEW.contractor_id
                           OR paid.rate_currency <> NEW.currency
                           OR NEW.amount <> owed
                           OR NEW.recorded_at <> paid.recorded_at
                           OR NEW.reason IS DISTINCT FROM paid.reason
                           OR (paid.reverses_id IS NULL) <> (NEW.reverses_id IS NULL)
                           OR (NEW.reverses_id IS NOT NULL AND NOT EXISTS (
                                  SELECT 1 FROM ledger_entries
                                   WHERE id = NEW.reverses_id AND work_order_delivery_id = paid.reverses_id)) THEN
                            RAISE EXCEPTION 'ledger_entries: a pay line is its delivery''s good pieces times its work order''s rate, for its contractor, at its moment; a reversal takes back the pay line of the check its row takes back, with its reason';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            // The checks saved before pay lines existed get theirs, at their own moment, so every
            // check of good pieces has its entry and a correction always finds one to take back.
            // Nothing is live yet (Phase 3 is the first release); this is the developer's test
            // data. Written here, not by EF, so the audit has no row for these entries (ADR 0038).
            migrationBuilder.Sql("""
                INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, work_order_delivery_id)
                SELECT gen_random_uuid(), w.contractor_id, 'Work', d.accepted * w.rate, w.rate_currency, d.recorded_at, d.id
                  FROM work_order_deliveries d
                  JOIN work_orders w ON w.id = d.work_order_id
                 WHERE d.reverses_id IS NULL AND d.taken_back = 0 AND d.accepted > 0;

                INSERT INTO ledger_entries (id, contractor_id, kind, amount, currency, recorded_at, reverses_id, reason, work_order_delivery_id)
                SELECT gen_random_uuid(), w.contractor_id, 'Work', -(d.accepted * w.rate), w.rate_currency, d.recorded_at, e.id, d.reason, d.id
                  FROM work_order_deliveries d
                  JOIN work_orders w ON w.id = d.work_order_id
                  JOIN ledger_entries e ON e.work_order_delivery_id = d.reverses_id
                 WHERE d.reverses_id IS NOT NULL AND d.accepted > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Pay lines are money: rolling back must never drop them, nor their link, in silence.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ledger_entries WHERE work_order_delivery_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'PayLines cannot be rolled back: ledger_entries holds pay lines';
                    END IF;
                END;
                $$;

                CREATE OR REPLACE FUNCTION guard_ledger_entry() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed ledger_entries%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'ledger_entries are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO reversed FROM ledger_entries WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR reversed.contractor_id <> NEW.contractor_id
                           OR reversed.kind <> NEW.kind
                           OR reversed.reverses_id IS NOT NULL
                           OR reversed.currency <> NEW.currency
                           OR reversed.amount <> -NEW.amount
                           OR NEW.recorded_at < reversed.recorded_at THEN
                            RAISE EXCEPTION 'ledger_entries: a reversal takes back an entry of the same contractor and kind that is not a reversal, with its amount negated, not before it';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_ledger_entries_work_order_delivery_work_order_delivery_id",
                table: "ledger_entries");

            migrationBuilder.DropIndex(
                name: "ix_ledger_entries_work_order_delivery_id",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_work_names_delivery",
                table: "ledger_entries");

            migrationBuilder.DropColumn(
                name: "work_order_delivery_id",
                table: "ledger_entries");
        }
    }
}
