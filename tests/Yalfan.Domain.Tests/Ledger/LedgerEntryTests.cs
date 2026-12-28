using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>
/// A contractor's account (ADR 0037): entries signed by their kind, never changed, a mistake taken
/// back by a reversal, and the balance added up from them. The roadmap's check for 2.4: a reversed
/// entry leaves the balance as before, and both entries stay visible. A work entry is a pay line
/// that names the delivery row it pays, never typed (ADR 0038). The other kinds are typed in the
/// account and numbered there; an advance and a payment name their bank transfer (ADR 0039).
/// </summary>
public class LedgerEntryTests
{
    private static readonly Guid Contractor = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 11, 30);

    private static readonly Iban Iban = Iban.Create("IR710570029971601460641001").Value;

    private static BankTransfer Transfer() => BankTransfer.Create(
        Iban, MoneyAccount.Create("ملت", MoneyAccountKind.Bank, Today).Value, null, Today, Today).Value;

    /// <summary>A typed entry of <paramref name="kind"/>, as the account's typed entry 1 unless another is given.</summary>
    private static LedgerEntry Entry(LedgerEntryKind kind, long rial, DateTimeOffset? at = null, int number = 1) => kind == LedgerEntryKind.Deduction
        ? LedgerEntry.ForDeduction(Contractor, Money.Rial(rial), "تکه‌ی خراب", number, at ?? Now).Value
        : LedgerEntry.ForTransfer(Contractor, kind, Money.Rial(rial), Transfer(), number, at ?? Now).Value;

    private static LedgerEntry Work(long rial, Guid? delivery = null) =>
        LedgerEntry.ForWork(Contractor, delivery ?? Guid.CreateVersion7(), Money.Rial(rial), Now);

    [Fact]
    public void A_payment_keeps_what_it_was_made_with_and_names_its_transfer()
    {
        var transfer = Transfer();

        var entry = LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Payment, Money.Rial(1_200_000), transfer, 3, Now).Value;

        Assert.Equal(Contractor, entry.ContractorId);
        Assert.Equal(LedgerEntryKind.Payment, entry.Kind);
        Assert.Equal(Money.Rial(-1_200_000), entry.Amount);
        Assert.Equal(Now, entry.RecordedAt);
        Assert.Equal(transfer.Id, entry.BankTransferId);
        Assert.Equal(3, entry.TypedNumber);
        Assert.Null(entry.ReversesId);
        Assert.Null(entry.Reason);
        Assert.Null(entry.WorkOrderDeliveryId);
        Assert.False(entry.IsReversal);
    }

    [Fact]
    public void A_deduction_says_what_it_is_for_and_names_no_transfer()
    {
        var entry = LedgerEntry.ForDeduction(Contractor, Money.Rial(50_000), "  ۲ تکه‌ی خراب برگه‌ی ۱۹ ", 2, Now).Value;

        Assert.Equal(LedgerEntryKind.Deduction, entry.Kind);
        Assert.Equal(Money.Rial(-50_000), entry.Amount);
        Assert.Equal("۲ تکه‌ی خراب برگه‌ی ۱۹", entry.Reason);
        Assert.Equal(2, entry.TypedNumber);
        Assert.Null(entry.BankTransferId);
        Assert.Null(entry.ReversesId);
        Assert.False(entry.IsReversal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void A_deduction_says_why(string? reason)
    {
        Assert.Equal(LedgerErrors.ReasonRequired, LedgerEntry.ForDeduction(Contractor, Money.Rial(100), reason, 1, Now).Error);
        Assert.Equal(
            LedgerErrors.ReasonTooLong,
            LedgerEntry.ForDeduction(Contractor, Money.Rial(100), new string('ا', LedgerEntry.ReasonMaxLength + 1), 1, Now).Error);
    }

    [Fact]
    public void A_credit_adds_to_what_he_is_owed_for_the_work_order_it_names_and_says_what_for()
    {
        var workOrder = Guid.CreateVersion7();

        var entry = LedgerEntry.ForCredit(Contractor, workOrder, Money.Rial(1_800_000), " نرخ ۱۲۰٬۰۰۰ بود نه ۱۰۰٬۰۰۰ ", 4, Now).Value;

        Assert.Equal(Contractor, entry.ContractorId);
        Assert.Equal(LedgerEntryKind.Credit, entry.Kind);
        Assert.Equal(Money.Rial(1_800_000), entry.Amount);
        Assert.Equal("نرخ ۱۲۰٬۰۰۰ بود نه ۱۰۰٬۰۰۰", entry.Reason);
        Assert.Equal(workOrder, entry.WorkOrderId);
        Assert.Equal(4, entry.TypedNumber);
        Assert.Equal(Now, entry.RecordedAt);
        Assert.Null(entry.BankTransferId);
        Assert.Null(entry.WorkOrderDeliveryId);
        Assert.Null(entry.ReversesId);

        // Typed, never work: no other entry names a work order.
        Assert.Null(Entry(LedgerEntryKind.Deduction, 100).WorkOrderId);
        Assert.Null(Entry(LedgerEntryKind.Payment, 100).WorkOrderId);
        Assert.Null(Work(100).WorkOrderId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void A_credit_says_why(string? reason)
    {
        Assert.Equal(LedgerErrors.ReasonRequired, LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(100), reason, 1, Now).Error);
        Assert.Equal(
            LedgerErrors.ReasonTooLong,
            LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(100), new string('ا', LedgerEntry.ReasonMaxLength + 1), 1, Now).Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_credits_amount_is_typed_positive_and_has_at_most_fifteen_digits(long rial)
    {
        Assert.Equal(LedgerErrors.AmountNotPositive, LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(rial), "دلیل", 1, Now).Error);
        Assert.Equal(
            LedgerErrors.AmountTooLarge,
            LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(LedgerEntry.MaxTypedAmount + 1), "دلیل", 1, Now).Error);
        Assert.True(LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(LedgerEntry.MaxTypedAmount), "دلیل", 1, Now).IsSuccess);
    }

    [Fact]
    public void A_credit_names_its_work_order_and_takes_a_number_from_one()
    {
        Assert.Throws<ArgumentException>(() => LedgerEntry.ForCredit(Contractor, Guid.Empty, Money.Rial(100), "دلیل", 1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(100), "دلیل", 0, Now));
        Assert.Throws<ArgumentException>(() => LedgerEntry.ForCredit(Guid.Empty, Guid.CreateVersion7(), Money.Rial(100), "دلیل", 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), new Money(100, Currency.Usd), "دلیل", 1, Now));
    }

    [Fact]
    public void A_credit_is_taken_back_like_any_typed_entry_and_its_reversal_names_no_work_order()
    {
        var credit = LedgerEntry.ForCredit(Contractor, Guid.CreateVersion7(), Money.Rial(1_800_000), "نرخ اشتباه", 1, Now).Value;

        var reversal = credit.ReverseTyped("مبلغ را اشتباه نوشتم", 2, Now.AddMinutes(1)).Value;

        Assert.Equal(LedgerEntryKind.Credit, reversal.Kind);
        Assert.Equal(Money.Rial(-1_800_000), reversal.Amount);
        Assert.Equal(credit.Id, reversal.ReversesId);
        Assert.Equal("مبلغ را اشتباه نوشتم", reversal.Reason);
        Assert.Equal(2, reversal.TypedNumber);
        Assert.Null(reversal.WorkOrderId);
        Assert.Equal(Money.Rial(0), LedgerEntry.Balance([credit, reversal]));
        Assert.Equal(LedgerErrors.EntryReversed, reversal.ReverseTyped("دلیل", 3, Now.AddMinutes(2)).Error);
    }

    [Fact]
    public void Only_an_advance_or_a_payment_is_sent_by_a_transfer_and_a_typed_entry_is_numbered_from_one()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Deduction, Money.Rial(100), Transfer(), 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Work, Money.Rial(100), Transfer(), 1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Advance, Money.Rial(100), Transfer(), 0, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LedgerEntry.ForDeduction(Contractor, Money.Rial(100), "دلیل", 0, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Entry(LedgerEntryKind.Payment, 100).ReverseTyped("دلیل", 0, Now));
    }

    [Fact]
    public void A_work_entry_names_the_delivery_it_pays_and_is_owed_to_him()
    {
        var delivery = Guid.CreateVersion7();

        var entry = Work(11_040_000, delivery);

        Assert.Equal(Contractor, entry.ContractorId);
        Assert.Equal(LedgerEntryKind.Work, entry.Kind);
        Assert.Equal(Money.Rial(11_040_000), entry.Amount);
        Assert.Equal(Now, entry.RecordedAt);
        Assert.Equal(delivery, entry.WorkOrderDeliveryId);
        Assert.Null(entry.ReversesId);
        Assert.Null(entry.Reason);

        // Work is not typed in the account, so it takes no number and moves no revision.
        Assert.Null(entry.TypedNumber);
        Assert.Null(entry.BankTransferId);
    }

    [Theory]
    [InlineData(LedgerEntryKind.Advance)]
    [InlineData(LedgerEntryKind.Payment)]
    [InlineData(LedgerEntryKind.Deduction)]
    public void The_kind_gives_the_sign_and_the_amount_is_typed_positive(LedgerEntryKind kind)
    {
        Assert.Equal(Money.Rial(-500_000), Entry(kind, 500_000).Amount);
        Assert.Equal(Money.Rial(500_000), Work(500_000).Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-500_000)]
    public void An_amount_is_more_than_zero(long rial)
    {
        Assert.Equal(
            LedgerErrors.AmountNotPositive,
            LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Payment, Money.Rial(rial), Transfer(), 1, Now).Error);
        Assert.Equal(LedgerErrors.AmountNotPositive, LedgerEntry.ForDeduction(Contractor, Money.Rial(rial), "دلیل", 1, Now).Error);
    }

    [Fact]
    public void A_typed_amount_has_at_most_fifteen_digits()
    {
        // More is a mistake at the keyboard, and would bring the account's sum near long's end.
        var most = Money.Rial(LedgerEntry.MaxTypedAmount);
        var tooMuch = Money.Rial(LedgerEntry.MaxTypedAmount + 1);

        Assert.True(LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Payment, most, Transfer(), 1, Now).IsSuccess);
        Assert.True(LedgerEntry.ForDeduction(Contractor, most, "دلیل", 1, Now).IsSuccess);
        Assert.Equal(LedgerErrors.AmountTooLarge, LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Advance, tooMuch, Transfer(), 1, Now).Error);
        Assert.Equal(LedgerErrors.AmountTooLarge, LedgerEntry.ForDeduction(Contractor, tooMuch, "دلیل", 1, Now).Error);
        Assert.Equal(LedgerErrors.AmountTooLarge, LedgerEntry.ForDeduction(Contractor, Money.Rial(long.MaxValue), "دلیل", 1, Now).Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_pay_line_of_nothing_is_a_bug(long rial)
    {
        // The work order works the amount out and a check of no good piece posts nothing.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LedgerEntry.ForWork(Contractor, Guid.CreateVersion7(), Money.Rial(rial), Now));
    }

    [Fact]
    public void A_contractors_account_is_in_rial()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForTransfer(Contractor, LedgerEntryKind.Payment, new Money(100, Currency.Usd), Transfer(), 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForDeduction(Contractor, new Money(100, Currency.Usd), "دلیل", 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForWork(Contractor, Guid.CreateVersion7(), new Money(100, Currency.Usd), Now));
    }

    [Fact]
    public void An_entry_names_its_contractor_and_a_known_kind_and_a_work_entry_its_delivery()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForTransfer(Guid.Empty, LedgerEntryKind.Payment, Money.Rial(100), Transfer(), 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForDeduction(Guid.Empty, Money.Rial(100), "دلیل", 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForTransfer(Contractor, (LedgerEntryKind)99, Money.Rial(100), Transfer(), 1, Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForWork(Guid.Empty, Guid.CreateVersion7(), Money.Rial(100), Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForWork(Contractor, Guid.Empty, Money.Rial(100), Now));
    }

    [Fact]
    public void A_reversal_mirrors_the_entry_with_its_reason()
    {
        var payment = Entry(LedgerEntryKind.Payment, 500_000);
        var later = Now.AddHours(2);

        var reversal = payment.ReverseTyped("  مبلغ را اشتباه نوشتم ", 2, later).Value;

        Assert.NotEqual(payment.Id, reversal.Id);
        Assert.Equal(Contractor, reversal.ContractorId);
        Assert.Equal(LedgerEntryKind.Payment, reversal.Kind);
        Assert.Equal(Money.Rial(500_000), reversal.Amount);
        Assert.Equal(later, reversal.RecordedAt);
        Assert.Equal(payment.Id, reversal.ReversesId);
        Assert.Equal("مبلغ را اشتباه نوشتم", reversal.Reason);
        Assert.Null(reversal.WorkOrderDeliveryId);
        Assert.True(reversal.IsReversal);

        // It takes the account's next number, and records no money sent: the transfer stays the payment's.
        Assert.Equal(2, reversal.TypedNumber);
        Assert.Null(reversal.BankTransferId);

        // The entry taken back is untouched: both stay as they were made.
        Assert.Equal(Money.Rial(-500_000), payment.Amount);
        Assert.Null(payment.ReversesId);
        Assert.Null(payment.Reason);
        Assert.NotNull(payment.BankTransferId);
    }

    [Fact]
    public void A_deductions_reversal_says_why_it_was_taken_back()
    {
        var deduction = Entry(LedgerEntryKind.Deduction, 50_000);

        var reversal = deduction.ReverseTyped("اشتباهی کسر شد", 2, Now).Value;

        Assert.Equal(LedgerEntryKind.Deduction, reversal.Kind);
        Assert.Equal(Money.Rial(50_000), reversal.Amount);
        Assert.Equal("اشتباهی کسر شد", reversal.Reason);
        Assert.Equal("تکه‌ی خراب", deduction.Reason);
        Assert.Equal(Money.Rial(0), LedgerEntry.Balance([deduction, reversal]));
    }

    [Fact]
    public void A_work_entry_is_taken_back_naming_the_row_that_takes_its_check_back()
    {
        var check = Guid.CreateVersion7();
        var reversalRow = Guid.CreateVersion7();
        var work = Work(8_000_000, check);
        var later = Now.AddHours(2);

        var reversal = work.ReverseWork("۱۰ تا را اشتباه سالم زدم", reversalRow, later).Value;

        Assert.Equal(LedgerEntryKind.Work, reversal.Kind);
        Assert.Equal(Money.Rial(-8_000_000), reversal.Amount);
        Assert.Equal(work.Id, reversal.ReversesId);
        Assert.Equal(reversalRow, reversal.WorkOrderDeliveryId);
        Assert.Equal("۱۰ تا را اشتباه سالم زدم", reversal.Reason);
        Assert.Null(reversal.TypedNumber);
        Assert.Equal(check, work.WorkOrderDeliveryId);
        Assert.Equal(Money.Rial(0), LedgerEntry.Balance([work, reversal]));
    }

    [Fact]
    public void A_work_entry_is_taken_back_only_by_its_deliverys_correction()
    {
        var work = Work(100);
        var payment = Entry(LedgerEntryKind.Payment, 100);

        // Taking work back while its check stands would leave the account and the deliveries
        // disagreeing; naming a row on a typed entry would tie it to a delivery it never paid.
        Assert.Throws<InvalidOperationException>(() => work.ReverseTyped("دلیل", 1, Now));
        Assert.Throws<ArgumentException>(() => work.ReverseWork("دلیل", Guid.Empty, Now));
        Assert.Throws<InvalidOperationException>(() => payment.ReverseWork("دلیل", Guid.CreateVersion7(), Now));
    }

    [Fact]
    public void A_reversed_entry_leaves_the_balance_as_before_and_both_entries_stay()
    {
        var work = Work(1_200_000);
        var before = LedgerEntry.Balance([work]);
        var payment = Entry(LedgerEntryKind.Payment, 500_000);
        Assert.Equal(Money.Rial(700_000), LedgerEntry.Balance([work, payment]));

        var reversal = payment.ReverseTyped("دو بار ثبت شد", 2, Now).Value;
        List<LedgerEntry> account = [work, payment, reversal];

        Assert.Equal(before, LedgerEntry.Balance(account));
        Assert.Equal(Money.Rial(1_200_000), LedgerEntry.Balance(account));
        Assert.Equal(3, account.Count);
    }

    [Fact]
    public void An_account_with_no_entries_owes_nothing_and_an_advance_beyond_the_work_is_his_debt()
    {
        Assert.Equal(Money.Rial(0), LedgerEntry.Balance([]));

        // An advance larger than the work checked leaves the rest as his debt (1405/09/06).
        var balance = LedgerEntry.Balance([Entry(LedgerEntryKind.Advance, 3_000_000), Work(1_000_000)]);

        Assert.Equal(Money.Rial(-2_000_000), balance);
    }

    [Fact]
    public void A_reversal_is_never_taken_back()
    {
        var reversal = Entry(LedgerEntryKind.Deduction, 200_000).ReverseTyped("دلیل", 2, Now).Value;
        var workReversal = Work(200_000).ReverseWork("دلیل", Guid.CreateVersion7(), Now).Value;

        Assert.Equal(LedgerErrors.EntryReversed, reversal.ReverseTyped("دلیل", 3, Now).Error);
        Assert.Equal(LedgerErrors.EntryReversed, workReversal.ReverseWork("دلیل", Guid.CreateVersion7(), Now).Error);
    }

    [Fact]
    public void A_reversal_is_not_recorded_before_its_entry()
    {
        var entry = Entry(LedgerEntryKind.Payment, 100);

        Assert.True(entry.ReverseTyped("دلیل", 2, Now).IsSuccess);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.ReverseTyped("دلیل", 2, Now.AddTicks(-1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_reversal_says_why(string? reason)
    {
        Assert.Equal(LedgerErrors.ReasonRequired, Entry(LedgerEntryKind.Payment, 100).ReverseTyped(reason, 2, Now).Error);
        Assert.Equal(LedgerErrors.ReasonRequired, Work(100).ReverseWork(reason, Guid.CreateVersion7(), Now).Error);
    }

    [Fact]
    public void A_reason_is_a_short_sentence()
    {
        var entry = Entry(LedgerEntryKind.Payment, 100);

        Assert.True(entry.ReverseTyped(new string('ا', LedgerEntry.ReasonMaxLength), 2, Now).IsSuccess);
        Assert.Equal(LedgerErrors.ReasonTooLong, entry.ReverseTyped(new string('ا', LedgerEntry.ReasonMaxLength + 1), 2, Now).Error);
    }
}
