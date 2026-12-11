using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Parties;
using Yalfan.Domain.Common;
using Yalfan.Domain.Notifications;

namespace Yalfan.Application.Notifications.SearchSentSms;

/// <summary>
/// The messages sent, for the owner (ADR 0055): the newest first, a page at a time, narrowed to
/// one group, and found by part of the name of whoever got them or part of the number. Only the
/// business messages: a login code is never listed, by the developer's decision (1405/09/20,
/// «کد ورود رو نیاز نداریم»), though its code was never stored.
/// </summary>
public sealed record SearchSentSmsQuery(string? Group, string? Search, int? Page, int? PageSize);

/// <summary>
/// One message as the owner reads it. <paramref name="Recipient"/> is the contractor or staff user
/// whose number it went to, as the number belongs today, or null for a number no one has now.
/// <paramref name="Text"/> is its words as the phone shows them, worded again; null when its
/// values cannot be worded. <paramref name="Failure"/> is the last reason it was not taken, as
/// the provider gave it (its status code, <c>timeout</c>, <c>network</c>, <c>expired</c>,
/// <c>error</c>), and <paramref name="DeliveryCode"/> the provider's own delivery status, both to
/// look up and each frontend to say in its words.
/// </summary>
public sealed record SentSmsListItem(
    Guid Id,
    DateTimeOffset QueuedAt,
    string MobileNumber,
    string? Recipient,
    string Kind,
    string Group,
    string? Text,
    SentSmsState State,
    int Attempts,
    DateTimeOffset? NextAttemptAt,
    DateTimeOffset? SentAt,
    string? Failure,
    string? DeliveryCode);

/// <summary>Where a message is, in one word for the owner's list.</summary>
public enum SentSmsState
{
    /// <summary>Waiting for its first try.</summary>
    Queued,

    /// <summary>Tried and not taken; tried again at <see cref="SentSmsListItem.NextAttemptAt"/>.</summary>
    Retrying,

    /// <summary>The provider took it; no word yet on whether it reached the phone.</summary>
    OnItsWay,

    Delivered,

    /// <summary>The operator could not deliver it, or the phone's owner blocked the line.</summary>
    NotDelivered,

    /// <summary>Taken, but the provider no longer knows where it went.</summary>
    Unknown,

    /// <summary>Never taken: refused, or given up after a day.</summary>
    Failed,
}

