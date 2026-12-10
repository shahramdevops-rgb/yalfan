// A contractor's account as both apps add it up (ADR 0037, ADR 0040): the balance after each entry,
// what the two columns come to, and the statement since his last settlement, as the notebook closes a
// page at each settlement. Moved from the panel (task 10.4e) so the office and the contractor never
// read two figures for one account, as `payOf` was (ADR 0050 point 8). Only figures: each app says
// them in its own words. Every sum is a whole number of Rial, never a floating-point one (ADR 0002).

/** A whole amount of Rial, as text: a sum may be larger than a number holds exactly. */
export type Sum = `${number}`;

const asSum = (value: bigint) => value.toString() as Sum;

/** The kinds of entry the account holds (ADR 0037, ADR 0039, ADR 0041). */
export type EntryKind = 'work' | 'advance' | 'payment' | 'deduction' | 'credit';

/** What the figures need of an entry, as both apps' answers carry it. */
export interface LedgerFigures {
  id: string;
  kind: EntryKind;
  /** Signed: positive what he earned, negative what he was paid or had taken off (ADR 0037 point 2). */
  amount: number;
  recordedAt: string;
  reverses: string | null;
}

/** What the figures need of a settlement. */
export interface SettlementMoment {
  number: number;
  recordedAt: string;
}

/** Work and credits are what he earned; the rest is what was paid to him or taken from it (ADR 0037 point 2). */
const isEarned = (kind: EntryKind) => kind === 'work' || kind === 'credit';

const add = (entries: readonly Pick<LedgerFigures, 'amount'>[]) =>
  entries.reduce((sum, entry) => sum + BigInt(entry.amount), 0n);

/** One line of the ledger: the entry, what it did in its column, and the balance after it. */
export interface LedgerRow<E extends LedgerFigures> {
  entry: E;
  /** The entry a reversal takes back, which says what it was. */
  takesBack: E | null;
  /** In the column of what he earned: negative on a reversal, so the column adds up to what stands. */
  earned: Sum | null;
  /** In the column of what he was paid or had taken off, typed positive; negative on a reversal. */
  taken: Sum | null;
  /** Everything up to and including it. */
  balance: Sum;
}

/**
 * The ledger as a screen shows it: the last entry first, so what was just recorded is at the top, each
 * with the balance after it. The account reads in the order the entries were saved (ADR 0037 point
 * 10), and the balance is added up in that order.
 */
export function ledgerRows<E extends LedgerFigures>(entries: readonly E[]): LedgerRow<E>[] {
  const byId = new Map(entries.map((entry) => [entry.id, entry]));
  let balance = 0n;
  const rows = entries.map((entry): LedgerRow<E> => {
    const amount = BigInt(entry.amount);
    balance += amount;
    const earned = isEarned(entry.kind);
    return {
      entry,
      takesBack: (entry.reverses && byId.get(entry.reverses)) || null,
      earned: earned ? asSum(amount) : null,
      taken: earned ? null : asSum(-amount),
      balance: asSum(balance),
    };
  });

  return rows.reverse();
}

/** The two columns added up, net of what was taken back: earned − taken is the balance. */
export function accountSums(entries: readonly LedgerFigures[]): { earned: Sum; taken: Sum } {
  return {
    earned: asSum(add(entries.filter((entry) => isEarned(entry.kind)))),
    taken: asSum(-add(entries.filter((entry) => !isEarned(entry.kind)))),
  };
}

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
export function lastSettlement<S extends SettlementMoment>(settlements: readonly S[]): S | null {
  let last: S | null = null;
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

/** The statement: where it starts, what it brings forward, its rows and what they add up to. */
export interface Statement<E extends LedgerFigures, S extends SettlementMoment> {
  /** The settlement it starts at; null before the first, when it starts at the account's first entry. */
  from: S | null;
  /** Every entry recorded up to that settlement's moment, as the API adds up its balance (ADR 0040 point 4). */
  broughtForward: Sum;
  /** The entries since, the oldest first, each with the balance after it, as the screen's ledger has it. */
  rows: LedgerRow<E>[];
  /** What the rows add up to in each column, net of what was taken back. */
  earned: Sum;
  taken: Sum;
  /** The balance after the last row: brought forward + earned − taken, the account's balance. */
  balance: Sum;
}

/**
 * The statement of an account: the entries after his last settlement, cut by the API's own rule (an entry
 * recorded at or before its moment is in its balance), so what is brought forward is the figure the
 * settlement's balance shows, and what follows adds up to the account's balance.
 */
export function statementOf<E extends LedgerFigures, S extends SettlementMoment>(account: {
  entries: readonly E[];
  settlements: readonly S[];
}): Statement<E, S> {
  const from = lastSettlement(account.settlements);
  const all = ledgerRows(account.entries).reverse();
  const cut = from === null ? null : instantKey(from.recordedAt);
  const since = cut === null ? 0 : all.findIndex((row) => instantKey(row.entry.recordedAt) > cut);
  const first = since === -1 ? all.length : since;
  const rows = all.slice(first);
  const broughtForward = first === 0 ? '0' : all[first - 1]!.balance;

  const sum = (pick: (row: LedgerRow<E>) => Sum | null) =>
    asSum(rows.reduce((total, row) => total + BigInt(pick(row) ?? 0), 0n));

  return {
    from,
    broughtForward,
    rows,
    earned: sum((row) => row.earned),
    taken: sum((row) => row.taken),
    balance: rows.at(-1)?.balance ?? broughtForward,
  };
}
