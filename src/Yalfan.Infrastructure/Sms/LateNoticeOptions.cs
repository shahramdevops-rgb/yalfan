using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Sms;

/// <summary>
/// <c>LateNotices</c>: the late messages' settings (task 10.5b, ADR 0057). The numbers live in the
/// server's <c>.env</c> (<c>LATE_SUMMARY_TO</c>) and in user-secrets, never in the repository.
/// </summary>
public sealed class LateNoticeOptions
{
    public const string SectionName = "LateNotices";

    /// <summary>
    /// The numbers the day's summary goes to, separated by commas; empty sends it to nobody. Each
    /// gets it only while an active staff user logs in with it, so a number of someone who has
    /// left gets nothing even if it stays here. The developer chose the owner's one number for now
    /// (1405/09/21); another is added here later, with no change to the code.
    /// </summary>
    public string? SummaryTo { get; set; }

    /// <summary>The numbers of <see cref="SummaryTo"/>, or null when one of them is not an Iranian mobile number.</summary>
    internal IReadOnlyList<MobileNumber>? SummaryNumbers()
    {
        var numbers = new List<MobileNumber>();
        foreach (var item in (SummaryTo ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var number = MobileNumber.Create(item);
            if (number.IsFailure)
            {
                return null;
            }

            numbers.Add(number.Value);
        }

        return numbers;
    }
}
