namespace Yalfan.Infrastructure.Identity;

/// <summary>
/// The store's login (<c>StoreLogin</c>, ADR 0099): how many codes it sends in an hour and in a day, everybody's together.
/// Far above what a workshop's store needs on a good day, and far below what a night of a program's requests would cost.
/// </summary>
public sealed class StoreLoginOptions
{
    public const string SectionName = "StoreLogin";

    public int CodesPerHour { get; set; } = 100;

    public int CodesPerDay { get; set; } = 500;
}
