import { describe, expect, it } from 'vitest';
import {
  catchInstallOffer,
  chromeLink,
  dismissedKey,
  dismissedRecently,
  installOffer,
  installWay,
  rememberDismissed,
  type BeforeInstallPromptEvent,
} from './install';

// Real user agents, as each browser sends them (2026).
const agents = {
  androidChrome:
    'Mozilla/5.0 (Linux; Android 14; SM-A546E) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Mobile Safari/537.36',
  samsung:
    'Mozilla/5.0 (Linux; Android 14; SM-A546E) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/29.0 Chrome/136.0.0.0 Mobile Safari/537.36',
  androidWebView:
    'Mozilla/5.0 (Linux; Android 14; SM-A546E; wv) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/158.0.0.0 Mobile Safari/537.36',
  iPhoneSafari:
    'Mozilla/5.0 (iPhone; CPU iPhone OS 18_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Mobile/15E148 Safari/604.1',
  iPhoneChrome:
    'Mozilla/5.0 (iPhone; CPU iPhone OS 18_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/158.0.0.0 Mobile/15E148 Safari/604.1',
  // An iPad says it is a Mac; only its touch screen tells them apart.
  mac: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Safari/605.1.15',
  windows:
    'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36',
};

describe('how a phone installs the app', () => {
  it('reads it from the browser', () => {
    expect(installWay(agents.androidChrome, 5)).toBe('android');
    expect(installWay(agents.androidWebView, 5)).toBe('android');
    expect(installWay(agents.samsung, 5)).toBe('samsung');
    expect(installWay(agents.iPhoneSafari, 5)).toBe('apple');
    expect(installWay(agents.iPhoneChrome, 5)).toBe('apple');
    expect(installWay(agents.mac, 5)).toBe('apple');
  });

  it('offers nothing on a computer', () => {
    expect(installWay(agents.mac, 0)).toBeNull();
    expect(installWay(agents.windows, 0)).toBeNull();
    // A touch screen on Windows is still a computer.
    expect(installWay(agents.windows, 10)).toBeNull();
  });
});

describe('the link that opens the app in Chrome', () => {
  it('carries the host and nothing of the page', () => {
    expect(chromeLink('app.yalfan.ir', 'https:')).toBe(
      'intent://app.yalfan.ir/#Intent;scheme=https;package=com.android.chrome;end',
    );
    expect(chromeLink('127.0.0.1:4173', 'http:')).toBe(
      'intent://127.0.0.1:4173/#Intent;scheme=http;package=com.android.chrome;end',
    );
  });
});

describe('«بعداً»', () => {
  const day = 24 * 60 * 60 * 1000;
  const now = Date.UTC(2026, 11, 11, 8);
  const storageWith = (value: string | null) => ({ getItem: (key: string) => (key === dismissedKey ? value : null) });

  it('hides the card for seven days', () => {
    expect(dismissedRecently(storageWith(String(now)), now)).toBe(true);
    expect(dismissedRecently(storageWith(String(now - 7 * day + 1)), now)).toBe(true);
    expect(dismissedRecently(storageWith(String(now - 7 * day)), now)).toBe(false);
    expect(dismissedRecently(storageWith(String(now - 30 * day)), now)).toBe(false);
  });

  it('hides nothing when never pressed, unreadable, or from a clock put back', () => {
    expect(dismissedRecently(storageWith(null), now)).toBe(false);
    expect(dismissedRecently(storageWith('soon'), now)).toBe(false);
    expect(dismissedRecently(storageWith(String(now + day)), now)).toBe(false);
    const refusing = {
      getItem: () => {
        throw new Error('storage refused');
      },
    };
    expect(dismissedRecently(refusing, now)).toBe(false);
  });

  it('is remembered as a moment and nothing else', () => {
    const kept = new Map<string, string>();
    rememberDismissed({ setItem: (key, value) => kept.set(key, value) }, now);
    expect([...kept]).toEqual([[dismissedKey, String(now)]]);
    expect(() =>
      rememberDismissed(
        {
          setItem: () => {
            throw new Error('storage refused');
          },
        },
        now,
      ),
    ).not.toThrow();
  });
});

describe("the browser's offer", () => {
  it('is used for one question only, and tells the card each change', async () => {
    let asked = 0;
    const offer = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
      prompt: () => {
        asked += 1;
        return Promise.resolve();
      },
      userChoice: Promise.resolve({ outcome: 'accepted' as const }),
    }) as BeforeInstallPromptEvent;
    const target = new EventTarget();
    let told = 0;
    const stop = installOffer.subscribe(() => (told += 1));

    catchInstallOffer(target as unknown as Window);
    target.dispatchEvent(offer);
    // Chrome's own bar at the bottom is stopped: the card asks instead.
    expect(offer.defaultPrevented).toBe(true);
    expect(installOffer.get()).toBe(offer);

    await installOffer.install();
    await installOffer.install();
    expect(asked).toBe(1);
    expect(installOffer.get()).toBeNull();
    expect(told).toBe(2);
    stop();
  });

  it('is dropped once the app is installed', () => {
    const target = new EventTarget();
    catchInstallOffer(target as unknown as Window);
    target.dispatchEvent(
      Object.assign(new Event('beforeinstallprompt', { cancelable: true }), { prompt: () => Promise.resolve() }),
    );
    expect(installOffer.get()).not.toBeNull();
    target.dispatchEvent(new Event('appinstalled'));
    expect(installOffer.get()).toBeNull();
  });
});
