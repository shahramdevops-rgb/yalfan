using Yalfan.Domain.Common;

namespace Yalfan.Domain.Ledger;

public static class LedgerErrors
{
    /// <summary>The contractor whose account is asked for does not exist.</summary>
    public static readonly Error ContractorNotFound = Error.NotFound("ledger.contractor_not_found");

    /// <summary>
    /// An amount is more than zero: the kind gives its direction (ADR 0037), so a minus sign is
    /// never typed, and an entry of nothing means nothing.
    /// </summary>
    public static readonly Error AmountNotPositive = Error.Validation("ledger.amount_not_positive");

    /// <summary>The entry to take back is not in this account.</summary>
    public static readonly Error EntryNotFound = Error.NotFound("ledger.entry_not_found");

    /// <summary>
    /// The entry is taken back already, or is itself a reversal: an entry is taken back once, and
    /// a reversal is never taken back; the entry is made again instead.
    /// </summary>
    public static readonly Error EntryReversed = Error.Conflict("ledger.entry_reversed");

    /// <summary>A reversal says why: a reversal with no reason means nothing later.</summary>
    public static readonly Error ReasonRequired = Error.Validation("ledger.reason_required");

    public static readonly Error ReasonTooLong = Error.Validation("ledger.reason_too_long");
}
