using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RecordTransfer;

/// <summary>
/// An advance or a payment sent to a contractor's IBAN (task 2.6, ADR 0039): how much in Rial,
/// the day it was sent and the bank's tracking number when there is one, with the account's
/// revision the page was showing. The owner transfers from his bank; the operator records it, and
/// says which of the workshop's bank accounts the money left (task 7.1c, ADR 0093).
/// </summary>
public sealed record RecordTransferCommand(
    Guid ContractorId,
    int? Revision,
    LedgerEntryKind? Kind,
    long? Amount,
    DateOnly? PaidOn,
    string? BankReference,
    Guid? FromAccountId);

public sealed class RecordTransferValidator : AbstractValidator<RecordTransferCommand>
{
    public RecordTransferValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Kind).NotNull().Must(kind => kind is null or LedgerEntryKind.Advance or LedgerEntryKind.Payment);
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.PaidOn).NotNull();
        RuleFor(command => command.BankReference).MaximumLength(BankTransfer.BankReferenceMaxLength);
        RuleFor(command => command.FromAccountId).NotEmpty();
    }
}

/// <summary>
/// Any staff role records it: the operator records what the owner sent, and the audit records who
/// (decided on the plan of 2.6). Neither the balance nor the pieces out for rework refuse it: an
/// advance beyond the work is his debt (1405/09/06), and holding money back is the owner's call,
/// so the page warns and the API does not. A switched-off contractor is still paid what he is owed.
/// <para>
/// The money is taken out of the workshop's account in the same save, and nothing about that account
/// refuses it: it is not on this page, so another row written there meanwhile only makes this one the
/// next (<see cref="IMoneyAccountTurns"/>); one switched off since the page was opened was paid from
/// all the same.
/// </para>
/// </summary>
internal sealed class RecordTransferHandler(IAppDbContext db, IMoneyAccountTurns turns, ContractorNotices notices, IClock clock)
    : ICommandHandler<RecordTransferCommand, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(RecordTransferCommand command, CancellationToken cancellationToken)
    {
        var contractor = await db.Contractors.AsNoTracking()
            .Where(c => c.Id == command.ContractorId)
            .Select(c => new { c.Iban })
            .SingleOrDefaultAsync(cancellationToken);
        if (contractor is null)
        {
            return LedgerErrors.ContractorNotFound;
        }

        if (contractor.Iban is null)
        {
            return LedgerErrors.IbanNotSet;
        }

        var revision = command.Revision!.Value;
        if (await LedgerRecords.RevisionAsync(db, command.ContractorId, cancellationToken) != revision)
        {
            return LedgerErrors.AccountChanged;
        }

        var from = await db.MoneyAccounts.AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == command.FromAccountId && account.Kind == MoneyAccountKind.Bank, cancellationToken);
        if (from is null)
        {
            return LedgerErrors.PaymentAccountNotFound;
        }

        // The IBAN on his profile now is copied onto the transfer (ADR 0039).
        var transfer = BankTransfer.Create(contractor.Iban, from, command.BankReference, command.PaidOn!.Value, clock.Today);
        if (transfer.IsFailure)
        {
            return transfer.Error;
        }

        await using var turn = await turns.TakeAsync(from.Id, cancellationToken);

        var now = clock.UtcNow;
        var amount = Money.Rial(command.Amount!.Value);
        var entry = LedgerEntry.ForTransfer(command.ContractorId, command.Kind!.Value, amount, transfer.Value, revision + 1, now);
        if (entry.IsFailure)
        {
            return entry.Error;
        }

        db.BankTransfers.Add(transfer.Value);
        db.LedgerEntries.Add(entry.Value);

        // One sent before the workshop's account was added is in its opening balance already, less this
        // money: he was paid all the same, and a row would take it out twice (ADR 0093 point 28).
        if (!from.HadBeforeOpening(transfer.Value.PaidOn))
        {
            db.MoneyMovements.Add(MoneyMovement.ForPayment(from, transfer.Value, amount, turn.NextNumber, now));
        }

        await notices.EntryTypedAsync(entry.Value, workOrderNumber: null, cancellationToken);

        var saved = await LedgerRecords.SaveTypedAsync(db, command.ContractorId, revision, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        await turn.CommitAsync(cancellationToken);

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }
}
