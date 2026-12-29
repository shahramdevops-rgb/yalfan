using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Parties;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(customer => customer.Id);
        builder.Property(customer => customer.Id).ValueGeneratedNever();

        // Not copied into the audit, which nothing is ever taken out of: the store's privacy page promises a buyer that
        // his number can be deleted (ADR 0097 point 5, ADR 0099).
        builder.Property(customer => customer.MobileNumber)
            .HasConversion(mobile => mobile.Value, value => MobileNumber.Create(value).Value)
            .HasMaxLength(11)
            .IsRequired()
            .IsAuditRedacted();

        // One customer per number, also in the database: the number is how he logs in.
        builder.HasIndex(customer => customer.MobileNumber).IsUnique();
    }
}
