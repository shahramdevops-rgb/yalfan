using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Reports.GetContractorBalances;
using Yalfan.Application.Reports.GetContractorQuality;
using Yalfan.Application.Reports.GetSpending;
using Yalfan.Application.Reports.GetWorkOut;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// The contractors' reports (task 2.11, ADR 0043): read only, added up from the ledger and the work
/// orders, nothing stored. Every staff role reads them, as every staff role reads an account (ADR
/// 0037): they show nothing an account does not, and no IBAN.
/// <para>
/// What the workshop's money went on (task 7.3b, ADR 0096) is for the owner and the manager alone, as the accounts it is
/// added up from are.
/// </para>
/// </summary>
public sealed class ReportEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var contractors = endpoints.MapGroup("/panel/reports/contractors").WithTags("Reports").RequireAuthorization(Policies.Staff);

        contractors.MapGet("/balances", async Task<Results<Ok<ContractorBalances>, ProblemHttpResult>> (
                IQueryHandler<GetContractorBalancesQuery, ContractorBalances> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetContractorBalancesQuery(), cancellationToken)).ToOk());

        contractors.MapGet("/work-out", async Task<Results<Ok<IReadOnlyList<WorkOrderOut>>, ProblemHttpResult>> (
                IQueryHandler<GetWorkOutQuery, IReadOnlyList<WorkOrderOut>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetWorkOutQuery(), cancellationToken)).ToOk());

        contractors.MapGet("/quality", async Task<Results<Ok<IReadOnlyList<ContractorQuality>>, ProblemHttpResult>> (
                IQueryHandler<GetContractorQualityQuery, IReadOnlyList<ContractorQuality>> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetContractorQualityQuery(), cancellationToken)).ToOk());

        endpoints.MapGet("/panel/reports/spending", async Task<Results<Ok<Spending>, ProblemHttpResult>> (
                DateOnly? from,
                DateOnly? to,
                IQueryHandler<GetSpendingQuery, Spending> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetSpendingQuery(from, to), cancellationToken)).ToOk())
            .WithTags("Reports")
            .RequireAuthorization(Policies.OwnerOrManager);
    }
}
