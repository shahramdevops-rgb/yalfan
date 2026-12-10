import { describe, expect, it } from 'vitest';
import {
  accountSums,
  instantKey,
  lastSettlement,
  ledgerRows,
  statementOf,
  type EntryKind,
  type LedgerFigures,
} from './ledger';

// Moved from the panel with the figures themselves (task 10.4e): the panel's account and statement and
// the contractor's app read them from here.

const entry = (
  id: string,
  kind: EntryKind,
  amount: number,
  recordedAt: string,
  more: Partial<LedgerFigures> = {},
): LedgerFigures => ({ id, kind, amount, recordedAt, reverses: null, ...more });

interface Settlement {
  id: string;
  number: number;
  recordedAt: string;
  balance: number;
}

const settlement = (number: number, recordedAt: string, balance: number): Settlement => ({
  id: `s${String(number)}`,
  number,
  recordedAt,
  balance,
});

describe('the ledger', () => {
  const at = '2026-11-20T08:30:00Z';
  /** Work, an advance taken back, a payment, a deduction and a credit, as the account reads them. */
  const ledger = [
    entry('work', 'work', 20_250_000, at),
    entry('advance', 'advance', -5_000_000, at),
    entry('back', 'advance', 5_000_000, at, { reverses: 'advance' }),
    entry('payment', 'payment', -12_000_000, at),
    entry('deduction', 'deduction', -500_000, at),
    entry('credit', 'credit', 1_350_000, at),
  ];

  it('shows the last entry first, with the balance after each', () => {
    const rows = ledgerRows(ledger);
    expect(rows.map((row) => row.entry.id)).toEqual(['credit', 'deduction', 'payment', 'back', 'advance', 'work']);
    expect(rows.map((row) => row.balance)).toEqual([
      '9100000',
      '7750000',
      '8250000',
      '20250000',
      '15250000',
      '20250000',
    ]);
  });

  it('puts work and credits in one column and the rest in the other, a reversal negative in its own', () => {
    const columns = Object.fromEntries(ledgerRows(ledger).map((row) => [row.entry.id, [row.earned, row.taken]]));
    expect(columns).toEqual({
      work: ['20250000', null],
      advance: [null, '5000000'],
      back: [null, '-5000000'],
      payment: [null, '12000000'],
      deduction: [null, '500000'],
      credit: ['1350000', null],
    });
  });

  it('says what a reversal takes back', () => {
    const back = ledgerRows(ledger).find((row) => row.entry.id === 'back')!;
    expect(back.takesBack?.id).toBe('advance');
    expect(ledgerRows(ledger).find((row) => row.entry.id === 'payment')!.takesBack).toBeNull();
  });

  it('adds up each column net of what was taken back, so the two make the balance', () => {
    const sums = accountSums(ledger);
    expect(sums).toEqual({ earned: '21600000', taken: '12500000' });
    expect(BigInt(sums.earned) - BigInt(sums.taken)).toBe(BigInt(ledgerRows(ledger)[0]!.balance));
    expect(accountSums([])).toEqual({ earned: '0', taken: '0' });
    const credit = entry('a', 'credit', 500, at);
    expect(accountSums([credit, entry('b', 'credit', -500, at, { reverses: 'a' })]).earned).toBe('0');
  });

  it('adds up exactly beyond what a floating-point number holds', () => {
    const large = Array.from({ length: 10 }, (_, index) => entry(String(index), 'work', 999_999_999_999_999, at));
    expect(accountSums(large).earned).toBe('9999999999999990');
    expect(ledgerRows(large)[0]!.balance).toBe('9999999999999990');
  });
});

/** Work, an advance later taken back, the settlement, a payment, the advance's reversal and more work. */
const entries = [
  entry('work', 'work', 20_000_000, '2026-11-18T08:00:00Z'),
  entry('advance', 'advance', -5_000_000, '2026-11-18T09:00:00Z'),
  entry('payment', 'payment', -12_000_000, '2026-11-20T09:00:00Z'),
  entry('back', 'advance', 5_000_000, '2026-11-21T09:00:00Z', { reverses: 'advance' }),
  entry('more', 'work', 3_000_000, '2026-11-22T09:00:00Z'),
];
const seven = settlement(7, '2026-11-19T12:00:00Z', 15_000_000);

