using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Common.Sms;

/// <summary>
/// Queues a business message (ADR 0054). The message joins the caller's unit of work: it is
/// stored by the same <c>SaveChanges</c> as the change it reports, so a payment and its notice
/// are saved together or not at all, and the background worker sends it after the save. Never a
/// login code: its code would be stored (<see cref="ILoginCodeSender"/> sends those).
/// </summary>
public interface IOutgoingSms
{
    /// <summary>
    /// Adds the message to the caller's save, unless the owner has turned its group off (ADR 0055):
    /// then nothing is queued and the answer is false. A message queued while its group was on is
    /// still sent if the group is turned off before it goes, since its event happened while it was on.
    /// It reads the switch on the caller's DbContext, so several messages of one save are added one
    /// after another, each awaited, never at once (a DbContext runs one query at a time).
    /// </summary>
    Task<bool> AddAsync(SmsMessage message, CancellationToken cancellationToken);
}

internal sealed class OutgoingSms(IAppDbContext db, IClock clock) : IOutgoingSms
{
    /// <summary>
    /// The local ids stay below 2^53, so any JSON reader on the provider's side keeps them exact.
    /// </summary>
    private const long LocalIdLimit = 1L << 53;

    public async Task<bool> AddAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (SmsKinds.IsLoginCode(message.Kind))
        {
            throw new ArgumentException("A login code is never queued: its code would be stored (ADR 0054).", nameof(message));
        }

        if (!SmsKinds.All.Contains(message.Kind))
        {
            throw new ArgumentException($"No words for the SMS kind \"{message.Kind}\".", nameof(message));
        }

        var group = SmsGroups.Of(message.Kind)
            ?? throw new ArgumentException($"The SMS kind \"{message.Kind}\" is in no group (ADR 0055).", nameof(message));

        // A group with no switch row counts as on: a migration forgotten for a new group must not
        // silently stop its messages (a test checks that every group has its row).
        var isOff = await db.SmsSwitches.AsNoTracking().AnyAsync(row => row.Group == group && !row.IsOn, cancellationToken);
        if (isOff)
        {
            return false;
        }

        db.SentSms.Add(SentSms.Queue(message.To, message.Kind, message.Values, NewLocalId(), clock.UtcNow));
        return true;
    }

    /// <summary>
    /// Random, not a sequence: a database wiped or restored would start a sequence again, and the
    /// provider would then take a new message for one it already sent and drop it (ADR 0054).
    /// </summary>
    internal static long NewLocalId()
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        long id;
        do
        {
            RandomNumberGenerator.Fill(bytes);
            id = BitConverter.ToInt64(bytes) & (LocalIdLimit - 1);
        }
        while (id == 0);

        return id;
    }
}
