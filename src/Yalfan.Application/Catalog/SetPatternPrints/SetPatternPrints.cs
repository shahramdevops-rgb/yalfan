using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetPatternPrints;

/// <summary>
/// The prints a buyer finds one of a model's bags in the store by, «پلنگی», «گلیم», picked from the shared list:
/// all of them as the operator left them, at most three, or none (task 11.5d, ADR 0085).
/// </summary>
public sealed record SetPatternPrintsCommand(Guid ProductId, Guid PatternId, IReadOnlyList<Guid>? PrintIds);

public sealed class SetPatternPrintsValidator : AbstractValidator<SetPatternPrintsCommand>
{
    public SetPatternPrintsValidator()
    {
        // Empty is allowed: none. Missing is a request made wrong.
        RuleFor(command => command.PrintIds).NotNull();
    }
}

internal sealed class SetPatternPrintsHandler(IAppDbContext db) : ICommandHandler<SetPatternPrintsCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(SetPatternPrintsCommand command, CancellationToken cancellationToken)
    {
        var (productId, patternId, asked) = command;
        var printIds = asked!.Distinct().ToList();

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var pattern = await ModelPatterns.FindAsync(db, productId, patternId, cancellationToken);
        if (pattern is null)
        {
            return CatalogErrors.PatternNotFound;
        }

        // A print chosen anew must be on the list and switched on (ADR 0022); one the bag has stays when it
        // has been switched off since, as its fabric does.
        var added = printIds.Except(pattern.PrintIds).ToList();
        var set = pattern.SetPrints(printIds);
        if (set.IsFailure)
        {
            return set.Error;
        }

        var found = await db.Prints.AsNoTracking()
            .Where(print => added.Contains(print.Id))
            .Select(print => new { print.Id, print.IsActive })
            .ToListAsync(cancellationToken);
        if (found.Count < added.Count)
        {
            return CatalogErrors.PrintNotFound;
        }

        if (found.Any(print => !print.IsActive))
        {
            return CatalogErrors.PrintInactive;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPatterns.InOrderAsync(db, productId, cancellationToken));
    }
}
