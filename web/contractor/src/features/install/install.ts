/**
 * Offering to install the app on his phone (10.4g, ADR 0053), after the gym app's install card.
 *
 * Chrome on Android announces that the app can be installed once, early, with
 * `beforeinstallprompt`, often before React has drawn anything; so the offer is caught from main.tsx
 * and kept here until he presses «نصب برنامه». Chrome makes the offer only once he has spent 30
 * seconds on the app and touched it once, and needs no service worker for it (ADR 0053 point 2).
 * An iPhone never offers: Safari installs only from its Share menu, which the card explains instead.
 *
 * The rest are plain functions of what the browser says, so the unit tests need no browser.
 */

/** Chromium's own event, not in TypeScript's DOM types. */
export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  readonly userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

let offer: BeforeInstallPromptEvent | null = null;
const listeners = new Set<() => void>();

function setOffer(next: BeforeInstallPromptEvent | null) {
  offer = next;
  listeners.forEach((listener) => listener());
}

/** The browser's offer to install, for `useSyncExternalStore`. */
export const installOffer = {
  get: (): BeforeInstallPromptEvent | null => offer,
  subscribe: (listener: () => void): (() => void) => {
    listeners.add(listener);
    return () => listeners.delete(listener);
  },
  /** Shows the browser's own install question. An offer is good for one question only. */
  install: async (): Promise<void> => {
    const current = offer;
    if (current === null) {
      return;
    }
    setOffer(null);
    await current.prompt();
  },
};

/** Called once from main.tsx, before the app is drawn, so an early offer is not missed. */
export function catchInstallOffer(target: Window = window): void {
  target.addEventListener('beforeinstallprompt', (event) => {
    // The app's own card asks, in its words, instead of the browser's bar at the bottom.
    event.preventDefault();
    setOffer(event as BeforeInstallPromptEvent);
  });
  target.addEventListener('appinstalled', () => setOffer(null));
}

/**
 * How this phone installs the app, from the browser's user agent and its number of touch points;
 * null on a computer, where nobody needs the app (the gym's finding, ADR 0053 point 4).
 * - `apple`: an iPhone or an iPad, an iPad that says it is a Mac included; Safari's Share menu.
 * - `samsung`: Samsung Internet, whose own install Google Play Protect blocks as «Unsafe app»
 *   (seen on the developer's phone with the gym app): sent to Chrome instead.
 * - `android`: any other browser on Android; Chrome's offer, when it makes one.
 */
export type InstallWay = 'apple' | 'samsung' | 'android';

export function installWay(userAgent: string, maxTouchPoints: number): InstallWay | null {
  if (/iPhone|iPad|iPod/.test(userAgent) || (userAgent.includes('Macintosh') && maxTouchPoints > 1)) {
    return 'apple';
  }
  if (/Android/.test(userAgent)) {
    return /SamsungBrowser/.test(userAgent) ? 'samsung' : 'android';
  }
  return null;
}

/** Opened from its icon on the home screen rather than in a browser tab: nothing to offer. */
export function isInstalledApp(): boolean {
  try {
    if (window.matchMedia('(display-mode: standalone)').matches) {
      return true;
    }
  } catch {
    // No media queries: a very old browser, in a tab.
  }
  // Safari's own flag, from before it knew display-mode.
  return (navigator as Navigator & { standalone?: boolean }).standalone === true;
}

/**
 * The app's address as a link that Android opens in Chrome. Only the host, never the page's path:
 * the card is on the login and the home, and nothing a link carries is copied into the intent.
 */
export function chromeLink(host: string, protocol: string): string {
  return `intent://${host}/#Intent;scheme=${protocol.replace(':', '')};package=com.android.chrome;end`;
}

/** When he last pressed «بعداً», on this phone and in this browser; nothing of his. */
export const dismissedKey = 'yalfan-app-install-dismissed-at';

/** How long «بعداً» hides the card (the developer, 1405/09/20): he opens the app once or twice a week. */
export const hiddenForDays = 7;

const hiddenForMs = hiddenForDays * 24 * 60 * 60 * 1000;

/**
 * Whether «بعداً» was pressed less than seven days before `now`. A moment after `now`, left by a
 * phone whose clock was later put back, hides nothing, so the card is never hidden for longer.
 */
export function dismissedRecently(storage: Pick<Storage, 'getItem'>, now: number): boolean {
  try {
    const at = Number(storage.getItem(dismissedKey));
    return Number.isFinite(at) && at > 0 && at <= now && now - at < hiddenForMs;
  } catch {
    // Storage refused (a private window): the card shows, and «بعداً» hides it on that page only.
    return false;
  }
}

export function rememberDismissed(storage: Pick<Storage, 'setItem'>, now: number): void {
  try {
    storage.setItem(dismissedKey, String(now));
  } catch {
    // As above.
  }
}

/** The browser's storage, or none when even reaching it is refused (some private windows throw). */
export function browserStorage(): Pick<Storage, 'getItem' | 'setItem'> {
  try {
    return window.localStorage;
  } catch {
    return { getItem: () => null, setItem: () => undefined };
  }
}
