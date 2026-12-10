using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Api.IntegrationTests.Ledger;
using Yalfan.Api.IntegrationTests.Parties;
using Yalfan.Api.IntegrationTests.Production;
using Yalfan.Application.Common;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.App.AppApi;

namespace Yalfan.Api.IntegrationTests.App;

/// <summary>
/// A contractor's own account in his app (ADR 0047): the panel's figures, every entry as his
/// printed statement says it, his settlements as their receipts say them, and nothing of another
/// contractor's or of the office's.
/// </summary>
public sealed class OwnAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    [Fact]
    public async Task His_account_reads_as_the_panels_and_holds_nothing_of_another_contractors()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office, ContractorApi.Iban);
        using var reza = await factory.NewAppContractorAsync(office, ContractorApi.OtherIban);
        var (alisWork, _) = await WorkedAsync(office, ali);
        await office.RecordTransferAsync(ali.Id, "payment", 300_000, Today, "BR-1");
        await office.RecordDeductionAsync(ali.Id, 20_000);
        await office.SettleAsync(ali.Id, alisWork);
        await WorkedAsync(office, reza);
        var rezasPanel = await office.RecordTransferAsync(reza.Id, "advance", 90_000, Today);

        var panel = await office.GetAccountAsync(ali.Id);
        var own = await ali.ReadAsync(Account);

        Assert.Equal(panel.Balance(), own.Balance());
        Assert.Equal(EntryLines(panel), EntryLines(own));
        Assert.Equal(
            panel.Settlements().Select(s => $"{s.GetProperty("id")} {s.GetProperty("number")} {s.GetProperty("work")} {s.GetProperty("balance")}"),
            own.Settlements().Select(s => $"{s.GetProperty("id")} {s.GetProperty("number")} {s.GetProperty("work")} {s.GetProperty("balance")}"));

        var rezasEntries = rezasPanel.Entries().Select(entry => entry.GetProperty("id").GetGuid().ToString()).ToList();
        var strings = own.AllStrings();
        Assert.NotEmpty(rezasEntries);
        Assert.DoesNotContain(strings, rezasEntries.Contains);
        Assert.DoesNotContain(strings, value => value.Contains(reza.FullName, StringComparison.Ordinal));

        // His own, Reza reads; nothing of Ali's.
        var rezas = await reza.ReadAsync(Account);
        Assert.Equal(rezasPanel.Balance(), rezas.Balance());
        Assert.DoesNotContain(rezas.AllStrings(), own.Entries().Select(entry => entry.GetProperty("id").GetString()).Contains);

        static List<string> EntryLines(JsonElement account) => account.Entries()
            .Select(entry => $"{entry.GetProperty("id")} {entry.GetProperty("kind")} {entry.GetProperty("amount")} {entry.GetProperty("reason")}")
            .ToList();
    }

    [Fact]
    public async Task An_entry_says_what_his_statement_says_and_nothing_of_the_office()
    {
        using var office = await factory.CreateClientAsAsync(Role.Manager);
        using var ali = await factory.NewAppContractorAsync(office, ContractorApi.Iban);
        var (workOrder, number) = await WorkedAsync(office, ali);
        await office.RecordCreditAsync(ali.Id, workOrder, 10_000, "نرخ اشتباه کپی شد");
        var paid = await office.RecordTransferAsync(ali.Id, "payment", 300_000, Today, "BR-7");
        await office.ReverseEntryAsync(ali.Id, paid.LastEntry(), "دو بار ثبت شد");
        await office.RecordDeductionAsync(ali.Id, 20_000, "تکهٔ خراب");
        await office.SettleAsync(ali.Id, workOrder);
        var panel = await office.GetAccountAsync(ali.Id);

        var own = await ali.ReadAsync(Account);

        own.AssertOnlyFields("balance", "entries", "settlements");
        var entries = own.Entries();
        Assert.All(entries, entry => entry.AssertOnlyFields(
            "id", "kind", "amount", "recordedAt", "reverses", "reversedBy", "reason", "payLine", "transfer", "workOrder"));
        Assert.Equal(["work", "credit", "payment", "payment", "deduction"], entries.Select(entry => entry.GetProperty("kind").GetString()));

        // The work: his work order, its row, its good pieces at his rate.
        var line = entries[0].GetProperty("payLine");
        line.AssertOnlyFields("workOrderId", "workOrderNumber", "deliveryNumber", "pieces", "rate");
        Assert.Equal(workOrder, line.GetProperty("workOrderId").GetGuid());
        Assert.Equal(number, line.GetProperty("workOrderNumber").GetInt32());
        Assert.Equal(1, line.GetProperty("deliveryNumber").GetInt32());
        Assert.Equal(10, line.GetProperty("pieces").GetInt32());
        Assert.Equal(50_000, line.GetProperty("rate").GetInt64());

        // The credit names his work order and why.
        entries[1].GetProperty("workOrder").AssertOnlyFields("id", "number");
        Assert.Equal(number, entries[1].GetProperty("workOrder").GetProperty("number").GetInt32());
        Assert.Equal("نرخ اشتباه کپی شد", entries[1].GetProperty("reason").GetString());

        // The payment where it went, the IBAN masked as the panel masks it and never whole; taken
        // back with why, both kept.
        var transfer = entries[2].GetProperty("transfer");
        transfer.AssertOnlyFields("paidOn", "maskedIban", "bankReference");
        Assert.Equal(panel.Entries()[2].GetProperty("transfer").GetProperty("maskedIban").GetString(), transfer.GetProperty("maskedIban").GetString());
        Assert.Equal("BR-7", transfer.GetProperty("bankReference").GetString());
        Assert.Equal(entries[3].GetProperty("id").GetGuid(), entries[2].GetProperty("reversedBy").GetGuid());
        Assert.Equal(entries[2].GetProperty("id").GetGuid(), entries[3].GetProperty("reverses").GetGuid());
        Assert.Equal("دو بار ثبت شد", entries[3].GetProperty("reason").GetString());
        Assert.DoesNotContain(own.AllStrings(), value => value.Contains(ContractorApi.Iban[4..], StringComparison.Ordinal));

        Assert.Equal("تکهٔ خراب", entries[4].GetProperty("reason").GetString());

        // The settlement as its receipt says it.
        var settlement = Assert.Single(own.Settlements());
        settlement.AssertOnlyFields("id", "number", "recordedAt", "work", "balance", "workOrders");
        var settled = Assert.Single(settlement.GetProperty("workOrders").EnumerateArray());
        settled.AssertOnlyFields("id", "number", "modelNumber", "modelName", "part", "pieces", "rate", "work");
        Assert.Equal(number, settled.GetProperty("number").GetInt32());
        Assert.Equal("تنه", settled.GetProperty("part").GetString());
        Assert.Equal(10, settled.GetProperty("pieces").GetInt32());
        Assert.Equal(500_000, settled.GetProperty("work").GetInt64());
        Assert.Equal(500_000, settlement.GetProperty("work").GetInt64());

        Assert.Equal(500_000 + 10_000 - 20_000, own.Balance());
    }

    /// <summary>A work order of ten pieces at 50,000 Rial given to him and brought back good; its id and number.</summary>
    private static async Task<(Guid Id, int Number)> WorkedAsync(HttpClient office, LoggedInContractor contractor)
    {
        var id = await office.IssueWorkOrderAsync(10, 50_000, contractor.Id);
        var read = await office.RecordDeliveryAsync(id, 1, accepted: 10);
        return (id, read.GetProperty("number").GetInt32());
    }
}
