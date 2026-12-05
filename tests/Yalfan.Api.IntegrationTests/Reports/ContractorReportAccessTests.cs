using System.Net;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Reports;

/// <summary>
/// Who reads the contractors' reports (task 2.11, ADR 0043 point 7), and what they answer before any
/// work. Nothing here adds data, so the database stays empty for every test of the class.
/// </summary>
public sealed class ContractorReportAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] Reports =
    [
        "/panel/reports/contractors/balances",
        "/panel/reports/contractors/work-out",
        "/panel/reports/contractors/quality",
    ];

    [Fact]
    public async Task Every_staff_role_reads_the_reports_and_no_one_else()
    {
        foreach (var role in new[] { Role.Owner, Role.Manager, Role.Operator })
        {
            using var staff = await factory.CreateClientAsAsync(role);
            foreach (var report in Reports)
            {
                Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(report, Cancel)).StatusCode);
            }
        }

        using var anonymous = factory.CreateBrowserClient();
        foreach (var report in Reports)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(report, Cancel)).StatusCode);
        }
    }

    [Fact]
    public async Task Before_any_work_every_report_is_empty()
    {
        using var client = await factory.CreateClientAsAsync(Role.Operator);

        var balances = await (await client.GetAsync(Reports[0], Cancel)).Body();
        Assert.Equal(0, balances.GetProperty("owedByWorkshop").GetInt64());
        Assert.Equal(0, balances.GetProperty("owedToWorkshop").GetInt64());
        Assert.Empty(balances.GetProperty("contractors").EnumerateArray());

        Assert.Empty((await (await client.GetAsync(Reports[1], Cancel)).Body()).EnumerateArray());
        Assert.Empty((await (await client.GetAsync(Reports[2], Cancel)).Body()).EnumerateArray());
    }
}
