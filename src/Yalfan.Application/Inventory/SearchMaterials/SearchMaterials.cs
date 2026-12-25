using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Domain.Common;
using Yalfan.Domain.Inventory;

namespace Yalfan.Application.Inventory.SearchMaterials;

/// <summary>
/// Materials found by part of the name, in Persian alphabetical order, one page at a time, each with what there is of
/// it (task 6.2).
/// <paramref name="IsActive"/> narrows the list to those in use or those switched off; empty lists both.
/// </summary>
public sealed record SearchMaterialsQuery(string? Search, bool? IsActive, int? Page, int? PageSize);

public sealed class SearchMaterialsValidator : AbstractValidator<SearchMaterialsQuery>
{
    public SearchMaterialsValidator()
    {
        RuleFor(query => query.Search).MaximumLength(Material.NameMaxLength);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class SearchMaterialsHandler(IAppDbContext db)
    : IQueryHandler<SearchMaterialsQuery, PagedList<MaterialInStock>>
{
    public async Task<Result<PagedList<MaterialInStock>>> Handle(SearchMaterialsQuery query, CancellationToken cancellationToken)
    {
        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? Paging.DefaultPageSize;

        var materials = db.Materials.AsNoTracking();

        if (query.IsActive is { } isActive)
        {
            materials = materials.Where(material => material.IsActive == isActive);
        }

        var term = Material.NormalizeName(query.Search);
        if (term.Length > 0)
        {
            materials = materials.Where(material => material.Name.Contains(term));
        }

        var totalCount = await materials.CountAsync(cancellationToken);

        // The name column sorts in Persian alphabetical order (its collation), and is unique, so the pages are stable.
        var found = await materials
            .OrderBy(material => material.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = (await StockRecords.WithStockAsync(db, found, cancellationToken))
            .Select(each => MaterialInStock.Of(each.Material, each.Stock))
            .ToList();

        return new PagedList<MaterialInStock>(items, totalCount, page, pageSize);
    }
}
