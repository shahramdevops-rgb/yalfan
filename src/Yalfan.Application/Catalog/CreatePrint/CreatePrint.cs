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

internal sealed class CreatePrintHandler(IAppDbContext db) : ICommandHandler<CreatePrintCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(CreatePrintCommand command, CancellationToken cancellationToken)
    {
        var created = Print.Create(command.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var print = created.Value;
        var name = print.PersianName;

        // Checked here for a coded answer; the unique index stops a duplicate that slips past at
        // the same moment.
        if (await db.Prints.AnyAsync(x => x.Names.Any(t => t.Locale == Locale.Fa && t.Name == name), cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        db.Prints.Add(print);
        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(print);
    }
}
