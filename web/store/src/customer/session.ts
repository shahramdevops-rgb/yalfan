import { cookies, headers } from 'next/headers';
import { customerOf } from './api';

/** The cookie's name. */
export const customerCookie = 'customer';

/** A session's secret as the API makes it; anything else in the cookie was written by someone and is asked of nobody. */
const secretPattern = /^[\w-]{43}$/;

/** The session's secret in the visitor's cookie, or nothing. */
export async function readSession(): Promise<string | null> {
  const secret = (await cookies()).get(customerCookie)?.value ?? '';
  return secretPattern.test(secret) ? secret : null;
}

/** Who is logged in on this browser, asked of the API on every page that needs it, so a session ended is over at once. */
export async function readCustomer(): Promise<{ mobileNumber: string } | null> {
  const secret = await readSession();
  return secret === null ? null : customerOf(secret);
}

/**
 * Keeps the login in the visitor's browser until the session itself is over (ADR 0099): read by the store's server alone and
 * never by a script, and sent only to the store. `Lax` and not `Strict`, under which a buyer coming back from the bank's page
 * would have come back logged out. `Secure` as the cart's is (src/cart/cookie.ts).
 */
export async function keepSession({ token, expiresAt }: { token: string; expiresAt: string }): Promise<void> {
  (await cookies()).set(customerCookie, token, {
    path: '/',
    expires: new Date(expiresAt),
    httpOnly: true,
    sameSite: 'lax',
    secure: (await headers()).get('x-forwarded-proto') === 'https',
  });
}

export async function dropSession(): Promise<void> {
  (await cookies()).delete(customerCookie);
}
