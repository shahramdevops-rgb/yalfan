using System.Text.Json;
using System.Text.RegularExpressions;
using Yalfan.Application.Assistant;
using Yalfan.Infrastructure.Assistant;

namespace Yalfan.Api.IntegrationTests.Assistant;

/// <summary>What is asked of the model and how little of its reply is taken on trust (ADR 0092), without a service.</summary>
public sealed class HowToAssistantTests
{
    [Fact]
    public void The_model_is_given_every_piece_with_its_name_and_who_may_do_it()
    {
        var instructions = HowToAssistant.Write(HowTo.Pieces);

        Assert.True(HowTo.Pieces.Count >= 19);
        Assert.All(HowTo.Pieces, piece =>
        {
            Assert.Contains($"\n[{piece.Id}] {piece.Title}\n", instructions, StringComparison.Ordinal);
            Assert.Contains(piece.Text, instructions, StringComparison.Ordinal);
        });
        Assert.Equal(
            HowTo.Pieces.Count(piece => piece.ManagersOnly),
            instructions.Split("(این کار را فقط مالک یا مدیر کارگاه می‌کند.)").Length - 1);
        Assert.DoesNotContain('\r', instructions);
    }

    [Theory]
    [InlineData("""{"pieces":["move-work"],"answer":"کارش را به نفر دیگری بدهید."}""")]
    [InlineData("""
        ```json
        {"pieces": ["move-work"], "answer": "کارش را به نفر دیگری بدهید."}
        ```
        """)]
    [InlineData("""<think>{"pieces":["pay"]} or move-work?</think>{"pieces":["move-work"],"answer":" کارش را  به نفر ديگری بدهيد. "}""")]
    public void A_reply_is_read_however_the_model_wraps_it(string reply)
    {
        var read = HowToAssistant.Read(reply);

        Assert.Equal(["move-work"], read!.Value.Pieces);
        Assert.Equal("کارش را به نفر دیگری بدهید.", read.Value.Answer);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("نمی‌دانم")]
    [InlineData("""{"pieces": "move-work"}""")]
    [InlineData("""{"answer": "کارش را به نفر دیگری بدهید."}""")]
    [InlineData("""{"pieces": ["move-work"], "answer": "کارش را""")]
    [InlineData("} {")]
    [InlineData("""{"pieces": ["move-work"], "answer": "half \ud83d of a pair"}""")]
    public void A_reply_that_is_not_what_was_asked_for_cannot_be_read(string? reply) => Assert.Null(HowToAssistant.Read(reply));

    [Fact]
    public void A_piece_the_how_to_does_not_have_is_left_out()
    {
        var read = HowToAssistant.Read("""{"pieces":["fly-a-plane","pay","pay",7,"settle","deduct","credit"],"answer":"پرداخت را ثبت کنید."}""");

        Assert.Equal(["pay", "settle", "deduct"], read!.Value.Pieces);
    }

    [Fact]
    public void With_no_real_piece_there_is_no_sentence_either()
    {
        // What the model says on its own, with nothing of the how-to under it, is what must never be shown.
        var read = HowToAssistant.Read("""{"pieces":["fly-a-plane"],"answer":"از منوی پرواز شروع کنید."}""");

        Assert.Empty(read!.Value.Pieces);
        Assert.Null(read.Value.Answer);
    }

    [Theory]
    [InlineData("دکمهٔ «ارسال به ماه» را بزنید.", false)]
    [InlineData("با «گرفتن کار و دادن به دیگری» هم می‌شود «پرواز» کرد.", false)]
    [InlineData("کار را از او بگیرید و به نفر دیگری بدهید.", true)]
    public void A_sentence_that_names_what_the_pieces_do_not_say_is_not_shown(string answer, bool shown)
    {
        var read = MoveWork(answer);

        Assert.Equal(["move-work"], read!.Value.Pieces);
        Assert.Equal(shown ? answer : null, read.Value.Answer);
    }

    [Fact]
    public void What_the_database_cannot_hold_is_taken_out_of_a_sentence()
    {
        var read = HowToAssistant.Read("""{"pieces":["move-work"],"answer":"کار را\u0000 به نفر\u0007 دیگری بدهید."}""");

        Assert.Equal("کار را به نفر دیگری بدهید.", read!.Value.Answer);
    }

    [Fact]
    public void A_name_the_piece_does_say_is_shown_and_an_essay_is_not()
    {
        var name = Regex.Match(HowTo.Pieces.Single(piece => piece.Id == "move-work").Text, "«[^»]+»").Value;
        var named = MoveWork($"از {name} شروع کنید.");
        var essay = MoveWork(new string('ک', 401));

        Assert.Equal($"از {name} شروع کنید.", named!.Value.Answer);
        Assert.Null(essay!.Value.Answer);
    }

    [Fact]
    public async Task The_trials_questions_expect_pieces_the_how_to_has()
    {
        var path = Path.Combine(RepositoryRoot(), "scripts", "assistant-questions.json");
        var questions = JsonSerializer.Deserialize<TrialQuestion[]>(
            await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken), JsonSerializerOptions.Web)!;

        Assert.True(questions.Length >= 20);
        Assert.Null(AssistantTrial.Unknown(questions));
        // Some whose answer is not there, or a model that always answers would look right.
        Assert.True(questions.Count(question => question.Expects.Count == 0) >= 5);
    }

    private static (IReadOnlyList<string> Pieces, string? Answer)? MoveWork(string answer) =>
        HowToAssistant.Read($$"""{"pieces":["move-work"],"answer":{{JsonSerializer.Serialize(answer)}} }""");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Yalfan.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }
}
