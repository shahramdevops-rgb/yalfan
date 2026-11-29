using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LedgerEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ledger_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_entries", x => x.id);
                    table.CheckConstraint("ck_ledger_entries_currency", "currency = 'IRR'");
                    table.CheckConstraint("ck_ledger_entries_kind", "kind IN ('Work', 'Advance', 'Payment', 'Deduction')");
                    table.CheckConstraint("ck_ledger_entries_not_self", "reverses_id IS NULL OR reverses_id <> id");
                    table.CheckConstraint("ck_ledger_entries_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL)");
                    table.CheckConstraint("ck_ledger_entries_reason_not_blank", "reason ~ '[^[:space:]]'");
                    table.CheckConstraint("ck_ledger_entries_sign", "amount <> 0 AND ((kind = 'Work') = (amount > 0)) = (reverses_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_ledger_entries_contractors_contractor_id",
                        column: x => x.contractor_id,
                        principalTable: "contractors",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ledger_entries_ledger_entries_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "ledger_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_contractor_id_recorded_at",
                table: "ledger_entries",
                columns: new[] { "contractor_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_reverses_id",
                table: "ledger_entries",
                column: "reverses_id",
                unique: true,
                filter: "reverses_id IS NOT NULL");

            // Append-only (ADR 0037): an entry is never changed or deleted, and a reversal takes
            // back an entry of the same contractor and kind that is not itself a reversal, with
            // its amount negated, recorded no earlier than it, so the account reads in order. That
            // it is taken back once is the unique index's.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_ledger_entry() RETURNS trigger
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

                CREATE TRIGGER ledger_entries_append_only
                    BEFORE INSERT OR UPDATE OR DELETE ON ledger_entries
                    FOR EACH ROW EXECUTE FUNCTION guard_ledger_entry();

                CREATE TRIGGER ledger_entries_no_truncate
                    BEFORE TRUNCATE ON ledger_entries
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_ledger_entry();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The entries are money: rolling back must never drop them in silence.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ledger_entries) THEN
                        RAISE EXCEPTION 'LedgerEntries cannot be rolled back: ledger_entries holds entries';
                    END IF;
                END;
                $$;

                DROP TRIGGER ledger_entries_no_truncate ON ledger_entries;
                DROP TRIGGER ledger_entries_append_only ON ledger_entries;
                DROP FUNCTION guard_ledger_entry();
                """);

            migrationBuilder.DropTable(
                name: "ledger_entries");
        }
    }
}
