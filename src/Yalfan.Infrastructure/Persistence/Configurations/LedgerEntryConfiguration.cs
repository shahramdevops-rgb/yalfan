using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Parties;
using Yalfan.Domain.Production;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// Contractors' accounts (ADR 0037). The table's trigger refuses an UPDATE, a DELETE and a
/// TRUNCATE, and a reversal that does not take back an entry of the same contractor and kind
/// with its amount negated; a unique index lets an entry be taken back once, even by two saves
/// at the same moment. These rows are money: a mistake is fixed by a reversal, never by an edit.
/// <para>
/// A work entry is a pay line (ADR 0038): it names the delivery row it pays, one entry per row
/// (a unique index), and the trigger refuses one that is not that row's good pieces × its work
/// order's rate, for its contractor, at its moment, or a reversal that does not take back the pay
/// line of the check its row takes back.
/// </para>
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

            // A work entry pays a delivery row, and only a work entry names one: every Rial earned
            // leads to a checked delivery, and nothing is typed as work (ADR 0038).
            table.HasCheckConstraint("ck_ledger_entries_work_names_delivery", "(kind = 'Work') = (work_order_delivery_id IS NOT NULL)");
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

        // Restrict: a delivery row is never deleted, and never from under the money it earned.
        // Unique: a check is paid once and its reversal takes it back once, even through a bug.
        // Two saves at the same moment never meet on it, because each writes rows of its own; and
        // the row is this entry's principal, so EF writes the row first, as the trigger reads it.
        builder.HasOne<WorkOrderDelivery>().WithMany().HasForeignKey(entry => entry.WorkOrderDeliveryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => entry.WorkOrderDeliveryId).IsUnique().HasFilter("work_order_delivery_id IS NOT NULL");

        builder.Ignore(entry => entry.IsReversal);
    }
}
