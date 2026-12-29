using System.Globalization;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Common.Validation;
using Yalfan.Application.Identity.RequestLoginCode;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Domain.Common;
using Yalfan.Domain.Identity;

namespace Yalfan.Application.Identity.RequestCustomerCode;

public sealed record RequestCustomerCodeCommand(string? MobileNumber);

public sealed class RequestCustomerCodeValidator : AbstractValidator<RequestCustomerCodeCommand>
{
    public RequestCustomerCodeValidator()
    {
        RuleFor(command => command.MobileNumber).MustBeMobileNumber();
    }
}

/// <summary>
/// Sends a login code to a number typed at the store (ADR 0099). Any number gets one, a customer's or not yet, so unlike
/// the other doors (ADR 0012) the answer says what happened: how long until another code can be asked for, or that none is sent
/// for now. Asked again before that, it sends nothing and gives the time left. No customer is made here: nobody has proved
/// the number is his.
/// </summary>
internal sealed partial class RequestCustomerCodeHandler(
    IAppDbContext db,
    ILoginCodeSender loginCodes,
    StoreCodeLimits limits,
    IClock clock,
    ILogger<RequestCustomerCodeHandler> logger) : ICommandHandler<RequestCustomerCodeCommand, LoginCodeRequested>
{
    /// <summary>
    /// One request counts and adds its code at a time: a thousand at once would each find the limits not reached yet, and
    /// that is what the limits are for. In memory, since the API is one process, and a turn is a few milliseconds; a second
    /// process would need the turn taken in the database, or each would send up to the ceiling (ADR 0099).
    /// </summary>
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    public async Task<Result<LoginCodeRequested>> Handle(RequestCustomerCodeCommand command, CancellationToken cancellationToken)
    {
        var mobile = MobileNumber.Create(command.MobileNumber).Value;
        await OneAtATime.WaitAsync(cancellationToken);
        try
        {
            return await SendAsync(mobile, cancellationToken);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    private async Task<Result<LoginCodeRequested>> SendAsync(MobileNumber mobile, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var dayAgo = now - TimeSpan.FromDays(1);
        var hourAgo = now - TimeSpan.FromHours(1);
        var recent = db.OtpCodes.Where(code => code.UserId == null && code.CreatedAt > dayAgo);

        var ofNumber = await recent
            .Where(code => code.MobileNumber == mobile)
            .OrderByDescending(code => code.CreatedAt)
            .Select(code => new { code.CreatedAt, code.ConsumedAt })
            .ToListAsync(cancellationToken);

        // A code that logged in is over: whoever used it holds the number, and may ask for another at once.
        if (ofNumber is [{ ConsumedAt: null } last, ..] && now - last.CreatedAt < SessionPolicy.CodeResendInterval)
        {
            return Answer(last.CreatedAt, now);
        }

        if (ofNumber.Count >= SessionPolicy.MaxStoreCodesPerDay
            || ofNumber.Count(code => code.CreatedAt > hourAgo) >= SessionPolicy.MaxCodesPerHour)
        {
            LogNumberExhausted(logger);
            return IdentityErrors.CodesExhausted;
        }

        if (await recent.CountAsync(cancellationToken) >= limits.PerDay
            || await recent.CountAsync(code => code.CreatedAt > hourAgo, cancellationToken) >= limits.PerHour)
        {
            LogStoreExhausted(logger, limits.PerHour, limits.PerDay);
            return IdentityErrors.CodesExhausted;
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        db.OtpCodes.Add(OtpCode.IssueAtStore(mobile, code, now));
        await db.SaveChangesAsync(cancellationToken);

        // Handed over only once the code is saved, so a code that is sent always logs in (ADR 0054).
        loginCodes.Send(new SmsMessage(mobile, SmsKinds.StoreLoginCode, new Dictionary<string, string> { ["code"] = code }), userId: null);

        return Answer(now, now);
    }

    private static LoginCodeRequested Answer(DateTimeOffset sentAt, DateTimeOffset now) => new(
        SecondsUntil(sentAt + OtpCode.Lifetime, now),
        SecondsUntil(sentAt + SessionPolicy.CodeResendInterval, now));

    private static int SecondsUntil(DateTimeOffset moment, DateTimeOffset now) => (int)Math.Ceiling((moment - now).TotalSeconds);

    // Without the number, which is personal data.
    [LoggerMessage(Level = LogLevel.Information, Message = "Login code refused at the store: too many to this number")]
    private static partial void LogNumberExhausted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Login codes refused at the store: its {PerHour} an hour or {PerDay} a day are sent, so no customer can log in for now")]
    private static partial void LogStoreExhausted(ILogger logger, int perHour, int perDay);
}
