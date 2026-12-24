using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetMeasures;

/// <summary>
/// How large a bag is, in centimetres, for the store (task 11.5b, ADR 0081): of one of the model's sizes, or
/// of the model itself (<paramref name="SizeId"/> null) when it has none. All four are sent, an empty one
/// taking what was there off. Every staff role may, as for the price; the last save wins, as on the lists,
/// since nothing is owed or paid by a measure.
/// </summary>
public sealed record SetMeasuresCommand(Guid ProductId, Guid? SizeId, int? Width, int? Height, int? Depth, int? Strap);

public sealed class SetMeasuresValidator : AbstractValidator<SetMeasuresCommand>
{
    public SetMeasuresValidator()
    {
        // On each field, with the catalog's own code, so the form points at the one mistyped.
        RuleFor(command => command.Width).InclusiveBetween(1, BagMeasures.MaxCentimetres).WithErrorCode(CatalogErrors.MeasureOutOfRange.Code);
        RuleFor(command => command.Height).InclusiveBetween(1, BagMeasures.MaxCentimetres).WithErrorCode(CatalogErrors.MeasureOutOfRange.Code);
        RuleFor(command => command.Depth).InclusiveBetween(1, BagMeasures.MaxCentimetres).WithErrorCode(CatalogErrors.MeasureOutOfRange.Code);
        RuleFor(command => command.Strap).InclusiveBetween(1, BagMeasures.MaxCentimetres).WithErrorCode(CatalogErrors.MeasureOutOfRange.Code);
    }
}

internal sealed class SetMeasuresHandler(IAppDbContext db) : ICommandHandler<SetMeasuresCommand, ProductDetails>
{
    public async Task<Result<ProductDetails>> Handle(SetMeasuresCommand command, CancellationToken cancellationToken)
    {
        var measures = BagMeasures.Create(command.Width, command.Height, command.Depth, command.Strap);
        if (measures.IsFailure)
        {
            return measures.Error;
        }

        var product = await ProductRecords.LoadAsync(db, command.ProductId, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var measured = product.SetMeasures(command.SizeId, measures.Value);
        if (measured.IsFailure)
        {
            return measured.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return await ProductRecords.DetailsAsync(db, product, cancellationToken);
    }
}
