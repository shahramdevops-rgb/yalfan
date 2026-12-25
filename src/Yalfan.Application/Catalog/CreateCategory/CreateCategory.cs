using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.CreateCategory;

public sealed record CreateCategoryCommand(string? Name);

public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
    }
}

internal sealed class CreateCategoryHandler(IAppDbContext db, IStoreNumbers numbers) : ICommandHandler<CreateCategoryCommand, CatalogListItem>
{
    public async Task<Result<CatalogListItem>> Handle(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        var name = PersianText.Normalize(command.Name);

        // Checked here for a coded answer; the unique index stops a duplicate that slips past at
        // the same moment.
        if (await db.Categories.AnyAsync(x => x.Names.Any(t => t.Locale == Locale.Fa && t.Name == name), cancellationToken))
        {
            return CatalogErrors.NameTaken;
        }

        // Taken last, so a refused name rarely uses up a number.
        var created = Category.Create(await numbers.NextCategoryAsync(cancellationToken), command.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var category = created.Value;
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);

        return CatalogListItem.Of(category);
    }
}
