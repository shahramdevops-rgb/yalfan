using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.TranslateFabric;

/// <summary>
/// The name of a fabric on the store's Arabic or English pages, or none when it is empty, the store then showing
/// the Persian (task 11.5c, ADR 0084). Every staff role may, as for its Persian name.
/// </summary>
public sealed record TranslateFabricCommand(Guid Id, string? Locale, string? Name);

public sealed class TranslateFabricValidator : AbstractValidator<TranslateFabricCommand>
{
    public TranslateFabricValidator()
    {
        RuleFor(command => command.Name).MaximumLength(Fabric.NameMaxLength);
    }
}

internal sealed class TranslateFabricHandler(IAppDbContext db) : ICommandHandler<TranslateFabricCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(TranslateFabricCommand command, CancellationToken cancellationToken)
    {
        var locale = CatalogTranslations.LocaleFrom(command.Locale);
        if (locale.IsFailure)
        {
            return locale.Error;
        }

        var fabric = await db.Fabrics.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (fabric is null)
        {
            return CatalogErrors.FabricNotFound;
        }

        var translated = fabric.Translate(locale.Value, command.Name);
        if (translated.IsFailure)
        {
            return translated.Error;
        }

        var others = db.Fabrics.AsNoTracking().Where(x => x.Id != command.Id).SelectMany(x => x.Names);
        if (await CatalogTranslations.IsTakenAsync(others, fabric.NameIn(locale.Value), locale.Value, cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(fabric);
    }
}
