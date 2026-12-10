// What a production order's form works out (ADR 0034), kept apart from the components so it is
// tested without a browser: the due date typed as days, the pieces typed per bag, the bags shown.
import { digitsOnly, toLatinDigits, toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';

/** «۱۰۱ · کوله شهری»: a model as it is written on paper, its number first. */
export const modelTitle = (model: { number: number; name: string }) =>
  t('orders.modelTitle', { number: toPersianDigits(String(model.number)), name: model.name });

/** The due date is typed as days from today (decided 1405/09/08); more than a year is a slip of the finger. */
export const maxDueDays = 365;

/** The pieces of one bag, as the API caps them: more is a runaway number, not an order. */
export const maxPieces = 100_000;

const msPerDay = 86_400_000;

function dayToUtc(day: string): number {
  const [year, month, date] = day.split('-').map(Number);
  return Date.UTC(year!, month! - 1, date);
}

/** A calendar day some days after another, as the API writes a day: "2026-11-25" and 12 is "2026-12-07". */
export function addDays(day: string, days: number): string {
  return new Date(dayToUtc(day) + days * msPerDay).toISOString().slice(0, 10);
}

/** How many days from one calendar day to another; negative when the second is earlier. */
export function daysBetween(from: string, to: string): number {
  return Math.round((dayToUtc(to) - dayToUtc(from)) / msPerDay);
}

/** What is kept of a typed number: its digits only, Persian or Latin typed, as Latin digits. */
export function typedDigits(text: string, maxLength = 6): string {
  return digitsOnly(toLatinDigits(text)).slice(0, maxLength);
}

/** The due date the days box says: none when empty, the day when 1 to `maxDueDays`, or out of range. */
export type DueFromDays = { kind: 'none' } | { kind: 'day'; day: string } | { kind: 'outOfRange' };

export function dueFromDays(days: string, today: string): DueFromDays {
  if (days === '') {
    return { kind: 'none' };
  }

  const count = Number(days);
  return count >= 1 && count <= maxDueDays ? { kind: 'day', day: addDays(today, count) } : { kind: 'outOfRange' };
}

/**
 * The days box of an order already saved: the days left to its due date, or empty when it has none
 * or the date has passed, since a number of days cannot say "before today".
 */
export function daysLeft(dueOn: string | null | undefined, today: string): string {
  if (!dueOn) {
    return '';
  }

  const left = daysBetween(today, dueOn);
  return left >= 0 ? String(left) : '';
}

/** An open order whose due date has passed: the list and the order's page mark it «دیرکرد». */
export function isLate(order: { status: string; dueOn?: string | null }, today: string): boolean {
  return order.status === 'open' && !!order.dueOn && order.dueOn < today;
}

/** The pieces typed per bag, by the bag's id, as Latin digits; a bag with nothing typed is not ordered. */
export type Pieces = Readonly<Record<string, string>>;

/** The lines to send: each bag with pieces, in the order the bags are shown; empty and zero are left out. */
export function orderLines(pieces: Pieces, bagIds: readonly string[]): { variantId: string; quantity: number }[] {
  return bagIds
    .map((variantId) => ({ variantId, quantity: Number(pieces[variantId] ?? '') }))
    .filter((line) => line.quantity > 0);
}

/** The bags whose pieces are more than an order may ask for. */
export function tooMany(pieces: Pieces): string[] {
  return Object.entries(pieces)
    .filter(([, count]) => Number(count) > maxPieces)
    .map(([variantId]) => variantId);
}

/** The pieces of the lines an order has, for its form. */
export function piecesOf(lines: readonly { variantId: string; quantity: number }[]): Record<string, string> {
  return Object.fromEntries(lines.map((line) => [line.variantId, String(line.quantity)]));
}

interface Named {
  id: string;
  name: string;
  isActive: boolean;
}

/** A model's bag as the catalog answers it. */
export interface Bag {
  id: string;
  sku: string;
  fabric: Named;
  colour: Named;
  size?: { id: string; name: string } | null;
  isActive: boolean;
}

/** A bag is put on an order only while it, its fabric, its colour and its model are in use (ADR 0023). */
export const inUse = (bag: Bag, modelIsActive: boolean) =>
  modelIsActive && bag.isActive && bag.fabric.isActive && bag.colour.isActive;

/** The bags of one fabric, in the order of their codes. */
export interface BagGroup {
  fabric: Named;
  bags: Bag[];
}

/**
 * The bags the form shows, grouped by fabric in the order of their codes: every bag in use, and a
 * bag already on the order even if it is no longer, so its pieces can still be lowered or taken off.
 */
export function bagGroups(bags: readonly Bag[], modelIsActive: boolean, onOrder: ReadonlySet<string>): BagGroup[] {
  const groups: BagGroup[] = [];
  for (const bag of bags) {
    if (!inUse(bag, modelIsActive) && !onOrder.has(bag.id)) {
      continue;
    }

    const group = groups.find((each) => each.fabric.id === bag.fabric.id);
    if (group) {
      group.bags.push(bag);
    } else {
      groups.push({ fabric: bag.fabric, bags: [bag] });
    }
  }

  return groups;
}
