using Yalfan.Domain.Notifications;

namespace Yalfan.Domain.Tests.Notifications;

public class SentSmsTests
{
    private static readonly MobileNumber Mobile = MobileNumber.Create("09121234567").Value;
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<string, string> Payment = new() { ["amount"] = "18000000" };

    [Fact]
    public void An_accepted_login_code_keeps_the_providers_id_no_failure_and_no_values()
    {
        var sent = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "8792343", Now, Now.AddSeconds(2));

        Assert.Equal(SentSmsOutcome.Accepted, sent.Outcome);
        Assert.Equal(Mobile, sent.MobileNumber);
        Assert.Equal("login_code", sent.Kind);
        Assert.Equal("Kavenegar", sent.Provider);
        Assert.Equal("8792343", sent.ProviderMessageId);
        Assert.Null(sent.Failure);
        Assert.Equal(Now, sent.QueuedAt);
        Assert.Equal(Now.AddSeconds(2), sent.SentAt);
        Assert.Equal(1, sent.Attempts);

        // Its code is in no column (ADR 0044).
        Assert.Null(sent.Values);
        Assert.Null(sent.LocalId);
    }

    [Fact]
    public void A_failed_login_code_keeps_the_reason_and_no_id_and_is_not_tried_again()
    {
        var sent = SentSms.Failed(Mobile, "login_code", "Kavenegar", "418", Now, Now);

        Assert.Equal(SentSmsOutcome.Failed, sent.Outcome);
        Assert.Equal("418", sent.Failure);
        Assert.Null(sent.ProviderMessageId);
        Assert.Null(sent.NextAttemptAt);
    }

    [Fact]
    public void A_long_reason_is_cut_so_the_failure_is_still_recorded()
    {
        var sent = SentSms.Failed(Mobile, "login_code", "Kavenegar", new string('x', SentSms.MaxFailureLength + 10), Now, Now);

        Assert.Equal(SentSms.MaxFailureLength, sent.Failure!.Length);
    }

    [Theory]
    [InlineData("", "Kavenegar")]
    [InlineData("login_code", " ")]
    public void A_message_needs_a_kind_and_a_provider(string kind, string provider)
    {
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Accepted(Mobile, kind, provider, null, Now, Now));
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Failed(Mobile, kind, provider, "418", Now, Now));
    }

    [Fact]
    public void A_failed_message_needs_a_reason()
    {
        Assert.ThrowsAny<ArgumentException>(() => SentSms.Failed(Mobile, "login_code", "Kavenegar", " ", Now, Now));
    }

    [Fact]
    public void A_queued_message_keeps_its_values_and_local_id_and_is_due_at_once()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);

        Assert.Equal(SentSmsOutcome.Queued, sms.Outcome);
        Assert.Equal("18000000", sms.Values!["amount"]);
        Assert.Equal(42, sms.LocalId);
        Assert.Equal(Now, sms.QueuedAt);
        Assert.Equal(Now, sms.NextAttemptAt);
        Assert.Equal(0, sms.Attempts);
        Assert.Null(sms.Provider);
        Assert.Null(sms.SentAt);
    }

    [Fact]
    public void A_queued_message_keeps_a_copy_of_its_values()
    {
        var values = new Dictionary<string, string>(Payment);
        var sms = SentSms.Queue(Mobile, "payment", values, 42, Now);

        values["amount"] = "1";

        Assert.Equal("18000000", sms.Values!["amount"]);
    }

    [Fact]
    public void A_queued_message_needs_a_positive_local_id()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SentSms.Queue(Mobile, "payment", Payment, 0, Now));
    }

    [Fact]
    public void A_queued_message_the_provider_takes_is_sent_with_its_id()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);

        sms.RecordAccepted("Kavenegar", "8792343", Now.AddSeconds(3));

        Assert.Equal(SentSmsOutcome.Accepted, sms.Outcome);
        Assert.Equal("8792343", sms.ProviderMessageId);
        Assert.Equal(Now.AddSeconds(3), sms.SentAt);
        Assert.Equal(1, sms.Attempts);
        Assert.Null(sms.NextAttemptAt);
        Assert.True(sms.IsOnItsWay);
    }

    [Fact]
    public void A_failed_try_waits_1_5_and_30_minutes_then_an_hour_each_keeping_the_last_reason()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);
        var at = Now;
        var waits = new[] { 1, 5, 30, 60, 60 };

        foreach (var minutes in waits)
        {
            sms.RecordFailure("Kavenegar", "network", final: false, at);

            Assert.Equal(SentSmsOutcome.Queued, sms.Outcome);
            Assert.Equal(at.AddMinutes(minutes), sms.NextAttemptAt);
            at = sms.NextAttemptAt!.Value;
        }

        Assert.Equal(waits.Length, sms.Attempts);
        Assert.Equal("network", sms.Failure);
        Assert.Equal("Kavenegar", sms.Provider);
        Assert.Null(sms.SentAt);
    }

    [Fact]
    public void A_message_the_provider_refuses_for_good_is_given_up_at_once()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);

        sms.RecordFailure("Kavenegar", "411", final: true, Now);

        Assert.Equal(SentSmsOutcome.Failed, sms.Outcome);
        Assert.Equal("411", sms.Failure);
        Assert.Equal(Now, sms.SentAt);
        Assert.Null(sms.NextAttemptAt);
    }

    [Fact]
    public void A_message_whose_next_try_falls_past_a_day_is_given_up_with_the_last_reason()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);
        // The first wait is a minute; the day ends before it.
        var almostADay = Now + SentSms.GiveUpAfter - TimeSpan.FromSeconds(30);

        sms.RecordFailure("Kavenegar", "418", final: false, almostADay);

        Assert.Equal(SentSmsOutcome.Failed, sms.Outcome);
        Assert.Equal("418", sms.Failure);
    }

    [Fact]
    public void A_message_not_tried_for_a_day_is_given_up_without_a_send()
    {
        var sms = SentSms.Queue(Mobile, "payment", Payment, 42, Now);

        Assert.False(sms.GiveUpIfTooOld(Now + SentSms.GiveUpAfter - TimeSpan.FromSeconds(1)));
        Assert.True(sms.GiveUpIfTooOld(Now + SentSms.GiveUpAfter));

        Assert.Equal(SentSmsOutcome.Failed, sms.Outcome);
        Assert.Equal("expired", sms.Failure);
        Assert.Null(sms.Provider);
        Assert.Equal(0, sms.Attempts);
    }

    [Fact]
    public void Only_a_queued_message_is_sent_or_given_up()
    {
        var sent = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "1", Now, Now);

        Assert.Throws<InvalidOperationException>(() => sent.RecordAccepted("Kavenegar", "2", Now));
        Assert.Throws<InvalidOperationException>(() => sent.RecordFailure("Kavenegar", "network", final: false, Now));
        Assert.Throws<InvalidOperationException>(() => sent.GiveUpIfTooOld(Now.AddDays(2)));
    }

    [Fact]
    public void A_delivery_is_recorded_with_the_providers_code_and_a_final_one_ends_the_asking()
    {
        var sms = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "1", Now, Now);

        sms.RecordDelivery(SmsDelivery.Pending, "4", Now.AddMinutes(5));
        Assert.True(sms.IsOnItsWay);

        sms.RecordDelivery(SmsDelivery.Delivered, "10", Now.AddMinutes(10));

        Assert.Equal(SmsDelivery.Delivered, sms.Delivery);
        Assert.Equal("10", sms.DeliveryCode);
        Assert.Equal(Now.AddMinutes(10), sms.DeliveryCheckedAt);
        Assert.False(sms.IsOnItsWay);
    }

    [Fact]
    public void A_message_not_sent_has_no_delivery()
    {
        var failed = SentSms.Failed(Mobile, "login_code", "Kavenegar", "418", Now, Now);
        var queued = SentSms.Queue(Mobile, "payment", Payment, 42, Now);

        Assert.Throws<InvalidOperationException>(() => failed.RecordDelivery(SmsDelivery.Delivered, "10", Now));
        Assert.Throws<InvalidOperationException>(() => queued.RecordDelivery(SmsDelivery.Delivered, "10", Now));
        Assert.False(failed.IsOnItsWay);
        Assert.False(queued.IsOnItsWay);
    }

    [Fact]
    public void Asked_without_an_answer_it_is_marked_as_asked_and_stays_on_its_way()
    {
        var sms = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "1", Now, Now);

        sms.RecordAskedWithoutAnswer(Now.AddMinutes(5));

        Assert.Null(sms.Delivery);
        Assert.Equal(Now.AddMinutes(5), sms.DeliveryCheckedAt);
        Assert.True(sms.IsOnItsWay);
    }

    [Fact]
    public void A_message_still_on_its_way_after_48_hours_is_unknown()
    {
        var sms = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "1", Now, Now);
        sms.RecordDelivery(SmsDelivery.Pending, "4", Now.AddMinutes(5));

        Assert.False(sms.GiveUpDeliveryIfTooOld(Now + SentSms.DeliveryKnownFor - TimeSpan.FromSeconds(1)));
        Assert.True(sms.GiveUpDeliveryIfTooOld(Now + SentSms.DeliveryKnownFor));

        Assert.Equal(SmsDelivery.Unknown, sms.Delivery);
        Assert.False(sms.IsOnItsWay);
    }

    [Fact]
    public void A_delivered_message_stays_delivered_after_48_hours()
    {
        var sms = SentSms.Accepted(Mobile, "login_code", "Kavenegar", "1", Now, Now);
        sms.RecordDelivery(SmsDelivery.Delivered, "10", Now.AddMinutes(5));

        Assert.False(sms.GiveUpDeliveryIfTooOld(Now.AddDays(3)));
        Assert.Equal(SmsDelivery.Delivered, sms.Delivery);
    }
}
