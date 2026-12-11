using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Paging;
using Yalfan.Application.Notifications;
using Yalfan.Application.Notifications.ListSmsGroups;
using Yalfan.Application.Notifications.SearchSentSms;
using Yalfan.Application.Notifications.TurnSmsGroup;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The owner's SMS page (ADR 0055): one switch per group of messages, and the messages sent with
/// whether each arrived. Owner only, on the whole group, so a route added here later cannot be left
/// open by forgetting it (the developer, 1405/09/20: «صاحب کارگاه بتونه که همه دسترسی ها رو داشته
/// باشه»; other staff's permissions are Q.16). A turn answers the whole group.
/// </summary>
public sealed class SmsEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var sms = endpoints.MapGroup("/panel/sms").WithTags("Sms").RequireAuthorization(Policies.Owner);

        sms.MapGet("/groups", async Task<Results<Ok<IReadOnlyList<SmsGroupDetails>>, ProblemHttpResult>> (
                IQueryHandler<ListSmsGroupsQuery, IReadOnlyList<SmsGroupDetails>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListSmsGroupsQuery(), cancellationToken)).ToOk());

        sms.MapPost("/groups/{group}/on", async Task<Results<Ok<SmsGroupDetails>, ProblemHttpResult>> (
                string group,
                ICommandHandler<TurnSmsGroupCommand, SmsGroupDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new TurnSmsGroupCommand(group, On: true), cancellationToken)).ToOk());

        sms.MapPost("/groups/{group}/off", async Task<Results<Ok<SmsGroupDetails>, ProblemHttpResult>> (
                string group,
                ICommandHandler<TurnSmsGroupCommand, SmsGroupDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new TurnSmsGroupCommand(group, On: false), cancellationToken)).ToOk());

        sms.MapGet("/messages", async Task<Results<Ok<PagedList<SentSmsListItem>>, ProblemHttpResult>> (
                string? group,
                string? search,
                int? page,
                int? pageSize,
                IQueryHandler<SearchSentSmsQuery, PagedList<SentSmsListItem>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SearchSentSmsQuery(group, search, page, pageSize), cancellationToken)).ToOk());
    }
}
