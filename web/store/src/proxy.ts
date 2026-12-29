import { NextResponse, type NextRequest } from 'next/server';
import { apiUrl } from './catalog/api';
import { directionOf, firstLocale, isLocale } from './i18n/locales';
import { messagesFor } from './i18n/messages';
import { createLimit } from './security/limit';
import { contentSecurityPolicy, newNonce } from './security/policy';

/**
 * A bag's photo, as the API serves it (ADR 0067 point 18): its id, a width, AVIF or JPEG. Nothing else
 * is forwarded, so no other address of the API can be reached through the store's server.
 */
const photoPath = /^\/photos\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\/\d{1,4}\.(?:avif|jpg)$/;

/**
 * What one address may ask (ADR 0097): a hundred people behind one address of a mobile operator open a page or two
 * each without meeting it, and a program in a loop costs the server a fraction of one core. Only pages are counted:
 * not the photos, the built files and the store's icons, which are files as they are, nor Next.js's prefetch of a
 * link, a dozen to a page and each a small part of one.
 */
const wait = createLimit({ now: () => Date.now(), atOnce: 240, perSecond: 4, most: 10_000 });

/** The store's icons (src/app), which a browser asks for by itself beside its first page. */
const icons = new Set(['/icon.png', '/apple-icon.png']);

/** From this machine itself: with nothing in front of the store, in development and in the tests, everyone is. */
const itself = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

/**
 * The visitor's own address, as the proxy in front says it: Caddy replaces whatever a visitor wrote there himself, and
 * nothing else on the server reaches the store (deploy/compose.yml). Next.js fills it in when nobody has.
 */
function visitorOf(request: NextRequest): string | null {
  const address = request.headers.get('x-forwarded-for');
  return address === null || itself.has(address) ? null : address;
}

/** In place of the page, in its language: what happened and when to try again. */
function busyAnswer(pathname: string, seconds: number): NextResponse {
  const first = pathname.split('/')[1] ?? '';
  const locale = isLocale(first) ? first : firstLocale;
  const { title, text } = messagesFor(locale).busy;
  const html = `<!doctype html><html lang="${locale}" dir="${directionOf(locale)}"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>${title}</title><h1>${title}</h1><p>${text}</p></html>`;
  return new NextResponse(html, {
    status: 429,
    headers: {
      'Content-Type': 'text/html; charset=utf-8',
      'Cache-Control': 'no-store',
      'Retry-After': String(seconds),
    },
  });
}

/**
 * Runs before every page (Next.js's proxy, once its middleware): the page's Content-Security-Policy
 * with a nonce of its own (security/policy.ts, ADR 0062). Set on the request, where Next.js finds
 * the nonce and writes it on each of its scripts, and on the answer, where the browser reads it.
 * The proxy in front (deploy/proxy/Caddyfile) adds the other security headers and leaves this one
 * alone. One that asks for too many pages at once is told to wait instead (ADR 0097).
 *
 * And the bags' photos, at the store's own address (ADR 0068). In the stack Caddy hands them to the API
 * before the store's server sees them; where nothing stands in front, on the developer's machine and in
 * the screenshots (ADR 0063), they are forwarded here, so the pages ask for them at the same address
 * everywhere.
 */
export function proxy(request: NextRequest): NextResponse {
  const { pathname } = request.nextUrl;
  if (photoPath.test(pathname)) {
    return NextResponse.rewrite(new URL(pathname, apiUrl()));
  }
  const visitor = visitorOf(request);
  const seconds = visitor === null || icons.has(pathname) ? 0 : wait(visitor);
  if (seconds > 0) {
    return busyAnswer(pathname, seconds);
  }
  const policy = contentSecurityPolicy(newNonce(), process.env.NODE_ENV === 'development');
  const headers = new Headers(request.headers);
  headers.set('Content-Security-Policy', policy);
  const response = NextResponse.next({ request: { headers } });
  response.headers.set('Content-Security-Policy', policy);
  return response;
}

// Not the built files, which are no page and are served as they are; the proxy in front gives them the
// panel's policy (deploy/proxy/Caddyfile). Nor Next.js's own prefetch of a link, which asks only for a page's
// data, never its HTML, and says so with both headers, each `1`: with one of them alone, or with another value in
// one, Next.js draws a whole page, which needs its nonce and is counted (ADR 0097), so each is asked for on its own
// and by its value (found by the review: `0` in both passed the limit). A browser's prefetch
// (`Purpose: prefetch`) is a whole page and passes here like any visit, so it gets its nonce: one without it
// would carry the proxy's policy, and a page the browser kept from it would run none of its scripts (found
// by the review). Next.js reads this as it is written, so the address stands in it twice.
export const config = {
  matcher: [
    {
      source: '/((?!_next/static|_next/image).*)',
      missing: [{ type: 'header', key: 'next-router-prefetch', value: '1' }],
    },
    { source: '/((?!_next/static|_next/image).*)', missing: [{ type: 'header', key: 'rsc', value: '1' }] },
  ],
};
