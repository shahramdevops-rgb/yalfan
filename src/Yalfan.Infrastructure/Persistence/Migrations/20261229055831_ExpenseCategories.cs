using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpenseCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_reason",
                table: "money_movements");

            migrationBuilder.AddColumn<Guid>(
                name: "expense_category_id",
                table: "money_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "expense_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_categories", x => x.id);
                    table.CheckConstraint("ck_expense_categories_kind", "kind IN ('Expense', 'Other', 'Personal')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_money_movements_expense_category_id",
                table: "money_movements",
                column: "expense_category_id",
                filter: "expense_category_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_expense_category",
                table: "money_movements",
                sql: "kind = 'Out' OR expense_category_id IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_reason",
                table: "money_movements",
                sql: "CASE WHEN reverses_id IS NOT NULL OR kind = 'In' THEN reason IS NOT NULL WHEN kind = 'Out' THEN reason IS NOT NULL OR expense_category_id IS NOT NULL ELSE reason IS NULL END");

            migrationBuilder.CreateIndex(
                name: "ix_expense_categories_kind",
                table: "expense_categories",
                column: "kind",
                unique: true,
                filter: "kind <> 'Expense'");

            migrationBuilder.CreateIndex(
                name: "ix_expense_categories_name",
                table: "expense_categories",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_money_movements_expense_categories_expense_category_id",
                table: "money_movements",
                column: "expense_category_id",
                principalTable: "expense_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The list to begin with, as the developer took it on 1405/10/08 (ADR 0096), the owner's and the manager's to
            // change from then on. Inserted once here rather than with HasData, so the model does not fight a new name back
            // (as the stages). Written by the migration, so they have no audit entry.
            migrationBuilder.InsertData(
                table: "expense_categories",
                columns: ["id", "name", "kind", "is_active"],
                values: new object[,]
                {
                    { new Guid("01a2bf18-c000-7000-8000-000000000001"), "اجاره", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000002"), "قبض‌ها", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000003"), "خرید پارچه و وسایل", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000004"), "دستمزد کارگران", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000005"), "تعمیر چرخ", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000006"), "کرایه و حمل", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000007"), "کارمزد بانک", "Expense", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000008"), "متفرقه", "Other", true },
                    { new Guid("01a2bf18-c000-7000-8000-000000000009"), "برداشت شخصی", "Personal", true },
                });

            // Money that went out says which category it was for, and in words too when the category says nothing (ADR 0096).
            // The row that takes it back is of the same one, so a category's rows add up to what was spent on it. A trigger,
            // unlike a constraint, asks only what is written from now on: what was typed before has its words alone.
            // A category's kind says whether its money is the workshop's expense, so it never changes under its rows.
            migrationBuilder.Sql("""
                CREATE FUNCTION guard_money_out() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW.reverses_id IS NOT NULL THEN
                        IF NEW.expense_category_id IS DISTINCT FROM
                           (SELECT expense_category_id FROM money_movements WHERE id = NEW.reverses_id) THEN
                            RAISE EXCEPTION 'money_movements: a row that takes another back is of the same expense category';
                        END IF;
                    ELSIF NEW.expense_category_id IS NULL THEN
                        RAISE EXCEPTION 'money_movements: money that went out names its expense category';
                    ELSIF NEW.reason IS NULL
                          AND (SELECT kind FROM expense_categories WHERE id = NEW.expense_category_id) = 'Other' THEN
                        RAISE EXCEPTION 'money_movements: money of the category that says nothing says what it was for';
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER money_movements_out_names_its_category
                    BEFORE INSERT ON money_movements
                    FOR EACH ROW WHEN (NEW.kind = 'Out') EXECUTE FUNCTION guard_money_out();

                CREATE FUNCTION guard_expense_category_kind() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'expense_categories: a category''s kind never changes';
                END;
                $$;

                CREATE TRIGGER expense_categories_kind_kept
                    BEFORE UPDATE ON expense_categories
                    FOR EACH ROW WHEN (OLD.kind IS DISTINCT FROM NEW.kind) EXECUTE FUNCTION guard_expense_category_kind();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // What money was for must never be dropped in silence by rolling back.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM money_movements WHERE expense_category_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'ExpenseCategories cannot be rolled back: money_movements says what money was for';
                    END IF;
                END;
                $$;

                DROP TRIGGER expense_categories_kind_kept ON expense_categories;
                DROP FUNCTION guard_expense_category_kind();
                DROP TRIGGER money_movements_out_names_its_category ON money_movements;
                DROP FUNCTION guard_money_out();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_money_movements_expense_categories_expense_category_id",
                table: "money_movements");

            migrationBuilder.DropTable(
                name: "expense_categories");

            migrationBuilder.DropIndex(
                name: "ix_money_movements_expense_category_id",
                table: "money_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_expense_category",
                table: "money_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_money_movements_reason",
                table: "money_movements");

            migrationBuilder.DropColumn(
                name: "expense_category_id",
                table: "money_movements");

            migrationBuilder.AddCheckConstraint(
                name: "ck_money_movements_reason",
                table: "money_movements",
                sql: "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind IN ('In', 'Out'))");
        }
    }
}
