using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Ledger;

/// <summary>Calls a contractor's account the way the panel will (ADR 0037, ADR 0039), for tests that need entries first.</summary>
internal static class LedgerApi
{
    public const string Accounts = "/panel/ledger/contractors";

    public static async Task<JsonElement> GetAccountAsync(this HttpClient client, Guid contractor)
    {
        var response = await client.GetAsync($"{Accounts}/{contractor}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>The account's revision as it reads now, as the page holds it.</summary>
    public static async Task<int> RevisionAsync(this HttpClient client, Guid contractor) =>
        (await client.GetAccountAsync(contractor)).GetProperty("revision").GetInt32();

    /// <summary>An advance or a payment out of <paramref name="from"/>, or of the tests' own bank account.</summary>
    public static Task<HttpResponseMessage> PostTransferAsync(
        this HttpClient client,
        Guid contractor,
        int revision,
        string kind,
        long amount,
        DateOnly paidOn,
        string? bankReference = null,
        Guid? from = null) =>
        client.PostAsJsonAsync(
            $"{Accounts}/{contractor}/transfers",
            new { revision, kind, amount, paidOn, bankReference, fromAccountId = from ?? ApiFactory.BankAccountId },
            Cancel);

    public static Task<HttpResponseMessage> PostDeductionAsync(this HttpClient client, Guid contractor, int revision, long amount, string reason) =>
        client.PostAsJsonAsync($"{Accounts}/{contractor}/deductions", new { revision, amount, reason }, Cancel);

    public static Task<HttpResponseMessage> PostCreditAsync(
        this HttpClient client, Guid contractor, int revision, Guid workOrderId, long amount, string reason) =>
        client.PostAsJsonAsync($"{Accounts}/{contractor}/credits", new { revision, workOrderId, amount, reason }, Cancel);

    public static Task<HttpResponseMessage> PostReversalAsync(this HttpClient client, Guid contractor, Guid entry, int revision, string reason) =>
        client.PostAsJsonAsync($"{Accounts}/{contractor}/entries/{entry}/reversal", new { revision, reason }, Cancel);

    /// <summary>
    /// Records an advance or a payment («advance», «payment») at the account's present revision and
    /// answers the account; fails the test if it is refused.
    /// </summary>
    public static async Task<JsonElement> RecordTransferAsync(
        this HttpClient client, Guid contractor, string kind, long amount, DateOnly paidOn, string? bankReference = null, Guid? from = null)
    {
        var response = await client.PostTransferAsync(
            contractor, await client.RevisionAsync(contractor), kind, amount, paidOn, bankReference, from);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>Records a deduction at the account's present revision and answers the account; fails the test if it is refused.</summary>
    public static async Task<JsonElement> RecordDeductionAsync(this HttpClient client, Guid contractor, long amount, string reason = "تکه‌ی خراب")
    {
        var response = await client.PostDeductionAsync(contractor, await client.RevisionAsync(contractor), amount, reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>
    /// Records a credit for <paramref name="workOrder"/> at the account's present revision and answers
    /// the account (ADR 0041); fails the test if it is refused. Only the owner and the manager may.
    /// </summary>
    public static async Task<JsonElement> RecordCreditAsync(
        this HttpClient client, Guid contractor, Guid workOrder, long amount, string reason = "نرخ اشتباه کپی شد")
    {
        var response = await client.PostCreditAsync(contractor, await client.RevisionAsync(contractor), workOrder, amount, reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>Takes an entry back at the account's present revision and answers the account; fails the test if it is refused.</summary>
    public static async Task<JsonElement> ReverseEntryAsync(this HttpClient client, Guid contractor, Guid entry, string reason = "دلیل")
    {
        var response = await client.PostReversalAsync(contractor, entry, await client.RevisionAsync(contractor), reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>A settlement of the work orders given, each with the revision a page would send (ADR 0040).</summary>
    public static Task<HttpResponseMessage> PostSettlementAsync(this HttpClient client, Guid contractor, params (Guid Id, int Revision)[] workOrders) =>
        client.PostAsJsonAsync(
            $"{Accounts}/{contractor}/settlements",
            new { workOrders = workOrders.Select(workOrder => new { id = workOrder.Id, revision = workOrder.Revision }) },
            Cancel);

    /// <summary>
    /// Settles the work orders given at the revisions the account shows now, as the page would
    /// send them, and answers the account; fails the test if it is refused.
    /// </summary>
    public static async Task<JsonElement> SettleAsync(this HttpClient client, Guid contractor, params Guid[] workOrders)
    {
        var response = await client.PostSettlementAsync(contractor, await client.TickedAsync(contractor, workOrders));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    /// <summary>The work orders given with their revisions as the account's list of unsettled ones shows them now.</summary>
    public static async Task<(Guid Id, int Revision)[]> TickedAsync(this HttpClient client, Guid contractor, params Guid[] workOrders)
    {
        var unsettled = (await client.GetAccountAsync(contractor)).UnsettledWorkOrders();
        return workOrders
            .Select(id => (id, unsettled.Single(w => w.GetProperty("id").GetGuid() == id).GetProperty("revision").GetInt32()))
            .ToArray();
    }

    public static List<JsonElement> UnsettledWorkOrders(this JsonElement account) =>
        account.GetProperty("unsettledWorkOrders").EnumerateArray().ToList();

    public static List<JsonElement> Settlements(this JsonElement account) =>
        account.GetProperty("settlements").EnumerateArray().ToList();

    /// <summary>The id of the account's last entry, as an answer lists them in order.</summary>
    public static Guid LastEntry(this JsonElement account) =>
        account.GetProperty("entries").EnumerateArray().Last().GetProperty("id").GetGuid();

    public static List<JsonElement> Entries(this JsonElement account) =>
        account.GetProperty("entries").EnumerateArray().ToList();

    public static long Balance(this JsonElement account) => account.GetProperty("balance").GetInt64();

    /// <summary>
    /// The roadmap's check for 2.6: the balance is the work earned less the advances, the payments
    /// and the deductions, each kind added up net of its reversals, whatever the account holds; and
    /// the credits of 2.7b added (ADR 0041). Answers the balance.
    /// </summary>
    public static long AssertBalanceAddsUp(this JsonElement account)
    {
        var entries = account.Entries();
        long Net(string kind) => entries.Where(e => e.GetProperty("kind").GetString() == kind).Sum(e => e.GetProperty("amount").GetInt64());

        // Work and credits are signed positive and the rest negative, so each of these is what it
        // says, positive.
        var earned = Net("work");
        var credits = Net("credit");
        var advances = -Net("advance");
        var payments = -Net("payment");
        var deductions = -Net("deduction");

        Assert.Equal(earned + credits - advances - payments - deductions, account.Balance());
        return account.Balance();
    }

    /// <summary>The code a refused request gives one field.</summary>
    public static async Task<string?> FieldCodeAsync(this HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Body()).GetProperty("errors").EnumerateArray();
        return errors.Single(error => error.GetProperty("field").GetString() == field).GetProperty("code").GetString();
    }
}
