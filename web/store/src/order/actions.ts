'use server';

import { refresh } from 'next/cache';
import { redirect } from 'next/navigation';
import { without } from '../cart/cart';
import { keepCart, readCart } from '../cart/cookie';
import { totalOf } from '../cart/lines';
import { shownCart } from '../cart/shown';
import { renewNow } from '../catalog/catalog';
import { dropSession, readSession } from '../customer/session';
import { firstLocale } from '../i18n/locales';
import { links } from '../shell/links';
import { shownIn, typedIn, type LeftOrder, type OrderAnswer, type Shown } from './answer';
import { leaveOrder } from './api';

/**
 * Leaves the order the form asks for (task 12.2, ADR 0100) and opens its page. Anyone can send this with anything in it: every
 * rule is the API's, which knows him by his session, reads each price itself, and refuses an order that says another.
 */
export async function placeOrder(_before: OrderAnswer, form: FormData): Promise<OrderAnswer> {
  const typed = typedIn(form);
  const shown = shownIn(form);
  const answer = await leave(typed, shown);
  if ('number' in answer) {
    // What was bought leaves the cart; a bag that could not be stays in it, with why.
    await keepCart(answer.bought.reduce(without, await readCart()));
    redirect(links.order(firstLocale, answer.number, answer.sentOtherwise));
  }
  if (answer.error === 'bagNotSold' || answer.error === 'pricesChanged') {
    // The page is drawn again by what the store sells this moment, not by its copy, or it would show the same old total.
    await renewNow(
      firstLocale,
      shown.bags.map(({ number }) => number),
    );
    const { lines } = await shownCart(firstLocale, await readCart());
    if (totalOf(lines) === null) {
      // Nothing left to buy: the cart says of each bag why.
      redirect(links.cart(firstLocale));
    }
    refresh();
  }
  return { typed, ...answer };
}

async function leave(
  typed: OrderAnswer['typed'],
  shown: Shown,
): Promise<LeftOrder | Pick<OrderAnswer, 'faults' | 'error'>> {
  const token = await readSession();
  try {
    const answer = token === null ? 'loggedOut' : await leaveOrder(token, typed, shown);
    if (answer !== 'loggedOut') {
      return answer;
    }
  } catch (error) {
    console.error('An order could not be left.', error);
    return { faults: {}, error: 'failed' };
  }
  // The page, drawn again, asks for his number.
  await dropSession();
  return { faults: {}, error: null };
}
