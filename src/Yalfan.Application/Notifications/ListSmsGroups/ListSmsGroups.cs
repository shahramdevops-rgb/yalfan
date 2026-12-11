using Yalfan.Application.Common;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Domain.Common;

namespace Yalfan.Application.Notifications.ListSmsGroups;

public sealed record ListSmsGroupsQuery;

/// <summary>Every group of messages with its switch, for the owner's page (ADR 0055).</summary>
internal sealed class ListSmsGroupsHandler(IAppDbContext db)
    : IQueryHandler<ListSmsGroupsQuery, IReadOnlyList<SmsGroupDetails>>
{
    public async Task<Result<IReadOnlyList<SmsGroupDetails>>> Handle(ListSmsGroupsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await SmsGroupReading.ReadAsync(db, SmsGroups.All, cancellationToken));
}
