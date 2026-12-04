// What the printed statement works out (task 2.10c, ADR 0040 points 31 to 38): the entries since his last
// settlement, the oldest first, with the balance brought forward from it, as the notebook closes a page
// at each settlement. Kept apart from the paper so it is tested without a browser. Every sum is a whole
// number of Rial, never a floating-point one (ADR 0002).
import type { ContractorAccount } from './accountApi';
import { ledgerRows, type LedgerRow } from './account';
import type { Settlement } from './settling';

/** A whole amount of Rial, as text: a sum may be larger than a number holds exactly. */
type Sum = `${number}`;

const asSum = (value: bigint) => value.toString() as Sum;

const instant = /^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})(?:\.(\d{1,7}))?(Z|[+-]\d{2}:\d{2})$/;

/**
 * A moment from the API as a whole number of tenths of a microsecond, so that two moments of the same
 * millisecond, which a JavaScript date cannot tell apart, still compare as the database compares them.
 * The API writes a moment with up to seven figures after the second and its offset.
 */
export function instantKey(moment: string): bigint {
  const match = instant.exec(moment);
  if (!match) {
    throw new RangeError(`Not a moment: ${moment}`);
  }

  const [, seconds = '', fraction = '', zone = ''] = match;
  const whole = Date.parse(`${seconds}${zone}`);
  if (Number.isNaN(whole)) {
    throw new RangeError(`Not a moment: ${moment}`);
  }

  return (BigInt(whole) / 1000n) * 10_000_000n + BigInt(fraction.padEnd(7, '0'));
}

/** His last settlement, where the notebook's page was last closed: the latest moment, then the higher number. */
export function lastSettlement(settlements: readonly Settlement[]): Settlement | null {
  let last: Settlement | null = null;
  for (const settlement of settlements) {
    if (last === null) {
      last = settlement;
      continue;
    }

    const now = instantKey(settlement.recordedAt);
    const before = instantKey(last.recordedAt);
    if (now > before || (now === before && settlement.number > last.number)) {
      last = settlement;
    }
  }

  return last;
}

/** The printed statement: where it starts, what it brings forward, its rows and what they add up to. */
export interface Statement {
  /** The settlement it starts at; null before the first, when it starts at the account's first entry. */
  from: Settlement | null;
  /** Every entry recorded up to that settlement's moment, as the API adds up its balance (ADR 0040 point 4). */
  broughtForward: Sum;
  /** The entries since, the oldest first, each with the balance after it, as the screen's ledger has it. */
  rows: LedgerRow[];
  /** What the rows add up to in each column, net of what was taken back. */
  earned: Sum;
  taken: Sum;
  /** The balance after the last row: brought forward + earned − taken, the account's balance. */
  balance: Sum;
}

/**
 * The statement of an account: the entries after his last settlement, cut by the API's own rule (an entry
 * recorded at or before its moment is in its balance), so what is brought forward is the figure the
 * settlements' card shows, and what follows adds up to the account's balance.
 */
export function statementOf(account: Pick<ContractorAccount, 'entries' | 'settlements'>): Statement {
  const from = lastSettlement(account.settlements);
  const all = ledgerRows(account.entries).reverse();
  const cut = from === null ? null : instantKey(from.recordedAt);
  const since = cut === null ? 0 : all.findIndex((row) => instantKey(row.entry.recordedAt) > cut);
  const first = since === -1 ? all.length : since;
  const rows = all.slice(first);
  const broughtForward = first === 0 ? '0' : all[first - 1]!.balance;

  const add = (pick: (row: LedgerRow) => Sum | null) =>
    asSum(rows.reduce((sum, row) => sum + BigInt(pick(row) ?? 0), 0n));

  return {
    from,
    broughtForward,
    rows,
    earned: add((row) => row.earned),
    taken: add((row) => row.taken),
    balance: rows.at(-1)?.balance ?? broughtForward,
  };
}
