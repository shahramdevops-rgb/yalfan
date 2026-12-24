using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetProductPrice;

/// <summary>
/// What the store sells a model for, in Rial, or null for none (task 11.5, ADR 0079). Every staff role may,
/// as for the store's switch (ADR 0060); the history tells the owner who and when.
/// <paramref name="Shown"/> is the price the page was showing, null for none: a save from a page that shows
/// another one than the model has now is refused, since a record that holds money never takes a change
/// unseen (Q.13).
/// </summary>
public sealed record SetProductPriceCommand(Guid Id, long? Amount, long? Shown);

public sealed class SetProductPriceValidator : AbstractValidator<SetProductPriceCommand>
{
    public SetProductPriceValidator()
    {
        // On the field, with the catalog's own codes, so the form points at the amount.
        RuleFor(command => command.Amount)
            .GreaterThan(0).WithErrorCode(CatalogErrors.PriceNotPositive.Code)
            .LessThanOrEqualTo(Product.MaxPrice).WithErrorCode(CatalogErrors.PriceTooLarge.Code);
    }
}

internal sealed class SetProductPriceHandler(IAppDbContext db) : ICommandHandler<SetProductPriceCommand, ProductDetails>
{
    public async Task<Result<ProductDetails>> Handle(SetProductPriceCommand command, CancellationToken cancellationToken)
    {
        var product = await ProductRecords.LoadAsync(db, command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        if (product.Price?.Amount != command.Shown)
        {
            return CatalogErrors.PriceChanged;
        }

        var priced = product.SetPrice(command.Amount is { } amount ? Money.Rial(amount) : null);
        if (priced.IsFailure)
        {
            return priced.Error;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A price removed between the question above and this save took its currency with it, and only
            // the changed column is written, so the table refuses the half left (ck_products_price): the page
            // is told what it would have been told a moment later. Anything else is a bug and is thrown.
            var now = await db.Products.AsNoTracking().SingleAsync(other => other.Id == command.Id, cancellationToken);
            if (now.Price?.Amount != command.Shown)
            {
                return CatalogErrors.PriceChanged;
            }

            throw;
        }

        return await ProductRecords.DetailsAsync(db, product, cancellationToken);
    }
}
