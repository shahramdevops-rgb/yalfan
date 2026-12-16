import { NextResponse, type NextRequest } from 'next/server';
import { contentSecurityPolicy, newNonce } from './security/policy';

/**
 * Runs before every page (Next.js's proxy, once its middleware): the page's Content-Security-Policy
 * with a nonce of its own (security/policy.ts, ADR 0062). Set on the request, where Next.js finds
 * the nonce and writes it on each of its scripts, and on the answer, where the browser reads it.
 * The proxy in front (deploy/proxy/Caddyfile) adds the other security headers and leaves this one
 * alone.
 */
export function proxy(request: NextRequest): NextResponse {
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
