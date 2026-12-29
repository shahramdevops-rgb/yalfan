using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Catalog.WriteStoreNote;

/// <summary>
/// One of the workshop's texts on every bag's page, in the languages typed (task 11.5e, ADR 0095). One not sent keeps
/// what it has, since another may have written it while the page was open; an empty one is taken off, the store then
/// showing the Persian, or nothing without it. Every staff role may, as for the price and the photos.
/// </summary>
public sealed record WriteStoreNoteCommand(StoreNoteKind Kind, string? Fa, string? Ar, string? En);

public sealed class WriteStoreNoteValidator : AbstractValidator<WriteStoreNoteCommand>
{
    public WriteStoreNoteValidator()
    {
        // On each box, with the catalog's own codes, so the form points at the one mistyped.
        RuleFor(command => command.Fa).MaximumLength(StoreNote.TextMaxLength).WithErrorCode(CatalogErrors.DescriptionTooLong.Code);
        RuleFor(command => command.Ar).MaximumLength(StoreNote.TextMaxLength).WithErrorCode(CatalogErrors.DescriptionTooLong.Code);
        RuleFor(command => command.En)
            .MaximumLength(StoreNote.TextMaxLength).WithErrorCode(CatalogErrors.DescriptionTooLong.Code)
            .Must(StoreLanguage.IsEnglish).WithErrorCode(CatalogErrors.TextNotEnglish.Code);
    }
}

internal sealed class WriteStoreNoteHandler(IAppDbContext db) : ICommandHandler<WriteStoreNoteCommand, StorePageDetails>
{
    public async Task<Result<StorePageDetails>> Handle(WriteStoreNoteCommand command, CancellationToken cancellationToken)
    {
        var rows = await db.StoreNotes.Where(note => note.Kind == command.Kind).ToListAsync(cancellationToken);
        var read = rows.ToDictionary(note => note.Locale, note => note.Text);

        foreach (var (locale, typed) in new[] { (Locale.Fa, command.Fa), (Locale.Ar, command.Ar), (Locale.En, command.En) })
        {
            if (typed is null)
            {
                continue;
            }

            var text = StoreNote.Checked(typed, locale);
            if (text.IsFailure)
            {
                return text.Error;
            }

            Put(rows.SingleOrDefault(note => note.Locale == locale), locale, text.Value);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another's save in the same moment: both wrote a language's first text, which its key keeps for one, or
            // one took off what the other changes. A stable answer then, and anything else is a bug and is thrown.
            var now = await db.StoreNotes.AsNoTracking().Where(note => note.Kind == command.Kind)
                .ToDictionaryAsync(note => note.Locale, note => note.Text, cancellationToken);
            if (now.Count != read.Count || now.Any(note => read.GetValueOrDefault(note.Key) != note.Value))
            {
                return CatalogErrors.StoreNoteChanged;
            }

            throw;
        }

        return await StorePagePlaces.ReadAsync(db, cancellationToken);

        void Put(StoreNote? row, Locale locale, string? text)
        {
            if (text is null)
            {
                if (row is not null)
                {
                    db.StoreNotes.Remove(row);
                }
            }
            else if (row is null)
            {
                db.StoreNotes.Add(StoreNote.Write(command.Kind, locale, text));
            }
            else
            {
                // In place, so the audit records it as one changed field, and nothing when it is the same.
                row.Change(text);
            }
        }
    }
}
