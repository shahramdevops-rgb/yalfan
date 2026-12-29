import type { Locale } from '../i18n/locales';

// The cart (task 11.7b, ADR 0098): which bags a visitor put aside and how many of each, kept in one cookie of his own
// browser and nowhere else. Codes and numbers alone: names, prices and what is sold out are read from the catalog
// each time it is shown, so nothing in it can be old or made up.

/** One bag of a model, in one of the model's sizes when it has sizes. */
export interface CartBag {
  /** The model's number, and the bag's in it: its code, «۱۰۹-۲». */
  number: number;
  key: number;
  /** The size by its id, not by its place among them as in an address: a cart lives for weeks, and places change. */
  size: string | null;
}

export interface CartLine extends CartBag {
  count: number;
}

/** The cookie's name. */
export const cartCookie = 'cart';

/** How long the cart is kept after its last change, in days. The privacy page says it too. */
export const cartDays = 30;

/** The most different bags in a cart, for a cookie a browser surely keeps (4 KB), and the most of one bag. */
export const mostBags = 30;
export const mostOfOne = 99;

/** Bags are put in the cart on the Persian pages alone: the workshop sends none abroad through the store. */
export const sellsIn = (locale: Locale): boolean => locale === 'fa';

const bagPattern =
  /^([1-9]\d{0,8})-([1-9]\d{0,8})(?:-([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}))?$/;

/** A bag as the cookie and the cart's forms name it: `109-2`, or `109-2-{size}`. */
export function bagText({ number, key, size }: CartBag): string {
  return size === null ? `${number}-${key}` : `${number}-${key}-${size}`;
}

/** The bag a text names, or nothing when it names none: a form and a cookie may hold whatever anyone wrote. */
export function bagNamed(text: unknown): CartBag | null {
  const [, number, key, size = null] = (typeof text === 'string' && bagPattern.exec(text)) || [];
  return number && key ? { number: Number(number), key: Number(key), size } : null;
}

/**
 * The cart as the cookie holds it: `109-2_1.108-1_2`, each bag with how many, in the order they were put in. What
 * cannot be read is left out, and a bag named twice is taken once.
 */
export function cartIn(cookie: string | undefined): CartLine[] {
  const lines = new Map<string, CartLine>();
  for (const each of (cookie ?? '').split('.')) {
    const [text, count = ''] = each.split('_');
    const bag = bagNamed(text);
    if (bag && /^[1-9]\d?$/.test(count) && !lines.has(bagText(bag)) && lines.size < mostBags) {
      lines.set(bagText(bag), { ...bag, count: Number(count) });
    }
  }
  return [...lines.values()];
}

export function cartText(lines: readonly CartLine[]): string {
  return lines.map((line) => `${bagText(line)}_${line.count}`).join('.');
}

/** How many of a bag are in the cart. */
export function countOf(lines: readonly CartLine[], bag: CartBag): number {
  return lines.find((line) => bagText(line) === bagText(bag))?.count ?? 0;
}

/** Every piece in the cart, for the header. */
export function piecesIn(lines: readonly CartLine[]): number {
  return lines.reduce((sum, { count }) => sum + count, 0);
}

/** The cart with one more of a bag, after the others when it is new; or nothing when no other bag fits in it. */
export function withOneMore(lines: readonly CartLine[], bag: CartBag): CartLine[] | null {
  const count = countOf(lines, bag);
  if (count > 0) {
    return withCount(lines, bag, count + 1);
  }
  return lines.length < mostBags ? [...lines, { ...bag, count: 1 }] : null;
}

/** The cart with that many of a bag it has, one at least; the last one is taken out by `without`, never by this. */
export function withCount(lines: readonly CartLine[], bag: CartBag, count: number): CartLine[] {
  const kept = Math.min(Math.max(Math.trunc(count) || 1, 1), mostOfOne);
  return lines.map((line) => (bagText(line) === bagText(bag) ? { ...line, count: kept } : line));
}

export function without(lines: readonly CartLine[], bag: CartBag): CartLine[] {
  return lines.filter((line) => bagText(line) !== bagText(bag));
}
