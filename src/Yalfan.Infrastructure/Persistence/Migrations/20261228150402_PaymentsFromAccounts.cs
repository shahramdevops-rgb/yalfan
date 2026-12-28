using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentsFromAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_kind",
                table: "money_movements");

            migrationBuilder.AddColumn<Guid>(
                name: "bank_transfer_id",
                table: "money_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "money_account_id",
                table: "bank_transfers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_bank_transfer_id",
                table: "money_movements",
                column: "bank_transfer_id",
                unique: true,
                filter: "bank_transfer_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_kind",
                table: "money_movements",
                sql: "kind IN ('Opening', 'In', 'Out', 'Transfer', 'Payment')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_payment",
                table: "money_movements",
                sql: "(kind = 'Payment' AND reverses_id IS NULL) = (bank_transfer_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_bank_transfers_money_account_id",
                table: "bank_transfers",
                column: "money_account_id");

            migrationBuilder.AddForeignKey(
                name: "fk_bank_transfers_money_accounts_money_account_id",
                table: "bank_transfers",
                column: "money_account_id",
                principalTable: "money_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_money_movements_bank_transfers_bank_transfer_id",
                table: "money_movements",
                column: "bank_transfer_id",
                principalTable: "bank_transfers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // A contractor's payment is in his account and in the workshop's, or in neither, written and taken back (ADR
            // 0093, task 7.1c). Asked as the save ends, because the rows of the two are written one after the other. The
            // transfers recorded before this keep no account and no row: which one they left was never written down, and a
            // trigger, unlike a constraint, asks only what is written from now on.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_bank_transfer_account() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW.money_account_id IS NULL THEN
                        RAISE EXCEPTION 'bank_transfers: a transfer says which of the workshop''s accounts it left';
                    END IF;

                    -- One sent before the account was added is in its opening balance already.
                    IF NEW.paid_on >= (SELECT opened_on FROM money_accounts WHERE id = NEW.money_account_id)
                       AND NOT EXISTS (SELECT 1 FROM money_movements WHERE bank_transfer_id = NEW.id) THEN
                        RAISE EXCEPTION 'bank_transfers: a transfer is a row of the account it left';
                    END IF;

                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER bank_transfers_leave_an_account
                    AFTER INSERT ON bank_transfers
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW EXECUTE FUNCTION guard_bank_transfer_account();

                CREATE FUNCTION guard_money_payment() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW.reverses_id IS NULL AND NOT EXISTS (
                        SELECT 1
                          FROM bank_transfers t
                          JOIN ledger_entries e ON e.bank_transfer_id = t.id
                         WHERE t.id = NEW.bank_transfer_id
                           AND t.money_account_id = NEW.account_id
                           AND t.paid_on = NEW.occurred_on
                           AND e.amount = NEW.amount) THEN
                        RAISE EXCEPTION 'money_movements: a payment is an entry of a contractor''s account, of the same amount and day, out of this account';
                    END IF;

                    IF NEW.reverses_id IS NOT NULL AND NOT EXISTS (
                        SELECT 1
                          FROM money_movements p
                          JOIN ledger_entries e ON e.bank_transfer_id = p.bank_transfer_id
                          JOIN ledger_entries r ON r.reverses_id = e.id
                         WHERE p.id = NEW.reverses_id) THEN
                        RAISE EXCEPTION 'money_movements: a payment is taken back in the contractor''s account too';
                    END IF;

                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER money_movements_payment_has_its_entry
                    AFTER INSERT ON money_movements
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW WHEN (NEW.kind = 'Payment') EXECUTE FUNCTION guard_money_payment();

                CREATE FUNCTION guard_ledger_payment_taken_back() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                          FROM ledger_entries e
                          JOIN money_movements p ON p.bank_transfer_id = e.bank_transfer_id
                         WHERE e.id = NEW.reverses_id
                           AND NOT EXISTS (SELECT 1 FROM money_movements r WHERE r.reverses_id = p.id)) THEN
                        RAISE EXCEPTION 'ledger_entries: a payment is taken back in the workshop''s account too';
                    END IF;

                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER ledger_entries_payment_taken_back_in_both
                    AFTER INSERT ON ledger_entries
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW WHEN (NEW.reverses_id IS NOT NULL AND NEW.kind IN ('Advance', 'Payment'))
                    EXECUTE FUNCTION guard_ledger_payment_taken_back();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Which account a payment left must never be dropped in silence by rolling back.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM bank_transfers WHERE money_account_id IS NOT NULL)
                       OR EXISTS (SELECT 1 FROM money_movements WHERE kind = 'Payment') THEN
                        RAISE EXCEPTION 'PaymentsFromAccounts cannot be rolled back: bank_transfers says which account a payment left';
                    END IF;
                END;
                $$;

                DROP TRIGGER ledger_entries_payment_taken_back_in_both ON ledger_entries;
                DROP FUNCTION guard_ledger_payment_taken_back();
                DROP TRIGGER money_movements_payment_has_its_entry ON money_movements;
                DROP FUNCTION guard_money_payment();
                DROP TRIGGER bank_transfers_leave_an_account ON bank_transfers;
                DROP FUNCTION guard_bank_transfer_account();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_bank_transfers_money_accounts_money_account_id",
                table: "bank_transfers");

            migrationBuilder.DropForeignKey(
                name: "fk_money_movements_bank_transfers_bank_transfer_id",
                table: "money_movements");

            migrationBuilder.DropIndex(
                name: "ix_money_movements_bank_transfer_id",
                table: "money_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_kind",
                table: "money_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_payment",
                table: "money_movements");

            migrationBuilder.DropIndex(
                name: "ix_bank_transfers_money_account_id",
                table: "bank_transfers");

            migrationBuilder.DropColumn(
                name: "bank_transfer_id",
                table: "money_movements");

            migrationBuilder.DropColumn(
                name: "money_account_id",
                table: "bank_transfers");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_kind",
                table: "money_movements",
                sql: "kind IN ('Opening', 'In', 'Out', 'Transfer')");
        }
    }
}
