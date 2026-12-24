import { describe, expect, it } from 'vitest';
import type { OwnLedgerEntry, OwnWorkOrder, OwnWorkOrderRow } from '../../shared/api/own';
import {
  countNote,
  countsText,
  creditsOf,
  doneLine,
  isId,
  jobOf,
  outLine,
  returnLine,
  rowMoment,
  rowTitle,
  stateOf,
  workDone,
  workWithHim,
} from './work';

const id = (number: number) => `00000000-0000-4000-8000-${String(number).padStart(12, '0')}`;

const workOrder = (number: number, more: Partial<OwnWorkOrder> = {}): OwnWorkOrder => ({
  id: id(number),
  number,
  productionOrderNumber: 14,
  modelNumber: 14,
  modelName: 'کولهٔ مدرسه',
  part: 'دسته',
  stage: 'دوخت',
  quantity: 60,
  rate: 120000,
  issuedAt: '2026-11-20T08:30:00Z',
  dueOn: '2026-11-30',
  isLate: false,
  accepted: 0,
  rejected: 0,
  outstanding: 60,
  reworkOutstanding: 0,
  takenBack: 0,
  isCancelled: false,
  settlementNumber: null,
  ...more,
});

const row = (number: number, more: Partial<OwnWorkOrderRow> = {}): OwnWorkOrderRow => ({
  number,
  kind: 'check',
  accepted: 0,
  rework: 0,
  rejected: 0,
  takenBack: 0,
  recordedAt: '2026-11-21T08:00:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  ...more,
});

