using FluentValidation;
using Yalfan.Domain.Production;

namespace Yalfan.Application.Production;

/// <summary>The checks of a delivery's counts that need no database, shared by recording and correcting one.</summary>
internal static class DeliveryRules
{
    /// <summary>A count is sent, zero included, and in range; the Domain checks it against the pieces still out.</summary>
    public static void Count<T>(this IRuleBuilder<T, int?> rule) =>
        rule.NotNull().InclusiveBetween(0, DeliveryCounts.MaxCount);

    /// <summary>The counts as the Domain takes them; the validator has made sure every value is there.</summary>
    public static DeliveryCounts Counts(int? accepted, int? rework, int? rejected) =>
        new(accepted!.Value, rework!.Value, rejected!.Value);
}
