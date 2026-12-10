/**
 * What a login or a renewal answers, at either door (ADR 0046): the access token and the user. Each
 * app gives its own type from its API document (the panel's `SessionResponse`).
 */
export interface Session<User> {
  accessToken: string;
  user: User;
}

export type SessionState<User> = { status: 'loading' } | { status: 'signedIn'; user: User } | { status: 'signedOut' };

/** What one call to the door's /auth/refresh gave: a new session, or the error code. */
export type RenewResult<S> = { ok: true; session: S } | { ok: false; code: string | undefined };

export const REFRESH_SUPERSEDED = 'identity.refresh_superseded';

export interface SessionStoreOptions<S> {
  /** Asks the API for a new session with the refresh cookie. */
  renew: () => Promise<RenewResult<S>>;
  /** Waits before the one retry after "superseded"; tests replace it. */
  wait?: (milliseconds: number) => Promise<void>;
}

/** Long enough for the other tab's response, with the new cookie, to arrive. */
const SUPERSEDED_RETRY_DELAY_MS = 1000;

const sleep = (milliseconds: number) => new Promise<void>((resolve) => setTimeout(resolve, milliseconds));

/**
 * The signed-in user and the access token. The token lives only in this closure, never in
 * localStorage, so an injected script cannot read it from storage (ADR 0012). After a reload
 * it is gone, and renew() gets a new one with the HttpOnly refresh cookie.
 */
export function createSessionStore<S extends Session<unknown>>({
  renew: callRenew,
  wait = sleep,
}: SessionStoreOptions<S>) {
  type State = SessionState<S['user']>;
  let state: State = { status: 'loading' };
  let accessToken: string | null = null;
  let renewing: Promise<boolean> | null = null;
  const listeners = new Set<() => void>();

  function setState(next: State) {
    state = next;
    listeners.forEach((listener) => listener());
  }

  function signIn(session: S) {
    accessToken = session.accessToken;
    setState({ status: 'signedIn', user: session.user });
  }

  function signOut() {
    accessToken = null;
    setState({ status: 'signedOut' });
  }

  async function renewOnce(): Promise<boolean> {
    let result: RenewResult<S>;
    try {
      result = await callRenew();
      if (!result.ok && result.code === REFRESH_SUPERSEDED) {
        // Another tab renewed with the same cookie a moment ago. Its response carries the new
        // cookie, so one more try after a short wait succeeds (ADR 0012).
        await wait(SUPERSEDED_RETRY_DELAY_MS);
        result = await callRenew();
      }
    } catch {
      // The API could not be reached. The cookie may still be good, so a session that exists
      // is kept; only the first check at start-up has to end somewhere, and it ends signed out.
      if (state.status === 'loading') {
        signOut();
      }
      return false;
    }

    if (result.ok) {
      signIn(result.session);
      return true;
    }

    signOut();
    return false;
  }

  return {
    getState: () => state,
    getAccessToken: () => accessToken,
    // Arrow functions, like every member here: React and the API client call them detached
    // from the store (useSyncExternalStore(store.subscribe, ...)).
    subscribe: (listener: () => void) => {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
    signIn,
    signOut,
    /**
     * One renewal at a time: callers that arrive while one is running share it, so a refresh
     * token that was just rotated is never sent a second time.
     */
    renew: (): Promise<boolean> => {
      renewing ??= renewOnce().finally(() => {
        renewing = null;
      });
      return renewing;
    },
  };
}

export type SessionStore<S extends Session<unknown> = Session<unknown>> = ReturnType<typeof createSessionStore<S>>;