const entry = (n: number, more: Partial<OwnLedgerEntry>): OwnLedgerEntry => ({
  id: id(900 + n),
  kind: 'credit',
  amount: 300000,
  recordedAt: '2026-11-22T08:00:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

describe('his work orders', () => {
  const all = [
    workOrder(31, { dueOn: '2026-12-05' }),
    workOrder(30, { outstanding: 0, accepted: 60 }),
    workOrder(29, { dueOn: '2026-11-20', isLate: true }),
    workOrder(28, { outstanding: 0, takenBack: 60, isCancelled: true }),
    workOrder(33, { dueOn: '2026-11-28' }),
    workOrder(32, { dueOn: '2026-11-28' }),
  ];

  it('keeps those with pieces still out with him, the soonest due first', () => {
    expect(workWithHim(all).map((each) => each.number)).toEqual([29, 32, 33, 31]);
  });

  it('keeps those all back in the order the API sends them, the newest first', () => {
    expect(workDone(all).map((each) => each.number)).toEqual([30, 28]);
  });

  it('counts back for rework among the pieces still with him', () => {
    expect(outLine(workOrder(31, { outstanding: 40 }))).toBe('۴۰ تکه از ۶۰ پیش شماست.');
    expect(outLine(workOrder(31, { outstanding: 12, reworkOutstanding: 5 }))).toBe(
      '۱۲ تکه از ۶۰ پیش شماست، ۵ تای آن برای تعمیر.',
    );
  });

  it('says what it sews and the day it is to come back', () => {
    expect(jobOf(workOrder(31))).toBe('دسته، ۱۴ · کولهٔ مدرسه');
    expect(returnLine(workOrder(31))).toBe('برگشت تا ۹ آذر ۱۴۰۵');
  });

  it('says what became of one all back, only the counts that are not zero', () => {
    expect(doneLine(workOrder(22, { accepted: 58, rejected: 2, outstanding: 0 }))).toBe('۵۸ سالم، ۲ خراب');
    expect(doneLine(workOrder(25, { takenBack: 60, outstanding: 0, isCancelled: true }))).toBe('۶۰ پس‌گرفته');
    expect(doneLine(workOrder(26, { accepted: 20, takenBack: 40, outstanding: 0 }))).toBe('۲۰ سالم، ۴۰ پس‌گرفته');
  });

  it('names its state in a word, as the panel does, and nothing for work on time', () => {
    const word = (more: Partial<OwnWorkOrder>) => stateOf(workOrder(31, more))?.word ?? null;
    expect(word({})).toBeNull();
    expect(word({ isLate: true })).toBe('دیر شده');
    expect(word({ outstanding: 0, accepted: 60 })).toBe('تمام‌شده');
    expect(word({ outstanding: 0, accepted: 60, settlementNumber: 3 })).toBe('تسویهٔ ۳');
    expect(word({ outstanding: 0, takenBack: 60 })).toBe('همه پس گرفته شد');
    // Cancelled outranks the rest, a settlement too, as on the panel's page.
    expect(word({ outstanding: 0, takenBack: 40, accepted: 20, isCancelled: true, settlementNumber: 3 })).toBe('باطل');
    expect(stateOf(workOrder(31, { isLate: true }))?.tone).toBe('warning');
  });

  it('reads an id in the address only as the API writes one', () => {
    expect(isId(id(31))).toBe(true);
    expect(isId('31')).toBe(false);
    expect(isId(undefined)).toBe(false);
  });
});

describe('his slip', () => {
  it('says the colours and sizes are not counted apart, and what must come back once some was taken back', () => {
    expect(countNote(workOrder(31))).toBe('رنگ‌ها و سایزها جدا شمرده نمی‌شوند؛ همین تعداد باید برگردد.');
    expect(countNote(workOrder(31, { takenBack: 10, outstanding: 50 }))).toBe(
      '۱۰ تکه پس گرفته شد؛ ۵۰ تکه باید برگردد. رنگ‌ها و سایزها جدا شمرده نمی‌شوند.',
    );
  });

  it('says nothing under the count once all is back or it is cancelled', () => {
    expect(countNote(workOrder(31, { outstanding: 0, accepted: 60 }))).toBeNull();
    expect(countNote(workOrder(31, { outstanding: 0, takenBack: 60, isCancelled: true }))).toBeNull();
  });
});

describe('the rows of a work order', () => {
  it('names each row, and a move never says to whom', () => {
    expect(rowTitle(row(2))).toBe('تحویل ۲');
    expect(rowTitle(row(3, { kind: 'reversal', reverses: 1 }))).toBe('برگشت تحویل ۱');
    expect(rowTitle(row(4, { kind: 'move', takenBack: 10 }))).toBe('۱۰ تکه از شما پس گرفته شد');
    expect(rowTitle(row(5, { kind: 'cancellation', takenBack: 20 }))).toBe('باطل شد: ۲۰ تکه پس گرفته شد');
  });

  it('says the counts that are not zero, and when it was written, in Tehran', () => {
    expect(countsText(row(1, { accepted: 55, rework: 3, rejected: 2 }))).toBe('۵۵ سالم، ۳ برای تعمیر، ۲ خراب');
    expect(countsText(row(1))).toBe('');
    expect(rowMoment(row(1, { recordedAt: '2026-11-21T08:00:00Z' }))).toBe('۳۰ آبان ۱۴۰۵، ساعت ۱۱:۳۰');
  });
});

describe('the credits of a work order', () => {
  it('are read from his account, its own only, with why, and why one was taken back', () => {
    const entries = [
      entry(1, { workOrder: { id: id(31), number: 31 }, reason: 'نرخ را کم نوشته بودیم', reversedBy: id(903) }),
      entry(2, { workOrder: { id: id(32), number: 32 } }),
      entry(3, { amount: -300000, reverses: id(901), reason: 'دو بار ثبت شد' }),
      entry(4, { workOrder: { id: id(31), number: 31 }, amount: 150000, reason: '۱۲ تکهٔ سالم را خراب زده بودیم' }),
      entry(5, { kind: 'deduction', amount: -50000, reason: 'نخ' }),
    ];

    expect(creditsOf(entries, id(31))).toEqual([
      {
        id: id(901),
        amount: 300000,
        reason: 'نرخ را کم نوشته بودیم',
        recordedAt: '2026-11-22T08:00:00Z',
        takenBack: true,
        takenBackFor: 'دو بار ثبت شد',
      },
      {
        id: id(904),
        amount: 150000,
        reason: '۱۲ تکهٔ سالم را خراب زده بودیم',
        recordedAt: '2026-11-22T08:00:00Z',
        takenBack: false,
        takenBackFor: null,
      },
    ]);
    expect(creditsOf(entries, id(33))).toEqual([]);
  });
});
