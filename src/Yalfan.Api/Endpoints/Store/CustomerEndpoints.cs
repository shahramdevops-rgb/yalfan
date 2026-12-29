using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Identity.EndCustomerSession;
using Yalfan.Application.Identity.GetCurrentCustomer;
using Yalfan.Application.Identity.LogInCustomer;
using Yalfan.Application.Identity.Logout;
using Yalfan.Application.Identity.RequestCustomerCode;
using Yalfan.Application.Identity.RequestLoginCode;

namespace Yalfan.Api.Endpoints.Store;

/// <summary>
/// The customer's door (task 12.1, ADR 0099), <c>/customer/…</c>: his login at the store, and later his orders. A door apart
/// from <c>/store</c>, which is open to anyone, read only and kept for a minute. Called by the store's own server from inside
/// the stack, as <c>/store</c> is (ADR 0062 point 8); the proxy forwards it at no host. So there is no limit per address
/// here, where every request comes from that one server: the store counts its visitors itself, and here are the limits
/// per number and over all.
/// </summary>
public sealed class CustomerEndpoints : IEndpointModule
{
    public const string RoutePrefix = "/customer";

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var customer = endpoints.MapGroup(RoutePrefix).WithTags("Customer").RequireAuthorization(Policies.Customer);

        customer.MapGet("/me", async Task<Results<Ok<CustomerDetails>, ProblemHttpResult>> (
                IQueryHandler<GetCurrentCustomerQuery, CustomerDetails> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetCurrentCustomerQuery(), cancellationToken)).ToOk());

        customer.MapPost("/auth/logout", async Task<NoContent> (
                ICommandHandler<EndCustomerSessionCommand, LogoutResult> handler,
                CancellationToken cancellationToken) =>
            {
                await handler.Handle(new EndCustomerSessionCommand(), cancellationToken);
                return TypedResults.NoContent();
            });

        var auth = endpoints.MapGroup(RoutePrefix + "/auth").WithTags("Customer");

        auth.MapPost("/otp", async Task<Results<Ok<LoginCodeRequested>, ProblemHttpResult>> (
                LoginCodeRequest request,
                ICommandHandler<RequestCustomerCodeCommand, LoginCodeRequested> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new RequestCustomerCodeCommand(request.MobileNumber), cancellationToken)).ToOk())
            .AllowAnonymous();

        auth.MapPost("/login", async Task<Results<Ok<CustomerSessionStarted>, ProblemHttpResult>> (
                LoginRequest request,
                ICommandHandler<LogInCustomerCommand, CustomerSessionStarted> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new LogInCustomerCommand(request.MobileNumber, request.Code), cancellationToken)).ToOk())
            .AllowAnonymous();

        auth.MapDevelopmentLoginCode(SmsKinds.StoreLoginCode);
    }
}
