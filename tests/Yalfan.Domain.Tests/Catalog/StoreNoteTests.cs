using Yalfan.Domain.Catalog;
using Yalfan.Domain.Common;

namespace Yalfan.Domain.Tests.Catalog;

/// <summary>The workshop's texts on every bag's page (task 11.5e, ADR 0095).</summary>
public class StoreNoteTests
{
    [Theory]
    [InlineData(Locale.Fa)]
    [InlineData(Locale.Ar)]
    [InlineData(Locale.En)]
    public void A_text_keeps_its_lines_without_the_space_around_it_and_an_empty_one_is_none(Locale locale)
    {
        Assert.Equal("1.\n\n2.", StoreNote.Checked("  1.\n\n2. \n", locale).Value);
        Assert.Null(StoreNote.Checked(" \n ", locale).Value);
        Assert.Null(StoreNote.Checked(null, locale).Value);
    }

    [Theory]
    [InlineData(Locale.Fa)]
    [InlineData(Locale.Ar)]
    [InlineData(Locale.En)]
    public void A_text_has_a_longest(Locale locale)
    {
        Assert.True(StoreNote.Checked(new string('1', StoreNote.TextMaxLength), locale).IsSuccess);
        Assert.Equal(CatalogErrors.DescriptionTooLong, StoreNote.Checked(new string('1', StoreNote.TextMaxLength + 1), locale).Error);
    }

    [Fact]
    public void English_takes_no_persian_letter_and_arabic_gets_its_own()
    {
        Assert.Equal(CatalogErrors.TextNotEnglish, StoreNote.Checked("Post یا Tipax", Locale.En).Error);
        Assert.Equal("كي", StoreNote.Checked("کی", Locale.Ar).Value);
        Assert.Equal("کی", StoreNote.Checked("کی", Locale.Fa).Value);
    }

    [Fact]
    public void Only_the_stores_texts_are_written_and_never_an_empty_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StoreNote.Write((StoreNoteKind)9, Locale.Fa, "متن"));
        Assert.Throws<ArgumentException>(() => StoreNote.Write(StoreNoteKind.Care, Locale.Fa, " "));

        var note = StoreNote.Write(StoreNoteKind.Care, Locale.Fa, "متن");
        Assert.Throws<ArgumentException>(() => note.Change(""));
        note.Change("متن دیگر");
        Assert.Equal((StoreNoteKind.Care, Locale.Fa, "متن دیگر"), (note.Kind, note.Locale, note.Text));
    }
}
