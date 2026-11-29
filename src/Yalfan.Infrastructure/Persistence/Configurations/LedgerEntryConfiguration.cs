using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Parties;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// Contractors' accounts (ADR 0037). The table's trigger refuses an UPDATE, a DELETE and a
/// TRUNCATE, and a reversal that does not take back an entry of the same contractor and kind
/// with its amount negated; a unique index lets an entry be taken back once, even by two saves
/// at the same moment. These rows are money: a mistake is fixed by a reversal, never by an edit.
/// </summary>
internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public const string Table = "ledger_entries";

    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        // The Domain's rules on one row, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable(Table, table =>
        {
            table.HasCheckConstraint("ck_ledger_entries_kind", "kind IN ('Work', 'Advance', 'Payment', 'Deduction')");

            // The kind gives the sign: work adds to what he is owed, the rest takes from it; a
            // reversal carries the opposite sign. No entry of nothing.
            table.HasCheckConstraint(
                "ck_ledger_entries_sign", "amount <> 0 AND ((kind = 'Work') = (amount > 0)) = (reverses_id IS NULL)");

            // A contractor's account is in Rial (ADR 0002); another party with another currency
            // changes this with its phase.
            table.HasCheckConstraint("ck_ledger_entries_currency", "currency = 'IRR'");

            // A reason exactly on a reversal, not blank, and a reversal never takes back itself.
            table.HasCheckConstraint("ck_ledger_entries_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL)");
            table.HasCheckConstraint("ck_ledger_entries_reason_not_blank", "reason ~ '[^[:space:]]'");
            table.HasCheckConstraint("ck_ledger_entries_not_self", "reverses_id IS NULL OR reverses_id <> id");
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();

        // Restrict: a contractor with entries must never disappear under them; contractors are
        // only switched off (ADR 0022). An account is read by its contractor, in order.
        builder.HasOne<Contractor>().WithMany().HasForeignKey(entry => entry.ContractorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => new { entry.ContractorId, entry.RecordedAt });

        builder.Property(entry => entry.Kind).HasConversion<string>().HasMaxLength(10);

        // The amount (ADR 0002, point 8): a signed bigint of Rial and its currency code.
        builder.ComplexProperty(entry => entry.Amount, money => MoneyMapping.Map(money, "amount", "currency"));

        builder.Property(entry => entry.RecordedAt);

        // Restrict: an entry taken back must never disappear under its reversal; none is deleted.
        // Unique, unlike a delivery's reversal (ADR 0035 point 11): a reversal typed in the
        // account itself (task 2.6) has no other record's revision to keep two saves apart, and a
        // second reversal would take the money back twice (ADR 0037).
        builder.HasOne<LedgerEntry>().WithMany().HasForeignKey(entry => entry.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => entry.ReversesId).IsUnique().HasFilter("reverses_id IS NOT NULL");

        builder.Property(entry => entry.Reason).HasMaxLength(LedgerEntry.ReasonMaxLength);

        builder.Ignore(entry => entry.IsReversal);
    }
}
