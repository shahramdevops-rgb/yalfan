using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>The workshop's own accounts and their rows (task 7.1, ADR 0093).</summary>
public class MoneyMovementTests
{
    private static readonly DateOnly Opened = new(2026, 12, 20);

    private static readonly DateOnly Today = new(2026, 12, 27);

    private static readonly DateTimeOffset Now = new(2026, 12, 27, 8, 0, 0, TimeSpan.Zero);

    private static readonly MoneyAccount Bank = Account("ملت");

    private static readonly MoneyAccount Till = Account("صندوق", MoneyAccountKind.Cash);

    private static readonly ExpenseCategory Rent = ExpenseCategory.Create("اجاره").Value;

    [Fact]
    public void An_accounts_name_is_tidied_and_its_digits_are_persian()
    {
        var account = MoneyAccount.Create("  بانك   ملت 4521 ", MoneyAccountKind.Bank, Opened).Value;

        Assert.Equal("بانک ملت ۴۵۲۱", account.Name);
        Assert.Equal(Opened, account.OpenedOn);
        Assert.True(account.IsActive);
    }

    [Fact]
    public void An_account_has_a_name_and_a_short_one()
    {
        Assert.Equal(MoneyAccountErrors.NameRequired, MoneyAccount.Create("  ", MoneyAccountKind.Bank, Opened).Error);
        Assert.Equal(
            MoneyAccountErrors.NameTooLong,
            MoneyAccount.Create(new string('ا', MoneyAccount.NameMaxLength + 1), MoneyAccountKind.Bank, Opened).Error);
    }

    [Theory]
    [InlineData(MoneyMovementKind.In, 500_000)]
    [InlineData(MoneyMovementKind.Out, -500_000)]
    public void The_kind_gives_the_sign_and_the_amount_is_typed_positive(MoneyMovementKind kind, long expected)
    {
        var row = Typed(kind, 500_000, reason: "  خرید نخ ").Value;

        Assert.Equal(Money.Rial(expected), row.Amount);
        Assert.Equal("خرید نخ", row.Reason);
        Assert.Equal(Today, row.OccurredOn);
        Assert.Equal(1, row.Number);
        Assert.False(row.IsReversal);
    }

    [Fact]
    public void An_opening_balance_is_of_the_day_the_account_was_added()
    {
        var row = MoneyMovement.ForOpening(Bank, Money.Rial(100_000_000), 1, Now).Value;

        Assert.Equal(MoneyMovementKind.Opening, row.Kind);
        Assert.Equal(Opened, row.OccurredOn);
        Assert.Equal(100_000_000, row.Amount.Amount);
        Assert.Null(row.Reason);
    }

    [Theory]
    [InlineData(0, "ledger.amount_not_positive")]
    [InlineData(-1, "ledger.amount_not_positive")]
    [InlineData(MoneyMovement.MaxAmount + 1, "ledger.amount_too_large")]
    public void An_amount_is_more_than_zero_and_at_most_15_digits(long amount, string code)
    {
        Assert.Equal(code, Typed(MoneyMovementKind.In, amount).Error.Code);
        Assert.Equal(code, MoneyMovement.ForOpening(Bank, Money.Rial(amount), 1, Now).Error.Code);
        Assert.Equal(code, Moved(amount: amount).Error.Code);
    }

    [Fact]
    public void Money_typed_by_hand_says_what_it_was()
    {
        Assert.Equal(LedgerErrors.ReasonRequired, Typed(MoneyMovementKind.In, 5, reason: " ").Error);
        Assert.Equal(LedgerErrors.ReasonTooLong, Typed(MoneyMovementKind.In, 5, reason: new string('ا', MoneyMovement.ReasonMaxLength + 1)).Error);
    }

    [Fact]
    public void A_day_is_not_ahead_nor_before_the_account_was_added()
    {
        Assert.Equal(MoneyAccountErrors.OccurredOnFuture, Typed(MoneyMovementKind.In, 5, Today.AddDays(1)).Error);
        Assert.Equal(MoneyAccountErrors.OccurredBeforeOpening, Typed(MoneyMovementKind.In, 5, Opened.AddDays(-1)).Error);
        Assert.True(Typed(MoneyMovementKind.In, 5, Opened).IsSuccess);

        // Of either account of a transfer.
        var newer = Account("تجارت", openedOn: Today);
        Assert.Equal(MoneyAccountErrors.OccurredBeforeOpening, Moved(to: newer, day: Today.AddDays(-1)).Error);
        Assert.Equal(MoneyAccountErrors.OccurredBeforeOpening, Moved(from: newer, day: Today.AddDays(-1)).Error);
    }

