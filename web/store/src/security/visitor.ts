/** From this machine itself: with nothing in front of the store, in development and in the tests, everyone is. */
const itself = new Set(['127.0.0.1', '::1', '::ffff:127.0.0.1']);

/**
 * The visitor's own address, as the proxy in front says it: Caddy replaces whatever a visitor wrote there himself, and
 * nothing else on the server reaches the store (deploy/compose.yml). Next.js fills it in when nobody has. Nothing for
 * this machine's own, which no limit counts.
 */
export function visitorOf(headers: Pick<Headers, 'get'>): string | null {
  const address = headers.get('x-forwarded-for');
  return address === null || itself.has(address) ? null : address;
}
