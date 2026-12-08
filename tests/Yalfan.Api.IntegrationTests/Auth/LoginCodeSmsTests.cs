using System.Net;
using Npgsql;
using Yalfan.Api.IntegrationTests.Infrastructure;
using Yalfan.Domain.Identity;
using static Yalfan.Api.IntegrationTests.Auth.AuthTestHelpers;

namespace Yalfan.Api.IntegrationTests.Auth;

/// <summary>
/// Every login code handed to the provider is recorded without its text, and a provider that
/// does not take it changes nothing in the answer (ADR 0044).
/// </summary>
public sealed class LoginCodeSmsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateBrowserClient();

    [Fact]
    public async Task A_sent_code_is_recorded_with_the_providers_id_and_never_its_text()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);

        Assert.Equal(HttpStatusCode.OK, (await _client.RequestCode(mobile)).StatusCode);

        var row = Assert.Single(await SentTo(mobile));
        Assert.Equal("login_code", row.Kind);
        Assert.Equal(CapturingSmsSender.Name, row.Provider);
        Assert.Equal("Accepted", row.Outcome);
        Assert.NotNull(row.ProviderMessageId);
        Assert.Null(row.Failure);
        Assert.DoesNotContain(factory.Sms.LastCodeFor(mobile), row.Json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_provider_that_does_not_take_the_code_gets_the_answer_a_stranger_gets_and_is_recorded()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);
        factory.Sms.FailFor(mobile, "418");

        var staff = await _client.RequestCode(mobile);
        var stranger = await _client.RequestCode(ApiFactory.NextMobile());

        // A different answer only when sending fails would show that the number is staff's.
        Assert.Equal(HttpStatusCode.OK, staff.StatusCode);
        Assert.Equal((await stranger.Body()).ToString(), (await staff.Body()).ToString());

        var row = Assert.Single(await SentTo(mobile));
        Assert.Equal("Failed", row.Outcome);
        Assert.Equal("418", row.Failure);
        Assert.Null(row.ProviderMessageId);
    }

    [Fact]
    public async Task A_dropped_request_cannot_cancel_a_send_the_provider_may_already_have()
    {
        var mobile = await factory.CreateUserAsync(Role.Operator);

        await _client.RequestCode(mobile);

        // The request's own token can be cancelled; the send's must not be (ADR 0044 point 11).
        Assert.False(factory.Sms.CouldBeCancelled(mobile));
    }

    [Fact]
    public async Task A_number_with_no_account_gets_no_sms_and_no_row()
    {
        var stranger = ApiFactory.NextMobile();

        await _client.RequestCode(stranger);

        Assert.Empty(await SentTo(stranger));
    }

    private async Task<List<SentRow>> SentTo(string mobile)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new NpgsqlCommand(
            """
            select kind, provider, outcome, provider_message_id, failure, row_to_json(s)::text
            from sent_sms s where mobile_number = @m order by sent_at
            """,
            connection);
        command.Parameters.AddWithValue("m", mobile);

        var rows = new List<SentRow>();
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        while (await reader.ReadAsync(Cancel))
        {
            rows.Add(new SentRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                await reader.IsDBNullAsync(3, Cancel) ? null : reader.GetString(3),
                await reader.IsDBNullAsync(4, Cancel) ? null : reader.GetString(4),
                reader.GetString(5)));
        }

        return rows;
    }

    private sealed record SentRow(string Kind, string Provider, string Outcome, string? ProviderMessageId, string? Failure, string Json);
}
