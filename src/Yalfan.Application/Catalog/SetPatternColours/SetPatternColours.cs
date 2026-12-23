using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.SetPatternColours;

/// <summary>
/// The colours of one of a model's bags in the store as the operator left them, where its first photo's guess
/// was wrong (task 11.4j, ADR 0071): the whole list, most first, at most three. Kept apart from the guess, so a
/// new guess never undoes it; the guess's own colours again are no correction.
/// </summary>
public sealed record SetPatternColoursCommand(Guid ProductId, Guid PatternId, IReadOnlyList<ColourFamily>? Colours);

public sealed class SetPatternColoursValidator : AbstractValidator<SetPatternColoursCommand>
{
    public SetPatternColoursValidator()
    {
        // Empty is allowed: none of the thirteen. Missing is a request made wrong.
        RuleFor(command => command.Colours).NotNull();
    }
}

internal sealed class SetPatternColoursHandler(IAppDbContext db) : ICommandHandler<SetPatternColoursCommand, IReadOnlyList<PatternDetails>>
{
    public async Task<Result<IReadOnlyList<PatternDetails>>> Handle(SetPatternColoursCommand command, CancellationToken cancellationToken)
    {
        var (productId, patternId, colours) = command;

        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return CatalogErrors.ProductNotFound;
        }

        var pattern = await ModelPatterns.FindAsync(db, productId, patternId, cancellationToken);
        if (pattern is null)
        {
            return CatalogErrors.PatternNotFound;
        }

        // The guess of the photo first now, which another user may have dragged there meanwhile: the
        // operator's colours are compared with what the bag would show without them. Its last photo taken
        // off since it was found takes the bag with it.
        var photos = await ModelPatterns.LoadPhotosAsync(db, pattern.Id, cancellationToken);
        if (photos.Count == 0)
        {
            return CatalogErrors.PatternNotFound;
        }

        var chosen = pattern.ChooseColours(colours!, ModelPatterns.GuessOf(photos));
        if (chosen.IsFailure)
        {
            return chosen.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelPatterns.InOrderAsync(db, productId, cancellationToken));
    }
}
