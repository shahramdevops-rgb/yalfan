using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetPrintActive;

/// <summary>
/// Deactivates a print, or activates it again. Inactive, it is left out of the pickers and of the store's
/// filter and search; the bags that have it keep it, and are found by it again once it is back on (ADR 0085).
/// </summary>
public sealed record SetPrintActiveCommand(Guid Id, bool IsActive);

internal sealed class SetPrintActiveHandler(IAppDbContext db) : ICommandHandler<SetPrintActiveCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(SetPrintActiveCommand command, CancellationToken cancellationToken)
    {
        var print = await db.Prints.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (print is null)
        {
            return CatalogErrors.PrintNotFound;
        }

        if (command.IsActive)
        {
            print.Activate();
        }
        else
        {
            print.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(print);
    }
}
