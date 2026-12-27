using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoneyAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "money_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "fa-x-icu"),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    opened_on = table.Column<DateOnly>(type: "date", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_money_accounts", x => x.id);
                    table.CheckConstraint("ck_money_accounts_kind", "kind IN ('Bank', 'Cash')");
                });

            migrationBuilder.CreateTable(
                name: "money_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    occurred_on = table.Column<DateOnly>(type: "date", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    transfer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    other_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_money_movements", x => x.id);
                    table.CheckConstraint("ck_money_movements_amount", "amount <> 0 AND abs(amount) <= 999999999999999");
                    table.CheckConstraint("ck_money_movements_currency", "currency = 'IRR'");
                    table.CheckConstraint("ck_money_movements_kind", "kind IN ('Opening', 'In', 'Out', 'Transfer')");
                    table.CheckConstraint("ck_money_movements_not_self", "reverses_id IS NULL OR reverses_id <> id");
                    table.CheckConstraint("ck_money_movements_number", "number > 0");
                    table.CheckConstraint("ck_money_movements_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind IN ('In', 'Out'))");
                    table.CheckConstraint("ck_money_movements_reason_not_blank", "reason ~ '[^[:space:]]'");
                    table.CheckConstraint("ck_money_movements_sign", "kind = 'Transfer' OR ((kind IN ('Opening', 'In')) = (amount > 0)) = (reverses_id IS NULL)");
                    table.CheckConstraint("ck_money_movements_transfer", "(kind = 'Transfer') = (transfer_id IS NOT NULL) AND (kind = 'Transfer') = (other_account_id IS NOT NULL)");
                    table.CheckConstraint("ck_money_movements_two_accounts", "other_account_id IS NULL OR other_account_id <> account_id");
                    table.ForeignKey(
                        name: "fk_money_movements_money_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "money_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_money_movements_money_accounts_other_account_id",
                        column: x => x.other_account_id,
                        principalTable: "money_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_money_movements_money_movements_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "money_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_money_accounts_name",
                table: "money_accounts",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_account_id_number",
                table: "money_movements",
                columns: new[] { "account_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_other_account_id",
                table: "money_movements",
                column: "other_account_id",
                filter: "other_account_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_reverses_id",
                table: "money_movements",
                column: "reverses_id",
                unique: true,
                filter: "reverses_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_transfer_id_account_id",
                table: "money_movements",
                columns: new[] { "transfer_id", "account_id" },
                unique: true,
                filter: "transfer_id IS NOT NULL");

            // Append-only (ADR 0093): a row is never changed or deleted, takes the next number of its account, and is of the
            // day the account was added or after it. An opening balance is of that day and stands alone. A row that takes
            // another back undoes it: the same account, kind and day, the amount negated, of a row that takes none back
            // itself. That a row is taken back once is the unique index's.
            // The accounts are locked first, both of a transfer's and always in one order, so two saves in one account wait
            // for each other, and two transfers the opposite ways never wait for each other for ever.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_money_movement() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    first_day date;
                    taken_back money_movements%ROWTYPE;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'money_movements are never changed or deleted: % is not allowed', TG_OP;
                    END IF;

                    PERFORM 1 FROM money_accounts
                      WHERE id IN (NEW.account_id, NEW.other_account_id)
                      ORDER BY id
                        FOR NO KEY UPDATE;

                    IF NEW.number <> COALESCE(
                           (SELECT max(number) FROM money_movements WHERE account_id = NEW.account_id), 0) + 1 THEN
                        RAISE EXCEPTION 'money_movements: a row takes the next number of its account';
                    END IF;

                    SELECT opened_on INTO first_day FROM money_accounts WHERE id = NEW.account_id;
                    IF NEW.occurred_on < first_day THEN
                        RAISE EXCEPTION 'money_movements: a row is not of a day before its account was added';
                    END IF;

                    IF NEW.kind = 'Opening' AND NEW.reverses_id IS NULL THEN
                        IF NEW.occurred_on <> first_day THEN
                            RAISE EXCEPTION 'money_movements: an opening balance is of the day its account was added';
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM money_movements m
                             WHERE m.account_id = NEW.account_id
                               AND m.kind = 'Opening'
                               AND m.reverses_id IS NULL
                               AND NOT EXISTS (SELECT 1 FROM money_movements r WHERE r.reverses_id = m.id)) THEN
                            RAISE EXCEPTION 'money_movements: an account has one opening balance at a time';
                        END IF;
                    END IF;

                    IF NEW.reverses_id IS NOT NULL THEN
                        SELECT * INTO taken_back FROM money_movements WHERE id = NEW.reverses_id;
                        IF NOT FOUND
                           OR taken_back.account_id <> NEW.account_id
                           OR taken_back.kind <> NEW.kind
                           OR taken_back.amount <> -NEW.amount
                           OR taken_back.occurred_on <> NEW.occurred_on
                           OR taken_back.other_account_id IS DISTINCT FROM NEW.other_account_id
                           OR taken_back.reverses_id IS NOT NULL
                           OR NEW.recorded_at < taken_back.recorded_at THEN
                            RAISE EXCEPTION 'money_movements: a row that takes another back undoes it, in the same account, and takes back none that does so itself';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER money_movements_append_only
                    BEFORE INSERT OR UPDATE OR DELETE ON money_movements
                    FOR EACH ROW EXECUTE FUNCTION guard_money_movement();

                CREATE TRIGGER money_movements_no_truncate
                    BEFORE TRUNCATE ON money_movements
                    FOR EACH STATEMENT EXECUTE FUNCTION guard_money_movement();
                """);

            // A transfer has its other side, in the other account, of the same amount and day, and is taken back on both
            // sides or on neither. Asked as the save ends, because the first of the two is written before the second.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_money_transfer() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM money_movements o
                         WHERE o.transfer_id = NEW.transfer_id
                           AND o.account_id = NEW.other_account_id
                           AND o.other_account_id = NEW.account_id
                           AND o.amount = -NEW.amount
                           AND o.occurred_on = NEW.occurred_on
                           AND (SELECT t.transfer_id FROM money_movements t WHERE t.id = o.reverses_id)
                               IS NOT DISTINCT FROM (SELECT t.transfer_id FROM money_movements t WHERE t.id = NEW.reverses_id)) THEN
                        RAISE EXCEPTION 'money_movements: a transfer is written, and taken back, in both its accounts';
                    END IF;

                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER money_movements_transfer_has_two_sides
                    AFTER INSERT ON money_movements
                    DEFERRABLE INITIALLY DEFERRED
                    FOR EACH ROW WHEN (NEW.transfer_id IS NOT NULL) EXECUTE FUNCTION guard_money_transfer();
                """);

            // The first day is what the rows are held to, so it never changes: moved later, the opening balance would be of a
            // day before it and could not be taken back.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_money_account_first_day() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'money_accounts: the day an account was added never changes';
                END;
                $$;

                CREATE TRIGGER money_accounts_first_day_kept
                    BEFORE UPDATE ON money_accounts
                    FOR EACH ROW WHEN (OLD.opened_on IS DISTINCT FROM NEW.opened_on) EXECUTE FUNCTION guard_money_account_first_day();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Money written down must never be dropped in silence by rolling back.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM money_movements) THEN
                        RAISE EXCEPTION 'MoneyAccounts cannot be rolled back: money_movements holds rows';
                    END IF;
                END;
                $$;

                DROP TRIGGER money_accounts_first_day_kept ON money_accounts;
                DROP FUNCTION guard_money_account_first_day();
                DROP TRIGGER money_movements_transfer_has_two_sides ON money_movements;
                DROP FUNCTION guard_money_transfer();
                DROP TRIGGER money_movements_no_truncate ON money_movements;
                DROP TRIGGER money_movements_append_only ON money_movements;
                DROP FUNCTION guard_money_movement();
                """);

            migrationBuilder.DropTable(
                name: "money_movements");

            migrationBuilder.DropTable(
                name: "money_accounts");
        }
    }
}
