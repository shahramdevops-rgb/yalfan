import { describe, expect, it } from 'vitest';
import {
  correctionStart,
  countsOf,
  countsText,
  mayCorrect,
  missingCounts,
  noCounts,
  payChange,
  readReceive,
  receiveAddress,
  receiveStep,
  staysText,
  staysWith,
  typedOf,
  workItems,
  workOrderAddress,
} from './receiveSteps';
import type { ContractorOpenWork } from './workOrdersApi';

const read = (address: string) => readReceive(new URL(address, 'http://panel').searchParams);

describe('the address', () => {
  it('asks who, then which work order, then how many', () => {
    expect(receiveStep(read(receiveAddress.who))).toBe('who');
    expect(receiveStep(read(receiveAddress.which('c1')))).toBe('which');
    expect(receiveStep(read(receiveAddress.count('w1')))).toBe('count');
  });

  it('names the delivery just recorded, and nothing that is not a number', () => {
    expect(read(receiveAddress.recorded('w1', 3))).toEqual({ contractor: null, workOrder: 'w1', recorded: 3 });
    expect(read('/work-orders/receive?workOrder=w1&recorded=x').recorded).toBeNull();
    expect(read('/work-orders/receive?workOrder=w1&recorded=0').recorded).toBeNull();
    expect(read(receiveAddress.count('w1')).recorded).toBeNull();
  });
});

const person = (id: string, fullName: string, isActive = true) => ({ id, fullName, isActive });
const rows: ContractorOpenWork[] = [
  {
    contractor: person('c1', 'زهرا حسینی'),
    outstanding: 0,
    reworkOutstanding: 0,
    workOrders: [{ id: 'w12', number: 12, outstanding: 0, isLate: false }],
  },
  {
    contractor: person('c2', 'علی کاظمی'),
    outstanding: 65,
    reworkOutstanding: 10,
    workOrders: [
      { id: 'w1', number: 1, outstanding: 25, isLate: true },
      { id: 'w31', number: 31, outstanding: 40, isLate: false },
      { id: 'w24', number: 24, outstanding: 0, isLate: false },
    ],
  },
  {
    contractor: person('c3', 'مهدی نوری', false),
    outstanding: 30,
    reworkOutstanding: 0,
    workOrders: [{ id: 'w130', number: 130, outstanding: 30, isLate: false }],
  },
];

describe('workItems', () => {
  it('lists those with pieces with them first, a switched-off one too', () => {
    const items = workItems(rows, '');
    expect(items.map((item) => item.id)).toEqual(['c2', 'c3', 'c1']);
    expect(items[0]!.detail).toBe('۲ برگهٔ کار باز · ۶۵ تکه پیشش · ۱۰ تعمیری · دیرکرد · ۱ برگهٔ کار تمام‌شده');
    expect(items[1]!.detail).toBe('۱ برگهٔ کار باز · ۳۰ تکه پیشش · غیرفعال');
    expect(items[2]!.detail).toBe('۱ برگهٔ کار تمام‌شده');
    expect(items[0]!.to).toBe(receiveAddress.which('c2'));
  });

  it('finds a name typed on an Arabic keyboard', () => {
    expect(workItems(rows, 'علي كاظمي').map((item) => item.id)).toEqual(['c2']);
    expect(workItems(rows, 'کسی')).toEqual([]);
  });

  it('finds a work order by the number on its slip, the exact one first, in any digits', () => {
    expect(workItems(rows, '1').map((item) => item.id)).toEqual(['w1', 'w12', 'w130']);
    expect(workItems(rows, '۳۱').map((item) => item.title)).toEqual(['برگهٔ کار ۳۱، علی کاظمی']);
    expect(workItems(rows, '9')).toEqual([]);
  });

  it('opens the counts of one with pieces out, and the page of one all back', () => {
    expect(workItems(rows, '31')[0]!.to).toBe(receiveAddress.count('w31'));
    expect(workItems(rows, '24')[0]!.to).toBe(workOrderAddress('w24'));
  });
});

