/**
 * The API's address as the store's server reaches it: in the stack, the API's own name on the
 * stack's network (11.2b); on the developer's machine, the API run from the host.
 */
export function apiUrl(): string {
  const url = process.env.YALFAN_API_URL;
  if (url) {
    return url;
  }
  if (process.env.NODE_ENV === 'production') {
    // A production store that silently asked localhost would only show its error page.
    throw new Error('YALFAN_API_URL is not set: the store does not know where the API is.');
  }
  return 'http://localhost:5080';
}