    [Fact]
    public void A_day_is_at_most_a_month_back()
    {
        var old = Account("قدیمی", openedOn: Today.AddDays(-400));

        Assert.True(Typed(MoneyMovementKind.In, 5, Today.AddDays(-MoneyMovement.OccurredMaxDaysBack), account: old).IsSuccess);
        Assert.Equal(
            MoneyAccountErrors.OccurredOnTooOld,
            Typed(MoneyMovementKind.In, 5, Today.AddDays(-MoneyMovement.OccurredMaxDaysBack - 1), account: old).Error);
    }

    [Fact]
    public void Money_that_went_out_names_what_it_was_for_and_says_more_only_when_there_is_more()
    {
        var rent = Spent(Rent, "  ").Value;

        Assert.Equal((MoneyMovementKind.Out, Rent.Id, null), (rent.Kind, rent.ExpenseCategoryId, rent.Reason));
        Assert.Equal("اجارهٔ دی", Spent(Rent, " اجارهٔ دی ").Value.Reason);
        Assert.Equal(LedgerErrors.ReasonTooLong, Spent(Rent, new string('ا', MoneyMovement.ReasonMaxLength + 1)).Error);

        // The row that takes it back is of the same category, so the two leave nothing spent on it.
        var back = rent.TakeBack("دو بار نوشتم", 2, Now.AddHours(1)).Value;
        Assert.Equal((Rent.Id, "دو بار نوشتم"), (back.ExpenseCategoryId, back.Reason));

        // Money that came in is no expense, and always says what it was.
        Assert.Null(Typed(MoneyMovementKind.In, 5).Value.ExpenseCategoryId);
        Assert.Equal(LedgerErrors.ReasonRequired, Typed(MoneyMovementKind.In, 5, reason: " ").Error);
    }

    [Fact]
    public void A_category_that_is_switched_off_still_takes_the_money_that_went_for_it()
    {
        var category = ExpenseCategory.Create("تعمیر چرخ").Value;
        category.Deactivate();

        Assert.Equal(category.Id, Spent(category).Value.ExpenseCategoryId);
    }

    [Fact]
    public void A_transfer_is_two_rows_that_add_up_to_nothing()
    {
        var (side, otherSide) = Moved(amount: 3_000_000).Value;

        Assert.Equal((Bank.Id, Till.Id, -3_000_000), (side.AccountId, side.OtherAccountId, side.Amount.Amount));
        Assert.Equal((Till.Id, Bank.Id, 3_000_000), (otherSide.AccountId, otherSide.OtherAccountId, otherSide.Amount.Amount));
        Assert.NotNull(side.TransferId);
        Assert.Equal(side.TransferId, otherSide.TransferId);
        Assert.Equal((4, 7), (side.Number, otherSide.Number));
        Assert.True((side.Amount + otherSide.Amount).IsZero);
    }

    [Fact]
    public void Money_is_not_moved_from_an_account_to_itself()
    {
        Assert.Equal(MoneyAccountErrors.SameAccount, Moved(to: Bank).Error);
    }

    [Fact]
    public void A_row_is_taken_back_by_one_that_undoes_it_and_says_why()
    {
        var row = Typed(MoneyMovementKind.Out, 500_000, Today.AddDays(-2)).Value;

        var back = row.TakeBack(" دو بار نوشتم ", 2, Now.AddHours(1)).Value;

        Assert.True((row.Amount + back.Amount).IsZero);
        Assert.Equal((row.Id, row.AccountId, row.Kind, row.OccurredOn), (back.ReversesId, back.AccountId, back.Kind, back.OccurredOn));
        Assert.Equal("دو بار نوشتم", back.Reason);
        Assert.Equal(MoneyAccountErrors.MovementReversed, back.TakeBack("دلیل", 3, Now.AddHours(2)).Error);
        Assert.Equal(LedgerErrors.ReasonRequired, row.TakeBack(null, 2, Now.AddHours(1)).Error);
    }

    [Fact]
    public void A_transfer_is_taken_back_on_both_sides_or_not_at_all()
    {
        var transfer = Moved(amount: 3_000_000).Value;

        var back = transfer.TakeBack("به حساب دیگری بود", 5, 9, Now.AddHours(1)).Value;

        Assert.Equal((transfer.Side.Id, transfer.OtherSide.Id), (back.Side.ReversesId, back.OtherSide.ReversesId));
        Assert.Equal((3_000_000, -3_000_000), (back.Side.Amount.Amount, back.OtherSide.Amount.Amount));
        Assert.Equal((5, 9), (back.Side.Number, back.OtherSide.Number));
        Assert.Equal(back.Side.TransferId, back.OtherSide.TransferId);
        Assert.NotEqual(transfer.Side.TransferId, back.Side.TransferId);

        Assert.Equal(MoneyAccountErrors.MovementReversed, back.TakeBack("دلیل", 6, 10, Now.AddHours(2)).Error);
        Assert.Throws<InvalidOperationException>(() => transfer.Side.TakeBack("دلیل", 5, Now.AddHours(1)));
        Assert.Throws<InvalidOperationException>(
            () => new MoneyTransfer(transfer.Side, Moved().Value.OtherSide).TakeBack("دلیل", 5, 9, Now.AddHours(1)));
    }

