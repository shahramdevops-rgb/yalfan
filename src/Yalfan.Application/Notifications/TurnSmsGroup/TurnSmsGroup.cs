using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Notifications.TurnSmsGroup;

public sealed record TurnSmsGroupCommand(string Group, bool On);

/// <summary>
/// Turns a group of messages on or off (ADR 0055). From the save on, none of its messages is
/// queued while it is off; one queued before still goes. The turn is in the audit, by the save
/// itself (ADR 0013). Turning it to where it already is writes nothing and answers the group as
/// it is, so a second tap or a second owner doing the same is harmless.
/// </summary>
internal sealed class TurnSmsGroupHandler(IAppDbContext db)
    : ICommandHandler<TurnSmsGroupCommand, SmsGroupDetails>
{
    public async Task<Result<SmsGroupDetails>> Handle(TurnSmsGroupCommand command, CancellationToken cancellationToken)
    {
        var group = SmsGroups.Find(command.Group);
        if (group is null)
        {
            return NotificationErrors.SmsGroupNotFound;
        }

        var row = await db.SmsSwitches.SingleOrDefaultAsync(each => each.Group == group.Key, cancellationToken);
        if (row is null)
        {
            // Every group has its row from its migration (a test checks it). Should one be missing,
            // the page shows the group on, as the queue treats it, so the owner's turn makes its
            // row rather than answering that a group he sees does not exist (found by the review
            // of 10.1b); the audit records it as created.
            row = SmsSwitch.For(group.Key);
            db.SmsSwitches.Add(row);
        }

        row.Turn(command.On);
        await db.SaveChangesAsync(cancellationToken);

        return (await SmsGroupReading.ReadAsync(db, [group], cancellationToken))[0];
    }
}