public sealed class SearchSentSmsValidator : AbstractValidator<SearchSentSmsQuery>
{
    public SearchSentSmsValidator()
    {
        RuleFor(query => query.Group)
            .Must(group => group is null || SmsGroups.Find(group) is not null)
            .WithErrorCode(NotificationErrors.SmsGroupNotFound.Code);
        RuleFor(query => query.Search).MaximumLength(PartySearch.SearchMaxLength);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class SearchSentSmsHandler(IAppDbContext db, ISmsWords words)
    : IQueryHandler<SearchSentSmsQuery, PagedList<SentSmsListItem>>
{
    public async Task<Result<PagedList<SentSmsListItem>>> Handle(SearchSentSmsQuery query, CancellationToken cancellationToken)
    {
        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? Paging.DefaultPageSize;

        // The kinds of one group, or of every group: either way a login code is left out.
        var kinds = (SmsGroups.Find(query.Group) is { } group ? group.Kinds : SmsGroups.All.SelectMany(each => each.Kinds)).ToList();
        var messages = db.SentSms.AsNoTracking().Where(sms => kinds.Contains(sms.Kind));

        var term = PersianText.Normalize(query.Search);
        if (term.Length > 0)
        {
            var named = await NumbersNamedAsync(term, cancellationToken);
            var digits = PartySearch.MobileDigits(term);

            // The mobile is a value object stored as text through a converter; the cast through
            // object lets EF compare and search the stored text, as the contractors' search does.
            messages = digits is null
                ? messages.Where(sms => named.Contains((string)(object)sms.MobileNumber))
                : messages.Where(sms => named.Contains((string)(object)sms.MobileNumber) || ((string)(object)sms.MobileNumber).Contains(digits));
        }

        var totalCount = await messages.CountAsync(cancellationToken);

        // The id keeps the pages stable when two messages share their moment.
        var found = await messages
            .OrderByDescending(sms => sms.QueuedAt)
            .ThenByDescending(sms => sms.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var recipients = await RecipientsAsync(found.Select(sms => sms.MobileNumber.Value).Distinct().ToList(), cancellationToken);

        var items = found
            .Select(sms => new SentSmsListItem(
                sms.Id,
                sms.QueuedAt,
                sms.MobileNumber.Value,
                recipients.GetValueOrDefault(sms.MobileNumber.Value),
                sms.Kind,
                SmsGroups.Of(sms.Kind)!,
                sms.Values is null ? null : words.Of(sms.MobileNumber, sms.Kind, sms.Values),
                StateOf(sms),
                sms.Attempts,
                sms.NextAttemptAt,
                sms.SentAt,
                sms.Failure,
                sms.DeliveryCode))
            .ToList();

        return new PagedList<SentSmsListItem>(items, totalCount, page, pageSize);
    }

    internal static SentSmsState StateOf(SentSms sms) => sms.Outcome switch
    {
        SentSmsOutcome.Queued => sms.Attempts == 0 ? SentSmsState.Queued : SentSmsState.Retrying,
        SentSmsOutcome.Failed => SentSmsState.Failed,
        _ => sms.Delivery switch
        {
            SmsDelivery.Delivered => SentSmsState.Delivered,
            SmsDelivery.NotDelivered => SentSmsState.NotDelivered,
            SmsDelivery.Unknown => SentSmsState.Unknown,
            _ => SentSmsState.OnItsWay,
        },
    };

    /// <summary>The numbers of the contractors and staff users whose name holds the term.</summary>
    private async Task<List<string>> NumbersNamedAsync(string term, CancellationToken cancellationToken)
    {
        // A contractor's name is stored normalized (Arabic «ي» and «ك» made Persian), as the term
        // is, so the database compares them.
        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => contractor.FullName.Contains(term))
            .Select(contractor => contractor.MobileNumber)
            .ToListAsync(cancellationToken);

        // A staff user's name is stored only trimmed, so it is normalized here before it is
        // compared, or a manager saved as «علي» could never be found (found by the review of
        // 10.1b). In memory: the panel has a handful of users.
        var users = (await db.Users.AsNoTracking()
                .SelectMany(user => user.LoginNumbers, (user, number) => new { user.FullName, number.MobileNumber })
                .ToListAsync(cancellationToken))
            .Where(user => PersianText.Normalize(user.FullName).Contains(term, StringComparison.Ordinal))
            .Select(user => user.MobileNumber);

        return contractors.Concat(users).Select(mobile => mobile.Value).Distinct().ToList();
    }

    /// <summary>
    /// Whose each number is today: a contractor's (his profile's mobile is unique), else a staff
    /// user's (one of his login numbers). Messages go to contractors and, for the late summary,
    /// to the manager; a number that belongs to both is named by the contractor.
    /// </summary>
    private async Task<Dictionary<string, string>> RecipientsAsync(List<string> mobiles, CancellationToken cancellationToken)
    {
        if (mobiles.Count == 0)
        {
            return [];
        }

        var contractors = await db.Contractors.AsNoTracking()
            .Where(contractor => mobiles.Contains((string)(object)contractor.MobileNumber))
            .Select(contractor => new { contractor.MobileNumber, contractor.FullName })
            .ToListAsync(cancellationToken);
        var users = await db.Users.AsNoTracking()
            .SelectMany(user => user.LoginNumbers, (user, number) => new { number.MobileNumber, user.FullName })
            .Where(pair => mobiles.Contains((string)(object)pair.MobileNumber))
            .ToListAsync(cancellationToken);

        var names = new Dictionary<string, string>();
        foreach (var user in users)
        {
            names[user.MobileNumber.Value] = user.FullName;
        }

        foreach (var contractor in contractors)
        {
            names[contractor.MobileNumber.Value] = contractor.FullName;
        }

        return names;
    }
}
