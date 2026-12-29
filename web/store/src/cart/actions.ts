'use server';

import { refresh } from 'next/cache';
import { bagIn, catalogIn } from '../catalog/catalog';
import { firstLocale } from '../i18n/locales';
import { bagNamed, withCount, withOneMore, without } from './cart';
import { keepCart, readCart } from './cookie';
import { shownLines } from './lines';

// What a visitor does to his cart. Each is a form's, so it works with no script too, and answers the page drawn again.
// Anyone can send one, with anything in it: a bag is put in only as the store sells it now, and nothing is written but
// the visitor's own cookie. What is no form at all, which a call made by hand can be, names no bag.

const bagOf = (form: unknown) => (form instanceof FormData ? bagNamed(form.get('bag')) : null);

/** One of a bag put in the cart. One the store cannot sell now, or the cart has no room for, is not: the page, drawn again, says why. */
export async function putInCart(form: FormData): Promise<void> {
  const bag = bagOf(form);
  const found = bag && (await bagIn(await catalogIn(firstLocale), firstLocale, String(bag.number)));
  const sold = bag && found && shownLines([{ ...bag, count: 1 }], [found])[0]?.state === 'ready';
  const lines = sold ? withOneMore(await readCart(), bag) : null;
  if (lines) {
    await keepCart(lines);
  } else {
    refresh();
  }
}

export async function setCount(form: FormData): Promise<void> {
  const bag = bagOf(form);
  if (bag) {
    await keepCart(withCount(await readCart(), bag, Number(form.get('count'))));
  }
}

export async function takeOut(form: FormData): Promise<void> {
  const bag = bagOf(form);
  if (bag) {
    await keepCart(without(await readCart(), bag));
  }
}
