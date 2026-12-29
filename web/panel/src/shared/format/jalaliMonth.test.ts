import { describe, expect, it } from 'vitest';
import {
  compareMonths,
  daysOfMonth,
  monthAfter,
  monthBefore,
  monthOf,
  monthTitle,
  readMonth,
  writeMonth,
} from './jalaliMonth';

describe('a Jalali month', () => {
  it('is the one a day is in, to its last day', () => {
    expect(monthOf('2026-11-21')).toEqual({ year: 1405, month: 8 });
    expect(monthOf('2026-11-22')).toEqual({ year: 1405, month: 9 });
    expect(monthTitle({ year: 1405, month: 9 })).toBe('آذر ۱۴۰۵');
  });

  it('has its own days, Esfand 30 of them only in a leap year', () => {
    expect(daysOfMonth({ year: 1405, month: 1 })).toEqual({ from: '2026-03-21', to: '2026-04-20' });
    expect(daysOfMonth({ year: 1405, month: 9 })).toEqual({ from: '2026-11-22', to: '2026-12-21' });
    expect(daysOfMonth({ year: 1403, month: 12 })).toEqual({ from: '2025-02-19', to: '2025-03-20' });
    expect(daysOfMonth({ year: 1404, month: 12 })).toEqual({ from: '2026-02-20', to: '2026-03-20' });
  });

  it('follows the one before it with no day between them or in both, over ten years', () => {
    let month = { year: 1400, month: 1 };
    for (let count = 0; count < 120; count++) {
      const next = monthAfter(month);
      expect(monthBefore(next)).toEqual(month);
      expect(compareMonths(month, next)).toBeLessThan(0);
      expect(Date.parse(daysOfMonth(next).from) - Date.parse(daysOfMonth(month).to)).toBe(86_400_000);
      month = next;
    }
    expect(month).toEqual({ year: 1410, month: 1 });
  });

  it('is read back from an address, and nothing else is', () => {
    expect(writeMonth({ year: 1405, month: 9 })).toBe('1405-09');
    expect(readMonth('1405-09')).toEqual({ year: 1405, month: 9 });
    for (const odd of [null, '', '1405-9', '1405-13', '1405-00', '2026-11', '1405-09-01', '۱۴۰۵-۰۹']) {
      expect(readMonth(odd)).toBeNull();
    }
  });
});