describe('a moment', () => {
  it('keeps the figures a JavaScript date drops', () => {
    expect(instantKey('2026-11-19T12:00:00.1234567+00:00')).toBeGreaterThan(
      instantKey('2026-11-19T12:00:00.1234+00:00'),
    );
    expect(instantKey('2026-11-19T12:00:00.123401Z')).toBeGreaterThan(instantKey('2026-11-19T12:00:00.1234Z'));
    expect(instantKey('2026-11-19T12:00:00.5Z')).toBe(instantKey('2026-11-19T12:00:00.5000000+00:00'));
  });

  it('reads the offset', () => {
    expect(instantKey('2026-11-19T15:30:00+03:30')).toBe(instantKey('2026-11-19T12:00:00Z'));
  });

  it('refuses what is not a moment', () => {
    expect(() => instantKey('2026-11-19')).toThrow(RangeError);
    expect(() => instantKey('2026-11-19T12:00:00.12345678Z')).toThrow(RangeError);
  });
});

describe('the last settlement', () => {
  it('is the latest, whatever the order given', () => {
    const eight = settlement(8, '2026-11-24T12:00:00Z', 0);
    expect(lastSettlement([seven, eight])).toBe(eight);
    expect(lastSettlement([eight, seven])).toBe(eight);
    expect(lastSettlement([])).toBeNull();
  });

  it('is the higher number of two at the same moment', () => {
    const eight = settlement(8, seven.recordedAt, 0);
    expect(lastSettlement([eight, seven])).toBe(eight);
  });
});

describe('the statement', () => {
  it('starts after the last settlement, with its balance brought forward', () => {
    const statement = statementOf({ entries, settlements: [seven] });
    expect(statement.from).toBe(seven);
    expect(statement.broughtForward).toBe('15000000');
    expect(statement.rows.map((row) => row.entry.id)).toEqual(['payment', 'back', 'more']);
    expect(statement.rows.map((row) => row.balance)).toEqual(['3000000', '8000000', '11000000']);
  });

  it('adds up to the balance', () => {
    const statement = statementOf({ entries, settlements: [seven] });
    expect(statement.earned).toBe('3000000');
    expect(statement.taken).toBe('7000000');
    expect(BigInt(statement.broughtForward) + BigInt(statement.earned) - BigInt(statement.taken)).toBe(11_000_000n);
    expect(statement.balance).toBe('11000000');
  });

  it('says what a reversal takes back, though that entry was before the settlement', () => {
    const back = statementOf({ entries, settlements: [seven] }).rows[1]!;
    expect(back.takesBack?.id).toBe('advance');
    expect(back.taken).toBe('-5000000');
  });

  it('cuts as the API does: an entry at the settlement moment is in its balance', () => {
    const at = [
      entry('a', 'work', 1_000, '2026-11-19T12:00:00.1234560Z'),
      entry('b', 'work', 2_000, '2026-11-19T12:00:00.123457Z'),
    ];
    const statement = statementOf({
      entries: at,
      settlements: [settlement(1, '2026-11-19T12:00:00.123456+00:00', 1_000)],
    });
    expect(statement.broughtForward).toBe('1000');
    expect(statement.rows.map((row) => row.entry.id)).toEqual(['b']);
  });

  it('starts at the first entry before any settlement', () => {
    const statement = statementOf({ entries, settlements: [] });
    expect(statement.from).toBeNull();
    expect(statement.broughtForward).toBe('0');
    expect(statement.rows).toHaveLength(5);
    expect(statement.balance).toBe('11000000');
  });

  it('brings everything forward when nothing came since', () => {
    const statement = statementOf({ entries, settlements: [settlement(9, '2026-11-30T12:00:00Z', 11_000_000)] });
    expect(statement.rows).toEqual([]);
    expect(statement.broughtForward).toBe('11000000');
    expect(statement.balance).toBe('11000000');
    expect(statement.earned).toBe('0');
  });

  it('has nothing for an empty account', () => {
    const statement = statementOf({ entries: [], settlements: [] });
    expect(statement.rows).toEqual([]);
    expect(statement.balance).toBe('0');
  });
});
