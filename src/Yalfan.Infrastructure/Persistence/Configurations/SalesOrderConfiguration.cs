using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Parties;
using Yalfan.Domain.Sales;
using Yalfan.Infrastructure.Persistence.Auditing;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// The orders left at the store (task 12.2, ADR 0100). A trigger in the migration refuses to delete one, and to change what it
/// was left with: whose it is, its number, how it is sent and what that cost.
/// </summary>
internal sealed class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> builder)
    {
        // Few checks, and none that a buyer's own typing could fail: PostgreSQL writes a refused row whole in its log, his
        // address and his number with it.
        builder.ToTable("sales_orders", table =>
        {
            table.HasCheckConstraint("ck_sales_orders_number", $"number >= {SalesOrder.FirstNumber}");
            table.HasCheckConstraint(
                "ck_sales_orders_post_cost",
                "(method = 'Post') = (post_cost IS NOT NULL) AND (post_cost IS NULL) = (post_cost_currency IS NULL) "
                + "AND (post_cost IS NULL OR (post_cost >= 0 AND post_cost_currency = 'IRR'))");
            table.HasCheckConstraint("ck_sales_orders_gift_by_post", "NOT is_gift OR method = 'Post'");
        });
        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id).ValueGeneratedNever();

        builder.HasIndex(order => order.Number).IsUnique();

        // Restrict: a customer with orders never disappears from under them.
        builder.HasOne<Customer>().WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);

        // One order of each form a customer sends, even by two requests at the same moment.
        builder.HasIndex(order => new { order.CustomerId, order.FormKey }).IsUnique();

        // By name, so a query and the audit read them.
        builder.Property(order => order.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(order => order.Method).HasConversion<string>().HasMaxLength(10);

        // Whoever he is and wherever he lives is not copied into the audit, which nothing is ever taken out of: the store's
        // privacy page promises that it can be deleted (ADR 0097 point 5, ADR 0099 point 4).
        builder.Property(order => order.BuyerName).HasMaxLength(OrderDelivery.NameMaxLength).IsRequired().IsAuditRedacted();
        builder.Property(order => order.ReceiverName).HasMaxLength(OrderDelivery.NameMaxLength).IsAuditRedacted();
        builder.Property(order => order.ReceiverMobile)
            .HasConversion(mobile => mobile!.Value, value => MobileNumber.Create(value).Value)
            .HasMaxLength(11)
            .IsAuditRedacted();
        builder.Property(order => order.City).HasMaxLength(OrderDelivery.CityMaxLength).IsRequired().IsAuditRedacted();
        builder.Property(order => order.Address).HasMaxLength(OrderDelivery.AddressMaxLength).IsRequired().IsAuditRedacted();
        builder.Property(order => order.HouseNumber).HasMaxLength(OrderDelivery.HouseNumberMaxLength).IsRequired().IsAuditRedacted();
        builder.Property(order => order.Unit).HasMaxLength(OrderDelivery.UnitMaxLength).IsAuditRedacted();
        builder.Property(order => order.PostalCode).HasMaxLength(OrderDelivery.PostalCodeLength).IsAuditRedacted();
        builder.Property(order => order.GiftMessage).HasMaxLength(OrderDelivery.GiftMessageMaxLength).IsAuditRedacted();

        builder.ComplexProperty(order => order.PostCost, money => MoneyMapping.Map(money!, "post_cost", "post_cost_currency"));

        builder.HasMany(order => order.Lines).WithOne().HasForeignKey("SalesOrderId").IsRequired().OnDelete(DeleteBehavior.Restrict);

        // The getter returns a sorted copy; EF reads and fills the list behind it.
        builder.Navigation(order => order.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(order => order.BagsTotal);
        builder.Ignore(order => order.Total);
    }
}
