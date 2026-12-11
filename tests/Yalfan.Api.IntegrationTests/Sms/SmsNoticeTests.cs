using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Infrastructure.Persistence;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>
/// A contractor's messages on the events of his work and his money (task 10.5, ADR 0056;
/// `docs/design/sms.md`): each event queues exactly one message to the mobile on his profile, in
/// its own save, with the values it is worded from; a refused event queues none, and neither does a
/// group the owner turned off. The roadmap's check: each event sends exactly one message. Each test
/// makes its own contractors with their own mobiles, because the tests of a class share one
/// database; the clock moves on a second between events, so the messages read in their order.
/// </summary>
public sealed class SmsNoticeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const long CardRate = 120_000;

    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task A_work_order_issued_tells_its_contractor_the_number_the_pieces_and_the_return_day()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (contractor, mobile) = await ContractorAsync(client);

        var workOrder = await client.IssueWorkOrderAsync(60, CardRate, contractor, dueOn: new DateOnly(2099, 3, 20));

        var issued = Assert.Single(await QueuedToAsync(mobile));
        Assert.Equal(SmsKinds.WorkOrderIssued, issued.Kind);
        Assert.Equal(Values(("number", await NumberAsync(client, workOrder)), ("pieces", "60"), ("dueOn", "2099-03-20")), issued.Values);
    }

    [Fact]
    public async Task A_delivery_checked_tells_its_counts_and_its_pay_and_its_correction_the_right_ones()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(100, CardRate, contractor);
        var number = await NumberAsync(client, workOrder);

        Step();
        var checkedOnce = await client.RecordDeliveryAsync(workOrder, 1, accepted: 38, rework: 2);
        Step();
        await client.CorrectDeliveryAsync(workOrder, checkedOnce.DeliveryNumbered(1), 2, "۳۷ سالم بود", accepted: 37, rework: 3);

        var messages = await QueuedToAsync(mobile);
        Assert.Equal([SmsKinds.WorkOrderIssued, SmsKinds.DeliveryChecked, SmsKinds.CheckCorrected], messages.Select(m => m.Kind));
        Assert.Equal(Check(number, "38", "2", "0", "4560000"), messages[1].Values);
        Assert.Equal(Check(number, "37", "3", "0", "4440000"), messages[2].Values);
    }

    [Fact]
    public async Task A_check_of_no_good_piece_tells_no_pay_and_a_check_taken_back_alone_tells_zeros()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(10, CardRate, contractor);
        var number = await NumberAsync(client, workOrder);

        Step();
        var checkedOnce = await client.RecordDeliveryAsync(workOrder, 1, accepted: 0, rejected: 4);
        Step();

        // Typed on the wrong work order: taken back with no right counts, which the words say as
        // the check taken back (decided on 10.5's plan).
        await client.CorrectDeliveryAsync(workOrder, checkedOnce.DeliveryNumbered(1), 2, "روی برگهٔ کار دیگری بود", accepted: 0);

        var messages = await QueuedToAsync(mobile);
        Assert.Equal([SmsKinds.WorkOrderIssued, SmsKinds.DeliveryChecked, SmsKinds.CheckCorrected], messages.Select(m => m.Kind));
        Assert.Equal(Check(number, "0", "0", "4", "0"), messages[1].Values);
        Assert.Equal(Check(number, "0", "0", "0", "0"), messages[2].Values);
    }

    [Fact]
    public async Task A_cancelled_work_order_is_told_by_its_number()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (contractor, mobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(20, CardRate, contractor);

        Step();
        await client.CancelWorkOrderAsync(workOrder, 1);

        var messages = await QueuedToAsync(mobile);
        Assert.Equal([SmsKinds.WorkOrderIssued, SmsKinds.WorkOrderCancelled], messages.Select(m => m.Kind));
        Assert.Equal(Values(("number", await NumberAsync(client, workOrder))), messages[1].Values);
    }

    [Fact]
    public async Task Pieces_moved_are_told_to_the_new_contractor_as_a_new_work_order_and_not_to_the_first()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);
        var (first, firstMobile) = await ContractorAsync(client);
        var (second, secondMobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(100, CardRate, first);

        Step();
        var moved = await client.MoveWorkAsync(workOrder, 1, 40, second, CardRate, new DateOnly(2099, 4, 1));

        Assert.Equal([SmsKinds.WorkOrderIssued], (await QueuedToAsync(firstMobile)).Select(m => m.Kind));
        var told = Assert.Single(await QueuedToAsync(secondMobile));
        Assert.Equal(SmsKinds.WorkOrderIssued, told.Kind);
        Assert.Equal(Values(("number", await NumberAsync(client, moved.MovedTo())), ("pieces", "40"), ("dueOn", "2099-04-01")), told.Values);
    }

    [Fact]
    public async Task Each_entry_typed_and_each_taken_back_is_told_by_its_kind_and_amount_and_a_settlement_is_not()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(10, CardRate, contractor);
        var number = await NumberAsync(client, workOrder);
        Step();
        await client.RecordDeliveryAsync(workOrder, 1, accepted: 10);

        Step();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 18_000_000, Today)).LastEntry();
        Step();
        var advance = (await client.RecordTransferAsync(contractor, "advance", 5_000_000, Today)).LastEntry();
        Step();
        var deduction = (await client.RecordDeductionAsync(contractor, 500_000)).LastEntry();
        Step();
        var credit = (await client.RecordCreditAsync(contractor, workOrder, 450_000)).LastEntry();
        foreach (var entry in new[] { payment, advance, deduction, credit })
        {
            Step();
            await client.ReverseEntryAsync(contractor, entry);
        }

        Step();
        await client.SettleAsync(contractor, workOrder);

        Assert.Equal(
            [
                new Told(SmsKinds.Payment, Values(("amount", "18000000"))),
                new Told(SmsKinds.Advance, Values(("amount", "5000000"))),
                new Told(SmsKinds.Deduction, Values(("amount", "500000"))),
                new Told(SmsKinds.Credit, Values(("amount", "450000"), ("number", number))),
                new Told(SmsKinds.EntryReversed, Values(("entry", SmsKinds.Payment), ("amount", "18000000"))),
                new Told(SmsKinds.EntryReversed, Values(("entry", SmsKinds.Advance), ("amount", "5000000"))),
                new Told(SmsKinds.EntryReversed, Values(("entry", SmsKinds.Deduction), ("amount", "500000"))),
                new Told(SmsKinds.EntryReversed, Values(("entry", SmsKinds.Credit), ("amount", "450000"))),
            ],
            (await QueuedToAsync(mobile)).Skip(2));
    }

    [Fact]
    public async Task Each_event_sends_exactly_one_message_through_the_provider()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(10, CardRate, contractor);
        Step();
        await client.RecordDeliveryAsync(workOrder, 1, accepted: 6, rework: 4);
        Step();
        await client.RecordTransferAsync(contractor, "payment", 720_000, Today);

        await factory.RunSmsRoundAsync();

        var queued = await QueuedToAsync(mobile);
        Assert.Equal(3, queued.Count);
        Assert.Equal(queued, factory.Sms.SentTo(mobile).Select(message => new Told(message.Kind, Flat(message.Values))));
    }

    [Fact]
    public async Task A_refused_event_queues_nothing()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var (other, _) = await ContractorAsync(client);
        var workOrder = await client.IssueWorkOrderAsync(10, CardRate, contractor);
        Step();

        // Each sent from a page that is no longer what is saved: the event and its message both
        // fail. A move and a cancellation first, while no check stands (ADR 0036 point 14).
        var moved = await client.PostAsJsonAsync(
            $"{WorkOrderApi.WorkOrders}/{workOrder}/moves",
            new { revision = 7, quantity = 2, contractorId = other, dueOn = new DateOnly(2099, 4, 1), rateKind = "model", rate = CardRate },
            Cancel);
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
        var cancelled = await client.PostAsJsonAsync($"{WorkOrderApi.WorkOrders}/{workOrder}/cancellation", new { revision = 7, reason = "دلیل" }, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);

        var checkedOnce = await client.RecordDeliveryAsync(workOrder, 1, accepted: 5);
        Step();
        var payment = (await client.RecordTransferAsync(contractor, "payment", 1_000_000, Today)).LastEntry();
        Step();

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostDeliveryAsync(workOrder, 7, 5, 0, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostCorrectionAsync(workOrder, checkedOnce.DeliveryNumbered(1), 7, "دلیل", 4, 0, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostTransferAsync(contractor, 9, "payment", 1_000_000, Today)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostDeductionAsync(contractor, 9, 1_000, "دلیل")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostCreditAsync(contractor, 9, workOrder, 1_000, "دلیل")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostReversalAsync(contractor, payment, 9, "دلیل")).StatusCode);

        Assert.Equal(
            [SmsKinds.WorkOrderIssued, SmsKinds.DeliveryChecked, SmsKinds.Payment],
            (await QueuedToAsync(mobile)).Select(m => m.Kind));
    }

    [Fact]
    public async Task A_group_turned_off_queues_nothing_from_its_events_and_the_other_group_still_goes()
    {
        using var owner = await factory.CreateClientAsAsync(Role.Owner);
        var (contractor, mobile) = await ContractorAsync(owner);

        await TurnAsync(owner, SmsGroups.ContractorWork, on: false);
        try
        {
            var workOrder = await owner.IssueWorkOrderAsync(10, CardRate, contractor);
            Step();
            await owner.RecordDeliveryAsync(workOrder, 1, accepted: 10);
            Step();
            await owner.RecordTransferAsync(contractor, "payment", 1_200_000, Today);

            Assert.Equal([SmsKinds.Payment], (await QueuedToAsync(mobile)).Select(m => m.Kind));
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.ContractorWork, on: true);
        }

        await TurnAsync(owner, SmsGroups.ContractorMoney, on: false);
        try
        {
            Step();
            await owner.RecordDeductionAsync(contractor, 100_000);
            Step();
            await owner.IssueWorkOrderAsync(5, CardRate, contractor);

            Assert.Equal([SmsKinds.Payment, SmsKinds.WorkOrderIssued], (await QueuedToAsync(mobile)).Select(m => m.Kind));
        }
        finally
        {
            await TurnAsync(owner, SmsGroups.ContractorMoney, on: true);
        }
    }

    [Fact]
    public async Task A_deactivated_contractor_still_gets_his_messages_at_the_mobile_on_his_profile_now()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var (contractor, mobile) = await ContractorAsync(client);
        var deactivated = await client.PostAsync($"{ContractorApi.Contractors}/{contractor}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        // The last payment for his work is what he waits for (decided on 10.5's plan).
        await client.RecordTransferAsync(contractor, "payment", 3_000_000, Today);

        Assert.Equal([SmsKinds.Payment], (await QueuedToAsync(mobile)).Select(m => m.Kind));
    }

    /// <summary>A new contractor with an IBAN, so a payment may be recorded, and a mobile of his own.</summary>
    private static async Task<(Guid Id, string Mobile)> ContractorAsync(HttpClient client)
    {
        var mobile = ApiFactory.NextMobile();
        var contractor = await client.CreateContractorAsync(mobileNumber: mobile, iban: ContractorApi.Iban);
        return (contractor.Id(), mobile);
    }

    private static async Task<string> NumberAsync(HttpClient client, Guid workOrder) =>
        (await client.GetWorkOrderAsync(workOrder)).GetProperty("number").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static async Task TurnAsync(HttpClient owner, string group, bool on)
    {
        var response = await owner.PostAsync($"/panel/sms/groups/{group}/{(on ? "on" : "off")}", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Every business message queued to this mobile, in the order of their events.</summary>
    private async Task<List<Told>> QueuedToAsync(string mobile)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var number = MobileNumber.Create(mobile).Value;
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().SentSms.AsNoTracking()
            .Where(row => row.MobileNumber == number)
            .OrderBy(row => row.QueuedAt)
            .ToListAsync(Cancel);
        return [.. rows.Select(row => new Told(row.Kind, Flat(row.Values!)))];
    }

    /// <summary>Moves the clock on a second, so the next event's message is queued after the last one.</summary>
    private void Step() => factory.Time.Advance(TimeSpan.FromSeconds(1));

    private static string Check(string number, string accepted, string rework, string rejected, string pay) =>
        Values(("number", number), ("accepted", accepted), ("rework", rework), ("rejected", rejected), ("pay", pay));

    private static string Values(params (string Key, string Value)[] values) =>
        Flat(values.ToDictionary(value => value.Key, value => value.Value));

    /// <summary>A message's values as one line, by key, so two messages compare as text.</summary>
    private static string Flat(IReadOnlyDictionary<string, string> values) =>
        string.Join(", ", values.OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => $"{value.Key}={value.Value}"));

    /// <summary>A message as it was queued or sent: its kind and its values.</summary>
    private sealed record Told(string Kind, string Values);
}
