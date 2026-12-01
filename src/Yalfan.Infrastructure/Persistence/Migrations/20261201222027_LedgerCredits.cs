using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LedgerCredits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_kind",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_sign",
                table: "ledger_entries");

            migrationBuilder.AddColumn<Guid>(
                name: "work_order_id",
                table: "ledger_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_work_order_id",
                table: "ledger_entries",
                column: "work_order_id",
                filter: "work_order_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_credit_names_work_order",
                table: "ledger_entries",
                sql: "(kind = 'Credit' AND reverses_id IS NULL) = (work_order_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_kind",
                table: "ledger_entries",
                sql: "kind IN ('Work', 'Advance', 'Payment', 'Deduction', 'Credit')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind IN ('Deduction', 'Credit'))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_sign",
                table: "ledger_entries",
                sql: "amount <> 0 AND ((kind IN ('Work', 'Credit')) = (amount > 0)) = (reverses_id IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_ledger_entries_work_orders_work_order_id",
                table: "ledger_entries",
                column: "work_order_id",
                principalTable: "work_orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The rules of 2.4, 2.5 and 2.6 (ADR 0037, ADR 0038, ADR 0039), and a credit names a
            // work order of its contractor that is not cancelled and had a piece back (ADR 0041).
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION guard_ledger_entry() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    reversed ledger_entries%ROWTYPE;
                    paid RECORD;
                    owed bigint;
                    credited RECORD;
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

                    -- A credit names a work order of its own contractor, not cancelled, with a piece
                    -- back (ADR 0041), counted from the rows that stand: every check no reversal
                    -- takes back.
                    IF NEW.work_order_id IS NOT NULL THEN
                        SELECT w.contractor_id,
                               COALESCE((SELECT sum(d.accepted + d.rejected)
                                           FROM work_order_deliveries d
                                          WHERE d.work_order_id = w.id
                                            AND d.reverses_id IS NULL
                                            AND NOT EXISTS (SELECT 1 FROM work_order_deliveries r WHERE r.reverses_id = d.id)), 0) AS back,
                               EXISTS (SELECT 1 FROM work_order_deliveries d
                                        WHERE d.work_order_id = w.id
                                          AND d.taken_back > 0 AND d.moved_to_work_order_id IS NULL) AS cancelled
                          INTO credited
                          FROM work_orders w
                         WHERE w.id = NEW.work_order_id;

                        IF NOT FOUND
                           OR credited.contractor_id <> NEW.contractor_id
                           OR credited.cancelled
                           OR credited.back = 0 THEN
                            RAISE EXCEPTION 'ledger_entries: a credit names a work order of its contractor that is not cancelled and had a piece back';
                        END IF;
                    END IF;

                    -- An entry typed in the account takes the next number of its account's typed
                    -- entries (ADR 0039): the page's revision is the last one, so a save from a
                    -- page that did not see the last entry is refused by the code, and the unique
                    -- index refuses the second of two saves at the same moment.
                    IF NEW.typed_number IS NOT NULL
                       AND NEW.typed_number <> COALESCE(
                               (SELECT max(typed_number) FROM ledger_entries WHERE contractor_id = NEW.contractor_id), 0) + 1 THEN
                        RAISE EXCEPTION 'ledger_entries: a typed entry takes the next number of its account';
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A credit is money: rolling back must never drop it, nor the work order it names, in
            // silence. Then the guard as task 2.6 left it.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ledger_entries WHERE kind = 'Credit') THEN
                        RAISE EXCEPTION 'LedgerCredits cannot be rolled back: ledger_entries holds credits';
                    END IF;
                END;
                $$;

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

                    -- An entry typed in the account takes the next number of its account's typed
                    -- entries (ADR 0039): the page's revision is the last one, so a save from a
                    -- page that did not see the last entry is refused by the code, and the unique
                    -- index refuses the second of two saves at the same moment.
                    IF NEW.typed_number IS NOT NULL
                       AND NEW.typed_number <> COALESCE(
                               (SELECT max(typed_number) FROM ledger_entries WHERE contractor_id = NEW.contractor_id), 0) + 1 THEN
                        RAISE EXCEPTION 'ledger_entries: a typed entry takes the next number of its account';
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_ledger_entries_work_orders_work_order_id",
                table: "ledger_entries");

            migrationBuilder.DropIndex(
                name: "ix_ledger_entries_work_order_id",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_credit_names_work_order",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_kind",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_sign",
                table: "ledger_entries");

            migrationBuilder.DropColumn(
                name: "work_order_id",
                table: "ledger_entries");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_kind",
                table: "ledger_entries",
                sql: "kind IN ('Work', 'Advance', 'Payment', 'Deduction')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind = 'Deduction')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_sign",
                table: "ledger_entries",
                sql: "amount <> 0 AND ((kind = 'Work') = (amount > 0)) = (reverses_id IS NULL)");
        }
    }
}
