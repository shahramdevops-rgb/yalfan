using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExpenseReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "reminded_since",
                table: "expense_categories",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reminder_day",
                table: "expense_categories",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_expense_categories_reminder",
                table: "expense_categories",
                sql: "CASE WHEN reminder_day IS NULL THEN reminded_since IS NULL ELSE kind = 'Expense' AND reminder_day BETWEEN 1 AND 31 AND reminded_since IS NOT NULL END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_expense_categories_reminder",
                table: "expense_categories");

            migrationBuilder.DropColumn(
                name: "reminded_since",
                table: "expense_categories");

            migrationBuilder.DropColumn(
                name: "reminder_day",
                table: "expense_categories");
        }
    }
}
