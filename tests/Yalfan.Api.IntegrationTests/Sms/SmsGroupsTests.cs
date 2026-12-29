using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Notifications;

namespace Yalfan.Api.IntegrationTests.Sms;

/// <summary>The groups the owner turns on and off (ADR 0055).</summary>
public sealed class SmsGroupsTests
{
    [Fact]
    public void Every_business_message_is_in_exactly_one_group_and_a_login_code_in_none()
    {
        foreach (var kind in SmsKinds.All)
        {
            var count = SmsGroups.All.Count(group => group.Kinds.Contains(kind));
            Assert.True(SmsKinds.IsLoginCode(kind) ? count == 0 : count == 1, $"{kind} is in {count} groups.");
        }

        Assert.All(SmsGroups.All.SelectMany(group => group.Kinds), kind => Assert.Contains(kind, SmsKinds.All));
        Assert.Null(SmsGroups.Of(SmsKinds.LoginCode));
        Assert.Null(SmsGroups.Of(SmsKinds.AppLoginCode));
        Assert.Null(SmsGroups.Of(SmsKinds.StoreLoginCode));
    }

    [Fact]
    public void The_groups_are_the_three_the_developer_approved()
    {
        // `docs/design/sms.md`: «کار پیمانکار», «پول پیمانکار», «دیرکرد», in that order.
        Assert.Equal([SmsGroups.ContractorWork, SmsGroups.ContractorMoney, SmsGroups.Late], SmsGroups.All.Select(group => group.Key));
        Assert.Equal(SmsGroups.ContractorWork, SmsGroups.Of(SmsKinds.CheckCorrected));
        Assert.Equal(SmsGroups.ContractorMoney, SmsGroups.Of(SmsKinds.EntryReversed));
        Assert.Equal(SmsGroups.Late, SmsGroups.Of(SmsKinds.LateSummary));
        Assert.All(SmsGroups.All, group => Assert.InRange(group.Key.Length, 1, SmsSwitch.MaxGroupLength));
    }
}
