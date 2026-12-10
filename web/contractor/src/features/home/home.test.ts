import { describe, expect, it } from 'vitest';
import { balanceTitle, jobOf, outLine, returnLine, workWithHim } from './home';
import type { OwnWorkOrder } from './homeApi';

const workOrder = (number: number, more: Partial<OwnWorkOrder> = {}): OwnWorkOrder => ({
  id: `00000000-0000-4000-8000-${String(number).padStart(12, '0')}`,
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

describe('the work still with him', () => {
  it('keeps only the work orders with pieces still out, the soonest due first', () => {
    const list = workWithHim([
      workOrder(31, { dueOn: '2026-12-05' }),
      workOrder(30, { outstanding: 0, accepted: 60 }),
      workOrder(29, { dueOn: '2026-11-20', isLate: true }),
      workOrder(28, { outstanding: 0, takenBack: 60, isCancelled: true }),
      workOrder(33, { dueOn: '2026-11-28' }),
      workOrder(32, { dueOn: '2026-11-28' }),
    ]);

    expect(list.map((each) => each.number)).toEqual([29, 32, 33, 31]);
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
});

describe('his balance', () => {
  it('says whose it is, to him', () => {
    expect([120000, '-50000', 0].map((balance) => balanceTitle(balance as never))).toEqual([
      'طلب شما از کارگاه',
      'بدهی شما به کارگاه',
      'حساب شما صاف است',
    ]);
  });
});
