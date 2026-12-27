using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The workshop's own bank accounts and its cash (task 7.1, ADR 0093). No column says what is in one: its rows do. The
/// table's trigger refuses another first day, which the rows are held to.
/// </summary>
internal sealed class MoneyAccountConfiguration : IEntityTypeConfiguration<MoneyAccount>
{
    public void Configure(EntityTypeBuilder<MoneyAccount> builder)
    {
        builder.ToTable("money_accounts", table => table.HasCheckConstraint("ck_money_accounts_kind", "kind IN ('Bank', 'Cash')"));
        builder.HasKey(account => account.Id);
        builder.Property(account => account.Id).ValueGeneratedNever();

        // Persian alphabetical order, as for the people (ADR 0019).
        builder.Property(account => account.Name)
            .HasMaxLength(MoneyAccount.NameMaxLength)
            .UseCollation(PersianCollation.Name)
            .IsRequired();

        // Unique names, also in the database: the handler's check cannot see a duplicate saved at the same moment.
        builder.HasIndex(account => account.Name).IsUnique();

        builder.Property(account => account.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(account => account.OpenedOn);
    }
}
