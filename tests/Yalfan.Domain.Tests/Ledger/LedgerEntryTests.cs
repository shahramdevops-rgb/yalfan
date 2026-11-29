using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>
/// A contractor's account (ADR 0037): entries signed by their kind, never changed, a mistake taken
/// back by a reversal, and the balance added up from them. The roadmap's check for 2.4: a reversed
/// entry leaves the balance as before, and both entries stay visible.
/// </summary>
public class LedgerEntryTests
{
    private static readonly Guid Contractor = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    private static LedgerEntry Entry(LedgerEntryKind kind, long rial, DateTimeOffset? at = null) =>
        LedgerEntry.ForContractor(Contractor, kind, Money.Rial(rial), at ?? Now).Value;

    [Fact]
    public void An_entry_keeps_what_it_was_made_with()
    {
        var entry = Entry(LedgerEntryKind.Work, 1_200_000);

        Assert.Equal(Contractor, entry.ContractorId);
        Assert.Equal(LedgerEntryKind.Work, entry.Kind);
        Assert.Equal(Money.Rial(1_200_000), entry.Amount);
        Assert.Equal(Now, entry.RecordedAt);
        Assert.Null(entry.ReversesId);
        Assert.Null(entry.Reason);
        Assert.False(entry.IsReversal);
    }

    [Theory]
    [InlineData(LedgerEntryKind.Work, 500_000)]
    [InlineData(LedgerEntryKind.Advance, -500_000)]
    [InlineData(LedgerEntryKind.Payment, -500_000)]
    [InlineData(LedgerEntryKind.Deduction, -500_000)]
    public void The_kind_gives_the_sign_and_the_amount_is_typed_positive(LedgerEntryKind kind, long stored)
    {
        Assert.Equal(Money.Rial(stored), Entry(kind, 500_000).Amount);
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

    [Fact]
    public void A_contractors_account_is_in_rial()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForContractor(Contractor, LedgerEntryKind.Work, new Money(100, Currency.Usd), Now));
    }

    [Fact]
    public void An_entry_names_its_contractor_and_a_known_kind()
    {
        Assert.Throws<ArgumentException>(() =>
            LedgerEntry.ForContractor(Guid.Empty, LedgerEntryKind.Work, Money.Rial(100), Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LedgerEntry.ForContractor(Contractor, (LedgerEntryKind)99, Money.Rial(100), Now));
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
        Assert.True(reversal.IsReversal);

        // The entry taken back is untouched: both stay as they were made.
        Assert.Equal(Money.Rial(-500_000), payment.Amount);
        Assert.Null(payment.ReversesId);
        Assert.Null(payment.Reason);
    }

    [Fact]
    public void A_reversed_entry_leaves_the_balance_as_before_and_both_entries_stay()
    {
        var work = Entry(LedgerEntryKind.Work, 1_200_000);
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
        var balance = LedgerEntry.Balance([Entry(LedgerEntryKind.Advance, 3_000_000), Entry(LedgerEntryKind.Work, 1_000_000)]);

        Assert.Equal(Money.Rial(-2_000_000), balance);
    }

    [Fact]
    public void A_reversal_is_never_taken_back()
    {
        var reversal = Entry(LedgerEntryKind.Deduction, 200_000).Reverse("دلیل", Now).Value;

        Assert.Equal(LedgerErrors.EntryReversed, reversal.Reverse("دلیل", Now).Error);
    }

    [Fact]
    public void A_reversal_is_not_recorded_before_its_entry()
    {
        var entry = Entry(LedgerEntryKind.Work, 100);

        Assert.True(entry.Reverse("دلیل", Now).IsSuccess);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.Reverse("دلیل", Now.AddTicks(-1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_reversal_says_why(string? reason)
    {
        Assert.Equal(LedgerErrors.ReasonRequired, Entry(LedgerEntryKind.Work, 100).Reverse(reason, Now).Error);
    }

    [Fact]
    public void A_reason_is_a_short_sentence()
    {
        var entry = Entry(LedgerEntryKind.Work, 100);

        Assert.True(entry.Reverse(new string('ا', LedgerEntry.ReasonMaxLength), Now).IsSuccess);
        Assert.Equal(LedgerErrors.ReasonTooLong, entry.Reverse(new string('ا', LedgerEntry.ReasonMaxLength + 1), Now).Error);
    }
}
