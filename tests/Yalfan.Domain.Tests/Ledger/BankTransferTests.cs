using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>
/// The money sent to a contractor's IBAN (task 2.6, ADR 0039): the IBAN copied when it is recorded,
/// the day it was sent, today or within the last month, and the bank's tracking number when there is one;
/// and the workshop's bank account it left (task 7.1c, ADR 0093).
/// </summary>
public class BankTransferTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static readonly Iban Iban = Iban.Create("IR710570029971601460641001").Value;

    private static readonly MoneyAccount Bank = MoneyAccount.Create("ملت", MoneyAccountKind.Bank, Today).Value;

    [Fact]
    public void A_transfer_keeps_the_iban_the_day_and_the_reference()
    {
        var transfer = BankTransfer.Create(Iban, Bank, "  ۱۴۰۵۰۹۰۹-۷۷۳۱ ", Today.AddDays(-2), Today).Value;

        Assert.Equal(Iban, transfer.Iban);
        Assert.Equal(Bank.Id, transfer.MoneyAccountId);
        Assert.Equal(Today.AddDays(-2), transfer.PaidOn);

        // Trimmed, and in Latin digits whatever keyboard typed it, so the same number reads the same.
        Assert.Equal("14050909-7731", transfer.BankReference);
        Assert.NotEqual(Guid.Empty, transfer.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void The_reference_is_optional(string? reference)
    {
        Assert.Null(BankTransfer.Create(Iban, Bank, reference, Today, Today).Value.BankReference);
    }

    [Fact]
    public void A_reference_is_a_tracking_number_not_a_paste()
    {
        Assert.True(BankTransfer.Create(Iban, Bank, new string('7', BankTransfer.BankReferenceMaxLength), Today, Today).IsSuccess);
        Assert.Equal(
            LedgerErrors.BankReferenceTooLong,
            BankTransfer.Create(Iban, Bank, new string('7', BankTransfer.BankReferenceMaxLength + 1), Today, Today).Error);
    }

    [Fact]
    public void The_day_is_today_or_within_the_last_month()
    {
        Assert.True(BankTransfer.Create(Iban, Bank, null, Today, Today).IsSuccess);
        Assert.True(BankTransfer.Create(Iban, Bank, null, Today.AddDays(-BankTransfer.PaidOnMaxDaysBack), Today).IsSuccess);

        // Money not sent yet is not recorded; a day before that is most likely a mistyped year.
        Assert.Equal(LedgerErrors.PaidOnFuture, BankTransfer.Create(Iban, Bank, null, Today.AddDays(1), Today).Error);
        Assert.Equal(
            LedgerErrors.PaidOnTooOld, BankTransfer.Create(Iban, Bank, null, Today.AddDays(-BankTransfer.PaidOnMaxDaysBack - 1), Today).Error);
        Assert.Equal(LedgerErrors.PaidOnTooOld, BankTransfer.Create(Iban, Bank, null, Today.AddYears(-1), Today).Error);
    }

    [Fact]
    public void A_transfer_names_its_iban_and_leaves_a_bank_account()
    {
        // Nobody is paid in cash (1405/09/06).
        var till = MoneyAccount.Create("صندوق", MoneyAccountKind.Cash, Today).Value;
        Assert.Throws<ArgumentException>(() => BankTransfer.Create(Iban, till, null, Today, Today));
        Assert.Throws<ArgumentNullException>(() => BankTransfer.Create(Iban, null!, null, Today, Today));
        Assert.Throws<ArgumentNullException>(() => BankTransfer.Create(null!, Bank, null, Today, Today));
    }
}
