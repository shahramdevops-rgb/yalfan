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
/// before and both are visible.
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
internal sealed class ReverseEntryHandler(IAppDbContext db, ContractorNotices notices, IClock clock)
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

        var revision = command.Revision!.Value;
        if (await LedgerRecords.RevisionAsync(db, command.ContractorId, cancellationToken) != revision)
        {
            return LedgerErrors.AccountChanged;
        }

        // A reversal moves the revision, so an entry taken back already was taken back before the
        // page was loaded, and the page should not have offered it. Asked all the same; the unique
        // index keeps it for two saves at the same moment.
        if (await LedgerRecords.IsReversedAsync(db, entry.Id, cancellationToken))
        {
            return LedgerErrors.EntryReversed;
        }

        var reversal = entry.ReverseTyped(command.Reason, revision + 1, clock.UtcNow);
        if (reversal.IsFailure)
        {
            return reversal.Error;
        }

        db.LedgerEntries.Add(reversal.Value);

        // Otherwise he believes he was paid, or charged, what he was not (task 10.5).
        await notices.EntryReversedAsync(entry, cancellationToken);

        var saved = await LedgerRecords.SaveTypedAsync(db, command.ContractorId, revision, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }
}
