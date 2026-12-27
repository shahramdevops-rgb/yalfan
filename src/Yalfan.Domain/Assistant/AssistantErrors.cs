using Yalfan.Domain.Common;

namespace Yalfan.Domain.Assistant;

/// <summary>
/// Why the assistant gave no answer (ADR 0092). Each is a rule and not a failure of the panel: the how-to's own
/// search answers as before, and only the assistant says it cannot.
/// </summary>
public static class AssistantErrors
{
    public static readonly Error QuestionRequired = Error.Validation("assistant.question_required");
    public static readonly Error QuestionTooLong = Error.Validation("assistant.question_too_long");

    /// <summary>No service is set up; the panel shows no way to ask, so only an old page gets this.</summary>
    public static readonly Error Off = Error.Rule("assistant.off");

    /// <summary>The day's questions are used up (<c>Assistant:QuestionsPerDay</c>).</summary>
    public static readonly Error DayLimit = Error.Rule("assistant.day_limit");

    /// <summary>The service's wallet is empty, or the ceiling set on its key is reached.</summary>
    public static readonly Error OutOfCredit = Error.Rule("assistant.out_of_credit");

    /// <summary>The service did not answer, or its answer could not be read.</summary>
    public static readonly Error Unavailable = Error.Rule("assistant.unavailable");
}
