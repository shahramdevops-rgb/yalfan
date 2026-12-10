import { NETWORK_UNREACHABLE, toProblem } from '@yalfan/shared/api/problem';
import type { ApiResult } from '@yalfan/shared/auth/LoginForm';
import { publicApi, sessionStore } from '../../shared/api/client';

// The app's door (ADR 0046): only an active contractor's mobile gets a code here, and only his
// account a session; the answers are the same for every other number.

/** Asks for a login code. The answer is the same for every number (ADR 0012). */
export async function requestLoginCode(mobileNumber: string): Promise<ApiResult<{ resendAfterSeconds: number }>> {
  return call(async () => {
    const { data, error } = await publicApi.POST('/app/auth/otp', { body: { mobileNumber } });
    return data
      ? { ok: true, value: { resendAfterSeconds: data.resendAfterSeconds } }
      : { ok: false, problem: toProblem(error) };
  });
}

/**
 * Development only: the app's login code the API kept instead of sending an SMS, shown on the login
 * page until the SMS provider is connected (ADR 0012, ADR 0049). The route exists only in a
 * Development API and is not in the contract, so this is a plain fetch; in a production build
 * `import.meta.env.DEV` is false and the call is dropped from the bundle.
 */
export async function developmentLoginCode(mobileNumber: string): Promise<string | undefined> {
  if (!import.meta.env.DEV) {
    return undefined;
  }

  try {
    const response = await fetch('/app/auth/dev/otp', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ mobileNumber }),
    });
    const body = response.ok ? ((await response.json()) as { code?: unknown }) : undefined;
    return typeof body?.code === 'string' ? body.code : undefined;
  } catch {
    return undefined;
  }
}

/** Logs in with the code; on success the session store holds the new session. */
export async function login(mobileNumber: string, code: string): Promise<ApiResult<void>> {
  return call(async () => {
    const { data, error } = await publicApi.POST('/app/auth/login', { body: { mobileNumber, code } });
    if (!data) {
      return { ok: false, problem: toProblem(error) };
    }

    // The new session's cookie took the place of any older one, so nothing is left to end.
    setLogoutPending(false);
    sessionStore.signIn(data);
    return { ok: true, value: undefined };
  });
}

/**
 * «خروج» (ADR 0049 point 9): the tab is signed out at once, whatever the network does, so his
 * balance never stays on the screen of a phone being handed on. Only the API can end the session
 * behind the HttpOnly cookie, so until it answers, a note on the phone says a logout is pending,
 * and the next start ends the session before anything else instead of renewing it: the next
 * person on the phone is never signed in as him.
 */
export function logout(): void {
  setLogoutPending(true);
  sessionStore.signOut();
  void endSession();
}

/**
 * At start-up: a «خروج» that never reached the API is finished first, and he stays signed out;
 * otherwise the refresh cookie brings a new session, or the login page.
 */
export async function startSession(): Promise<void> {
  if (logoutPending()) {
    await endSession();
    sessionStore.signOut();
    return;
  }

  await sessionStore.renew();
}

/** Asks the API to end the session behind the cookie; its 204 means it is ended, or there was none. */
async function endSession(): Promise<void> {
  try {
    const { response } = await publicApi.POST('/app/auth/logout');
    if (response.ok) {
      setLogoutPending(false);
    }
  } catch {
    // No network: the note stays, and the next start tries again.
  }
}

/** The note of a pending «خروج»: not a secret, only that the cookie on this phone must be ended. */
const logoutPendingKey = 'yalfan_app_logout_pending';

function logoutPending(): boolean {
  try {
    return localStorage.getItem(logoutPendingKey) !== null;
  } catch {
    return false;
  }
}

function setLogoutPending(pending: boolean) {
  try {
    if (pending) {
      localStorage.setItem(logoutPendingKey, '1');
    } else {
      localStorage.removeItem(logoutPendingKey);
    }
  } catch {
    // A browser that keeps nothing (a private window): the logout is as good as its one request.
  }
}

async function call<T>(send: () => Promise<ApiResult<T>>): Promise<ApiResult<T>> {
  try {
    return await send();
  } catch {
    // fetch itself failed: no network, or the API is down.
    return { ok: false, problem: { code: NETWORK_UNREACHABLE } };
  }
}
