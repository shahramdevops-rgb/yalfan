import { cookies, headers } from 'next/headers';
import { cartCookie, cartDays, cartIn, cartText, type CartLine } from './cart';

/** The visitor's cart, from his own cookie. */
export async function readCart(): Promise<CartLine[]> {
  return cartIn((await cookies()).get(cartCookie)?.value);
}

/**
 * Keeps the cart in the visitor's browser, from an action alone (actions.ts), or takes the cookie away with the last bag
 * in it, as the privacy page says. Read by the store's server alone and never by a script, and sent only to the store.
 * `Secure` wherever the visitor came by https, as the proxy in front says; the developer's own machine has none.
 */
export async function keepCart(lines: readonly CartLine[]): Promise<void> {
  const jar = await cookies();
  if (lines.length === 0) {
    jar.delete(cartCookie);
    return;
  }
  jar.set(cartCookie, cartText(lines), {
    path: '/',
    maxAge: cartDays * 24 * 60 * 60,
    httpOnly: true,
    sameSite: 'lax',
    secure: (await headers()).get('x-forwarded-proto') === 'https',
  });
}
