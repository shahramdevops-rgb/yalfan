using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Parties;

namespace Yalfan.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table => table.HasCheckConstraint(
            "ck_users_contractor_account",
            "(role = 'Contractor') = (contractor_id IS NOT NULL)"));
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).ValueGeneratedNever();

        // Sorted in Persian alphabetical order on the users screen, like contractors (ADR 0019).
        builder.Property(user => user.FullName)
            .HasMaxLength(User.FullNameMaxLength)
            .UseCollation(PersianCollation.Name)
            .IsRequired();

        // Stored as text ("Owner"), so a report or a hand-written query reads it without a lookup
        // table and reordering the enum never changes stored meaning.
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);

        builder.Ignore(user => user.IsOwnerAccount);
        builder.Ignore(user => user.IsContractorAccount);

        // A contractor's login to the app (ADR 0046): one account per contractor, and the account
        // exactly when the role says so, so a staff account can never be read as a contractor's.
        builder.HasOne<Contractor>().WithOne().HasForeignKey<User>(user => user.ContractorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(user => user.ContractorId).IsUnique();

        // A table of their own (ADR 0026): an owner account logs in with several numbers, each
        // switched on and off by itself, and each change is audited as a row of this table.
        builder.OwnsMany(user => user.LoginNumbers, number =>
        {
            number.ToTable("user_login_numbers");
            number.WithOwner().HasForeignKey("UserId");
            number.HasKey(x => x.Id);
            number.Property(x => x.Id).ValueGeneratedNever();

            number.Property(x => x.MobileNumber)
                .HasConversion(mobile => mobile.Value, value => MobileNumber.Create(value).Value)
                .HasMaxLength(11)
                .IsRequired();

            // One account per number, whoever holds it: the number is how a person logs in.
            number.HasIndex(x => x.MobileNumber).IsUnique();
        });

        builder.Navigation(user => user.LoginNumbers).HasField("_loginNumbers").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
