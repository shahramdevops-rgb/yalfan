import { describe, expect, it } from 'vitest';
import {
  balanceWith,
  balanceWithout,
  cameIn,
  dayProblem,
  earliestDay,
  inAll,
  isBelowZero,
  lastNumber,
  mayBeTakenBack,
  maySeeMoney,
  movementTitle,
  oneSided,
  refusedAt,
} from './money';

const row = {
  kind: 'in',
  amount: 500,
  reverses: null,
  otherAccount: null,
  payment: null,
  expenseCategory: null,
} as const;
const cash = { id: 'cash', name: 'صندوق' };

describe('the accounts', () => {
  it('are the owner’s and the manager’s alone to see', () => {
    expect(['owner', 'manager', 'operator', 'contractor', undefined].map(maySeeMoney)).toEqual([
      true,
      true,
      false,
      false,
      false,
    ]);
  });

  it('are added up exactly, one below zero and past what a number holds too', () => {
    expect(inAll([])).toBe('0');
    expect(inAll([{ balance: 100 }, { balance: -30 }])).toBe('70');
    expect(inAll(Array.from({ length: 10 }, () => ({ balance: 999_999_999_999_999 })))).toBe('9999999999999990');
    expect([-1, 0, 1].map(isBelowZero)).toEqual([true, false, false]);
  });
});

describe('a row', () => {
  it('gives its number to the page as the last one it saw, the first of the list', () => {
    expect(lastNumber({ items: [{ number: 7 }, { number: 6 }] })).toBe(7);
    expect(lastNumber({ items: [] })).toBe(0);
  });

  it('stands in the column of the money it moved, and one that takes it back in the same', () => {
    expect(cameIn(row)).toBe(true);
    expect(cameIn({ amount: -500, reverses: 'row' })).toBe(true);
    expect(cameIn({ amount: -500, reverses: null })).toBe(false);
    expect(cameIn({ amount: 500, reverses: 'row' })).toBe(false);
  });

  it('is named by what it is, a transfer by the other account and its direction', () => {
    expect(movementTitle(row)).toBe('ورود پول');
    // Money that went out by what it went on, and by no more than that when nothing was said of it.
    const out = { ...row, kind: 'out', amount: -500 } as const;
    expect(movementTitle({ ...out, expenseCategory: { name: 'اجاره' } })).toBe('اجاره');
    expect(movementTitle(out)).toBe('خروج پول');
    expect(movementTitle({ ...row, kind: 'opening' })).toBe('موجودی روز اول');
    expect(movementTitle({ ...row, kind: 'transfer', amount: -500, otherAccount: cash })).toBe('انتقال به صندوق');
    expect(movementTitle({ ...row, kind: 'transfer', otherAccount: cash })).toBe('انتقال از صندوق');
    // The one that takes a transfer back puts the money where it was, and is named by the transfer.
    expect(movementTitle({ ...row, kind: 'transfer', reverses: 'row', otherAccount: cash })).toBe('انتقال به صندوق');
    const paid = { ...row, kind: 'payment', amount: -500 } as const;
    expect(movementTitle({ ...paid, payment: { kind: 'payment', fullName: 'رضا احمدی' } })).toBe('پرداخت به رضا احمدی');
    expect(movementTitle({ ...paid, payment: { kind: 'advance', fullName: 'رضا احمدی' } })).toBe(
      'پیش‌پرداخت به رضا احمدی',
    );
  });

  it('is taken back once, and one that takes another back never is', () => {
    expect(mayBeTakenBack({ kind: 'out', reverses: null, reversedBy: null })).toBe(true);
    expect(mayBeTakenBack({ kind: 'out', reverses: null, reversedBy: 'back' })).toBe(false);
    expect(mayBeTakenBack({ kind: 'out', reverses: 'row', reversedBy: null })).toBe(false);
  });

  it('that paid a contractor is taken back in the contractor’s account, never here', () => {
    expect(mayBeTakenBack({ kind: 'payment', reverses: null, reversedBy: null })).toBe(false);
  });
});

