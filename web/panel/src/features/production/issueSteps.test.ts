import { describe, expect, it } from 'vitest';
import {
  addressOf,
  agreedRate,
  countProblem,
  dueOnOf,
  giveAddress,
  givenAddress,
  issuedAddress,
  noTerms,
  readAddress,
  refusalStep,
  shownStep,
  stepBefore,
  stepsOf,
  type IssueAddress,
} from './issueSteps';

const nothing: IssueAddress = { contractor: null, order: null, part: null, step: null, issued: null };
const chosen: IssueAddress = { ...nothing, contractor: 'c1', order: 'o1', part: 'p1' };
const allDone = { count: true, rate: true };

describe('shownStep', () => {
  it('starts with who, then the job, then the count', () => {
    expect(shownStep(nothing, allDone)).toBe('who');
    expect(shownStep({ ...nothing, contractor: 'c1' }, allDone)).toBe('job');
    expect(shownStep({ ...nothing, contractor: 'c1', order: 'o1' }, allDone)).toBe('job');
    expect(shownStep(chosen, allDone)).toBe('count');
  });

  it('shows the rate and the check only once the steps before are done', () => {
    expect(shownStep({ ...chosen, step: 'rate' }, { count: true, rate: false })).toBe('rate');
    expect(shownStep({ ...chosen, step: 'check' }, allDone)).toBe('check');
    expect(shownStep({ ...chosen, step: 'check' }, { count: true, rate: false })).toBe('rate');
  });

  it('lands on the count when an address asks for a later step with nothing typed, as after a reload', () => {
    expect(shownStep({ ...chosen, step: 'check' }, { count: false, rate: false })).toBe('count');
    expect(shownStep({ ...chosen, step: 'rate' }, { count: false, rate: true })).toBe('count');
    expect(shownStep({ ...chosen, step: 'something' }, allDone)).toBe('count');
  });
});

describe('the address', () => {
  it('carries only the choices made before each step', () => {
    const all = { contractor: 'c1', order: 'o1', part: 'p1' };
    expect(addressOf('who', all)).toBe('/work-orders/new');
    expect(addressOf('job', all)).toBe('/work-orders/new?contractor=c1');
    expect(addressOf('count', all)).toBe('/work-orders/new?contractor=c1&order=o1&part=p1');
    expect(addressOf('rate', all)).toBe('/work-orders/new?contractor=c1&order=o1&part=p1&step=rate');
    expect(addressOf('check', all)).toBe('/work-orders/new?contractor=c1&order=o1&part=p1&step=check');
  });

  it('reads back what it wrote, and the page after an issue', () => {
    const read = readAddress(
      new URL(`http://x${addressOf('rate', { contractor: 'c1', order: 'o1', part: 'p1' })}`).searchParams,
    );
    expect(read).toEqual({ contractor: 'c1', order: 'o1', part: 'p1', step: 'rate', issued: null });

    const issued = readAddress(new URL(`http://x${issuedAddress('c1', 'w9')}`).searchParams);
    expect(issued).toEqual({ ...nothing, contractor: 'c1', issued: 'w9' });
  });

  it('goes back one step at a time, and not before the first', () => {
    expect(stepBefore('check')).toBe('rate');
    expect(stepBefore('job')).toBe('who');
    expect(stepBefore('who')).toBeNull();
  });
});