    [Fact]
    public void A_payment_is_a_row_of_the_account_it_left_on_the_day_it_was_sent()
    {
        var transfer = Sent(Bank, Today.AddDays(-2));

        var row = MoneyMovement.ForPayment(Bank, transfer, Money.Rial(3_500_000), 4, Now);

        Assert.Equal((MoneyMovementKind.Payment, Money.Rial(-3_500_000), 4), (row.Kind, row.Amount, row.Number));
        Assert.Equal((Bank.Id, transfer.Id, transfer.PaidOn), (row.AccountId, row.BankTransferId, row.OccurredOn));
        Assert.Null(row.Reason);

        // The row that takes it back sends no money, so it names no transfer (ADR 0039 point 5).
        var back = row.TakeBack("دو بار ثبت شد", 5, Now.AddHours(1)).Value;
        Assert.Equal((MoneyMovementKind.Payment, Money.Rial(3_500_000), row.Id), (back.Kind, back.Amount, back.ReversesId));
        Assert.Equal((transfer.PaidOn, "دو بار ثبت شد"), (back.OccurredOn, back.Reason));
        Assert.Null(back.BankTransferId);
    }

    [Fact]
    public void Money_sent_before_an_account_was_added_is_in_its_opening_and_has_no_row()
    {
        Assert.True(Bank.HadBeforeOpening(Opened.AddDays(-1)));

        // Of the first day itself it is taken to have left after the balance was read.
        Assert.False(Bank.HadBeforeOpening(Opened));
        Assert.Equal(Opened, MoneyMovement.ForPayment(Bank, Sent(Bank, Opened), Money.Rial(5), 1, Now).OccurredOn);

        Assert.Throws<ArgumentException>(() => MoneyMovement.ForPayment(Bank, Sent(Bank, Opened.AddDays(-1)), Money.Rial(5), 1, Now));
    }

    [Fact]
    public void What_only_a_bug_can_send_is_thrown()
    {
        Assert.Throws<ArgumentException>(() => MoneyMovement.ForPayment(Account("تجارت"), Sent(Bank, Today), Money.Rial(5), 1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMovement.ForPayment(Bank, Sent(Bank, Today), Money.Rial(0), 1, Now));
        Assert.Throws<ArgumentException>(() => MoneyMovement.ForOpening(Bank, new Money(5, Currency.Usd), 1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMovement.ForOpening(Bank, Money.Rial(5), 0, Now));

        var row = Typed(MoneyMovementKind.In, 5).Value;
        Assert.Throws<ArgumentOutOfRangeException>(() => row.TakeBack("دلیل", 1, Now.AddHours(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => row.TakeBack("دلیل", 2, Now.AddHours(-1)));
    }

    private static MoneyAccount Account(string name, MoneyAccountKind kind = MoneyAccountKind.Bank, DateOnly? openedOn = null) =>
        MoneyAccount.Create(name, kind, openedOn ?? Opened).Value;

    private static BankTransfer Sent(MoneyAccount from, DateOnly paidOn) =>
        BankTransfer.Create(Iban.Create("IR710570029971601460641001").Value, from, null, paidOn, Today).Value;

    private static Result<MoneyMovement> Typed(
        MoneyMovementKind kind, long amount, DateOnly? day = null, string? reason = "خرید نخ", MoneyAccount? account = null) =>
        kind == MoneyMovementKind.In
            ? MoneyMovement.ForIn(account ?? Bank, Money.Rial(amount), day ?? Today, reason, 1, Today, Now)
            : Spent(Rent, reason, amount, day, account);

    private static Result<MoneyMovement> Spent(
        ExpenseCategory category, string? reason = null, long amount = 5, DateOnly? day = null, MoneyAccount? account = null) =>
        MoneyMovement.ForOut(account ?? Bank, category, Money.Rial(amount), day ?? Today, reason, 1, Today, Now);

    private static Result<MoneyTransfer> Moved(
        MoneyAccount? from = null, MoneyAccount? to = null, long amount = 1_000_000, DateOnly? day = null) =>
        MoneyMovement.ForTransfer(from ?? Bank, 4, to ?? Till, 7, Money.Rial(amount), day ?? Today, Today, Now);
}
