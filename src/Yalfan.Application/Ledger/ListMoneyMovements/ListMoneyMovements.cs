using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.ListMoneyMovements;

/// <summary>
/// The rows of an account, the one written last first (task 7.1, ADR 0093). In pages, unlike a contractor's account,
/// because every payment, expense and sale is to be a row of a bank account.
/// </summary>
public sealed record ListMoneyMovementsQuery(Guid AccountId, int? Page, int? PageSize);

public sealed class ListMoneyMovementsValidator : AbstractValidator<ListMoneyMovementsQuery>
{
    public ListMoneyMovementsValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class ListMoneyMovementsHandler(IAppDbContext db) : IQueryHandler<ListMoneyMovementsQuery, PagedList<MoneyMovementDetails>>
{
    public async Task<Result<PagedList<MoneyMovementDetails>>> Handle(ListMoneyMovementsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.MoneyAccounts.AnyAsync(account => account.Id == query.AccountId, cancellationToken))
        {
            return MoneyAccountErrors.NotFound;
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? Paging.DefaultPageSize;

        var movements = db.MoneyMovements.AsNoTracking().Where(movement => movement.AccountId == query.AccountId);
        var totalCount = await movements.CountAsync(cancellationToken);

        // The number is unique in the account, so the pages are stable.
        var rows = await movements
            .OrderByDescending(movement => movement.Number)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // The row that took one back may be on another page than it.
        var ids = rows.Select(row => row.Id).ToList();
        var reversedBy = await db.MoneyMovements.AsNoTracking()
            .Where(movement => movement.ReversesId != null && ids.Contains(movement.ReversesId.Value))
            .Select(movement => new { movement.Id, Reverses = movement.ReversesId!.Value })
            .ToDictionaryAsync(movement => movement.Reverses, movement => movement.Id, cancellationToken);

        var otherIds = rows.Where(row => row.OtherAccountId is not null).Select(row => row.OtherAccountId!.Value).Distinct().ToList();
        var others = await db.MoneyAccounts.AsNoTracking()
            .Where(account => otherIds.Contains(account.Id))
            .Select(account => new OtherMoneyAccount(account.Id, account.Name))
            .ToDictionaryAsync(account => account.Id, cancellationToken);

        var items = rows
            .Select(row => new MoneyMovementDetails(
                row.Id,
                row.Number,
                row.Kind,
                row.Amount.Amount,
                row.OccurredOn,
                row.RecordedAt,
                row.Reason,
                row.OtherAccountId is { } other ? others[other] : null,
                row.ReversesId,
                reversedBy.TryGetValue(row.Id, out var by) ? by : null))
            .ToList();

        return new PagedList<MoneyMovementDetails>(items, totalCount, page, pageSize);
    }
}
