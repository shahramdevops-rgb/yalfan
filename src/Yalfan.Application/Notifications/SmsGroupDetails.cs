using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.History;
using Yalfan.Domain.Audit;

namespace Yalfan.Application.Notifications;

/// <summary>
/// One group of messages on the owner's page (ADR 0055): whether it is on, the kinds it holds, so
/// the page says which messages it stops, and its last turn, so the owner sees since when a
/// group is off and who turned it, which tells him why a contractor got no message.
/// </summary>
public sealed record SmsGroupDetails(string Group, bool IsOn, IReadOnlyList<string> Kinds, SmsSwitchChange? LastChange);

/// <summary>When the switch was last turned, and by whom: a staff user's name, or null for nobody (a job).</summary>
public sealed record SmsSwitchChange(DateTimeOffset At, string? By);

internal static class SmsGroupReading
{
    /// <summary>
    /// The groups in their own order. A group with no switch row reads as on, as the queue treats
    /// it (a test checks that every group has its row).
    /// </summary>
    public static async Task<IReadOnlyList<SmsGroupDetails>> ReadAsync(
        IAppDbContext db,
        IReadOnlyList<SmsGroup> groups,
        CancellationToken cancellationToken)
    {
        var keys = groups.Select(group => group.Key).ToList();
        var switches = await db.SmsSwitches.AsNoTracking()
            .Where(row => keys.Contains(row.Group))
            .ToDictionaryAsync(row => row.Group, row => row.IsOn, cancellationToken);

        // The last turn of each, read from the audit (ADR 0013): one small query per group on the
        // (entity_type, entity_id, occurred_at) index; there are three groups.
        var lastTurns = new Dictionary<string, AuditEntry>();
        foreach (var key in keys)
        {
            var last = await db.AuditEntries
                .Where(entry => entry.EntityType == AuditedTables.SmsSwitches && entry.EntityId == key)
                .OrderByDescending(entry => entry.OccurredAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (last is not null)
            {
                lastTurns[key] = last;
            }
        }

        var userIds = lastTurns.Values.Select(entry => entry.UserId).OfType<Guid>().Distinct().ToList();
        var names = await db.Users.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.FullName, cancellationToken);

        return groups
            .Select(group => new SmsGroupDetails(
                group.Key,
                switches.GetValueOrDefault(group.Key, true),
                group.Kinds,
                lastTurns.TryGetValue(group.Key, out var turn)
                    ? new SmsSwitchChange(turn.OccurredAt, turn.UserId is { } userId ? names.GetValueOrDefault(userId) : null)
                    : null))
            .ToList();
    }
}
