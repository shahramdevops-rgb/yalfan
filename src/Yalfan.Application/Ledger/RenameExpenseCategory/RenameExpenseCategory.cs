using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.RenameExpenseCategory;

/// <summary>
/// A category's name put right (task 7.3, ADR 0096). The last save stands, as in the other lists (Q.13), and the rows that
/// name it show the new name, since it is the same category.
/// </summary>
public sealed record RenameExpenseCategoryCommand(Guid Id, string? Name);

public sealed class RenameExpenseCategoryValidator : AbstractValidator<RenameExpenseCategoryCommand>
{
    public RenameExpenseCategoryValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ExpenseCategory.NameMaxLength);
    }
}

internal sealed class RenameExpenseCategoryHandler(IAppDbContext db)
    : ICommandHandler<RenameExpenseCategoryCommand, ExpenseCategoryDetails>
{
    public async Task<Result<ExpenseCategoryDetails>> Handle(RenameExpenseCategoryCommand command, CancellationToken cancellationToken)
    {
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
        if (category is null)
        {
            return ExpenseCategoryErrors.NotFound;
        }

        var renamed = category.Rename(command.Name);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        if (await ExpenseCategoryNames.TakenAsync(db, category, cancellationToken))
        {
            return ExpenseCategoryErrors.NameTaken;
        }

        await db.SaveChangesAsync(cancellationToken);

        return ExpenseCategoryDetails.Of(category);
    }
}
