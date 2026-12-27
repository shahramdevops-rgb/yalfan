using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Domain.Assistant;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Assistant.AskHowTo;

/// <summary>
/// «علی مریض شده، کارش رو چیکار کنم؟»: asks the assistant which pieces of the how-to answer it (task 3.11, ADR 0092).
/// A command, because the question is kept and costs money.
/// </summary>
public sealed record AskHowToCommand(string? Question);

/// <summary>
/// <paramref name="Pieces"/> are the pieces that answer it, the best first, by their names in the how-to's addresses;
/// none means the how-to does not hold it, «نمی‌دانم». <paramref name="Answer"/> is a sentence over them, when there is one.
/// </summary>
public sealed record HowToAnswer(IReadOnlyList<string> Pieces, string? Answer);

public sealed class AskHowToValidator : AbstractValidator<AskHowToCommand>
{
    public AskHowToValidator()
    {
        RuleFor(command => command.Question)
            .Must(question => AssistantText.Clean(question).Length > 0)
            .WithErrorCode(AssistantErrors.QuestionRequired.Code)
            .Must(question => AssistantText.Clean(question).Length <= AssistantQuestion.QuestionMaxLength)
            .WithErrorCode(AssistantErrors.QuestionTooLong.Code);
    }
}

internal sealed class AskHowToHandler(
    IAppDbContext db,
    IClock clock,
    IAssistantModel model,
    HowToAssistant assistant,
    AssistantLimits limits) : ICommandHandler<AskHowToCommand, HowToAnswer>
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    public async Task<Result<HowToAnswer>> Handle(AskHowToCommand command, CancellationToken cancellationToken)
    {
        if (!model.IsOn)
        {
            return AssistantErrors.Off;
        }

        // The month's ceiling in money is on the service's own key; this one stops a page left asking, or a person, from
        // using it up in an afternoon. A question is counted once it is answered, so those still on their way may pass it
        // by a few, which costs nothing worth a lock.
        var askedAt = clock.UtcNow;
        var today = await db.AssistantQuestions.CountAsync(question => question.AskedAt > askedAt - Day, cancellationToken);
        if (today >= limits.QuestionsPerDay)
        {
            return AssistantErrors.DayLimit;
        }

        // From here on the page may be closed, but the question is out and paid for: it is waited for, at most the model's
        // own time limit, and counted.
        var question = AssistantText.Clean(command.Question);
        var reading = await assistant.AskAsync(question, CancellationToken.None);

        db.AssistantQuestions.Add(reading.Failure is { } failure
            ? AssistantQuestion.Failed(question, failure, reading.Use, askedAt)
            : AssistantQuestion.Answered(question, reading.Pieces, reading.Answer, reading.Use, askedAt));
        await db.SaveChangesAsync(CancellationToken.None);

        return reading.Failure switch
        {
            null => new HowToAnswer(reading.Pieces, reading.Answer),
            ModelReply.OutOfCredit => AssistantErrors.OutOfCredit,
            _ => AssistantErrors.Unavailable,
        };
    }
}
