using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// What came into each of the workshop's own accounts and went out of it (task 7.1, ADR 0093). The table's trigger refuses
/// an UPDATE, a DELETE and a TRUNCATE, a row out of turn or of a day before its account was added, a second opening balance
/// while one stands, and one that takes back a row it does not undo; another refuses money that went out without its expense
/// category; others, asked as the save ends, refuse one side of a transfer without the other, and a contractor's payment here
/// without its entry in the contractor's account.
/// </summary>
internal sealed class MoneyMovementConfiguration : IEntityTypeConfiguration<MoneyMovement>
{
    public void Configure(EntityTypeBuilder<MoneyMovement> builder)
    {
        // The Domain's rules on one row, repeated where a bug or a hand-written query cannot pass them.
        builder.ToTable("money_movements", table =>
        {
            table.HasCheckConstraint("ck_money_movements_kind", "kind IN ('Opening', 'In', 'Out', 'Transfer', 'Payment')");
            table.HasCheckConstraint("ck_money_movements_amount", "amount <> 0 AND abs(amount) <= 999999999999999");

            // The kind gives the sign, and a row that takes another back carries the opposite one. A transfer has a side
            // of each.
            table.HasCheckConstraint(
                "ck_money_movements_sign", "kind = 'Transfer' OR ((kind IN ('Opening', 'In')) = (amount > 0)) = (reverses_id IS NULL)");
            table.HasCheckConstraint("ck_money_movements_currency", "currency = 'IRR'");
            table.HasCheckConstraint("ck_money_movements_number", "number > 0");

            // Always on money that came in (what it was) and on a row that takes another back (why). Money that went out says
            // it by its category, and may say more; what was typed before the categories has the words alone (the trigger
            // refuses that from now on). Nothing else has one, and it is never blank.
            table.HasCheckConstraint(
                "ck_money_movements_reason",
                "CASE WHEN reverses_id IS NOT NULL OR kind = 'In' THEN reason IS NOT NULL "
                + "WHEN kind = 'Out' THEN reason IS NOT NULL OR expense_category_id IS NOT NULL ELSE reason IS NULL END");
            table.HasCheckConstraint("ck_money_movements_reason_not_blank", "reason ~ '[^[:space:]]'");
            table.HasCheckConstraint("ck_money_movements_not_self", "reverses_id IS NULL OR reverses_id <> id");

            // A side of a transfer names the transfer and the other account, and nothing else does.
            table.HasCheckConstraint(
                "ck_money_movements_transfer",
                "(kind = 'Transfer') = (transfer_id IS NOT NULL) AND (kind = 'Transfer') = (other_account_id IS NOT NULL)");
            table.HasCheckConstraint("ck_money_movements_two_accounts", "other_account_id IS NULL OR other_account_id <> account_id");

            // A payment names the money sent to the contractor's IBAN; the row that takes it back sends none (ADR 0039).
            table.HasCheckConstraint(
                "ck_money_movements_payment", "(kind = 'Payment' AND reverses_id IS NULL) = (bank_transfer_id IS NOT NULL)");
            table.HasCheckConstraint("ck_money_movements_expense_category", "kind = 'Out' OR expense_category_id IS NULL");
        });
        builder.HasKey(movement => movement.Id);
        builder.Property(movement => movement.Id).ValueGeneratedNever();

        // Restrict: an account is only switched off (ADR 0022), never deleted from under its rows.
        builder.HasOne<MoneyAccount>().WithMany().HasForeignKey(movement => movement.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MoneyAccount>().WithMany().HasForeignKey(movement => movement.OtherAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(movement => movement.OtherAccountId).HasFilter("other_account_id IS NOT NULL");

        // Unique per account: of two saves from pages that saw the same revision, one takes the number (ADR 0039). An
        // account is read by it too.
        builder.HasIndex(movement => new { movement.AccountId, movement.Number }).IsUnique();

        builder.Property(movement => movement.Kind).HasConversion<string>().HasMaxLength(10);

        // The amount (ADR 0002, point 8): a signed bigint of Rial and its currency code.
        builder.ComplexProperty(movement => movement.Amount, money => MoneyMapping.Map(money, "amount", "currency"));

        builder.Property(movement => movement.Reason).HasMaxLength(MoneyMovement.ReasonMaxLength);

        // One side of a transfer in each account.
        builder.HasIndex(movement => new { movement.TransferId, movement.AccountId }).IsUnique().HasFilter("transfer_id IS NOT NULL");

        // Restrict, and unique: a transfer leaves one account, once.
        builder.HasOne<BankTransfer>().WithMany().HasForeignKey(movement => movement.BankTransferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(movement => movement.BankTransferId).IsUnique().HasFilter("bank_transfer_id IS NOT NULL");

        // Restrict: a category is only switched off (ADR 0022), never deleted from under its rows.
        builder.HasOne<ExpenseCategory>().WithMany().HasForeignKey(movement => movement.ExpenseCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(movement => movement.ExpenseCategoryId).HasFilter("expense_category_id IS NOT NULL");

        // Restrict, and unique: a row is taken back once, even by two saves at the same moment.
        builder.HasOne<MoneyMovement>().WithMany().HasForeignKey(movement => movement.ReversesId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(movement => movement.ReversesId).IsUnique().HasFilter("reverses_id IS NOT NULL");

        builder.Ignore(movement => movement.IsReversal);
    }
}
