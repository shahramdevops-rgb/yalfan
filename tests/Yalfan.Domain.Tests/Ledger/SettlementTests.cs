using Yalfan.Domain.Ledger;

namespace Yalfan.Domain.Tests.Ledger;

/// <summary>A settlement (ADR 0040): a number and a contractor at a moment; its work orders are settled through their own rules.</summary>
public class SettlementTests
{
    private static readonly Guid Contractor = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void A_settlement_keeps_its_number_contractor_and_moment()
    {
        var settlement = Settlement.Create(3, Contractor, Now);

        Assert.Equal(3, settlement.Number);
        Assert.Equal(Contractor, settlement.ContractorId);
        Assert.Equal(Now, settlement.RecordedAt);
        Assert.NotEqual(Guid.Empty, settlement.Id);
    }

    [Fact]
    public void A_number_before_the_first_or_no_contractor_is_a_bug()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Settlement.Create(0, Contractor, Now));
        Assert.Throws<ArgumentException>(() => Settlement.Create(1, Guid.Empty, Now));
    }
}
