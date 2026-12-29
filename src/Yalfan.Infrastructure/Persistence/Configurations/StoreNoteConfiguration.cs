using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Catalog;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The workshop's texts on every bag's page (task 11.5e, ADR 0095): a row per text and language. No table of the
/// texts themselves beside it, as a fabric has beside its names, since they are a fixed three.
/// </summary>
internal sealed class StoreNoteConfiguration : IEntityTypeConfiguration<StoreNote>
{
    public void Configure(EntityTypeBuilder<StoreNote> builder)
    {
        builder.ToTable("store_notes");
        builder.HasKey(note => new { note.Kind, note.Locale });
        builder.Property(note => note.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(note => note.Locale)
            .HasConversion(TranslationMapping.LocaleConverter)
            .HasMaxLength(TranslationMapping.LocaleMaxLength);
        builder.Property(note => note.Text).HasMaxLength(StoreNote.TextMaxLength).IsRequired();
    }
}
