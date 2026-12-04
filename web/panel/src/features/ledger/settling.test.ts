import { describe, expect, it } from 'vitest';
import { t } from '../../shared/i18n/fa';
import {
  meansStale,
  newestFirst,
  settlementRequest,
  ticked,
  tickedWork,
  whyNotYet,
  type Settlement,
  type UnsettledWorkOrder,
} from './settling';

const workOrder = (id: string, more: Partial<UnsettledWorkOrder> = {}): UnsettledWorkOrder => ({
  id,
  number: 33,
  product: { id: 'm', number: 101, name: 'کوله شهری' },
  part: { id: 'p', name: 'تنه' },
  revision: 2,
  accepted: 30,
  rejected: 0,
  rate: 100_000,
  work: 3_000_000,
  outstanding: 0,
  reworkOutstanding: 0,
  isSettleable: true,
  ...more,
});

const out = workOrder('out', { isSettleable: false, outstanding: 40, reworkOutstanding: 10 });

describe('ticked', () => {
  it('ticks every settleable work order but those unticked, never one with pieces out', () => {
    const list = [workOrder('a'), out, workOrder('b'), workOrder('c')];

    expect(ticked(list, new Set()).map((each) => each.id)).toEqual(['a', 'b', 'c']);
    expect(ticked(list, new Set(['b'])).map((each) => each.id)).toEqual(['a', 'c']);
    expect(ticked(list, new Set(['out']))).toHaveLength(3);
    expect(ticked([out], new Set())).toEqual([]);
  });

  it('ticks a work order that became settleable since, as a page opened afresh would', () => {
    const unticked = new Set(['b']);
    expect(ticked([workOrder('a'), workOrder('b'), workOrder('d')], unticked).map((each) => each.id)).toEqual([
      'a',
      'd',
    ]);
  });
});

describe('tickedWork', () => {
  it('adds up the work of the ticked as whole numbers, beyond what a number holds exactly', () => {
    expect(tickedWork([])).toBe('0');
    expect(tickedWork([workOrder('a'), workOrder('b', { work: 2_700_000 })])).toBe('5700000');
    const large = workOrder('l', { work: 9_007_199_254_740_991 });
    expect(tickedWork([large, workOrder('m', { work: 2 })])).toBe('9007199254740993');
  });
});

describe('whyNotYet', () => {
  it('says the pieces still with him, and of them those out to be fixed', () => {
    expect(whyNotYet(workOrder('a'))).toBeNull();
    expect(whyNotYet(out)).toBe(t('settle.outWithRework', { count: '۴۰', rework: '۱۰' }));
    expect(whyNotYet(workOrder('b', { isSettleable: false, outstanding: 5 }))).toBe(t('settle.out', { count: '۵' }));
  });
});

describe('settlementRequest', () => {
  it('sends each ticked work order with the revision the page showed, and nothing else', () => {
    expect(settlementRequest([workOrder('a', { revision: 4 }), workOrder('b')])).toEqual([
      { id: 'a', revision: 4 },
      { id: 'b', revision: 2 },
    ]);
  });
});

describe('meansStale', () => {
  it('reads the account again when the work orders shown no longer hold', () => {
    for (const code of [
      'ledger.account_changed',
      'production.work_order_settled',
      'production.work_order_outstanding',
      'production.work_order_cancelled',
      'production.nothing_came_back',
      'production.work_order_not_found',
    ]) {
      expect(meansStale(code)).toBe(true);
    }

    expect(meansStale('ledger.work_order_duplicate')).toBe(false);
    expect(meansStale('network.unreachable')).toBe(false);
  });
});

describe('newestFirst', () => {
  it('puts the last settlement first and leaves the account as it was', () => {
    const settlement = (number: number): Settlement => ({
      id: String(number),
      number,
      recordedAt: '2026-11-20T08:30:00Z',
      work: 0,
      balance: 0,
      workOrders: [],
    });
    const settlements = [settlement(3), settlement(7)];

    expect(newestFirst(settlements).map((each) => each.number)).toEqual([7, 3]);
    expect(settlements.map((each) => each.number)).toEqual([3, 7]);
  });
});
