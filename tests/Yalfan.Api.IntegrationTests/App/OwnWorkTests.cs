using System.Net;
using System.Text.Json;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.App.AppApi;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.App;

/// <summary>
/// A contractor's own work orders in his app (ADR 0047): his and no one else's, as his slip says
/// them, never with the model's rate or another contractor's name. The roadmap's check for 10.3:
/// one contractor can never read another's data.
/// </summary>
public sealed class OwnWorkTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>The fields of a work order in the app; nothing else may appear (ADR 0047).</summary>
    private static readonly string[] WorkOrderFields =
    [
        "id", "number", "productionOrderNumber", "modelNumber", "modelName", "part", "stage", "quantity", "rate",
        "issuedAt", "dueOn", "isLate", "accepted", "rejected", "outstanding", "reworkOutstanding", "takenBack",
        "isCancelled", "settlementNumber",
    ];

    private static readonly string[] RowFields =
        ["number", "kind", "accepted", "rework", "rejected", "takenBack", "recordedAt", "reverses", "reversedBy", "reason"];

    [Fact]
    public async Task Each_contractor_reads_his_own_work_orders_and_none_of_the_others()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        using var reza = await factory.NewAppContractorAsync(office);

        var first = await office.IssueWorkOrderAsync(20, 50_000, ali.Id);
        var second = await office.IssueWorkOrderAsync(30, 60_000, ali.Id);
        var rezas = await office.IssueWorkOrderAsync(40, 70_000, reza.Id);

        // The newest first.
        Assert.Equal([second, first], await ali.OwnWorkOrderIdsAsync());
        Assert.Equal([rezas], await reza.OwnWorkOrderIdsAsync());
    }

    [Fact]
    public async Task Another_contractors_work_order_answers_as_one_that_does_not_exist()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        using var reza = await factory.NewAppContractorAsync(office);
        var rezas = await office.IssueWorkOrderAsync(10, 50_000, reza.Id);

        var theirs = await ali.App.GetAsync($"{WorkOrders}/{rezas}", Cancel);
        var none = await ali.App.GetAsync($"{WorkOrders}/{Guid.CreateVersion7()}", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, theirs.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal(WithoutTrace(await none.Body()), WithoutTrace(await theirs.Body()));
        Assert.Equal("production.work_order_not_found", (await theirs.Body()).GetProperty("code").GetString());

        // His own he reads.
        Assert.Equal(rezas, (await reza.ReadAsync($"{WorkOrders}/{rezas}")).GetProperty("workOrder").GetProperty("id").GetGuid());

        static string WithoutTrace(JsonElement problem) => string.Join(
            '|',
            problem.EnumerateObject().Where(property => property.Name is not ("traceId" or "instance")).Select(property => $"{property.Name}={property.Value}"));
    }

    [Fact]
    public async Task A_work_order_reads_as_his_slip_with_its_rows_and_never_the_models_rate()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);

        // His rate differs from the model's: the model's must never reach him (ADR 0003 point 26).
        var id = await office.IssueWorkOrderAsync(20, cardRate: 77_770, ali.Id, otherRate: 55_550);
        var checkedOnce = await office.RecordDeliveryAsync(id, 1, accepted: 8, rework: 2, rejected: 1);
        await office.CorrectDeliveryAsync(id, checkedOnce.DeliveryNumbered(1), 2, "اشتباه شمرده شد", accepted: 9, rework: 1, rejected: 1);
        var panel = await office.GetWorkOrderAsync(id);

        var read = await ali.ReadAsync($"{WorkOrders}/{id}");

        read.AssertOnlyFields("workOrder", "rows");
        var workOrder = read.GetProperty("workOrder");
        workOrder.AssertOnlyFields(WorkOrderFields);
        Assert.Equal(panel.GetProperty("number").GetInt32(), workOrder.GetProperty("number").GetInt32());
        Assert.Equal(panel.GetProperty("productionOrder").GetProperty("number").GetInt32(), workOrder.GetProperty("productionOrderNumber").GetInt32());
        Assert.Equal(panel.GetProperty("product").GetProperty("number").GetInt32(), workOrder.GetProperty("modelNumber").GetInt32());
        Assert.Equal(panel.GetProperty("product").GetProperty("name").GetString(), workOrder.GetProperty("modelName").GetString());
        Assert.Equal("تنه", workOrder.GetProperty("part").GetString());
        Assert.Equal("دوخت", workOrder.GetProperty("stage").GetString());
        Assert.Equal(20, workOrder.GetProperty("quantity").GetInt32());
        Assert.Equal(55_550, workOrder.GetProperty("rate").GetInt64());
        Assert.Equal(new DateOnly(2099, 3, 20), DateOnly.Parse(workOrder.GetProperty("dueOn").GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.False(workOrder.GetProperty("isLate").GetBoolean());
        Assert.Equal(9, workOrder.GetProperty("accepted").GetInt32());
        Assert.Equal(1, workOrder.GetProperty("rejected").GetInt32());
        Assert.Equal(10, workOrder.GetProperty("outstanding").GetInt32());
        Assert.Equal(1, workOrder.GetProperty("reworkOutstanding").GetInt32());
        Assert.Equal(0, workOrder.GetProperty("takenBack").GetInt32());
        Assert.False(workOrder.GetProperty("isCancelled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, workOrder.GetProperty("settlementNumber").ValueKind);

        // The check, its reversal with the office's reason, and the check that replaced it.
        var rows = read.GetProperty("rows").EnumerateArray().ToList();
        Assert.All(rows, row => row.AssertOnlyFields(RowFields));
        Assert.Equal(["check", "reversal", "check"], rows.Select(row => row.GetProperty("kind").GetString()));
        Assert.Equal(2, rows[0].GetProperty("reversedBy").GetInt32());
        Assert.Equal(1, rows[1].GetProperty("reverses").GetInt32());
        Assert.Equal("اشتباه شمرده شد", rows[1].GetProperty("reason").GetString());
        Assert.Equal(8, rows[1].GetProperty("accepted").GetInt32());
        Assert.Equal((9, 1, 1), (rows[2].GetProperty("accepted").GetInt32(), rows[2].GetProperty("rework").GetInt32(), rows[2].GetProperty("rejected").GetInt32()));

        // Nowhere the model's rate, in the work order or in the list.
        var list = await ali.ReadAsync(WorkOrders);
        Assert.DoesNotContain(read.GetRawText(), "77770", StringComparison.Ordinal);
        Assert.DoesNotContain(list.GetRawText(), "77770", StringComparison.Ordinal);
        list.AssertOnlyFields("workOrders");
        Assert.All(list.GetProperty("workOrders").EnumerateArray(), item => item.AssertOnlyFields(WorkOrderFields));
    }

    [Fact]
    public async Task A_move_names_neither_contractor_to_the_other()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        using var reza = await factory.NewAppContractorAsync(office);
        var from = await office.IssueWorkOrderAsync(20, 50_000, ali.Id);

        var to = (await office.MoveWorkAsync(from, 1, 5, reza.Id, 50_000, new DateOnly(2099, 4, 1))).MovedTo();

        var alis = await ali.ReadAsync($"{WorkOrders}/{from}");
        Assert.Equal(5, alis.GetProperty("workOrder").GetProperty("takenBack").GetInt32());
        Assert.Equal(15, alis.GetProperty("workOrder").GetProperty("outstanding").GetInt32());
        var move = Assert.Single(alis.GetProperty("rows").EnumerateArray());
        Assert.Equal("move", move.GetProperty("kind").GetString());
        Assert.Equal(5, move.GetProperty("takenBack").GetInt32());
        AssertNamesNone(alis, reza.FullName, to);

        var rezas = await reza.ReadAsync($"{WorkOrders}/{to}");
        Assert.Equal(5, rezas.GetProperty("workOrder").GetProperty("quantity").GetInt32());
        AssertNamesNone(rezas, ali.FullName, from);

        Assert.Equal([from], await ali.OwnWorkOrderIdsAsync());
        Assert.Equal([to], await reza.OwnWorkOrderIdsAsync());
        AssertNamesNone(await ali.ReadAsync(WorkOrders), reza.FullName, to);
        AssertNamesNone(await reza.ReadAsync(WorkOrders), ali.FullName, from);

        static void AssertNamesNone(JsonElement answer, string otherName, Guid otherWorkOrder)
        {
            var strings = answer.AllStrings();
            Assert.DoesNotContain(strings, value => value.Contains(otherName, StringComparison.Ordinal));
            Assert.DoesNotContain(otherWorkOrder.ToString(), strings);
        }
    }

    [Fact]
    public async Task A_cancelled_and_a_settled_work_order_say_so()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office);
        var cancelled = await office.IssueWorkOrderAsync(10, 40_000, ali.Id);
        await office.CancelWorkOrderAsync(cancelled, 1, "اشتباه صادر شد");
        var done = await office.IssueWorkOrderAsync(10, 40_000, ali.Id);
        await office.RecordDeliveryAsync(done, 1, accepted: 10);
        var settlement = (await office.SettleAsync(ali.Id, done)).Settlements().Single().GetProperty("number").GetInt32();

        var gone = await ali.ReadAsync($"{WorkOrders}/{cancelled}");
        Assert.True(gone.GetProperty("workOrder").GetProperty("isCancelled").GetBoolean());
        Assert.Equal(10, gone.GetProperty("workOrder").GetProperty("takenBack").GetInt32());
        Assert.Equal(0, gone.GetProperty("workOrder").GetProperty("outstanding").GetInt32());
        var row = Assert.Single(gone.GetProperty("rows").EnumerateArray());
        Assert.Equal("cancellation", row.GetProperty("kind").GetString());
        Assert.Equal("اشتباه صادر شد", row.GetProperty("reason").GetString());

        var settled = await ali.ReadAsync($"{WorkOrders}/{done}");
        Assert.Equal(settlement, settled.GetProperty("workOrder").GetProperty("settlementNumber").GetInt32());
        Assert.Equal(10, settled.GetProperty("workOrder").GetProperty("accepted").GetInt32());
    }
}
