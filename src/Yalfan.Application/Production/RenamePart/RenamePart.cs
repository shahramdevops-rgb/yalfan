using FluentValidation;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Common;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production.RenamePart;

/// <summary>Corrects the name of a part; it stays unique among the model's active parts (ADR 0033).</summary>
public sealed record RenamePartCommand(Guid ProductId, Guid PartId, string? Name);

public sealed class RenamePartValidator : AbstractValidator<RenamePartCommand>
{
    public RenamePartValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ProductPart.NameMaxLength);
    }
}

internal sealed class RenamePartHandler(IAppDbContext db) : ICommandHandler<RenamePartCommand, IReadOnlyList<PartSummary>>
{
    public async Task<Result<IReadOnlyList<PartSummary>>> Handle(RenamePartCommand command, CancellationToken cancellationToken)
    {
        var parts = await ModelParts.LoadAsync(db, command.ProductId, cancellationToken);
        var part = parts.SingleOrDefault(p => p.Id == command.PartId);
        if (part is null)
        {
            return ProductionErrors.PartNotFound;
        }

        var renamed = part.Rename(parts, command.Name);
        if (renamed.IsFailure)
        {
            return renamed.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Success(await ModelParts.InOrderAsync(db, command.ProductId, cancellationToken));
    }
}
