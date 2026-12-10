using System.Globalization;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Common.Validation;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Identity.RequestLoginCode;

/// <summary>The door is the route's, set by the endpoint, never read from the body.</summary>
public sealed record RequestLoginCodeCommand(string? MobileNumber, LoginDoor Door);

/// <summary>What the panel needs for its countdown. The same answer comes back for every number.</summary>
public sealed record LoginCodeRequested(int ExpiresInSeconds, int ResendAfterSeconds);

public sealed class RequestLoginCodeValidator : AbstractValidator<RequestLoginCodeCommand>
{
    public RequestLoginCodeValidator()
    {
        RuleFor(command => command.MobileNumber).MustBeMobileNumber();
    }
}

/// <summary>
/// Sends a login code to a number this door opens for: a staff user's switched-on number at the
/// panel, an active contractor's mobile at the app (ADR 0046). A number with no such account, a
/// switched-off number, a number of the other door, or one that asked too often, gets the same
/// answer and no SMS: the endpoint must not reveal which numbers belong to staff or to
/// contractors, and must not send SMS at the workshop's cost on a stranger's request. The wait and
/// the hourly limit count per number (ADR 0026), so codes asked on a stolen phone do not block the
/// owner's other phone. Every send is recorded, and a provider that does not take the message
/// changes nothing in the answer either (ADR 0044): only numbers with an account get an SMS, so
/// only they could fail, and a different answer would show which numbers have one.
/// </summary>
internal sealed partial class RequestLoginCodeHandler(
    IAppDbContext db,
    ISmsSender sms,
    IClock clock,
    ILogger<RequestLoginCodeHandler> logger) : ICommandHandler<RequestLoginCodeCommand, LoginCodeRequested>
{
    private static readonly LoginCodeRequested Answer = new(
        (int)OtpCode.Lifetime.TotalSeconds,
        (int)SessionPolicy.CodeResendInterval.TotalSeconds);

    public async Task<Result<LoginCodeRequested>> Handle(RequestLoginCodeCommand command, CancellationToken cancellationToken)
    {
        var mobile = MobileNumber.Create(command.MobileNumber).Value;
        var now = clock.UtcNow;

        var user = await UserLogin.HoldingNumber(db, command.Door, mobile).SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            LogUnknownNumber(logger, command.Door);
            return Answer;
        }

        var hourAgo = now - TimeSpan.FromHours(1);
        var recent = await db.OtpCodes
            .Where(code => code.UserId == user.Id && code.MobileNumber == mobile && code.CreatedAt > hourAgo)
            .Select(code => code.CreatedAt)
            .ToListAsync(cancellationToken);

        if (recent.Count >= SessionPolicy.MaxCodesPerHour
            || recent.Exists(createdAt => now - createdAt < SessionPolicy.CodeResendInterval))
        {
            LogThrottled(logger, user.Id, command.Door);
            return Answer;
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        db.OtpCodes.Add(OtpCode.Issue(user.Id, mobile, code, now));
        await db.SaveChangesAsync(cancellationToken);

        // Each door's code names its own site, so the phone offers it only there (ADR 0044, ADR 0046).
        var kind = command.Door == LoginDoor.App ? SmsKinds.AppLoginCode : SmsKinds.LoginCode;
        var message = new SmsMessage(mobile, kind, new Dictionary<string, string> { ["code"] = code });

        // Not cancelled with the request: once Kavenegar has the message it is sent and paid for,
        // so a dropped connection must not lose its record (ADR 0044 point 11). The provider's own
        // timeout bounds the wait.
        var receipt = await sms.SendAsync(message, CancellationToken.None);
        if (!receipt.IsAccepted)
        {
            LogNotSent(logger, user.Id, receipt.Provider, receipt.Failure);
        }

        db.SentSms.Add(receipt.IsAccepted
            ? SentSms.Accepted(mobile, message.Kind, receipt.Provider, receipt.ProviderMessageId, clock.UtcNow)
            : SentSms.Failed(mobile, message.Kind, receipt.Provider, receipt.Failure!, clock.UtcNow));
        await db.SaveChangesAsync(CancellationToken.None);

        return Answer;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Login code asked at the {Door} door for a number with no active account there, or switched off")]
    private static partial void LogUnknownNumber(ILogger logger, LoginDoor door);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Login code refused for user {UserId} at the {Door} door: asked too often")]
    private static partial void LogThrottled(ILogger logger, Guid userId, LoginDoor door);

    [LoggerMessage(Level = LogLevel.Error, Message = "Login code for user {UserId} not sent: {Provider} answered {Failure}")]
    private static partial void LogNotSent(ILogger logger, Guid userId, string provider, string? failure);
}
