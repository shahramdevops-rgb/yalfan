using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RecordDeduction;

/// <summary>
/// An amount taken off what a contractor is owed (task 2.6, ADR 0039), in Rial, with what it is
/// for, such as a piece that cannot be fixed (decided 1405/09/08), and the account's revision the
/// page was showing. It moves no money, so it needs no IBAN.
/// </summary>
public sealed record RecordDeductionCommand(Guid ContractorId, int? Revision, long? Amount, string? Reason);

public sealed class RecordDeductionValidator : AbstractValidator<RecordDeductionCommand>
{
    public RecordDeductionValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.Reason).Reason();
    }
}

/// <summary>
/// Any staff role records it: the manager decides whether a piece that cannot be fixed costs the
/// contractor anything, and the operator may type it; the audit records who (decided on the plan
/// of 2.6). Taking it back is the owner's or the manager's.
/// </summary>
internal sealed class RecordDeductionHandler(IAppDbContext db, ContractorNotices notices, IClock clock)
    : ICommandHandler<RecordDeductionCommand, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(RecordDeductionCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Contractors.AnyAsync(c => c.Id == command.ContractorId, cancellationToken))
        {
            return LedgerErrors.ContractorNotFound;
        }

        var revision = command.Revision!.Value;
        if (await LedgerRecords.RevisionAsync(db, command.ContractorId, cancellationToken) != revision)
        {
            return LedgerErrors.AccountChanged;
        }

        var entry = LedgerEntry.ForDeduction(command.ContractorId, Money.Rial(command.Amount!.Value), command.Reason, revision + 1, clock.UtcNow);
        if (entry.IsFailure)
        {
            return entry.Error;
        }

        db.LedgerEntries.Add(entry.Value);
        await notices.EntryTypedAsync(entry.Value, workOrderNumber: null, cancellationToken);

        var saved = await LedgerRecords.SaveTypedAsync(db, command.ContractorId, revision, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }
}
