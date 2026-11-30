using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BankTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No route wrote an advance, a payment or a deduction before this task (ADR 0037), so
            // there is none to number or to give a transfer; one written by hand stops the
            // migration here with its reason, rather than at a constraint below.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ledger_entries WHERE kind <> 'Work') THEN
                        RAISE EXCEPTION 'BankTransfers: ledger_entries holds entries typed before task 2.6, which no route wrote; they have no number and no transfer';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries");

            migrationBuilder.AddColumn<Guid>(
                name: "bank_transfer_id",
                table: "ledger_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "typed_number",
                table: "ledger_entries",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "bank_transfers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    iban = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    bank_reference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    paid_on = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_transfers", x => x.id);
                    table.CheckConstraint("ck_bank_transfers_reference_not_blank", "bank_reference ~ '[^[:space:]]'");
                });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_bank_transfer_id",
                table: "ledger_entries",
                column: "bank_transfer_id",
                unique: true,
                filter: "bank_transfer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_contractor_id_typed_number",
                table: "ledger_entries",
                columns: new[] { "contractor_id", "typed_number" },
                unique: true,
                filter: "typed_number IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind = 'Deduction')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_transfer",
                table: "ledger_entries",
                sql: "(kind IN ('Advance', 'Payment') AND reverses_id IS NULL) = (bank_transfer_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_typed_amount",
                table: "ledger_entries",
                sql: "abs(amount) <= 999999999999999 OR kind = 'Work'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_typed_number",
                table: "ledger_entries",
                sql: "(kind = 'Work') = (typed_number IS NULL) AND typed_number > 0");

            migrationBuilder.AddForeignKey(
                name: "fk_ledger_entries_bank_transfers_bank_transfer_id",
                table: "ledger_entries",
                column: "bank_transfer_id",
                principalTable: "bank_transfers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The rules of 2.4 and 2.5 (ADR 0037, ADR 0038), and an entry typed in the account
            // takes the next number of its account (ADR 0039).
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

            // A transfer is what was recorded (ADR 0039): never changed or deleted; a mistake is
            // taken back by reversing its entry.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_bank_transfer() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'bank_transfers are never changed or deleted: % is not allowed', TG_OP;
                END;
                $$;

                CREATE TRIGGER bank_transfers_append_only
                    BEFORE UPDATE OR DELETE ON bank_transfers
                    FOR EACH ROW EXECUTE FUNCTION guard_bank_transfer();

                CREATE TRIGGER bank_transfers_no_truncate
                    BEFORE TRUNCATE ON bank_transfers
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_bank_transfer();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Transfers and typed entries are money: rolling back must never drop them, nor their
            // numbers, in silence.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ledger_entries WHERE kind <> 'Work') OR EXISTS (SELECT 1 FROM bank_transfers) THEN
                        RAISE EXCEPTION 'BankTransfers cannot be rolled back: ledger_entries holds typed entries or bank_transfers holds transfers';
                    END IF;
                END;
                $$;

                DROP TRIGGER bank_transfers_no_truncate ON bank_transfers;
                DROP TRIGGER bank_transfers_append_only ON bank_transfers;
                DROP FUNCTION guard_bank_transfer();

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

            migrationBuilder.DropForeignKey(
                name: "fk_ledger_entries_bank_transfers_bank_transfer_id",
                table: "ledger_entries");

            migrationBuilder.DropTable(
                name: "bank_transfers");

            migrationBuilder.DropIndex(
                name: "ix_ledger_entries_bank_transfer_id",
                table: "ledger_entries");

            migrationBuilder.DropIndex(
                name: "ix_ledger_entries_contractor_id_typed_number",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_transfer",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_typed_amount",
                table: "ledger_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ledger_entries_typed_number",
                table: "ledger_entries");

            migrationBuilder.DropColumn(
                name: "bank_transfer_id",
                table: "ledger_entries");

            migrationBuilder.DropColumn(
                name: "typed_number",
                table: "ledger_entries");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ledger_entries_reason",
                table: "ledger_entries",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL)");
        }
    }
}
