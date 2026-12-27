namespace Yalfan.Domain.Ledger;

/// <summary>Where the workshop's money is kept (task 7.1, ADR 0093).</summary>
public enum MoneyAccountKind
{
    /// <summary>An account at a bank.</summary>
    Bank,

    /// <summary>«صندوق»: the cash in the workshop.</summary>
    Cash,
}
