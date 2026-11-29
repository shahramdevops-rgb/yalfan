using Microsoft.EntityFrameworkCore;
using Yalfan.Application.Common;
using Yalfan.Domain.Common;
using Yalfan.Domain.Ledger;

namespace Yalfan.Application.Ledger;

/// <summary>Answers an account as the panel reads it, and takes an entry back for the use cases that correct one.</summary>
internal static class LedgerRecords
{
    /// <summary>The entries, in the order given, each naming the reversal that took it back or the entry it takes back.</summary>
    public static IReadOnlyList<LedgerEntryDetails> Details(IReadOnlyList<LedgerEntry> entries)
    {
        var reversedBy = entries
            .Where(entry => entry.ReversesId is not null)
            .ToDictionary(entry => entry.ReversesId!.Value, entry => entry.Id);

        return entries
            .Select(entry => new LedgerEntryDetails(
                entry.Id,
                entry.Kind,
                entry.Amount.Amount,
                entry.RecordedAt,
                entry.ReversesId,
                reversedBy.TryGetValue(entry.Id, out var reversal) ? reversal : null,
                entry.Reason))
            .ToList();
    }

    /// <summary>
    /// Takes back one entry of a contractor's account with its reason (ADR 0037): the reversal is
    /// added to be saved by the caller, in the same save as whatever it corrects (a delivery's
    /// correction, task 2.5). An entry taken back already is refused here; for two saves at the
    /// same moment the database's unique index refuses the second.
    /// </summary>
    public static async Task<Result<LedgerEntry>> ReverseAsync(
        IAppDbContext db,
        Guid contractorId,
        Guid entryId,
        string? reason,
        DateTimeOffset recordedAt,
        CancellationToken cancellationToken)
    {
        var entry = await db.LedgerEntries.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == entryId && e.ContractorId == contractorId, cancellationToken);
        if (entry is null)
        {
            return LedgerErrors.EntryNotFound;
        }

        if (await db.LedgerEntries.AnyAsync(e => e.ReversesId == entryId, cancellationToken))
        {
            return LedgerErrors.EntryReversed;
        }

        var reversal = entry.Reverse(reason, recordedAt);
        if (reversal.IsSuccess)
        {
            db.LedgerEntries.Add(reversal.Value);
        }

        return reversal;
    }
}
