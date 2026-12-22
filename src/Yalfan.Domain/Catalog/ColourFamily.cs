namespace Yalfan.Domain.Catalog;

/// <summary>
/// The colours a buyer finds a bag by in the store, filtered or searched («کیف زرد»), guessed from its
/// photo (ADR 0069). A short fixed list, because the guess needs to know what each name looks like,
/// which the operator could not be asked for, and a buyer's filter stays short and the same in the
/// three languages. Each frontend names them in its own words; the API sends the code.
/// </summary>
public enum ColourFamily
{
    Black,
    White,
    Grey,
    Cream,
    Brown,
    Red,
    Orange,
    Yellow,
    Green,
    Blue,
    Navy,
    Pink,
    Purple,
}
