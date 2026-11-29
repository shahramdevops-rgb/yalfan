using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.GetPieceRateHistory;

/// <summary>
/// Every rate ever entered for one model, or for one of its parts when
/// <paramref name="PartId"/> is given: past, current, future and replaced (ADR 0021).
/// </summary>
public sealed record GetPieceRateHistoryQuery(Guid? ProductId, Guid? PartId);

public sealed class GetPieceRateHistoryValidator : AbstractValidator<GetPieceRateHistoryQuery>
{
    public GetPieceRateHistoryValidator()
    {
        RuleFor(query => query.ProductId).NotEmpty();
    }
}

/// <summary>
/// Grouped by part in the order of the model's page, and within a part the newest first: the
/// latest start date, then the latest entry. No paging: a model has a few entries per part a year.
/// </summary>
internal sealed class GetPieceRateHistoryHandler(IAppDbContext db)
    : IQueryHandler<GetPieceRateHistoryQuery, IReadOnlyList<PieceRateEntry>>
{
    public async Task<Result<IReadOnlyList<PieceRateEntry>>> Handle(
        GetPieceRateHistoryQuery query,
        CancellationToken cancellationToken)
    {
        var productId = query.ProductId!.Value;

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return ProductionErrors.ProductNotFound;
        }

        // Another model's part, or an inside one, has no rates of this model.
        var parts = await PieceRateLookups.OutsidePartsAsync(db, productId, cancellationToken);
        if (query.PartId is { } partId && parts.All(part => part.Id != partId))
        {
            return ProductionErrors.PartNotFound;
        }

        var partIds = parts
            .Select(part => part.Id)
            .Where(id => query.PartId == null || id == query.PartId)
            .ToList();
        var entries = await db.PieceRates.AsNoTracking()
            .Where(rate => partIds.Contains(rate.PartId))
            .ToListAsync(cancellationToken);

        var history = partIds
            .SelectMany(id => RateCard.NewestFirst(entries.Where(entry => entry.PartId == id))
                .Select(entry => PieceRateEntry.Of(entry, RateCard.IsReplaced(entry, entries))))
            .ToList();

        return history;
    }
}
