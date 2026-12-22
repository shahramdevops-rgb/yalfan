import { NextResponse, type NextRequest } from 'next/server';
import { apiUrl } from './catalog/api';
import { contentSecurityPolicy, newNonce } from './security/policy';

/**
 * A bag's photo, as the API serves it (ADR 0067 point 18): its id, a width, AVIF or JPEG. Nothing else
 * is forwarded, so no other address of the API can be reached through the store's server.
 */
const photoPath = /^\/photos\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\/\d{1,4}\.(?:avif|jpg)$/;

/**
 * Runs before every page (Next.js's proxy, once its middleware): the page's Content-Security-Policy
 * with a nonce of its own (security/policy.ts, ADR 0062). Set on the request, where Next.js finds
 * the nonce and writes it on each of its scripts, and on the answer, where the browser reads it.
 * The proxy in front (deploy/proxy/Caddyfile) adds the other security headers and leaves this one
 * alone.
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
  const policy = contentSecurityPolicy(newNonce(), process.env.NODE_ENV === 'development');
  const headers = new Headers(request.headers);
  headers.set('Content-Security-Policy', policy);
  const response = NextResponse.next({ request: { headers } });
  response.headers.set('Content-Security-Policy', policy);
  return response;
}

export const config = {
  matcher: [
    {
      // Not the built files, which are no page and are served as they are; the proxy in front gives
      // them the panel's policy (deploy/proxy/Caddyfile). Nor Next.js's own prefetch of a link, which
      // asks only for a page's data, never its HTML. A browser's prefetch (`Purpose: prefetch`) is a
      // whole page and passes here like any visit, so it gets its nonce: one without it would carry
      // the proxy's policy, and a page the browser kept from it would run none of its scripts (found
      // by the review).
      source: '/((?!_next/static|_next/image).*)',
      missing: [{ type: 'header', key: 'next-router-prefetch' }],
    },
  ],
};
