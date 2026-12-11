using System.Security.Cryptography;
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
    void Add(SmsMessage message);
}

internal sealed class OutgoingSms(IAppDbContext db, IClock clock) : IOutgoingSms
{
    /// <summary>
    /// The local ids stay below 2^53, so any JSON reader on the provider's side keeps them exact.
    /// </summary>
    private const long LocalIdLimit = 1L << 53;

    public void Add(SmsMessage message)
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

        db.SentSms.Add(SentSms.Queue(message.To, message.Kind, message.Values, NewLocalId(), clock.UtcNow));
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
