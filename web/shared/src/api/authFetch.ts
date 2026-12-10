import type { SessionStore } from '../session/sessionStore';

/** The door's routes that answer without a session (ADR 0046); a 401 from them is an answer, not an expired token. */
const anonymousActions = ['otp', 'login', 'refresh', 'logout'];

/**
 * The fetch behind the typed API client. It adds the access token, and when the API answers
 * 401 because the 10-minute token expired, it renews the session once and sends the request
 * again. If renewing fails the store is signed out and the 401 is returned as it was.
 * `authPrefix` is the door's login routes: `/panel/auth` for the panel, `/app/auth` for the app.
 */
export function createAuthFetch(
  session: Pick<SessionStore, 'getAccessToken' | 'renew'>,
  authPrefix: string,
  send: (request: Request) => Promise<Response> = (request) => fetch(request),
) {
  const anonymousRoutes = new Set(anonymousActions.map((action) => `${authPrefix}/${action}`));

  return async function authFetch(request: Request): Promise<Response> {
    // Kept before sending: a request body can be read only once.
    const retry = request.clone();
    const response = await send(withToken(request, session.getAccessToken()));

    if (response.status !== 401 || anonymousRoutes.has(new URL(request.url).pathname)) {
      return response;
    }

    if (!(await session.renew())) {
      return response;
    }

    return send(withToken(retry, session.getAccessToken()));
  };
}

function withToken(request: Request, token: string | null): Request {
  if (token) {
    request.headers.set('Authorization', `Bearer ${token}`);
  }

  return request;
}
