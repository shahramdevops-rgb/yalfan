using Microsoft.AspNetCore.Http.HttpResults;
using Yalfan.Api.Common.Endpoints;
using Yalfan.Api.Common.Errors;
using Yalfan.Api.Common.Security;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Ledger;
using Yalfan.Application.Ledger.GetContractorAccount;
using Yalfan.Application.Ledger.ListPaymentAccounts;
using Yalfan.Application.Ledger.RecordCredit;
using Yalfan.Application.Ledger.RecordDeduction;
using Yalfan.Application.Ledger.RecordTransfer;
using Yalfan.Application.Ledger.ReverseEntry;
using Yalfan.Application.Ledger.SettleWork;
using Yalfan.Domain.Ledger;

namespace Yalfan.Api.Endpoints.Panel;

/// <summary>
/// Contractors' accounts (ADR 0037). Every staff role may read one, because the operator records
/// the payments with the bank's reference (answered 1405/09/06) and cannot do it without seeing
/// the account. Work is credited by its checks (task 2.5); advances, payments and deductions are
/// typed here (task 2.6, ADR 0039), each with the account's revision the page was showing, and
/// each answers the whole account with its new revision. The IBAN is only ever masked here. A
/// contractor's finished work orders are settled here too (task 2.7, ADR 0040), and a work order
/// that paid him too little is made right by a credit (task 2.7b, ADR 0041). An advance or a payment
/// says which of the workshop's bank accounts it left, by its name alone (task 7.1c, ADR 0093).
/// </summary>
public sealed class LedgerEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var ledger = endpoints.MapGroup("/panel/ledger").WithTags("Ledger").RequireAuthorization(Policies.Staff);
        var accounts = ledger.MapGroup("/contractors/{contractorId:guid}");

        // Every staff role, unlike the workshop's accounts themselves: names, and nothing of what is in them.
        ledger.MapGet("/payment-accounts", async Task<Results<Ok<PaymentAccounts>, ProblemHttpResult>> (
                IQueryHandler<ListPaymentAccountsQuery, PaymentAccounts> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new ListPaymentAccountsQuery(), cancellationToken)).ToOk());

        accounts.MapGet("/", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                IQueryHandler<GetContractorAccountQuery, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new GetContractorAccountQuery(contractorId), cancellationToken)).ToOk());

        // Every staff role: the operator records what the owner sent or the manager decided
        // (decided on the plan of 2.6); the audit records who.
        accounts.MapPost("/transfers", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                TransferRequest request,
                ICommandHandler<RecordTransferCommand, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordTransferCommand(
                        contractorId, request.Revision, request.Kind, request.Amount, request.PaidOn, request.BankReference, request.FromAccountId),
                    cancellationToken)).ToOk());

        accounts.MapPost("/deductions", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                DeductionRequest request,
                ICommandHandler<RecordDeductionCommand, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordDeductionCommand(contractorId, request.Revision, request.Amount, request.Reason), cancellationToken)).ToOk());

        // Only the owner and the manager: a credit adds to what he is owed, as taking a payment back
        // does (the roadmap, task 2.7b; ADR 0041).
        accounts.MapPost("/credits", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                CreditRequest request,
                ICommandHandler<RecordCreditCommand, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new RecordCreditCommand(contractorId, request.Revision, request.WorkOrderId, request.Amount, request.Reason),
                    cancellationToken)).ToOk())
            .RequireAuthorization(Policies.OwnerOrManager);

        // Every staff role: a settlement moves no money and closes only work orders with nothing
        // out (decided on the plan of 2.7, ADR 0040); the audit records who.
        accounts.MapPost("/settlements", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                SettlementRequest request,
                ICommandHandler<SettleWorkCommand, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(new SettleWorkCommand(contractorId, request.WorkOrders), cancellationToken)).ToOk());

        // Only the owner and the manager: taking back a payment raises what he is owed and could
        // pay him twice, as a delivery's correction moves money (decided on the plan of 2.6).
        accounts.MapPost("/entries/{entryId:guid}/reversal", async Task<Results<Ok<ContractorAccount>, ProblemHttpResult>> (
                Guid contractorId,
                Guid entryId,
                ReversalRequest request,
                ICommandHandler<ReverseEntryCommand, ContractorAccount> handler,
                CancellationToken cancellationToken) =>
                (await handler.Handle(
                    new ReverseEntryCommand(contractorId, entryId, request.Revision, request.Reason), cancellationToken)).ToOk())
            .RequireAuthorization(Policies.OwnerOrManager);
    }
}

/// <summary>
/// An advance or a payment sent to the contractor's IBAN: how much in Rial, the day it was sent,
/// the bank's tracking number when there is one, and the workshop's bank account it left, with the
/// account's revision the page was showing.
/// </summary>
public sealed record TransferRequest(
    int? Revision, LedgerEntryKind? Kind, long? Amount, DateOnly? PaidOn, string? BankReference, Guid? FromAccountId);

/// <summary>An amount in Rial taken off what he is owed and what for, with the account's revision.</summary>
public sealed record DeductionRequest(int? Revision, long? Amount, string? Reason);

/// <summary>
/// An amount in Rial added to what he is owed for his work order that paid him too little, and
/// what for, with the account's revision (ADR 0041).
/// </summary>
public sealed record CreditRequest(int? Revision, Guid? WorkOrderId, long? Amount, string? Reason);

/// <summary>Why an entry typed in the account is taken back, with the account's revision.</summary>
public sealed record ReversalRequest(int? Revision, string? Reason);

/// <summary>The work orders ticked for a settlement, each with the revision the page was showing (ADR 0040).</summary>
public sealed record SettlementRequest(IReadOnlyList<SettledWorkOrderRequest>? WorkOrders);
