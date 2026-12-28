using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.ReverseEntry;

/// <summary>
/// An entry typed in a contractor's account taken back (task 2.6, ADR 0039): an advance, a payment,
/// a deduction or a credit (task 2.7b, ADR 0041), with why, and the account's revision the page was
/// showing. The entry stays; its reversal, the amount negated, sits beside it, so the balance is as
/// before and both are visible. An advance's or a payment's row in the workshop's own account is
/// taken back in the same save, for the same reason (task 7.1c, ADR 0093).
/// </summary>
public sealed record ReverseEntryCommand(Guid ContractorId, Guid EntryId, int? Revision, string? Reason);

public sealed class ReverseEntryValidator : AbstractValidator<ReverseEntryCommand>
{
    public ReverseEntryValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.Reason).Reason();
    }
}

/// <summary>
/// Only the owner and the manager take an entry back, as a delivery's correction (ADR 0035):
/// taking back a payment raises what he is owed, and could pay him twice (decided on the plan of
/// 2.6). The API's policy checks it, and the audit records who. A work entry is refused with a
/// code of its own, because only its delivery's correction takes it back (ADR 0038).
/// </summary>
internal sealed class ReverseEntryHandler(IAppDbContext db, IMoneyAccountTurns turns, ContractorNotices notices, IClock clock)
    : ICommandHandler<ReverseEntryCommand, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(ReverseEntryCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Contractors.AnyAsync(c => c.Id == command.ContractorId, cancellationToken))
        {
            return LedgerErrors.ContractorNotFound;
        }

        // Another contractor's entry is not found: an account reaches only its own entries.
        var entry = await db.LedgerEntries.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == command.EntryId && e.ContractorId == command.ContractorId, cancellationToken);
        if (entry is null)
        {
            return LedgerErrors.EntryNotFound;
        }

        if (entry.Kind == LedgerEntryKind.Work)
        {
            return LedgerErrors.WorkEntryNotReversible;
        }

        // Asked before the revision, never after it (ADR 0039 point 13): a reversal and its number are
        // one row, so a reversal seen here has moved the revision read below, and a stale page is told
        // so whichever moment the other save lands in. The other way round, one saved between the two
        // questions was answered as reversed, and the page did not load the account again.
        var isReversed = await LedgerRecords.IsReversedAsync(db, entry.Id, cancellationToken);

        var revision = command.Revision!.Value;
        if (await LedgerRecords.RevisionAsync(db, command.ContractorId, cancellationToken) != revision)
        {
            return LedgerErrors.AccountChanged;
        }

        // The page showed the account as it is, with the entry taken back already, so it should not
        // have offered it. Asked all the same; the unique index keeps it for two saves at the same moment.
        if (isReversed)
        {
            return LedgerErrors.EntryReversed;
        }

        // None for a deduction or a credit, which move no money, for a payment sent before the workshop's
        // account was added, and for one recorded before those accounts were kept.
        var paid = entry.BankTransferId is null
            ? null
            : await db.MoneyMovements.AsNoTracking().SingleOrDefaultAsync(row => row.BankTransferId == entry.BankTransferId, cancellationToken);
        await using var turn = paid is null ? null : await turns.TakeAsync(paid.AccountId, cancellationToken);

        var now = clock.UtcNow;
        var reversal = entry.ReverseTyped(command.Reason, revision + 1, now);
        if (reversal.IsFailure)
        {
            return reversal.Error;
        }

        db.LedgerEntries.Add(reversal.Value);

        if (paid is not null)
        {
            var back = paid.TakeBack(command.Reason, turn!.NextNumber, now);
            if (back.IsFailure)
            {
                return back.Error;
            }

            db.MoneyMovements.Add(back.Value);
        }

        // Otherwise he believes he was paid, or charged, what he was not (task 10.5).
        await notices.EntryReversedAsync(entry, cancellationToken);

        var saved = await LedgerRecords.SaveTypedAsync(db, command.ContractorId, revision, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        if (turn is not null)
        {
            await turn.CommitAsync(cancellationToken);
        }

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }
}
