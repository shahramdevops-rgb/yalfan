using System.Text.Json;

namespace Yalfan.Application.Assistant;

/// <summary>One piece of the panel's how-to, as the assistant reads it.</summary>
/// <param name="Id">Its name in the panel's address, <c>/help/give-work</c>, which never changes (ADR 0091).</param>
/// <param name="Title">The question it answers.</param>
/// <param name="ManagersOnly">Only the owner and the manager may do it.</param>
/// <param name="Text">All of it: when it is the job to do, its steps, a mistake, what is good to know.</param>
public sealed record HowToPiece(string Id, string Title, bool ManagersOnly, string Text);

/// <summary>
/// The panel's how-to, held in the API (ADR 0092). It is written in the panel, <c>help.fa.ts</c>, whose buttons' names
/// are read from the screens' own words; <c>how-to.fa.json</c> here is that text written out by the panel's test
/// (<c>howTo.test.ts</c>), which fails when the two differ, as the API's contract is kept (ADR 0014). So the text the
/// model is given is never sent by a browser, which could send anything.
/// </summary>
public static class HowTo
{
    private const string Resource = "Yalfan.Application.Assistant.how-to.fa.json";

    public static IReadOnlyList<HowToPiece> Pieces { get; } = Read();

    private static HowToPiece[] Read()
    {
        using var stream = typeof(HowTo).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"{Resource} is not in the assembly.");
        return JsonSerializer.Deserialize<HowToPiece[]>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException($"{Resource} is empty.");
    }
}
