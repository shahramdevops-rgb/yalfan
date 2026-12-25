using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.CreatePrint;

public sealed record CreatePrintCommand(string? Name);

public sealed class CreatePrintValidator : AbstractValidator<CreatePrintCommand>
{
    public CreatePrintValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Print.NameMaxLength);
    }
}

internal sealed class CreatePrintHandler(IAppDbContext db, IStoreNumbers numbers) : ICommandHandler<CreatePrintCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(CreatePrintCommand command, CancellationToken cancellationToken)
    {
        var name = PersianText.Normalize(command.Name);

        // Checked here for a coded answer; the unique index stops a duplicate that slips past at
        // the same moment.
        if (await db.Prints.AnyAsync(x => x.Names.Any(t => t.Locale == Locale.Fa && t.Name == name), cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        // Taken last, so a refused name rarely uses up a number.
        var created = Print.Create(await numbers.NextPrintAsync(cancellationToken), command.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var print = created.Value;
        db.Prints.Add(print);
        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(print);
    }
}
