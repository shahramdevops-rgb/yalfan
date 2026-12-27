using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yalfan.Api.IntegrationTests.Assistant;

/// <summary>
/// A stand-in for the service the assistant's model runs at (ADR 0092), as far as the adapter sees it: keeps each
/// request and answers as told, in the shape of <c>chat/completions</c>.
/// </summary>
internal sealed class StubModelService : HttpMessageHandler
{
    public const string ApiKey = "px-secret-key-of-the-assistant";

    public const string Url = "https://models.example.ir/v1";

    public const string Model = "a-model";

    public static readonly Dictionary<string, string?> Settings = new()
    {
        ["Assistant:Url"] = Url,
        ["Assistant:ApiKey"] = ApiKey,
        ["Assistant:Model"] = Model,
    };

    public List<(HttpRequestMessage Request, JsonNode Body)> Requests { get; } = [];

    /// <summary>What it answers next; a test sets it.</summary>
    public Func<HttpResponseMessage> Answer { get; set; } = () => Says("""{"pieces":[],"answer":""}""");

    /// <summary>Never answers, as a stuck service would.</summary>
    public bool Hang { get; init; }

    /// <summary>An answer whose text is <paramref name="content"/>.</summary>
    public static HttpResponseMessage Says(string? content) => Status(HttpStatusCode.OK, JsonSerializer.Serialize(new
    {
        id = "chatcmpl-1",
        @object = "chat.completion",
        choices = new[] { new { index = 0, message = new { role = "assistant", content }, finish_reason = "stop" } },
        usage = new { prompt_tokens = 6100, completion_tokens = 90, total_tokens = 6190 },
    }));

    public static HttpResponseMessage Status(HttpStatusCode status, string body = """{"error":{"message":"خطا"}}""") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        lock (Requests)
        {
            Requests.Add((request, body));
        }

        if (Hang)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        return Answer();
    }
}
