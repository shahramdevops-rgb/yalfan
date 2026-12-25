namespace Yalfan.Domain.Inventory;

/// <summary>
/// What a row of a material's stock says (task 6.2, ADR 0004). Nothing says «used»: the workshop cannot tell how
/// much thread, lining or cloth a job took (the developer, 1405/10/05), so what was used is the difference between
/// two counts and is never typed.
/// </summary>
public enum StockMovementKind
{
    /// <summary>«خریدیم»: an amount that came in, on the day it came.</summary>
    Purchase,

    /// <summary>«شمردیم»: what is on the shelf, all of it. The stock is this from here on, whatever it was thought to be.</summary>
    Count,
}
