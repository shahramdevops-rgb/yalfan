using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.TranslatePrint;

/// <summary>
/// The name of a print on the store's Arabic or English pages, or none when it is empty, the store then showing
/// the Persian (ADR 0084, ADR 0085). Every staff role may, as for its Persian name.
/// </summary>
public sealed record TranslatePrintCommand(Guid Id, string? Locale, string? Name);

public sealed class TranslatePrintValidator : AbstractValidator<TranslatePrintCommand>
{
    public TranslatePrintValidator()
    {
        RuleFor(command => command.Name).MaximumLength(Print.NameMaxLength);
    }
}

internal sealed class TranslatePrintHandler(IAppDbContext db) : ICommandHandler<TranslatePrintCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(TranslatePrintCommand command, CancellationToken cancellationToken)
    {
        var locale = CatalogTranslations.LocaleFrom(command.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var print = await db.Prints.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (print is null)
        {
            return CatalogErrors.PrintNotFound;
        }

        var translated = print.Translate(locale.Value, command.Name);
        if (translated.IsFailure)
        {
            return translated.Error;
        }

        var others = db.Prints.AsNoTracking().Where(x => x.Id != command.Id).SelectMany(x => x.Names);
        if (await CatalogTranslations.IsTakenAsync(others, print.NameIn(locale.Value), locale.Value, cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(print);
    }
}
