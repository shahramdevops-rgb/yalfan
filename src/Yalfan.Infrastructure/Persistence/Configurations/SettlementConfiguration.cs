using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;
using Yalfan.Domain.Parties;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// Settlements (ADR 0040). The table's trigger refuses an UPDATE, a DELETE and a TRUNCATE: a
/// settlement is never changed or taken back. Its work orders name it (<c>work_orders.settlement_id</c>),
/// and the work orders' trigger lets that be set once, for a work order of the same contractor
/// with nothing out.
/// </summary>
internal sealed class SettlementConfiguration : IEntityTypeConfiguration<Settlement>
{
    public const string Table = "settlements";

    public void Configure(EntityTypeBuilder<Settlement> builder)
    {
        builder.ToTable(Table, table => table.HasCheckConstraint("ck_settlements_number_positive", "number > 0"));
        builder.HasKey(settlement => settlement.Id);
        builder.Property(settlement => settlement.Id).ValueGeneratedNever();

        // The number people read; taken from the sequence by the handler.
        builder.HasIndex(settlement => settlement.Number).IsUnique();

        // Restrict: a contractor with settlements must never disappear under them; contractors are
        // only switched off (ADR 0022). An account reads its settlements by its contractor.
        builder.HasOne<Contractor>().WithMany().HasForeignKey(settlement => settlement.ContractorId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(settlement => settlement.RecordedAt);
    }
}
