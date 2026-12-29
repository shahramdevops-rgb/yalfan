using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// What money that went out was for (task 7.3, ADR 0096). The list the developer chose is inserted once by the migration
/// that creates the table, not here, so a later rename is never compared against seed data (as the stages). The table's
/// trigger refuses another kind for a category.
/// </summary>
internal sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> builder)
    {
        builder.ToTable(
            "expense_categories",
            table =>
            {
                table.HasCheckConstraint("ck_expense_categories_kind", "kind IN ('Expense', 'Other', 'Personal')");

                // Reminded of from a day a month has, since a day that is known, and an expense alone (task 7.3c).
                table.HasCheckConstraint(
                    "ck_expense_categories_reminder",
                    "CASE WHEN reminder_day IS NULL THEN reminded_since IS NULL "
                    + "ELSE kind = 'Expense' AND reminder_day BETWEEN 1 AND 31 AND reminded_since IS NOT NULL END");
            });
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id).ValueGeneratedNever();
        builder.Property(category => category.Name).HasMaxLength(ExpenseCategory.NameMaxLength).IsRequired();

        // Unique names, also in the database: the handler's check cannot see a duplicate saved at the same moment.
        builder.HasIndex(category => category.Name).IsUnique();

        // One for what has no category, and one for what is no expense.
        builder.Property(category => category.Kind).HasConversion<string>().HasMaxLength(10);
        builder.HasIndex(category => category.Kind).IsUnique().HasFilter("kind <> 'Expense'");

        builder.Ignore(category => category.NeedsReason);
    }
}
