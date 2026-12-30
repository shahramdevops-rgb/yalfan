using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Catalog;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Sales;

namespace Yalfan.Application.Sales.SetPostCharge;

/// <summary>
/// What the post costs a buyer of the store, in Rial, and from what purchase on it is free, or null for never (task 12.2, ADR
/// 0100). Every staff role may, as for a model's price (ADR 0079). <paramref name="Revision"/> is the one the page was showing.
/// It answers the panel's whole page, as each change made on it does.
/// </summary>
public sealed record SetPostChargeCommand(long? Price, long? FreeFrom, int? Revision);

public sealed class SetPostChargeValidator : AbstractValidator<SetPostChargeCommand>
{
    public SetPostChargeValidator()
    {
        RuleFor(command => command.Price)
            .NotNull()
            .GreaterThan(0).WithErrorCode(SalesErrors.PostChargeNotPositive.Code)
            .LessThanOrEqualTo(PostCharge.MaxAmount).WithErrorCode(SalesErrors.PostChargeTooLarge.Code);
        RuleFor(command => command.FreeFrom)
            .GreaterThan(0).WithErrorCode(SalesErrors.PostChargeNotPositive.Code)
            .LessThanOrEqualTo(PostCharge.MaxAmount).WithErrorCode(SalesErrors.PostChargeTooLarge.Code);
        RuleFor(command => command.Revision).NotNull();
    }
}

internal sealed class SetPostChargeHandler(IAppDbContext db) : ICommandHandler<SetPostChargeCommand, StorePageDetails>
{
    public async Task<Result<StorePageDetails>> Handle(SetPostChargeCommand command, CancellationToken cancellationToken)
    {
        var charge = await db.PostCharges.SingleAsync(cancellationToken);
        var changed = charge.Change(
            command.Revision!.Value,
            Money.Rial(command.Price!.Value),
            command.FreeFrom is { } freeFrom ? Money.Rial(freeFrom) : null);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another's save in the same moment.
            return SalesErrors.PostChargeChanged;
        }

        return await StorePagePlaces.ReadAsync(db, cancellationToken);
    }
}
