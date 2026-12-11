using Yalfan.Domain.Notifications;

namespace Yalfan.Domain.Tests.Notifications;

public class SmsSwitchTests
{
    [Fact]
    public void A_switch_starts_on_and_turns_off_and_on()
    {
        var sms = SmsSwitch.For("contractor_money");
        Assert.Equal("contractor_money", sms.Group);
        Assert.True(sms.IsOn);

        sms.Turn(on: false);
        Assert.False(sms.IsOn);

        sms.Turn(on: true);
        Assert.True(sms.IsOn);
    }

    [Fact]
    public void A_group_needs_a_key_that_fits()
    {
        Assert.Throws<ArgumentException>(() => SmsSwitch.For(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmsSwitch.For(new string('a', SmsSwitch.MaxGroupLength + 1)));
    }
}
