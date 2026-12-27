using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Yalfan.Application.Assistant;

namespace Yalfan.Infrastructure.Assistant;

/// <summary>
/// Asks the configured model a file of questions whose right pieces are known, and writes down what it answered
/// (<c>try-assistant</c>, scripts/assistant-trial.ps1; ADR 0092). It asks through <see cref="HowToAssistant"/>, as the
/// panel does, so a model is chosen by what it would really have shown; nothing is kept in the database.
/// </summary>
public static class AssistantTrial
{
    private static readonly JsonSerializerOptions Readable = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// How many are asked at a time: fewer than the four ParsinX answers at once for a key, so the trial takes a minute
    /// or two, and the seconds it measures are those of a busy moment.
    /// </summary>
    private const int AtOnce = 3;

    /// <summary>What is missing in the settings, or null when the model can be asked.</summary>
    public static string? Missing(IServiceProvider services) =>
        services.GetRequiredService<IOptions<AssistantOptions>>().Value.Missing();

    public static async Task<TrialReport> RunAsync(
        IServiceProvider services,
        string questionsPath,
        string reportPath,
        CancellationToken cancellationToken)
    {
        TrialQuestion[] questions;
        await using (var file = File.OpenRead(questionsPath))
        {
            questions = await JsonSerializer.DeserializeAsync<TrialQuestion[]>(file, Readable, cancellationToken) ?? [];
        }

        if (Unknown(questions) is { } unknown)
        {
            throw new InvalidOperationException($"{questionsPath} expects «{unknown}», which is no piece of the how-to.");
        }

        await using var scope = services.CreateAsyncScope();
        var assistant = scope.ServiceProvider.GetRequiredService<HowToAssistant>();

        // The first alone: a wrong key or an empty wallet fails every question alike, and is said after one.
        var results = new TrialResult?[questions.Length];
        if (questions is [var first, ..])
        {
            results[0] = await AskAsync(assistant, first, cancellationToken);
        }

        if (results is [{ Failure: null }, ..])
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(1, questions.Length - 1),
                new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = cancellationToken },
                async (next, stop) => results[next] = await AskAsync(assistant, questions[next], stop));
        }

        var report = new TrialReport(
            scope.ServiceProvider.GetRequiredService<IOptions<AssistantOptions>>().Value.Model!,
            questions.Length,
            [.. results.OfType<TrialResult>()]);
        if (Path.GetDirectoryName(Path.GetFullPath(reportPath)) is { } directory)
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, Readable), cancellationToken);
        return report;
    }

    /// <summary>The first piece a question expects that the how-to does not have: a slip in the file, or a piece since gone.</summary>
    public static string? Unknown(IEnumerable<TrialQuestion> questions) =>
        questions.SelectMany(question => question.Expects).FirstOrDefault(id => HowTo.Pieces.All(piece => piece.Id != id));

    private static async Task<TrialResult> AskAsync(HowToAssistant assistant, TrialQuestion asked, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var reading = await assistant.AskAsync(asked.Question, cancellationToken);
        return new TrialResult(
            asked.Question, asked.Expects, reading.Pieces, reading.Answer, reading.Failure, Judge(asked, reading),
            Math.Round(clock.Elapsed.TotalSeconds, 1), reading.Use.InputTokens, reading.Use.OutputTokens);
    }

    private static TrialVerdict Judge(TrialQuestion asked, HowToReading reading)
    {
        if (reading.Failure is not null)
        {
            return TrialVerdict.Failed;
        }

        if (asked.Expects.Count == 0)
        {
            return reading.Pieces.Count == 0 ? TrialVerdict.Right : TrialVerdict.MadeUp;
        }

        return reading.Pieces switch
        {
            [] => TrialVerdict.Missed,
            [var first, ..] when asked.Expects.Contains(first) => TrialVerdict.Right,
            _ => reading.Pieces.Any(asked.Expects.Contains) ? TrialVerdict.NotFirst : TrialVerdict.Wrong,
        };
    }
}

/// <summary>A question, and the pieces any of which is a right first answer; none for one the how-to does not hold.</summary>
public sealed record TrialQuestion(string Question, IReadOnlyList<string> Expects);

public sealed record TrialResult(
    string Question,
    IReadOnlyList<string> Expects,
    IReadOnlyList<string> Pieces,
    string? Answer,
    string? Failure,
    TrialVerdict Verdict,
    double Seconds,
    int? InputTokens,
    int? OutputTokens);

public sealed record TrialReport(string Model, int Questions, IReadOnlyList<TrialResult> Results)
{
    public int Count(TrialVerdict verdict) => Results.Count(result => result.Verdict == verdict);
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<TrialVerdict>))]
public enum TrialVerdict
{
    /// <summary>The right piece first, or «نمی‌دانم» where the how-to holds no answer.</summary>
    Right,

    /// <summary>The right piece is shown, under another.</summary>
    NotFirst,

    /// <summary>Only pieces that do not answer it.</summary>
    Wrong,

    /// <summary>«نمی‌دانم», though the how-to holds it.</summary>
    Missed,

    /// <summary>A piece for a question the how-to does not hold: the mistake that misleads.</summary>
    MadeUp,

    Failed,
}
