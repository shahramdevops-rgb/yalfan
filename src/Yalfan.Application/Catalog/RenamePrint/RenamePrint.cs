using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.RenamePrint;

public sealed record RenamePrintCommand(Guid Id, string? Name);

public sealed class RenamePrintValidator : AbstractValidator<RenamePrintCommand>
{
    public RenamePrintValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Print.NameMaxLength);
    }
}

internal sealed class RenamePrintHandler(IAppDbContext db) : ICommandHandler<RenamePrintCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(RenamePrintCommand command, CancellationToken cancellationToken)
    {
        var print = await db.Prints.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (print is null)
        {
            return CatalogErrors.PrintNotFound;
        }

        var renamed = print.Rename(command.Name);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        var name = print.PersianName;
        if (await db.Prints.AnyAsync(
                x => x.Id != command.Id && x.Names.Any(t => t.Locale == Locale.Fa && t.Name == name),
                cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(print);
    }
}
