import { createAuthFetch } from '@yalfan/shared/api/authFetch';
import { toProblem } from '@yalfan/shared/api/problem';
import { createSessionStore, type RenewResult } from '@yalfan/shared/session/sessionStore';
import createClient from 'openapi-fetch';
import type { SessionResponse } from '../session/session';
import type { paths } from './schema';

// The API is on the app's own origin (ADR 0014, ADR 0049), and the browser sends the refresh
// cookie with same-origin requests by itself.
const baseUrl = window.location.origin;

/** The app's door: its login routes, which answer without a session (ADR 0046). */
export const authPrefix = '/app/auth';

/** For the login routes. */
export const publicApi = createClient<paths>({ baseUrl });

async function renewWithCookie(): Promise<RenewResult<SessionResponse>> {
  const { data, error } = await publicApi.POST('/app/auth/refresh');
  return data ? { ok: true, session: data } : { ok: false, code: toProblem(error).code };
}

/** The one session of this tab. */
export const sessionStore = createSessionStore<SessionResponse>({ renew: renewWithCookie });

/**
 * For everything behind the login: adds the token and, on any 401, renews once and sends again.
 * A 401 that renewing cannot fix (the token expired and the session ended, or the office switched
 * him off: `identity.contractor_inactive`, ADR 0047) signs the store out, and the login shows.
 */
export const api = createClient<paths>({ baseUrl, fetch: createAuthFetch(sessionStore, authPrefix) });
