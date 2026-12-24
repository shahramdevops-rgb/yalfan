using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.TranslateCategory;

/// <summary>
/// The name of a category on the store's Arabic or English pages, or none when it is empty, the store then showing
/// the Persian (task 11.5c, ADR 0084). Every staff role may, as for its Persian name.
/// </summary>
public sealed record TranslateCategoryCommand(Guid Id, string? Locale, string? Name);

public sealed class TranslateCategoryValidator : AbstractValidator<TranslateCategoryCommand>
{
    public TranslateCategoryValidator()
    {
        RuleFor(command => command.Name).MaximumLength(Category.NameMaxLength);
    }
}

internal sealed class TranslateCategoryHandler(IAppDbContext db) : ICommandHandler<TranslateCategoryCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(TranslateCategoryCommand command, CancellationToken cancellationToken)
    {
        var locale = CatalogTranslations.LocaleFrom(command.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var category = await db.Categories.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (category is null)
        {
            return CatalogErrors.CategoryNotFound;
        }

        var translated = category.Translate(locale.Value, command.Name);
        if (translated.IsFailure)
        {
            return translated.Error;
        }

        var others = db.Categories.AsNoTracking().Where(x => x.Id != command.Id).SelectMany(x => x.Names);
        if (await CatalogTranslations.IsTakenAsync(others, category.NameIn(locale.Value), locale.Value, cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(category);
    }
}
