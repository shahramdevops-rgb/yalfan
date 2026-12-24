using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.OpenProductionOrder;

/// <summary>
/// A new production order: one model and how many pieces to make of it, a number for each of its sizes
/// when it has sizes (ADR 0034, ADR 0080).
/// </summary>
public sealed record OpenProductionOrderCommand(Guid? ProductId, IReadOnlyList<OrderLineRequest>? Lines);

public sealed class OpenProductionOrderValidator : AbstractValidator<OpenProductionOrderCommand>
{
    public OpenProductionOrderValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty();
        RuleFor(command => command.Lines).Lines();
    }
}

internal sealed class OpenProductionOrderHandler(IAppDbContext db, IProductionOrderNumbers numbers, IClock clock)
    : ICommandHandler<OpenProductionOrderCommand, ProductionOrderDetails>
{
    public async Task<Result<ProductionOrderDetails>> Handle(OpenProductionOrderCommand command, CancellationToken cancellationToken)
    {
        var productId = command.ProductId!.Value;
        var pieces = ProductionOrderRules.Pieces(command.Lines);

        var productIsActive = await ProductionOrderRecords.ProductIsActiveAsync(db, productId, cancellationToken);
        if (productIsActive is null)
        {
            return ProductionErrors.ProductNotFound;
        }

        // Nothing new is made of a deactivated model (ADR 0023).
        if (productIsActive is false)
        {
            return ProductionErrors.ProductInactive;
        }

        var checkedSizes = await ProductionOrderRecords.CheckNewSizesAsync(
            db, productId, pieces.Select(each => each.SizeId).ToList(), cancellationToken);
        if (checkedSizes.IsFailure)
        {
            return checkedSizes.Error;
        }

        // Taken after every check that reads the database, so a refused request rarely uses up a
        // number (as for models, ADR 0016).
        var number = await numbers.NextAsync(cancellationToken);

        var opened = ProductionOrder.Open(number, productId, pieces, clock.UtcNow);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        db.ProductionOrders.Add(opened.Value);
        await db.SaveChangesAsync(cancellationToken);

        return await ProductionOrderRecords.DetailsAsync(db, opened.Value, clock.Today, cancellationToken);
    }
}
