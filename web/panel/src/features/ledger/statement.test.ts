import { describe, expect, it } from 'vitest';
import type { LedgerEntry } from './accountApi';
import type { Settlement } from './settling';
import { instantKey, lastSettlement, statementOf } from './statement';

const entry = (
  id: string,
  kind: LedgerEntry['kind'],
  amount: number,
  recordedAt: string,
  more: Partial<LedgerEntry> = {},
): LedgerEntry => ({
  id,
  kind,
  amount,
  recordedAt,
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

const settlement = (number: number, recordedAt: string, balance: number): Settlement => ({
  id: `s${String(number)}`,
  number,
  recordedAt,
  work: 0,
  balance,
  workOrders: [],
});

/** Work, an advance later taken back, the settlement, a payment, the advance's reversal and more work. */
const entries = [
  entry('work', 'work', 20_000_000, '2026-11-18T08:00:00Z'),
  entry('advance', 'advance', -5_000_000, '2026-11-18T09:00:00Z', { reversedBy: 'back' }),
  entry('payment', 'payment', -12_000_000, '2026-11-20T09:00:00Z'),
  entry('back', 'advance', 5_000_000, '2026-11-21T09:00:00Z', { reverses: 'advance', reason: 'اشتباه بود' }),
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
