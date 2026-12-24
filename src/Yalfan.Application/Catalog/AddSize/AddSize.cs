using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.AddSize;

/// <summary>
/// One more size for an existing model (decided 1405/09/03, ADR 0023). From then on an order of a model
/// that had none asks how many of each size (ADR 0080).
/// </summary>
public sealed record AddSizeCommand(Guid ProductId, string? Name);

public sealed class AddSizeValidator : AbstractValidator<AddSizeCommand>
{
    public AddSizeValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ProductSize.NameMaxLength);
    }
}

internal sealed class AddSizeHandler(IAppDbContext db) : ICommandHandler<AddSizeCommand, ProductDetails>
{
    public async Task<Result<ProductDetails>> Handle(AddSizeCommand command, CancellationToken cancellationToken)
    {
        var product = await ProductRecords.LoadAsync(db, command.ProductId, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var added = product.AddSize(command.Name);
        if (added.IsFailure)
        {
            return added.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return await ProductRecords.DetailsAsync(db, product, cancellationToken);
    }
}
