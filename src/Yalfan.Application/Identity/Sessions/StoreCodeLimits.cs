namespace Yalfan.Application.Identity.Sessions;

/// <summary>
/// The most login codes the store sends in an hour and in a day, everybody's together (<c>StoreLogin:CodesPerHour</c>,
/// <c>StoreLogin:CodesPerDay</c>; ADR 0099). At the other doors only the workshop's own people get a code; here anyone has one
/// sent to any number, each a paid SMS, so the bill needs a ceiling whatever is tried. Settings and not constants, since a
/// day that sells well may need more, and that must not wait for a release.
/// </summary>
public sealed record StoreCodeLimits(int PerHour, int PerDay);
