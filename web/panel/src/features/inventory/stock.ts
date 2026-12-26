// What a material's page works out of its stock (task 6.2b, ADR 0004): what there will be once a purchase or a count
// is saved, whether the page must ask if a purchase was on the shelf, and the rows as they are read, kept apart from
// the components so it is tested without a browser. The stock itself is the API's; the page only says first what a
// save will do, and what taking a row back leaves comes with the row (`onHandWithout`).
import type { components } from '../../shared/api/schema';
import { addDays } from '../../shared/format/days';

export type Stock = components['schemas']['MaterialStockDetails'];
export type Movement = components['schemas']['StockMovementDetails'];

/** No unit is finer than a thousandth, so 0.1 and 0.2 are 0.3. */
const rounded = (amount: number) => Math.round(amount * 1000) / 1000;

/** How far back the day a purchase came may be (`StockMovement.ReceivedMaxDaysBack`). */
const receivedMaxDaysBack = 180;

/** The earliest day a purchase may say it came. */
export const earliestReceivedOn = (today: string) => addDays(today, -receivedMaxDaysBack);

/** The code the API would refuse a purchase's day with, known before it is sent; null for a day it takes. */
export function receivedOnProblem(day: string, today: string) {
  if (day > today) {
    return 'inventory.received_on_future';
  }

  return day < earliestReceivedOn(today) ? 'inventory.received_on_too_old' : null;
}

/**
 * A purchase of the last count's own day must say whether it was on the shelf then (ADR 0004 point 17): neither the
 * day nor the order the two are written in tells, and guessed, it would be counted twice or not at all.
 */
export const asksIfOnShelf = (stock: Pick<Stock, 'countedOn'>, receivedOn: string) => stock.countedOn === receivedOn;

/** Whether the last count has the purchase in its number, so the stock stays as it is; null until it is answered. */
export function isInCount(
  stock: Pick<Stock, 'countedOn'>,
  receivedOn: string,
  onShelf: boolean | null,
): boolean | null {
  if (stock.countedOn === null) {
    return false;
  }

  return asksIfOnShelf(stock, receivedOn) ? onShelf : receivedOn < stock.countedOn;
}

/** What there will be with so much more of it. */
export const withPurchase = (onHand: number, amount: number) => rounded(onHand + amount);

/** What was used since the last count, were so much counted now; below zero when it is more than there should be. */
export const usedUntilNow = (onHand: number, counted: number) => rounded(onHand - counted);

/** A purchase or a count nothing has taken back, which can still be. */
export const stands = (movement: Pick<Movement, 'reverses' | 'reversedBy'>) =>
  movement.reverses === null && movement.reversedBy === null;

/** Whether there is less of it than the level its warning is set at; one never counted is not known to be. */
export const isLow = (item: { onHand: number | null; lowLevel: number | null }) =>
  item.onHand !== null && item.lowLevel !== null && item.onHand < item.lowLevel;

export interface StockRow {
  movement: Movement;
  /** The row this one takes back, or null. */
  takesBack: Movement | null;
}

/** The rows as they are read: the last written first, each that takes one back with the row it takes. */
export function stockRows(movements: readonly Movement[]): StockRow[] {
  const byId = new Map(movements.map((movement) => [movement.id, movement]));
  return movements
    .map((movement) => ({
      movement,
      takesBack: movement.reverses === null ? null : (byId.get(movement.reverses) ?? null),
    }))
    .reverse();
}

/** The longest reason, as the API takes it. */
export const reasonMaxLength = 200;

/** The field of a stock's form a refusal belongs to, said beside it; `form` is the whole of it. */
export type StockField = 'amount' | 'receivedOn' | 'onShelf' | 'reason' | 'form';

const refusedField: Readonly<Record<string, StockField>> = {
  'inventory.received_on_future': 'receivedOn',
  'inventory.received_on_too_old': 'receivedOn',
  'inventory.on_shelf_unanswered': 'onShelf',
};

const apiFields: readonly string[] = ['amount', 'receivedOn', 'reason'] satisfies StockField[];

/** Where a refusal is said, and the code said there: a validation error's own, or the request's. */
export function refusedAt(problem: { code: string; errors?: { field: string; code: string }[] }): {
  field: StockField;
  code: string;
} {
  const error = problem.errors?.find((each) => apiFields.includes(each.field));
  return error
    ? { field: error.field as StockField, code: error.code }
    : { field: refusedField[problem.code] ?? 'form', code: problem.code };
}
