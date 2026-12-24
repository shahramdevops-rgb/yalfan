using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.ListPrints;

public sealed record ListPrintsQuery;

/// <summary>
/// Every print, active or not, in the order they were added. The panel sorts by name itself,
/// with Persian alphabetical order, which the database's default collation does not have, and
/// its pickers leave the inactive ones out (ADR 0022).
/// </summary>
internal sealed class ListPrintsHandler(IAppDbContext db) : IQueryHandler<ListPrintsQuery, IReadOnlyList<CatalogListItem>>
{
    public async Task<Result<IReadOnlyList<CatalogListItem>>> Handle(ListPrintsQuery query, CancellationToken cancellationToken)
    {
        var prints = await db.Prints.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken);

        return prints.Select(x => CatalogListItem.Of(x)).ToList();
    }
}
