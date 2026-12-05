using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Reports;

/// <summary>
/// The contractors' reports (task 2.11, ADR 0043). The roadmap's check: each report matches
/// hand-calculated test data. The workshop below is the class's only data, because a report reads
/// every contractor: so each answer is checked whole, totals included, against the figures worked
/// out by hand in the comments.
/// </summary>
public sealed class ContractorReportTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task Each_report_matches_the_workshop_worked_out_by_hand()
    {
        using var client = await factory.CreateClientAsAsync(Role.Manager);
        var day0 = Today;
        var akbar = (await client.CreateContractorAsync("اکبر کریمی", iban: ContractorApi.Iban)).Id();
        var bahram = (await client.CreateContractorAsync("بهرام بهرامی", iban: ContractorApi.Iban)).Id();
        var javad = (await client.CreateContractorAsync("جواد جوادی", iban: ContractorApi.Iban)).Id();
        var davood = (await client.CreateContractorAsync("داوود داوودی", iban: ContractorApi.Iban)).Id();
        var hamid = (await client.CreateContractorAsync("حمید حمیدی", iban: ContractorApi.Iban)).Id();

        // Akbar. Work order 1: 100 at 10,000, due on day 3; 80 good, 10 rework and 5 rejected
        // (+800,000), then the 10 rework back good (+100,000): 5 still out, no rework. Work order 2:
        // 50 at 20,000, due on day 20, nothing back. An advance of 500,000.
        // Balance 800,000 + 100,000 − 500,000 = 400,000 owed to him.
        var akbar1 = await client.IssueWorkOrderAsync(100, 10_000, akbar, dueOn: day0.AddDays(3));
        await client.RecordDeliveryAsync(akbar1, 1, 80, rework: 10, rejected: 5);
        await client.RecordDeliveryAsync(akbar1, 2, 10);
        var akbar2 = await client.IssueWorkOrderAsync(50, 20_000, akbar, dueOn: day0.AddDays(20));
        await client.RecordTransferAsync(akbar, "advance", 500_000, day0);

        // Bahram. Work order 3: 60 at 10,000, due on day 5; checked as 50 good and 10 rejected
        // (+500,000), corrected to 40 good and 20 rejected (−500,000, +400,000), settled, then a
        // deduction of 50,000 and a credit of 30,000 naming it. Work order 4: 30 at 10,000, due on
        // day 2; 10 good and 5 rework (+100,000), then 15 untouched pieces moved to Javad: 5 still
        // with him, all of them rework. A payment of 200,000.
        // Balance 400,000 − 50,000 + 30,000 + 100,000 − 200,000 = 280,000 owed to him.
        var bahram3 = await client.IssueWorkOrderAsync(60, 10_000, bahram, dueOn: day0.AddDays(5));
        var typed = await client.RecordDeliveryAsync(bahram3, 1, 50, rejected: 10);
        await client.CorrectDeliveryAsync(bahram3, typed.DeliveryNumbered(1), 2, "۱۰ تکه‌ی خراب را سالم زدم", 40, rejected: 20);
        await client.SettleAsync(bahram, bahram3);
        await client.RecordDeductionAsync(bahram, 50_000, "۲۰ تکه‌ی خراب برگه‌ی ۳");
        await client.RecordCreditAsync(bahram, bahram3, 30_000);
        var bahram4 = await client.IssueWorkOrderAsync(30, 10_000, bahram, dueOn: day0.AddDays(2));
        await client.RecordDeliveryAsync(bahram4, 1, 10, rework: 5);
        var javad5 = (await client.MoveWorkAsync(bahram4, 2, 15, javad, 10_000, day0.AddDays(4))).MovedTo();
        await client.RecordTransferAsync(bahram, "payment", 200_000, day0);

        // Javad. Work order 5: the 15 moved to him, due on day 4, nothing back. Work order 6: 40 at
        // 15,000, cancelled before anything came back. Work order 7: 20 at 5,000, due on day 30; 4
        // pieces sent back for rework and none good, so nothing is posted: no entry at all, and
        // nothing finished.
        var javad6 = await client.IssueWorkOrderAsync(40, 15_000, javad, dueOn: day0.AddDays(1));
        await client.CancelWorkOrderAsync(javad6, 1);
        var javad7 = await client.IssueWorkOrderAsync(20, 5_000, javad, dueOn: day0.AddDays(30));
        await client.RecordDeliveryAsync(javad7, 1, 0, rework: 4);

        // Davood. Work order 8: 10 at 10,000, due on day 1, all back good (+100,000), paid in full
        // (−100,000): his account is square.
        var davood8 = await client.IssueWorkOrderAsync(10, 10_000, davood, dueOn: day0.AddDays(1));
        await client.RecordDeliveryAsync(davood8, 1, 10);
        await client.RecordTransferAsync(davood, "payment", 100_000, day0);

        // Hamid. Work order 9: 10 at 10,000, due on day 10, nothing back; an advance of 300,000, then
        // switched off. Balance −300,000: he owes the workshop.
        var hamid9 = await client.IssueWorkOrderAsync(10, 10_000, hamid, dueOn: day0.AddDays(10));
        await client.RecordTransferAsync(hamid, "advance", 300_000, day0);
        var switchedOff = await client.PostAsync($"{ContractorApi.Contractors}/{hamid}/deactivate", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, switchedOff.StatusCode);

        // Ten days on: the reports are read on day 10.
        factory.Time.Advance(TimeSpan.FromDays(10));
        Assert.Equal(day0.AddDays(10), Today);
        using var later = await factory.CreateClientAsAsync(Role.Operator);

        // Owed per contractor: Akbar 400,000 and Bahram 280,000 owed to them, Hamid 300,000 in debt;
        // Davood square and Javad with no entry are not listed. The workshop owes 680,000 and is
        // owed 300,000, never netted.
        var balances = await GetAsync(later, "balances");
        Assert.Equal(680_000, balances.GetProperty("owedByWorkshop").GetInt64());
        Assert.Equal(300_000, balances.GetProperty("owedToWorkshop").GetInt64());
        var accounts = balances.GetProperty("contractors").EnumerateArray().ToList();
        Assert.Equal(
            [(akbar, 400_000L, true), (bahram, 280_000L, true), (hamid, -300_000L, false)],
            accounts.Select(row => (ContractorOf(row), row.GetProperty("balance").GetInt64(), row.GetProperty("contractor").GetProperty("isActive").GetBoolean())));
        Assert.Equal("اکبر کریمی", accounts[0].GetProperty("contractor").GetProperty("fullName").GetString());

        // The same figure as each account's page, which adds the entries up by kind.
        foreach (var row in accounts)
        {
            Assert.Equal((await later.GetAccountAsync(ContractorOf(row))).AssertBalanceAddsUp(), row.GetProperty("balance").GetInt64());
        }

        // Work not returned, on day 10: work order 4 is 8 days late (due on day 2), 1 is 7 (day 3), 5
        // is 6 (day 4); 9 is due today, so not late; then 2 (day 20) and 7 (day 30). Work orders 3
        // (settled), 6 (cancelled) and 8 (all back) have nothing out.
        var workOut = await GetAsync(later, "work-out");
        Assert.Equal(
            [
                new WorkOut(bahram4, bahram, Given: 15, Outstanding: 5, Rework: 5, DueOn: day0.AddDays(2), DaysLate: 8),
                new WorkOut(akbar1, akbar, Given: 100, Outstanding: 5, Rework: 0, DueOn: day0.AddDays(3), DaysLate: 7),
                new WorkOut(javad5, javad, Given: 15, Outstanding: 15, Rework: 0, DueOn: day0.AddDays(4), DaysLate: 6),
                new WorkOut(hamid9, hamid, Given: 10, Outstanding: 10, Rework: 0, DueOn: day0.AddDays(10), DaysLate: 0),
                new WorkOut(akbar2, akbar, Given: 50, Outstanding: 50, Rework: 0, DueOn: day0.AddDays(20), DaysLate: 0),
                new WorkOut(javad7, javad, Given: 20, Outstanding: 20, Rework: 4, DueOn: day0.AddDays(30), DaysLate: 0),
            ],
            workOut.EnumerateArray().Select(WorkOut.Of));

        // Each row names its work order, model and part as the work order's page does; a switched-off
        // contractor is listed with his flag.
        foreach (var row in workOut.EnumerateArray())
        {
            var page = await later.GetWorkOrderAsync(row.GetProperty("id").GetGuid());
            Assert.Equal(page.GetProperty("number").GetInt32(), row.GetProperty("number").GetInt32());
            Assert.Equal(page.GetProperty("product").GetProperty("id").GetGuid(), row.GetProperty("product").GetProperty("id").GetGuid());
            Assert.Equal(page.GetProperty("product").GetProperty("number").GetInt32(), row.GetProperty("product").GetProperty("number").GetInt32());
            Assert.Equal(page.GetProperty("product").GetProperty("name").GetString(), row.GetProperty("product").GetProperty("name").GetString());
            Assert.Equal(page.GetProperty("part").GetProperty("id").GetGuid(), row.GetProperty("part").GetProperty("id").GetGuid());
            Assert.Equal("تنه", row.GetProperty("part").GetProperty("name").GetString());
            Assert.Equal(page.GetProperty("isLate").GetBoolean(), row.GetProperty("daysLate").GetInt32() > 0);
        }

        Assert.False(workOut.EnumerateArray().Single(row => ContractorOf(row) == hamid).GetProperty("contractor").GetProperty("isActive").GetBoolean());

        // Quality, over the checks that stand: Bahram 50 good (40 + 10), 5 rework, 20 rejected (the
        // corrected count), 70 finished, a bad share of 25/70 = 36%; Akbar 90 good, 10 rework, 5
        // rejected, 95 finished, 15/95 = 16%; Davood 10 good, none bad, 0%; Javad 4 rework and
        // nothing finished, so no share, last. Hamid has no check and is not listed; the 15 pieces
        // taken back from work order 4 and the 40 of the cancelled 6 count nowhere.
        var quality = await GetAsync(later, "quality");
        Assert.Equal(
            [
                new Quality(bahram, Accepted: 50, Rework: 5, Rejected: 20, Finished: 70),
                new Quality(akbar, Accepted: 90, Rework: 10, Rejected: 5, Finished: 95),
                new Quality(davood, Accepted: 10, Rework: 0, Rejected: 0, Finished: 10),
                new Quality(javad, Accepted: 0, Rework: 4, Rejected: 0, Finished: 0),
            ],
            quality.EnumerateArray().Select(Quality.Of));

        // The good and rejected pieces added up in the database are the Domain's own counts of each
        // work order, the ones the pay and the settlement read.
        var workOrders = new Dictionary<Guid, Guid[]>
        {
            [akbar] = [akbar1, akbar2],
            [bahram] = [bahram3, bahram4],
            [javad] = [javad5, javad6, javad7],
            [davood] = [davood8],
        };
        foreach (var row in quality.EnumerateArray())
        {
            var pages = await Task.WhenAll(workOrders[ContractorOf(row)].Select(later.GetWorkOrderAsync));
            Assert.Equal(pages.Sum(page => page.GetProperty("accepted").GetInt64()), row.GetProperty("accepted").GetInt64());
            Assert.Equal(pages.Sum(page => page.GetProperty("rejected").GetInt64()), row.GetProperty("rejected").GetInt64());
        }
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string report)
    {
        var response = await client.GetAsync($"/panel/reports/contractors/{report}", Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Body();
    }

    private static Guid ContractorOf(JsonElement row) => row.GetProperty("contractor").GetProperty("id").GetGuid();

    private sealed record WorkOut(Guid Id, Guid Contractor, int Given, int Outstanding, int Rework, DateOnly DueOn, int DaysLate)
    {
        public static WorkOut Of(JsonElement row) => new(
            row.GetProperty("id").GetGuid(),
            ContractorOf(row),
            row.GetProperty("given").GetInt32(),
            row.GetProperty("outstanding").GetInt32(),
            row.GetProperty("reworkOutstanding").GetInt32(),
            DateOnly.Parse(row.GetProperty("dueOn").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            row.GetProperty("daysLate").GetInt32());
    }

    private sealed record Quality(Guid Contractor, long Accepted, long Rework, long Rejected, long Finished)
    {
        public static Quality Of(JsonElement row) => new(
            ContractorOf(row),
            row.GetProperty("accepted").GetInt64(),
            row.GetProperty("rework").GetInt64(),
            row.GetProperty("rejected").GetInt64(),
            row.GetProperty("finished").GetInt64());
    }
}
