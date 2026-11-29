using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.SearchProductionOrders;

/// <summary>
/// Production orders, one page at a time: the open ones first, then the closed ones, each newest
/// first, because the day's work is the open orders and the list needs no filter to show them
/// (ADR 0034). A search finds an order by its number, or by its model's number or name.
/// </summary>
public sealed record SearchProductionOrdersQuery(string? Search, int? Page, int? PageSize);

public sealed record ProductionOrderListItem(
    Guid Id,
    int Number,
    OrderModel Product,
    int TotalQuantity,
    int BagCount,
    DateOnly? DueOn,
    ProductionOrderStatus Status);

public sealed class SearchProductionOrdersValidator : AbstractValidator<SearchProductionOrdersQuery>
{
    public const int SearchMaxLength = 100;

    public SearchProductionOrdersValidator()
    {
        RuleFor(query => query.Search).MaximumLength(SearchMaxLength);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class SearchProductionOrdersHandler(IAppDbContext db)
    : IQueryHandler<SearchProductionOrdersQuery, PagedList<ProductionOrderListItem>>
{
    public async Task<Result<PagedList<ProductionOrderListItem>>> Handle(
        SearchProductionOrdersQuery query,
        CancellationToken cancellationToken)
    {
        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? Paging.DefaultPageSize;

        var orders = db.ProductionOrders.AsNoTracking();

        var term = PersianText.Normalize(query.Search);
        if (term.Length > 0)
        {
            // "۱۲" typed on a Persian keyboard finds order 12 and model 12, as the models' search does.
            var number = int.TryParse(Digits.ToLatin(term), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : -1;

            orders = orders.Where(order =>
                order.Number == number
                || db.Products.Any(product => product.Id == order.ProductId
                    && (product.Number == number
                        || product.Translations.Any(t => t.Locale == Locale.Fa && t.Name.Contains(term)))));
        }

        var totalCount = await orders.CountAsync(cancellationToken);

        var rows = await orders
            .OrderBy(order => order.Status == ProductionOrderStatus.Closed)
            .ThenByDescending(order => order.Number)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new
            {
                order.Id,
                order.Number,
                order.ProductId,
                TotalQuantity = order.Lines.Sum(line => line.Quantity),
                BagCount = order.Lines.Count,
                order.DueOn,
                order.Status,
            })
            .ToListAsync(cancellationToken);

        var productIds = rows.Select(row => row.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new OrderModel(
                product.Id,
                product.Number,
                product.Translations.Where(t => t.Locale == Locale.Fa).Select(t => t.Name).First(),
                product.IsActive))
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        var items = rows
            .Select(row => new ProductionOrderListItem(
                row.Id,
                row.Number,
                products[row.ProductId],
                row.TotalQuantity,
                row.BagCount,
                row.DueOn,
                row.Status))
            .ToList();

        return new PagedList<ProductionOrderListItem>(items, totalCount, page, pageSize);
    }
}
