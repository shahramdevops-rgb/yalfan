using Yalfan.Domain.Assistant;

namespace Yalfan.Domain.Tests.Assistant;

public class AssistantQuestionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 8, 0, 0, TimeSpan.Zero);
    private static readonly ModelUse Use = new("a-model", 6100, 90);

    [Fact]
    public void An_answered_question_keeps_its_pieces_its_sentence_and_what_it_cost()
    {
        var kept = AssistantQuestion.Answered("چجوری کار بدم", ["give-work"], "کار را از منو می‌دهید.", Use, Now);

        Assert.Equal(AssistantOutcome.Answered, kept.Outcome);
        Assert.Equal(["give-work"], kept.Pieces);
        Assert.Equal("کار را از منو می‌دهید.", kept.Answer);
        Assert.Equal(("a-model", 6100, 90), (kept.Model, kept.InputTokens, kept.OutputTokens));
        Assert.Equal(Now, kept.AskedAt);
        Assert.Null(kept.Failure);
    }

    [Fact]
    public void A_question_with_no_piece_is_not_in_the_how_to_and_keeps_no_sentence()
    {
        var kept = AssistantQuestion.Answered("هوا چطوره", [], "نمی‌دانم.", Use, Now);

        Assert.Equal(AssistantOutcome.NotInHowTo, kept.Outcome);
        Assert.Null(kept.Answer);
    }

    [Fact]
    public void A_failed_question_keeps_its_reason_cut_to_its_place()
    {
        var kept = AssistantQuestion.Failed("چجوری کار بدم", new string('x', 60), Use, Now);

        Assert.Equal(AssistantOutcome.Failed, kept.Outcome);
        Assert.Equal(AssistantQuestion.FailureMaxLength, kept.Failure!.Length);
        Assert.Empty(kept.Pieces);
    }

    [Fact]
    public void A_question_is_never_empty_or_longer_than_its_place()
    {
        Assert.Throws<ArgumentException>(() => AssistantQuestion.Answered(" ", [], null, Use, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssistantQuestion.Failed(new string('س', AssistantQuestion.QuestionMaxLength + 1), "timeout", Use, Now));
    }
}
