import { describe, expect, it } from 'vitest';
import type { ExpenseCategory } from './categories';
import { readReminderDay, unrecordedIn, unrecordedNow } from './reminders';
import type { Spending } from './spending';

// 1405: Azar and Dey have 30 days, Esfand 29. 1 Azar is 2026-11-22, 1 Dey 2026-12-22, 1 Bahman 2027-01-21.
const azar = { year: 1405, month: 9 };
const dey = { year: 1405, month: 10 };

const every = (name: string, day: number | null, more: Partial<ExpenseCategory> = {}): ExpenseCategory => ({
  id: name,
  name,
  kind: 'expense',
  isActive: true,
  reminderDay: day,
  remindedSince: day === null ? null : '2026-07-10',
  ...more,
});

/** A month in which these were recorded, of a workshop whose accounts were added long ago unless said. */
const month = (recorded: string[], recordedSince: string | null = '2026-07-01'): Spending => ({
  recordedSince,
  contractors: 0,
  categories: recorded.map((name) => ({ id: name, name, kind: 'expense', amount: 5 })),
  uncategorised: 0,
  total: 0,
});

const rent = every('اجاره', 5);
const now = (today: string, categories: ExpenseCategory[], recorded: string[] = [], before: string[] = []) =>
  unrecordedNow({ spending: month(recorded), before: month(before), categories }, today).map(({ name, due }) => [
    name,
    due,
  ]);

describe('what is still to be recorded today', () => {
  it('is the rent from its day on, until it is recorded', () => {
    // Nothing on the 4th, when the month before has it; from the 5th on, this month's.
    expect(now('2026-12-25', [rent], [], ['اجاره'])).toEqual([]);
    expect(now('2026-12-26', [rent], [], ['اجاره'])).toEqual([['اجاره', '2026-12-26']]);
    expect(now('2027-01-20', [rent], [], ['اجاره'])).toEqual([['اجاره', '2026-12-26']]);
    expect(now('2026-12-26', [rent], ['اجاره'], [])).toEqual([]);
  });

  it('is asked of the month that ended until its day comes again, and not when it was recorded late', () => {
    const wages = every('دستمزد', 28);
    expect(now('2026-12-24', [wages])).toEqual([['دستمزد', '2026-12-19']]);
    expect(now('2026-12-24', [wages], ['دستمزد'])).toEqual([]);
    expect(now('2026-12-24', [wages], [], ['دستمزد'])).toEqual([]);
    // Its day come again, this month's is asked for, once.
    expect(now('2027-01-18', [wages])).toEqual([['دستمزد', '2027-01-18']]);
  });

  it('has the last day of a month that has no such day', () => {
    const wages = every('دستمزد', 31);
    expect(now('2027-01-19', [wages], [], ['دستمزد'])).toEqual([]);
    expect(now('2027-01-20', [wages], [], ['دستمزد'])).toEqual([['دستمزد', '2027-01-20']]);
    // 29 Esfand 1405.
    expect(now('2027-03-20', [wages], [], ['دستمزد'])).toEqual([['دستمزد', '2027-03-20']]);
    // 1408 is a leap year, so its Esfand has a 30th.
    expect(now('2030-03-19', [wages], [], ['دستمزد'])).toEqual([]);
    expect(now('2030-03-20', [wages], [], ['دستمزد'])).toEqual([['دستمزد', '2030-03-20']]);
  });

  it('is of the year before in Farvardin', () => {
    expect(now('2027-03-22', [every('دستمزد', 28)])).toEqual([['دستمزد', '2027-03-19']]);
  });

  it('is nothing of what has no day, or is switched off', () => {
    expect(now('2026-12-29', [every('تعمیر چرخ', null), { ...rent, isActive: false }])).toEqual([]);
  });

  it('begins with the month its day was written in, though that day had passed', () => {
    const written = (on: string, day: number) => [every('بیمه', day, { remindedSince: on })];
    expect(now('2026-12-29', written('2026-12-29', 5))).toEqual([['بیمه', '2026-12-26']]);
    // Of the month before nobody was asked, and it may be under another category there.
    expect(now('2026-12-24', written('2026-12-24', 10))).toEqual([]);
    expect(now('2026-12-31', written('2026-12-24', 10))).toEqual([['بیمه', '2026-12-31']]);
  });

  it('is nothing from before there was an account to write it in', () => {
    const read = (recordedSince: string | null, today: string) => {
      const none = month([], recordedSince);
      return unrecordedNow({ spending: none, before: none, categories: [rent] }, today).length;
    };
    expect(read('2026-12-27', '2026-12-29')).toBe(0);
    expect(read('2026-12-26', '2026-12-29')).toBe(1);
    expect(read(null, '2026-12-29')).toBe(0);
  });

  it('stands with the longest waiting first, and those of one day in the order of the alphabet', () => {
    const all = [every('قبض', 1), every('پول چای', 5), rent, every('دستمزد', 28)];
    expect(now('2026-12-27', all).map(([name]) => name)).toEqual(['دستمزد', 'قبض', 'اجاره', 'پول چای']);
  });
});

describe('what is not in a month', () => {
  const inMonth = (which: typeof azar, recorded: string[], today = '2026-12-29') =>
    unrecordedIn(which, month(recorded), [rent, every('دستمزد', 28)], today).map(({ name }) => name);

  it('is said of one whose rent is not recorded, and not of one whose rent is', () => {
    expect(inMonth(azar, [])).toEqual(['اجاره', 'دستمزد']);
    expect(inMonth(azar, ['اجاره'])).toEqual(['دستمزد']);
    expect(inMonth(azar, ['اجاره', 'دستمزد'])).toEqual([]);
  });

  it('is only what its day has come for', () => {
    expect(inMonth(dey, [])).toEqual(['اجاره']);
  });

  it('is nothing in a month before the reminders began', () => {
    expect(inMonth({ year: 1405, month: 3 }, [])).toEqual([]);
  });
});

describe('a typed day', () => {
  it('is a number, or nothing for an emptied box, and never nothing for what is no number', () => {
    expect([' ۵ ', '28', '٣', ''].map(readReminderDay)).toEqual([5, 28, 3, null]);
    expect(['پنج', '۵-', '-5', '5.', '1 2'].map(readReminderDay)).toEqual(Array(5).fill(undefined));
  });
});
