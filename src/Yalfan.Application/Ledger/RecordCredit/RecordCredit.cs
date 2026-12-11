using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Notifications;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Ledger.RecordCredit;

/// <summary>
/// «کم‌پرداخت» (task 2.7b, ADR 0041): an amount in Rial added to what a contractor is owed for his work
/// order that paid him too little, such as good pieces typed as rejected after it was settled, or
/// the wrong rate copied onto it, with what it is for and the account's revision the page was
/// showing. Too much is fixed by a deduction (task 2.6).
/// </summary>
public sealed record RecordCreditCommand(Guid ContractorId, int? Revision, Guid? WorkOrderId, long? Amount, string? Reason);

public sealed class RecordCreditValidator : AbstractValidator<RecordCreditCommand>
{
    public RecordCreditValidator()
    {
        RuleFor(command => command.Revision).AccountRevision();
        RuleFor(command => command.WorkOrderId).NotEmpty();
        RuleFor(command => command.Amount).Amount();
        RuleFor(command => command.Reason).Reason();
    }
}

/// <summary>
/// Only the owner and the manager record it, because it adds to what he is owed (the roadmap, task
/// 2.7b), as only they take a payment back; the API's policy checks it, and the audit records who.
/// It reads the work order through the shared database and changes nothing on it (ARCHITECTURE.md
/// 5): a settled work order takes no change, and the credit fixes its pay in the account instead.
/// </summary>
internal sealed class RecordCreditHandler(IAppDbContext db, ContractorNotices notices, IClock clock)
    : ICommandHandler<RecordCreditCommand, ContractorAccount>
{
    public async Task<Result<ContractorAccount>> Handle(RecordCreditCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Contractors.AnyAsync(c => c.Id == command.ContractorId, cancellationToken))
        {
            return LedgerErrors.ContractorNotFound;
        }

        // Another contractor's work order is not found, as one that does not exist: a credit goes
        // only to the account of the contractor who did the work. Read with its rows, which say
        // whether it is cancelled and what came back.
        var workOrder = await db.WorkOrders.AsNoTracking()
            .Include(w => w.Deliveries)
            .SingleOrDefaultAsync(w => w.Id == command.WorkOrderId && w.ContractorId == command.ContractorId, cancellationToken);
        if (workOrder is null)
        {
            return ProductionErrors.WorkOrderNotFound;
        }

        var creditable = workOrder.CheckCredit();
        if (creditable.IsFailure)
        {
            return creditable.Error;
        }

        var revision = command.Revision!.Value;
        if (await LedgerRecords.RevisionAsync(db, command.ContractorId, cancellationToken) != revision)
        {
            return LedgerErrors.AccountChanged;
        }

        var entry = LedgerEntry.ForCredit(
            command.ContractorId, workOrder.Id, Money.Rial(command.Amount!.Value), command.Reason, revision + 1, clock.UtcNow);
        if (entry.IsFailure)
        {
            return entry.Error;
        }

        db.LedgerEntries.Add(entry.Value);
        await notices.EntryTypedAsync(entry.Value, workOrder.Number, cancellationToken);

        var saved = await LedgerRecords.SaveTypedAsync(db, command.ContractorId, revision, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return (await LedgerRecords.AccountAsync(db, command.ContractorId, cancellationToken))!;
    }
}
