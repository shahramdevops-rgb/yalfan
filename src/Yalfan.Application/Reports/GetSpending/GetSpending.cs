using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Reports.GetSpending;

/// <summary>
/// What the workshop's money went on from one day to another, both counted (task 7.3b, ADR 0096). The days are the
/// caller's, because a month is a Jalali one and the calendar is the panel's choice (ADR 0005).
/// </summary>
public sealed record GetSpendingQuery(DateOnly? From, DateOnly? To);

public sealed class GetSpendingValidator : AbstractValidator<GetSpendingQuery>
{
    /// <summary>A leap year: the longest stretch anyone asks the cost of, and a bound against a mistyped one.</summary>
    public const int MaxDays = 366;

    public GetSpendingValidator()
    {
        RuleFor(query => query.From).NotNull();
        RuleFor(query => query.To).NotNull();
        RuleFor(query => query.To)
            .Must((query, to) => to >= query.From && to.Value.DayNumber - query.From.Value.DayNumber < MaxDays)
            .When(query => query.From is not null && query.To is not null);
    }
}

/// <summary>
/// What was spent, in Rial and positive, by the day the money went and not the day it was typed.
/// <see cref="Total"/> is what the workshop spent: the contractors' payments, the categories and what names none, and not
/// what the owner took for himself, a category of its own kind among <see cref="Categories"/>.
/// </summary>
/// <param name="RecordedSince">
/// The day the first of the workshop's accounts was added, before which nothing but the contractors' payments was written;
/// null while there is none. A figure of an earlier day would read as nothing spent.
/// </param>
/// <param name="Contractors">The advances and the payments sent to the contractors.</param>
/// <param name="Categories">Those something was spent on, the most first.</param>
/// <param name="Uncategorised">What was typed before there were categories, in words alone (ADR 0096 point 7).</param>
public sealed record Spending(
    DateOnly? RecordedSince, long Contractors, IReadOnlyList<CategorySpending> Categories, long Uncategorised, long Total);

/// <summary>What was spent on one category, under the name it has now.</summary>
public sealed record CategorySpending(Guid Id, string Name, ExpenseCategoryKind Kind, long Amount);

/// <summary>
/// Added up in the database, stored nowhere. A row that takes another back is of the same category and day with the amount
/// negated (ADR 0093 point 4), so what was taken back leaves nothing, in the month it was written for.
/// <para>
/// The contractors' payments are read from their own accounts and not from the workshop's rows: one sent before its
/// account was added is there alone (ADR 0093 point 28), and it was paid all the same. The workshop's row of a payment is
/// left out, so none is counted twice. Money moved between two accounts is no spending, and money that came in lowers none.
/// One moved to an account before that one was added is typed as money that went out (ADR 0093 point 21), and no row tells
/// it from an expense: it is counted (ADR 0096 point 13).
/// </para>
/// </summary>
internal sealed class GetSpendingHandler(IAppDbContext db) : IQueryHandler<GetSpendingQuery, Spending>
{
    public async Task<Result<Spending>> Handle(GetSpendingQuery query, CancellationToken cancellationToken)
    {
        var from = query.From!.Value;
        var to = query.To!.Value;

        var spent = await db.MoneyMovements.AsNoTracking()
            .Where(movement => movement.Kind == MoneyMovementKind.Out && movement.OccurredOn >= from && movement.OccurredOn <= to)
            .GroupBy(movement => movement.ExpenseCategoryId)
            .Select(rows => new { CategoryId = rows.Key, Amount = -rows.Sum(row => row.Amount.Amount) })
            .Where(rows => rows.Amount != 0)
            .ToListAsync(cancellationToken);

        // The entry that takes a payment back names no transfer (ADR 0039 point 5), so a payment counts while nothing took
        // it back.
        var contractors = await db.LedgerEntries.AsNoTracking()
            .Where(entry => !db.LedgerEntries.Any(back => back.ReversesId == entry.Id))
            .Join(
                db.BankTransfers.Where(transfer => transfer.PaidOn >= from && transfer.PaidOn <= to),
                entry => entry.BankTransferId,
                transfer => transfer.Id,
                (entry, transfer) => entry.Amount.Amount)
            .SumAsync(amount => -amount, cancellationToken);

        var ids = spent.Where(rows => rows.CategoryId is not null).Select(rows => rows.CategoryId!.Value).ToList();
        var categories = await db.ExpenseCategories.AsNoTracking()
            .Where(category => ids.Contains(category.Id))
            .OrderBy(category => category.Name)
            .Select(category => new { category.Id, category.Name, category.Kind })
            .ToListAsync(cancellationToken);
        var byCategory = categories
            .Select(category => new CategorySpending(
                category.Id, category.Name, category.Kind, spent.Single(rows => rows.CategoryId == category.Id).Amount))
            .OrderByDescending(category => category.Amount)
            .ToList();

        var uncategorised = spent.Where(rows => rows.CategoryId is null).Sum(rows => rows.Amount);
        var recordedSince = await db.MoneyAccounts.MinAsync(account => (DateOnly?)account.OpenedOn, cancellationToken);

        return new Spending(
            recordedSince,
            contractors,
            byCategory,
            uncategorised,
            contractors + uncategorised + byCategory.Where(category => category.Kind != ExpenseCategoryKind.Personal).Sum(category => category.Amount));
    }
}
