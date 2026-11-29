import { describe, expect, it } from 'vitest';
import {
  addDays,
  bagGroups,
  daysBetween,
  daysLeft,
  dueFromDays,
  isLate,
  orderLines,
  piecesOf,
  tooMany,
  typedDigits,
  type Bag,
} from './orderForm';

const canvas = { id: 'canvas', name: 'برزنت', isActive: true };
const cotton = { id: 'cotton', name: 'کتان', isActive: true };
const black = { id: 'black', name: 'مشکی', isActive: true };
const grey = { id: 'grey', name: 'طوسی', isActive: true };
const orange = { id: 'orange', name: 'نارنجی', isActive: false };

const bag = (id: string, fabric = canvas, colour = black, isActive = true): Bag => ({
  id,
  sku: `101-${id}`,
  fabric,
  colour,
  size: null,
  isActive,
});

describe('the due date typed as days', () => {
  it('counts days on the calendar, across a month and a year', () => {
    expect(addDays('2026-11-25', 12)).toBe('2026-12-07');
    expect(addDays('2026-12-25', 10)).toBe('2027-01-04');
    expect(daysBetween('2026-11-25', '2026-12-07')).toBe(12);
    expect(daysBetween('2026-11-25', '2026-11-20')).toBe(-5);
  });

  it('is none when empty, a day from 1 to 365, and out of range otherwise', () => {
    expect(dueFromDays('', '2026-11-25')).toEqual({ kind: 'none' });
    expect(dueFromDays('1', '2026-11-25')).toEqual({ kind: 'day', day: '2026-11-26' });
    expect(dueFromDays('365', '2026-11-25')).toEqual({ kind: 'day', day: '2027-11-25' });
    expect(dueFromDays('0', '2026-11-25')).toEqual({ kind: 'outOfRange' });
    expect(dueFromDays('366', '2026-11-25')).toEqual({ kind: 'outOfRange' });
  });

  it('shows a saved order its days left, or nothing once the date has passed', () => {
    expect(daysLeft('2026-12-07', '2026-11-25')).toBe('12');
    expect(daysLeft('2026-11-25', '2026-11-25')).toBe('0');
    expect(daysLeft('2026-11-20', '2026-11-25')).toBe('');
    expect(daysLeft(null, '2026-11-25')).toBe('');
  });

  it('marks an open order late only after its due date', () => {
    expect(isLate({ status: 'open', dueOn: '2026-11-24' }, '2026-11-25')).toBe(true);
    expect(isLate({ status: 'open', dueOn: '2026-11-25' }, '2026-11-25')).toBe(false);
    expect(isLate({ status: 'closed', dueOn: '2026-11-24' }, '2026-11-25')).toBe(false);
    expect(isLate({ status: 'open', dueOn: null }, '2026-11-25')).toBe(false);
  });
});

describe('the pieces typed per bag', () => {
  it('keeps the digits of what is typed, Persian or Latin', () => {
    expect(typedDigits('۱۵۰')).toBe('150');
    expect(typedDigits('1,5a0')).toBe('150');
    expect(typedDigits('12345678')).toBe('123456');
  });

  it('sends the bags with pieces in the order they are shown, leaving out empty and zero', () => {
    expect(orderLines({ b: '100', a: '150', c: '', d: '0' }, ['a', 'b', 'c', 'd'])).toEqual([
      { variantId: 'a', quantity: 150 },
      { variantId: 'b', quantity: 100 },
    ]);
  });

  it('names the bags asked for more than an order may hold', () => {
    expect(tooMany({ a: '100000', b: '100001' })).toEqual(['b']);
  });

  it('fills the form from an order', () => {
    expect(piecesOf([{ variantId: 'a', quantity: 150 }])).toEqual({ a: '150' });
  });
});

describe('the bags shown', () => {
  it('groups the bags in use by fabric, in the order of their codes', () => {
    const groups = bagGroups([bag('1'), bag('2', cotton, grey), bag('3', canvas, grey)], true, new Set());

    expect(groups.map((group) => [group.fabric.name, group.bags.map((each) => each.id)])).toEqual([
      ['برزنت', ['1', '3']],
      ['کتان', ['2']],
    ]);
  });

  it('leaves out a bag no longer in use, unless it is already on the order', () => {
    const bags = [bag('1'), bag('2', canvas, black, false), bag('3', canvas, orange)];

    expect(bagGroups(bags, true, new Set()).flatMap((group) => group.bags.map((each) => each.id))).toEqual(['1']);
    expect(bagGroups(bags, true, new Set(['2'])).flatMap((group) => group.bags.map((each) => each.id))).toEqual([
      '1',
      '2',
    ]);
  });

  it('offers no new bag of a model switched off', () => {
    expect(
      bagGroups([bag('1'), bag('2')], false, new Set(['2'])).flatMap((group) => group.bags.map((each) => each.id)),
    ).toEqual(['2']);
  });
});
