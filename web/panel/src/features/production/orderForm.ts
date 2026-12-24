// What a production order's form works out (ADR 0034, ADR 0080), kept apart from the components so it
// is tested without a browser: the pieces typed per size and the boxes shown; and what other forms
// share with it: a model's title, typed digits, and a return day typed as days.
import { digitsOnly, toLatinDigits, toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';

/** «۱۰۱ · کوله شهری»: a model as it is written on paper, its number first. */
export const modelTitle = (model: { number: number; name: string }) =>
  t('orders.modelTitle', { number: toPersianDigits(String(model.number)), name: model.name });

/** A return day is typed as days from today (decided 1405/09/08); more than a year is a slip of the finger. */
export const maxDueDays = 365;

/** The pieces of one size, as the API caps them: more is a runaway number, not an order. */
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

/** What is kept of a typed number: its digits only, Persian or Latin typed, as Latin digits. */
export function typedDigits(text: string, maxLength = 6): string {
  return digitsOnly(toLatinDigits(text)).slice(0, maxLength);
}

/** The day the days box says: none when empty, the day when 1 to `maxDueDays`, or out of range. */
export type DueFromDays = { kind: 'none' } | { kind: 'day'; day: string } | { kind: 'outOfRange' };

export function dueFromDays(days: string, today: string): DueFromDays {
  if (days === '') {
    return { kind: 'none' };
  }

  const count = Number(days);
  return count >= 1 && count <= maxDueDays ? { kind: 'day', day: addDays(today, count) } : { kind: 'outOfRange' };
}

/**
 * The box of pieces that name no size: a model's without sizes, and those ordered before it had any. A
 * size's id is never empty, so it is no size's box.
 */
export const noSize = '';

/** The pieces typed per box, by its size's id or `noSize`, as Latin digits; a box left empty is not ordered. */
export type Pieces = Readonly<Record<string, string>>;

interface Line {
  size?: { id: string; name: string } | null;
  quantity: number;
}

/** The lines to send: each box with pieces, in the order they are shown; empty and zero are left out. */
export function orderLines(pieces: Pieces, boxes: readonly SizeBox[]): { sizeId: string | null; quantity: number }[] {
  return boxes
    .map((box) => ({ sizeId: box.id === noSize ? null : box.id, quantity: Number(pieces[box.id] ?? '') }))
    .filter((line) => line.quantity > 0);
}

/**
 * Whether the pieces typed say something else than the order has saved. Work given out while they do
 * would freeze the order at the pieces saved, and what was typed would be lost (ADR 0003 point 30).
 */
export function piecesChanged(pieces: Pieces, boxes: readonly SizeBox[], saved: readonly Line[]): boolean {
  const typed = orderLines(pieces, boxes);
  const before = new Map(saved.map((line) => [line.size?.id ?? noSize, line.quantity]));
  return typed.length !== before.size || typed.some((line) => before.get(line.sizeId ?? noSize) !== line.quantity);
}

/** The boxes with more pieces than an order may ask for. */
export function tooMany(pieces: Pieces): string[] {
  return Object.entries(pieces)
    .filter(([, count]) => Number(count) > maxPieces)
    .map(([box]) => box);
}

/** The pieces of the lines an order has, for its form. */
export function piecesOf(lines: readonly Line[]): Record<string, string> {
  return Object.fromEntries(lines.map((line) => [line.size?.id ?? noSize, String(line.quantity)]));
}

/** A box for the pieces of one size, or of none (`noSize`, its name then null). */
export interface SizeBox {
  id: string;
  name: string | null;
}

/**
 * The boxes the form shows: one alone when the model has no sizes, else one for each of its sizes in
 * their order. Pieces ordered before the model had any size keep a box of their own, first, so they can
 * be lowered or taken off. A model switched off takes no new size, so only those on the order are shown.
 */
export function sizeBoxes(
  model: { isActive: boolean; sizes: readonly { id: string; name: string }[] },
  onOrder: readonly Line[] = [],
): SizeBox[] {
  if (model.sizes.length === 0) {
    return [{ id: noSize, name: null }];
  }

  const ordered = new Set(onOrder.map((line) => line.size?.id ?? noSize));
  return [
    ...(ordered.has(noSize) ? [{ id: noSize, name: null }] : []),
    ...model.sizes.filter((size) => model.isActive || ordered.has(size.id)).map(({ id, name }) => ({ id, name })),
  ];
}
