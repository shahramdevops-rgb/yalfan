using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Ledger;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The money sent to contractors' IBANs (ADR 0039), each named by its advance or payment. The
/// table's trigger refuses an UPDATE, a DELETE and a TRUNCATE: a transfer is what was recorded,
/// and a mistake is taken back by reversing its entry. Another, asked as the save ends, refuses one
/// that names no account of the workshop's, or has no row there when it should (task 7.1c, ADR 0093).
/// </summary>
internal sealed class BankTransferConfiguration : IEntityTypeConfiguration<BankTransfer>
{
    public const string Table = "bank_transfers";

    public void Configure(EntityTypeBuilder<BankTransfer> builder)
    {
        // A tracking number, when there is one, is not blank (the Domain trims it to null).
        builder.ToTable(Table, table => table.HasCheckConstraint("ck_bank_transfers_reference_not_blank", "bank_reference ~ '[^[:space:]]'"));
        builder.HasKey(transfer => transfer.Id);
        builder.Property(transfer => transfer.Id).ValueGeneratedNever();

        // Encrypted and audited without its value, like every IBAN (IbanMapping, ADR 0019).
        builder.Property(transfer => transfer.Iban);

        builder.Property(transfer => transfer.BankReference).HasMaxLength(BankTransfer.BankReferenceMaxLength);
        builder.Property(transfer => transfer.PaidOn);

        // Restrict: an account is only switched off (ADR 0022). Null on the transfers recorded before 7.1c.
        builder.HasOne<MoneyAccount>().WithMany().HasForeignKey(transfer => transfer.MoneyAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}
