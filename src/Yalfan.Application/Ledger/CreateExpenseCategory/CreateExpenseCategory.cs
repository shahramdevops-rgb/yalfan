using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger.CreateExpenseCategory;

/// <summary>One more kind of spending in the list (task 7.3, ADR 0096), always an expense of the workshop.</summary>
public sealed record CreateExpenseCategoryCommand(string? Name);

public sealed class CreateExpenseCategoryValidator : AbstractValidator<CreateExpenseCategoryCommand>
{
    public CreateExpenseCategoryValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ExpenseCategory.NameMaxLength);
    }
}

internal sealed class CreateExpenseCategoryHandler(IAppDbContext db)
    : ICommandHandler<CreateExpenseCategoryCommand, ExpenseCategoryDetails>
{
    public async Task<Result<ExpenseCategoryDetails>> Handle(CreateExpenseCategoryCommand command, CancellationToken cancellationToken)
    {
        var created = ExpenseCategory.Create(command.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await ExpenseCategoryNames.TakenAsync(db, created.Value, cancellationToken))
        {
            return ExpenseCategoryErrors.NameTaken;
        }

        db.ExpenseCategories.Add(created.Value);
        await db.SaveChangesAsync(cancellationToken);

        return ExpenseCategoryDetails.Of(created.Value);
    }
}
