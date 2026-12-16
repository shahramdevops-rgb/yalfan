/**
 * Whether the store's server answers, for the stack's own health check (deploy/compose.yml), with
 * nothing read from the API: the store's server is up while the API is not, answering from its last
 * copy (ADR 0061 point 16). The proxy does not forward it, as it does not the API's (ADR 0062).
 */
export function GET(): Response {
  return new Response('Healthy', { headers: { 'Content-Type': 'text/plain', 'Cache-Control': 'no-store' } });
}