describe('what will be in the account', () => {
  it('is more by what came in, and less by what went out or to another account', () => {
    expect(balanceWith(1000, 'in', '300')).toBe('1300');
    expect(balanceWith(1000, 'out', '300')).toBe('700');
    expect(balanceWith(1000, 'transfer', '1300')).toBe('-300');
  });

  it('is what it was before a row, once the row is taken back', () => {
    expect(balanceWithout(1000, 300)).toBe('700');
    expect(balanceWithout(1000, -300)).toBe('1300');
  });
});

describe('a row’s day', () => {
  const today = '2026-12-27';
  const old = { openedOn: '2026-01-01' };
  const young = { openedOn: '2026-12-20' };

  it('is today or of the last 30 days', () => {
    expect(dayProblem(today, today, [old])).toBeNull();
    expect(dayProblem('2026-12-28', today, [old])).toBe('money_account.occurred_on_future');
    expect(dayProblem('2026-11-27', today, [old])).toBeNull();
    expect(dayProblem('2026-11-26', today, [old])).toBe('money_account.occurred_on_too_old');
  });

  it('is never before the day either of its accounts was added', () => {
    expect(dayProblem('2026-12-19', today, [young])).toBe('money_account.occurred_before_opening');
    expect(dayProblem('2026-12-19', today, [old, young])).toBe('money_account.occurred_before_opening');
    expect(dayProblem('2026-12-20', today, [old, young])).toBeNull();
    expect(earliestDay(today, [old])).toBe('2026-11-27');
    expect(earliestDay(today, [old, young])).toBe('2026-12-20');
  });
});

describe('money that moved before one of its two accounts was added', () => {
  const old = { name: 'ملت', openedOn: '2026-12-01' };
  const young = { name: 'صندوق', openedOn: '2026-12-10' };

  it('is written in the other alone: out of it, or in to it', () => {
    expect(oneSided('2026-12-08', old, young)).toEqual({ added: 'صندوق', other: 'ملت', kind: 'out' });
    expect(oneSided('2026-12-08', young, old)).toEqual({ added: 'صندوق', other: 'ملت', kind: 'in' });
    // On the first day itself it may have been, and on the older one's own first day the younger is still the one.
    expect(oneSided('2026-12-10', old, young)).toEqual({ added: 'صندوق', other: 'ملت', kind: 'out' });
    expect(oneSided('2026-12-01', old, young)).toEqual({ added: 'صندوق', other: 'ملت', kind: 'out' });
  });

  it('is nothing to say of a day both were there, or neither was', () => {
    expect(oneSided('2026-12-11', old, young)).toBeNull();
    expect(oneSided('2026-11-30', old, young)).toBeNull();
    expect(oneSided('2026-12-10', young, { ...old, openedOn: '2026-12-10' })).toBeNull();
  });
});

describe('a refusal', () => {
  it('is said beside its field, whether the API names the field or the code does', () => {
    expect(refusedAt({ code: 'money_account.name_taken' })).toEqual({
      field: 'name',
      code: 'money_account.name_taken',
    });
    expect(
      refusedAt({ code: 'validation.failed', errors: [{ field: 'amount', code: 'ledger.amount_too_large' }] }),
    ).toEqual({ field: 'amount', code: 'ledger.amount_too_large' });
  });

  it('of a category is said beside the categories', () => {
    expect(refusedAt({ code: 'expense_category.not_found' })).toEqual({
      field: 'expenseCategoryId',
      code: 'expense_category.not_found',
    });
    expect(
      refusedAt({ code: 'validation.failed', errors: [{ field: 'expenseCategoryId', code: 'validation.required' }] }),
    ).toEqual({ field: 'expenseCategoryId', code: 'validation.required' });
  });

  it('is said of the whole form when it is of no field', () => {
    expect(refusedAt({ code: 'money_account.changed' })).toEqual({ field: 'form', code: 'money_account.changed' });
    expect(
      refusedAt({ code: 'validation.failed', errors: [{ field: 'revision', code: 'validation.required' }] }),
    ).toEqual({ field: 'form', code: 'validation.failed' });
  });
});
