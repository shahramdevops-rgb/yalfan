/**
 * The store's Content-Security-Policy (ADR 0062): the panel's and the app's, written in
 * deploy/proxy/Caddyfile, with one change. Next.js writes inline scripts into every page, its data
 * for the browser among them, so `script-src 'self'` alone would block the store; they are allowed
 * by a nonce made fresh for each page instead, which Next.js reads from this header on the request
 * and writes on each of its scripts. Why not hashes: those scripts carry the page's own data and
 * change from visit to visit, so their hashes cannot be known before. Every page is drawn for each
 * visit already (ADR 0061 point 2), so a nonce costs nothing. `policy.test.ts` holds every other
 * directive to the Caddyfile's, so the two cannot drift apart.
 */
export function contentSecurityPolicy(nonce: string, development: boolean): string {
  // React's development build rebuilds server errors' stacks in the browser with eval; its
  // production build has no eval, and the policy then allows none.
  const scripts = development ? `'self' 'nonce-${nonce}' 'unsafe-eval'` : `'self' 'nonce-${nonce}'`;
  return [
    "default-src 'self'",
    `script-src ${scripts}`,
    "style-src 'self'",
    "img-src 'self' data:",
    "font-src 'self'",
    "connect-src 'self'",
    "object-src 'none'",
    "base-uri 'none'",
    "form-action 'self'",
    "frame-ancestors 'none'",
  ].join('; ');
}

/** A nonce of 128 random bits, unguessable and never the same twice, in base64 as CSP writes it. */
export function newNonce(): string {
  const bytes = new Uint8Array(16);
  crypto.getRandomValues(bytes);
  return Buffer.from(bytes).toString('base64');
}
