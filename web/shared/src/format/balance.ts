import type { RialAmount } from './money';

// A contractor's balance is in Rial and carries its sign (ADR 0037): positive what the workshop
// owes him, negative what he owes the workshop. The panel and the app both say whose it is in
// words and show the figure with no minus (ADR 0039), so both read the sign here.

/** Whose the balance is: the workshop owes him, he owes the workshop, or nobody owes. */
export type Side = 'owed' | 'owes' | 'even';

export function sideOf(balance: RialAmount): Side {
  const value = BigInt(balance);
  return value > 0n ? 'owed' : value < 0n ? 'owes' : 'even';
}

/** The figure beside the word that says whose it is («بدهی …»), so without its minus. */
export function magnitude(amount: RialAmount): `${number}` {
  const value = BigInt(amount);
  return (value < 0n ? -value : value).toString() as `${number}`;
}
