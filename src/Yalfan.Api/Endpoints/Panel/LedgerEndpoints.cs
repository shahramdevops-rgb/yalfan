using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Ledger.GetContractorAccount;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Contractors' accounts (ADR 0037). Every staff role may read one, because the operator records
/// the payments with the bank's reference (answered 1405/09/06) and cannot do it without seeing
/// the account. Nothing here writes: work is credited by its checks (task 2.5), and advances,
/// payments, deductions and their reversals come with task 2.6. No IBAN is in an account.
/// </summary>
public sealed class LedgerEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var ledger = endpoints.MapGroup("/panel/ledger").WithTags("Ledger").RequireAuthorization(Policies.Staff);

        ledger.MapGet("/contractors/{contractorId:guid}", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                IQueryHandler<GetContractorAccountQuery, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetContractorAccountQuery(contractorId), cancellationToken)).ToOk());
    }
}
