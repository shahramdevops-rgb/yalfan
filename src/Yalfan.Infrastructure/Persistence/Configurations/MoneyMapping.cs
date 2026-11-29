using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Yalfan.Domain.Common;

namespace Yalfan.Infrastructure.Persistence.Configurations;

/// <summary>
/// An amount of money as plain columns of its row (ADR 0002, point 8): a bigint of the
/// currency's smallest unit and a 3-letter currency code. A code not in <see cref="Currency"/>
/// cannot be read back, so a hand-written "IRT" fails loudly instead of being taken as Rial.
/// </summary>
internal static class MoneyMapping
{
    public static void Map(ComplexPropertyBuilder<Money> money, string amountColumn, string currencyColumn)
    {
        money.Property(m => m.Amount).HasColumnName(amountColumn);
        money.Property(m => m.Currency)
            .HasConversion(currency => currency.Code, code => Currency.FromCode(code).Value)
            .HasColumnName(currencyColumn)
            .HasMaxLength(3);
    }
}
