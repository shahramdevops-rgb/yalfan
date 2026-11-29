using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.AddPieceRate;

/// <summary>
/// A new entry in the rate card: the pay for one piece of one of a model's outside parts, in
/// Rial, from a start date on (ADR 0021, ADR 0033). The start date may be in the past or the
/// future. Entering a rate with the start date of an existing entry corrects that entry; the old
/// one stays, replaced. The part is reached only through its own model.
/// </summary>
public sealed record AddPieceRateCommand(Guid? ProductId, Guid? PartId, long? Amount, DateOnly? StartsOn);

public sealed class AddPieceRateValidator : AbstractValidator<AddPieceRateCommand>
{
    public AddPieceRateValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty();
        RuleFor(command => command.PartId).NotEmpty();
        RuleFor(command => command.Amount).NotNull().GreaterThan(0);
        RuleFor(command => command.StartsOn).NotNull();
    }
}

/// <summary>
/// No stale-page check (Q.13): a rate is always a new entry and never overwrites another, so two
/// users entering rates at once both stay in the history, and the start dates decide.
/// </summary>
internal sealed class AddPieceRateHandler(IAppDbContext db, IClock clock)
    : ICommandHandler<AddPieceRateCommand, PieceRateEntry>
{
    public async Task<Result<PieceRateEntry>> Handle(AddPieceRateCommand command, CancellationToken cancellationToken)
    {
        var productId = command.ProductId!.Value;
        var partId = command.PartId!.Value;

        var productIsActive = await ModelParts.ProductIsActiveAsync(db, productId, cancellationToken);
        if (productIsActive is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        // Nothing new is given out for a deactivated model; its old rates stay (ADR 0023).
        if (productIsActive is false)
        {
            return ProductionErrors.ProductInactive;
        }

        // Another model's part is not found, as everywhere a part is reached (ADR 0033).
        var part = await db.ProductParts.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == partId && p.ProductId == productId, cancellationToken);
        if (part is null)
        {
            return ProductionErrors.PartNotFound;
        }

        // An inside part and a switched-off one are refused by the Domain.
        var created = PieceRate.Create(part, Money.Rial(command.Amount!.Value), command.StartsOn!.Value, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var rate = created.Value;
        db.PieceRates.Add(rate);
        await db.SaveChangesAsync(cancellationToken);

        return PieceRateEntry.Of(rate, isReplaced: false);
    }
}