describe("the steps opened from an order's page", () => {
  const all = { order: 'o1', part: 'p1', contractor: 'c1' };
  const readBack = (address: string) => readAddress(new URL(`http://x${address}`).searchParams, 'o1');

  it('do not ask for the job, which is known', () => {
    expect(stepsOf('order')).toEqual(['who', 'count', 'rate', 'check']);
    expect(stepBefore('count', 'order')).toBe('who');
    expect(stepBefore('who', 'order')).toBeNull();
  });

  it("have their addresses under the order's own, the part in each from the first", () => {
    expect(giveAddress('who', all)).toBe('/orders/o1/give?part=p1');
    expect(giveAddress('count', all)).toBe('/orders/o1/give?part=p1&contractor=c1');
    expect(giveAddress('rate', all)).toBe('/orders/o1/give?part=p1&contractor=c1&step=rate');
    expect(giveAddress('check', all)).toBe('/orders/o1/give?part=p1&contractor=c1&step=check');
  });

  it('read back what they wrote, the order from the path', () => {
    expect(readBack(giveAddress('rate', all))).toEqual({ ...chosen, step: 'rate' });
    expect(readBack(givenAddress('o1', 'c1', 'w9'))).toEqual({ ...chosen, part: null, issued: 'w9' });
  });

  it('go from who to the count, and back to who when the address names no part', () => {
    expect(shownStep({ ...chosen, contractor: null }, allDone, 'order')).toBe('who');
    expect(shownStep(chosen, allDone, 'order')).toBe('count');
    expect(shownStep({ ...chosen, part: null }, allDone, 'order')).toBe('who');
    expect(shownStep({ ...chosen, step: 'check' }, { count: false, rate: false }, 'order')).toBe('count');
  });

  it('take a refusal of the job to who, where the order is read again, and a missing rate to the rate', () => {
    expect(refusalStep('production.order_closed', 'order')).toBe('who');
    expect(refusalStep('production.part_inactive', 'order')).toBe('who');
    expect(refusalStep('production.contractor_stage_missing', 'order')).toBe('who');
    expect(refusalStep('production.part_rate_missing', 'order')).toBe('rate');
    expect(refusalStep('production.rate_changed', 'order')).toBe('rate');
    expect(refusalStep('production.quantity_over_remaining', 'order')).toBe('count');
    expect(refusalStep('production.order_changed', 'order')).toBe('check');
  });
});

describe('the terms typed', () => {
  it('wants a count from one to the pieces left', () => {
    expect(countProblem('', 180)).toBe('missing');
    expect(countProblem('0', 180)).toBe('missing');
    expect(countProblem('181', 180)).toBe('over');
    expect(countProblem('180', 180)).toBeNull();
    expect(countProblem('1', 180)).toBeNull();
  });

  it('wants the days, from one to a year, and says the day they fall on', () => {
    expect(dueOnOf('', '2026-12-02')).toBeNull();
    expect(dueOnOf('0', '2026-12-02')).toBeNull();
    expect(dueOnOf('366', '2026-12-02')).toBeNull();
    expect(dueOnOf('7', '2026-12-02')).toBe('2026-12-09');
    expect(dueOnOf('30', '2026-12-02')).toBe('2027-01-01');
  });

  it('agrees no rate until the question is answered, and another rate only above zero', () => {
    expect(agreedRate(noTerms, 500_000)).toBeNull();
    expect(agreedRate({ ...noTerms, rateKind: 'model' }, 500_000)).toBe(500_000);
    expect(agreedRate({ ...noTerms, rateKind: 'model' }, null)).toBeNull();
    expect(agreedRate({ ...noTerms, rateKind: 'other', otherRate: '' }, 500_000)).toBeNull();
    expect(agreedRate({ ...noTerms, rateKind: 'other', otherRate: '0' }, 500_000)).toBeNull();
    expect(agreedRate({ ...noTerms, rateKind: 'other', otherRate: '650000' }, 500_000)).toBe(650_000);
  });
});

describe('refusalStep', () => {
  it('takes a refusal back to the step whose choice no longer holds', () => {
    expect(refusalStep('production.rate_changed')).toBe('rate');
    expect(refusalStep('production.quantity_over_remaining')).toBe('count');
    expect(refusalStep('production.due_date_past')).toBe('count');
    expect(refusalStep('production.order_closed')).toBe('job');
    expect(refusalStep('production.part_rate_missing')).toBe('job');
    expect(refusalStep('production.contractor_inactive')).toBe('job');
    expect(refusalStep('production.contractor_not_found')).toBe('who');
  });

  it('keeps any other refusal on the last step', () => {
    expect(refusalStep('production.order_changed')).toBe('check');
    expect(refusalStep('validation.required')).toBe('check');
    expect(refusalStep('network.unreachable')).toBe('check');
  });
});
