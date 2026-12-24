using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.TranslateProduct;

/// <summary>
/// A model's name and description, and its sizes' names, on the store's Arabic or English pages (task 11.5c,
/// ADR 0084), typed together in the store's part of its page. An empty one is taken off, the store then
/// showing the Persian; a size not sent keeps what it has. Every staff role may, as for the price.
/// </summary>
public sealed record TranslateProductCommand(
    Guid Id,
    string? Locale,
    string? Name,
    string? Description,
    IReadOnlyList<SizeTranslation>? Sizes);

public sealed record SizeTranslation(Guid Id, string? Name);

public sealed class TranslateProductValidator : AbstractValidator<TranslateProductCommand>
{
    public TranslateProductValidator()
    {
        // On each field, with the catalog's own codes, so the form points at the one mistyped.
        RuleFor(command => command.Name)
            .NotEmpty().When(command => !string.IsNullOrWhiteSpace(command.Description), ApplyConditionTo.CurrentValidator)
            .WithErrorCode(CatalogErrors.NameRequired.Code)
            .MaximumLength(Product.NameMaxLength).WithErrorCode(CatalogErrors.NameTooLong.Code)
            .Must(StoreLanguage.IsEnglish).When(IsEnglishAsked, ApplyConditionTo.CurrentValidator)
            .WithErrorCode(CatalogErrors.TextNotEnglish.Code);

        RuleFor(command => command.Description)
            .MaximumLength(Product.DescriptionMaxLength).WithErrorCode(CatalogErrors.DescriptionTooLong.Code)
            .Must(StoreLanguage.IsEnglish).When(IsEnglishAsked, ApplyConditionTo.CurrentValidator)
            .WithErrorCode(CatalogErrors.TextNotEnglish.Code);

        // Each size once: a request the panel never makes otherwise.
        RuleFor(command => command.Sizes).Must(sizes =>
            sizes is null
            || (sizes.Count <= Product.MaxSizes
                && sizes.All(size => size is not null)
                && sizes.Select(size => size.Id).Distinct().Count() == sizes.Count));

        RuleForEach(command => command.Sizes).ChildRules(size =>
            size.RuleFor(each => each.Name).MaximumLength(ProductSize.NameMaxLength).WithErrorCode(CatalogErrors.NameTooLong.Code));

        RuleForEach(command => command.Sizes)
            .ChildRules(size => size.RuleFor(each => each.Name).Must(StoreLanguage.IsEnglish).WithErrorCode(CatalogErrors.TextNotEnglish.Code))
            .When(IsEnglishAsked);
    }

    private static bool IsEnglishAsked(TranslateProductCommand command) => command.Locale == "en";
}

internal sealed class TranslateProductHandler(IAppDbContext db) : ICommandHandler<TranslateProductCommand, ProductDetails>
{
    public async Task<Result<ProductDetails>> Handle(TranslateProductCommand command, CancellationToken cancellationToken)
    {
        var locale = CatalogTranslations.LocaleFrom(command.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var product = await ProductRecords.LoadAsync(db, command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound;
        }

        var sizes = (command.Sizes ?? []).ToDictionary(size => size.Id, size => size.Name);
        var translated = product.Translate(locale.Value, command.Name, command.Description, sizes);
        if (translated.IsFailure)
        {
            return translated.Error;
        }

        if (product.TextIn(locale.Value) is { } text
            && await CatalogReferences.ProductTranslationTakenAsync(db, text.Name, locale.Value, product.Id, cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return await ProductRecords.DetailsAsync(db, product, cancellationToken);
    }
}
