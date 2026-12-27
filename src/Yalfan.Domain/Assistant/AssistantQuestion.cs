using Yalfan.Domain.Common;

namespace Yalfan.Domain.Assistant;

/// <summary>
/// One question that reached the assistant's model, and what came of it (task 3.11, ADR 0092): kept so the workshop's
/// real questions show what the how-to lacks and whether the right piece was given, and forgotten after
/// <see cref="KeptFor"/>. It does not say who asked: it is there to mend the how-to, not to watch people.
/// </summary>
public sealed class AssistantQuestion : Entity
{
    public const int QuestionMaxLength = 300;
    public const int AnswerMaxLength = 400;
    public const int ModelMaxLength = 100;
    public const int FailureMaxLength = 40;

    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(90);

    private AssistantQuestion()
    {
    }

    /// <summary>As it was typed, in one line.</summary>
    public string Question { get; private init; } = null!;

    public DateTimeOffset AskedAt { get; private init; }

    public AssistantOutcome Outcome { get; private init; }

    /// <summary>The pieces of the how-to given for it, the best first; none unless it was answered.</summary>
    public IReadOnlyList<string> Pieces { get; private init; } = [];

    /// <summary>The model's own sentence over them, when it had one worth showing.</summary>
    public string? Answer { get; private init; }

    /// <summary>Why there was no answer, in the adapter's short words: <c>timeout</c>, <c>network</c>, <c>status_503</c>.</summary>
    public string? Failure { get; private init; }

    /// <summary>The model that was asked, since it is a setting and may change.</summary>
    public string Model { get; private init; } = null!;

    /// <summary>What it cost, in the tokens the service counted; null when it did not say.</summary>
    public int? InputTokens { get; private init; }

    public int? OutputTokens { get; private init; }

    /// <summary>A question the model answered, with these pieces or with none of the how-to's.</summary>
    public static AssistantQuestion Answered(
        string question,
        IReadOnlyList<string> pieces,
        string? answer,
        ModelUse use,
        DateTimeOffset askedAt)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(use);

        return new AssistantQuestion
        {
            Question = Checked(question),
            Outcome = pieces.Count > 0 ? AssistantOutcome.Answered : AssistantOutcome.NotInHowTo,
            Pieces = [.. pieces],
            Answer = pieces.Count > 0 ? answer : null,
            Model = Cut(use.Model, ModelMaxLength),
            InputTokens = use.InputTokens,
            OutputTokens = use.OutputTokens,
            AskedAt = askedAt,
        };
    }

    /// <summary>A question that got no answer, for this reason.</summary>
    public static AssistantQuestion Failed(string question, string failure, ModelUse use, DateTimeOffset askedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);
        ArgumentNullException.ThrowIfNull(use);

        return new AssistantQuestion
        {
            Question = Checked(question),
            Outcome = AssistantOutcome.Failed,
            Failure = Cut(failure, FailureMaxLength),
            Model = Cut(use.Model, ModelMaxLength),
            InputTokens = use.InputTokens,
            OutputTokens = use.OutputTokens,
            AskedAt = askedAt,
        };
    }

    private static string Checked(string question)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(question.Length, QuestionMaxLength, nameof(question));
        return question;
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;
}

/// <summary>The model that was asked, and the tokens its service counted for it.</summary>
public sealed record ModelUse(string Model, int? InputTokens, int? OutputTokens);

public enum AssistantOutcome
{
    /// <summary>One or more pieces of the how-to answer it.</summary>
    Answered = 1,

    /// <summary>The model said the how-to does not hold it: a piece may be missing.</summary>
    NotInHowTo = 2,

    /// <summary>The service did not answer, or not in a way that could be read.</summary>
    Failed = 3,
}
