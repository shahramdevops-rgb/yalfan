using System.Text;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Assistant;

/// <summary>A question from a person, or a sentence from a model, as it can be sent and kept.</summary>
internal static class AssistantText
{
    /// <summary>
    /// Normalized as every Persian text is, and without what PostgreSQL cannot hold: a control character, or half of a
    /// pair of characters. One of them in a model's sentence would fail the save after the question was paid for.
    /// </summary>
    public static string Clean(string? text)
    {
        var normalized = PersianText.Normalize(text);
        var whole = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(normalized));
        return PersianText.Normalize(string.Concat(whole.Where(c => !char.IsControl(c) && c != '\uFFFD')));
    }
}