describe('the three counts', () => {
  it('are each typed, zero included', () => {
    expect(missingCounts(noCounts)).toEqual(['accepted', 'rework', 'rejected']);
    expect(missingCounts({ accepted: '5', rework: '', rejected: '0' })).toEqual(['rework']);
    expect(missingCounts({ accepted: '0', rework: '0', rejected: '0' })).toEqual([]);
  });

  it('are read back as they were typed', () => {
    const counts = { accepted: 55, rework: 0, rejected: 2 };
    expect(countsOf(typedOf(counts))).toEqual(counts);
  });

  it('are said without the zeros', () => {
    expect(countsText({ accepted: 55, rework: 3, rejected: 2 })).toBe('۵۵ سالم، ۳ برای تعمیر، ۲ خراب');
    expect(countsText({ accepted: 55, rework: 0, rejected: 0 })).toBe('۵۵ سالم');
    expect(countsText({ accepted: 0, rework: 0, rejected: 0 })).toBe('');
  });
});

describe('staysWith', () => {
  it('counts the pieces brought back against the rework first, as the Domain does', () => {
    // 100 given, 80 back: 70 good, 10 for rework (ADR 0035 question 3).
    expect(staysWith({ outstanding: 100, reworkOutstanding: 0 }, { accepted: 70, rework: 10, rejected: 0 })).toEqual({
      pieces: 30,
      rework: 10,
    });
    // Then 15 good: the 10 fixed and 5 new.
    expect(staysWith({ outstanding: 30, reworkOutstanding: 10 }, { accepted: 15, rework: 0, rejected: 0 })).toEqual({
      pieces: 15,
      rework: 0,
    });
    // Four of the ten, two of them back again.
    expect(staysWith({ outstanding: 30, reworkOutstanding: 10 }, { accepted: 2, rework: 2, rejected: 0 })).toEqual({
      pieces: 28,
      rework: 8,
    });
  });

  it('is said in words', () => {
    expect(staysText({ pieces: 8, rework: 3 })).toBe('۸ تکه پیشش می‌ماند، ۳ تای آن برای تعمیر.');
    expect(staysText({ pieces: 8, rework: 0 })).toBe('۸ تکه پیشش می‌ماند.');
    expect(staysText({ pieces: 0, rework: 0 })).toBe('چیزی پیشش نمی‌ماند.');
  });
});

describe('correctionStart', () => {
  const wrong = { accepted: 50, rework: 6, rejected: 4 };

  it('is the check as it was typed while its rework is still with him', () => {
    expect(correctionStart(wrong, { reworkOutstanding: 6 })).toEqual(wrong);
    expect(correctionStart(wrong, { reworkOutstanding: 9 })).toEqual(wrong);
  });

  it('leaves out the rework that has come back since, counted in a later check', () => {
    expect(correctionStart(wrong, { reworkOutstanding: 0 })).toEqual({ ...wrong, rework: 0 });
    expect(correctionStart(wrong, { reworkOutstanding: 2 })).toEqual({ ...wrong, rework: 2 });
  });
});

describe('payChange', () => {
  it('is what a correction adds to his account or takes from it, never rounded', () => {
    expect(payChange(450_000, 50, 45)).toEqual({ direction: 'take', amount: '2250000' });
    expect(payChange(450_000, 45, 50)).toEqual({ direction: 'add', amount: '2250000' });
    expect(payChange(999_999_999_999, 0, 100_000)).toEqual({ direction: 'add', amount: '99999999999900000' });
    expect(payChange(450_000, 45, 45)).toBeNull();
  });
});

describe('mayCorrect', () => {
  it('is the owner and the manager only', () => {
    expect(mayCorrect('owner')).toBe(true);
    expect(mayCorrect('manager')).toBe(true);
    expect(mayCorrect('operator')).toBe(false);
    expect(mayCorrect(undefined)).toBe(false);
  });
});
