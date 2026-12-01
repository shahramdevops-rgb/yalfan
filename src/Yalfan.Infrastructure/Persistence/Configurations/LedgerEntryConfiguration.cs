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
/// <para>
/// An entry typed in the account (ADR 0039) takes the next number of the account's typed entries,
/// which the trigger checks and a unique index keeps for two saves at the same moment; an advance
/// or a payment names the bank transfer it records, one entry per transfer.
/// </para>
/// <para>
/// A credit (ADR 0041) names the work order it makes right, which the trigger checks is of its
/// contractor, not cancelled, and had a piece back.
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
            table.HasCheckConstraint("ck_ledger_entries_kind", "kind IN ('Work', 'Advance', 'Payment', 'Deduction', 'Credit')");

            // The kind gives the sign: work and a credit add to what he is owed, the rest takes
            // from it; a reversal carries the opposite sign. No entry of nothing.
            table.HasCheckConstraint(
                "ck_ledger_entries_sign", "amount <> 0 AND ((kind IN ('Work', 'Credit')) = (amount > 0)) = (reverses_id IS NULL)");

            // A contractor's account is in Rial (ADR 0002); another party with another currency
            // changes this with its phase.
            table.HasCheckConstraint("ck_ledger_entries_currency", "currency = 'IRR'");

            // A reason exactly on a reversal (why taken back), a deduction or a credit (what for),
            // not blank, and a reversal never takes back itself.
            table.HasCheckConstraint(
                "ck_ledger_entries_reason", "(reason IS NOT NULL) = (reverses_id IS NOT NULL OR kind IN ('Deduction', 'Credit'))");
            table.HasCheckConstraint("ck_ledger_entries_reason_not_blank", "reason ~ '[^[:space:]]'");
            table.HasCheckConstraint("ck_ledger_entries_not_self", "reverses_id IS NULL OR reverses_id <> id");

            // A work entry pays a delivery row, and only a work entry names one: every Rial earned
            // leads to a checked delivery, and nothing is typed as work (ADR 0038).
            table.HasCheckConstraint("ck_ledger_entries_work_names_delivery", "(kind = 'Work') = (work_order_delivery_id IS NOT NULL)");

            // Every entry that is not work is typed in the account and numbered 1, 2, 3… in it, its
            // reversals included; work is not, so a check never moves the account's revision (ADR 0039).
            table.HasCheckConstraint("ck_ledger_entries_typed_number", "(kind = 'Work') = (typed_number IS NULL) AND typed_number > 0");

            // A typed amount has at most 15 digits (ADR 0024, ADR 0039), so no typed entry brings an
            // account's sum near the end of a bigint; work is pieces × a copied rate, bounded by 2.9.
            table.HasCheckConstraint("ck_ledger_entries_typed_amount", "abs(amount) <= 999999999999999 OR kind = 'Work'");

            // Every advance and payment records the money sent to his IBAN; its reversal sends none.
            table.HasCheckConstraint(
                "ck_ledger_entries_transfer",
                "(kind IN ('Advance', 'Payment') AND reverses_id IS NULL) = (bank_transfer_id IS NOT NULL)");

            // Every credit names the work order it makes right; its reversal names none, and no
            // other entry names one (ADR 0041).
            table.HasCheckConstraint(
                "ck_ledger_entries_credit_names_work_order", "(kind = 'Credit' AND reverses_id IS NULL) = (work_order_id IS NOT NULL)");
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

        // Unique per account: of two saves from pages that saw the same revision, one takes the
        // number and the other is refused, even at the same moment (ADR 0039).
        builder.HasIndex(entry => new { entry.ContractorId, entry.TypedNumber }).IsUnique().HasFilter("typed_number IS NOT NULL");

        // Restrict: a transfer is never deleted, and never from under its entry. Unique: a
        // transfer is one advance or one payment. The transfer is this entry's principal, so EF
        // writes it first.
        builder.HasOne<BankTransfer>().WithMany().HasForeignKey(entry => entry.BankTransferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => entry.BankTransferId).IsUnique().HasFilter("bank_transfer_id IS NOT NULL");

        // Restrict: a work order is never deleted, and never from under a credit that makes it
        // right. Not unique: a credit taken back is made again, and one work order may have two
        // mistakes. Filtered, as only credits name one.
        builder.HasOne<WorkOrder>().WithMany().HasForeignKey(entry => entry.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entry => entry.WorkOrderId).HasFilter("work_order_id IS NOT NULL");

        builder.Ignore(entry => entry.IsReversal);
    }
}
