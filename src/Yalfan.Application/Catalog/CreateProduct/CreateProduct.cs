using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Catalog.CreateProduct;

/// <summary>
/// A new model with its sizes in one request, so a half-entered model is never saved (ADR 0082). <see cref="Sizes"/> empty or missing means the model has no sizes. The model
/// starts with the three inside parts almost every bag has (ADR 0033).
/// </summary>
public sealed record CreateProductCommand(
    string? Name,
    string? Description,
    Guid? CategoryId,
    IReadOnlyList<string?>? Sizes);

public sealed record CreateProductResponse(Guid Id, int Number);

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(command => command.Description).MaximumLength(Product.DescriptionMaxLength);
        RuleFor(command => command.CategoryId).NotEqual(Guid.Empty);

        RuleFor(command => command.Sizes).Must(sizes => sizes is null || sizes.Count <= Product.MaxSizes);
        RuleForEach(command => command.Sizes).NotEmpty().MaximumLength(ProductSize.NameMaxLength);
    }
}

internal sealed class CreateProductHandler(IAppDbContext db, IProductNumbers numbers, IClock clock)
    : ICommandHandler<CreateProductCommand, CreateProductResponse>
{
    public async Task<Result<CreateProductResponse>> Handle(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var category = await CatalogReferences.CheckCategoryAsync(db, command.CategoryId, cancellationToken);
        if (category.IsFailure)
        {
            return category.Error;
        }

        if (await CatalogReferences.ProductNameTakenAsync(db, PersianText.Normalize(command.Name), exceptId: null, cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        // Taken last, after every check that reads the database, so a refused request rarely
        // uses up a number.
        var number = await numbers.NextAsync(cancellationToken);

        var created = Product.Create(number, command.Name, command.Description, command.CategoryId, command.Sizes ?? [], clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var product = created.Value;
        db.Products.Add(product);

        // In the same save, so a model is never stored without them. Production's own rule makes
        // them; the catalog only asks for them (ARCHITECTURE.md 5).
        db.ProductParts.AddRange(ProductPart.WorkshopParts(product.Id));
        await db.SaveChangesAsync(cancellationToken);

        return new CreateProductResponse(product.Id, product.Number);
    }
}
