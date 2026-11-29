namespace Yalfan.Domain.Production;

/// <summary>
/// Where a production order stands (ADR 0034). Whether it has been started is not a status: it
/// is read from its work orders (task 2.2), so it can never disagree with them.
/// </summary>
public enum ProductionOrderStatus
{
    /// <summary>Being made, or still to be made.</summary>
    Open = 1,

    /// <summary>Finished, or given up; reopened by a staff user when closed by mistake.</summary>
    Closed = 2,
}
