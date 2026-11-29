using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>
/// A contractor's account (ADR 0037): entries signed by their kind, never changed, a mistake taken
/// back by a reversal, and the balance added up from them. The roadmap's check for 2.4: a reversed
/// entry leaves the balance as before, and both entries stay visible. A work entry is a pay line
/// that names the delivery row it pays, never typed (ADR 0038).
/// </summary>
public class LedgerEntryTests
{
    private static readonly Guid Contractor = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    private static LedgerEntry Entry(LedgerEntryKind kind, long rial, DateTimeOffset? at = null) =>
        LedgerEntry.ForContractor(Contractor, kind, Money.Rial(rial), at ?? Now).Value;

    private static LedgerEntry Work(long rial, Guid? delivery = null) =>
        LedgerEntry.ForWork(Contractor, delivery ?? Guid.CreateVersion7(), Money.Rial(rial), Now);

    [Fact]
    public void An_entry_keeps_what_it_was_made_with()
    {
        var entry = Entry(LedgerEntryKind.Payment, 1_200_000);

        Assert.Equal(Contractor, entry.ContractorId);
        Assert.Equal(LedgerEntryKind.Payment, entry.Kind);
        Assert.Equal(Money.Rial(-1_200_000), entry.Amount);
        Assert.Equal(Now, entry.RecordedAt);
        Assert.Null(entry.ReversesId);
        Assert.Null(entry.Reason);
        Assert.Null(entry.WorkOrderDeliveryId);
        Assert.False(entry.IsReversal);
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

    [Fact]
    public void A_work_entry_is_never_typed()
    {
        // Every Rial earned leads to a checked delivery: work is posted for its row, not typed.
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForContractor(Contractor, LedgerEntryKind.Work, Money.Rial(100), Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-500_000)]
    public void An_amount_is_more_than_zero(long rial)
    {
        var entry = LedgerEntry.ForContractor(Contractor, LedgerEntryKind.Payment, Money.Rial(rial), Now);

        Assert.Equal(LedgerErrors.AmountNotPositive, entry.Error);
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
            LedgerEntry.ForContractor(Contractor, LedgerEntryKind.Payment, new Money(100, Currency.Usd), Now));
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForWork(Contractor, Guid.CreateVersion7(), new Money(100, Currency.Usd), Now));
    }

    [Fact]
    public void An_entry_names_its_contractor_and_a_known_kind_and_a_work_entry_its_delivery()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForContractor(Guid.Empty, LedgerEntryKind.Payment, Money.Rial(100), Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LedgerEntry.ForContractor(Contractor, (LedgerEntryKind)99, Money.Rial(100), Now));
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

        var reversal = payment.Reverse("  مبلغ را اشتباه نوشتم ", later).Value;

        Assert.NotEqual(payment.Id, reversal.Id);
        Assert.Equal(Contractor, reversal.ContractorId);
        Assert.Equal(LedgerEntryKind.Payment, reversal.Kind);
        Assert.Equal(Money.Rial(500_000), reversal.Amount);
        Assert.Equal(later, reversal.RecordedAt);
        Assert.Equal(payment.Id, reversal.ReversesId);
        Assert.Equal("مبلغ را اشتباه نوشتم", reversal.Reason);
        Assert.Null(reversal.WorkOrderDeliveryId);
        Assert.True(reversal.IsReversal);

        // The entry taken back is untouched: both stay as they were made.
        Assert.Equal(Money.Rial(-500_000), payment.Amount);
        Assert.Null(payment.ReversesId);
        Assert.Null(payment.Reason);
    }

    [Fact]
    public void A_work_entry_is_taken_back_naming_the_row_that_takes_its_check_back()
    {
        var check = Guid.CreateVersion7();
        var reversalRow = Guid.CreateVersion7();
        var work = Work(8_000_000, check);
        var later = Now.AddHours(2);

        var reversal = work.Reverse("۱۰ تا را اشتباه سالم زدم", later, reversalRow).Value;

        Assert.Equal(LedgerEntryKind.Work, reversal.Kind);
        Assert.Equal(Money.Rial(-8_000_000), reversal.Amount);
        Assert.Equal(work.Id, reversal.ReversesId);
        Assert.Equal(reversalRow, reversal.WorkOrderDeliveryId);
        Assert.Equal("۱۰ تا را اشتباه سالم زدم", reversal.Reason);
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
        Assert.Throws<ArgumentException>(() => work.Reverse("دلیل", Now));
        Assert.Throws<ArgumentException>(() => work.Reverse("دلیل", Now, Guid.Empty));
        Assert.Throws<ArgumentException>(() => payment.Reverse("دلیل", Now, Guid.CreateVersion7()));
    }

    [Fact]
    public void A_reversed_entry_leaves_the_balance_as_before_and_both_entries_stay()
    {
        var work = Work(1_200_000);
        var before = LedgerEntry.Balance([work]);
        var payment = Entry(LedgerEntryKind.Payment, 500_000);
        Assert.Equal(Money.Rial(700_000), LedgerEntry.Balance([work, payment]));

        var reversal = payment.Reverse("دو بار ثبت شد", Now).Value;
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
        var reversal = Entry(LedgerEntryKind.Deduction, 200_000).Reverse("دلیل", Now).Value;
        var workReversal = Work(200_000).Reverse("دلیل", Now, Guid.CreateVersion7()).Value;

        Assert.Equal(LedgerErrors.EntryReversed, reversal.Reverse("دلیل", Now).Error);
        Assert.Equal(LedgerErrors.EntryReversed, workReversal.Reverse("دلیل", Now, Guid.CreateVersion7()).Error);
    }

    [Fact]
    public void A_reversal_is_not_recorded_before_its_entry()
    {
        var entry = Entry(LedgerEntryKind.Payment, 100);

        Assert.True(entry.Reverse("دلیل", Now).IsSuccess);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.Reverse("دلیل", Now.AddTicks(-1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_reversal_says_why(string? reason)
    {
        Assert.Equal(LedgerErrors.ReasonRequired, Entry(LedgerEntryKind.Payment, 100).Reverse(reason, Now).Error);
        Assert.Equal(LedgerErrors.ReasonRequired, Work(100).Reverse(reason, Now, Guid.CreateVersion7()).Error);
    }

    [Fact]
    public void A_reason_is_a_short_sentence()
    {
        var entry = Entry(LedgerEntryKind.Payment, 100);

        Assert.True(entry.Reverse(new string('ا', LedgerEntry.ReasonMaxLength), Now).IsSuccess);
        Assert.Equal(LedgerErrors.ReasonTooLong, entry.Reverse(new string('ا', LedgerEntry.ReasonMaxLength + 1), Now).Error);
    }
}
