using Yalfan.Domain.Notifications;

namespace Yalfan.Domain.Tests.Notifications;

public class SentSmsTests
{
    private static readonly MobileNumber Mobile = MobileNumber.Create("09121234567").Value;
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_accepted_message_keeps_the_providers_id_and_no_failure()
    {
        var sent = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "8792343", Now);

        Assert.Equal(SentSmsOutcome.Accepted, sent.Outcome);
        Assert.Equal(Mobile, sent.MobileNumber);
        Assert.Equal("login_code", sent.Kind);
        Assert.Equal("Kavenegar", sent.Provider);
        Assert.Equal("8792343", sent.ProviderMessageId);
        Assert.Null(sent.Failure);
        Assert.Equal(Now, sent.SentAt);
    }

    [Fact]
    public void A_failed_message_keeps_the_reason_and_no_id()
    {
        var sent = SentSms.Failed(Mobile, "login_code", "Kavenegar", "418", Now);

        Assert.Equal(SentSmsOutcome.Failed, sent.Outcome);
        Assert.Equal("418", sent.Failure);
        Assert.Null(sent.ProviderMessageId);
    }

    [Fact]
    public void A_long_reason_is_cut_so_the_failure_is_still_recorded()
    {
        var sent = SentSms.Failed(Mobile, "login_code", "Kavenegar", new string('x', SentSms.MaxFailureLength + 10), Now);

        Assert.Equal(SentSms.MaxFailureLength, sent.Failure!.Length);
    }

    [Theory]
    [InlineData("", "Kavenegar")]
    [InlineData("login_code", " ")]
    public void A_message_needs_a_kind_and_a_provider(string kind, string provider)
    {
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Accepted(Mobile, kind, provider, null, Now));
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Failed(Mobile, kind, provider, "418", Now));
    }

    [Fact]
    public void A_failed_message_needs_a_reason()
    {
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Failed(Mobile, "login_code", "Kavenegar", " ", Now));
    }
}
