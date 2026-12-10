import { expect, test, type Page } from '@playwright/test';
import { dismissedKey, hiddenForDays } from '../src/features/install/install';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// The offer to install the app (10.4g, ADR 0053): Chrome's offer on Android, the Share menu's steps
// on an iPhone, Chrome instead of Samsung Internet; never on a computer or in the installed app;
// «بعداً» puts it off for seven days. Chrome's offer is made here by the test, as Chrome makes it:
// one `beforeinstallprompt`, as soon as the page is read, before the card is drawn.

const agents = {
  android:
    'Mozilla/5.0 (Linux; Android 14; SM-A546E) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Mobile Safari/537.36',
  samsung:
    'Mozilla/5.0 (Linux; Android 14; SM-A546E) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/29.0 Chrome/136.0.0.0 Mobile Safari/537.36',
  iPhone:
    'Mozilla/5.0 (iPhone; CPU iPhone OS 18_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Mobile/15E148 Safari/604.1',
};

/** Shown on his home only once it has loaded. */
const homeLoaded = t('work.workOrder', { number: '۲۸' });
const day = 24 * 60 * 60 * 1000;

const phoneOnly = () => test.skip(test.info().project.name !== 'phone', 'the card is for a phone');

/** The card, found by its heading. */
const card = (page: Page) => page.getByRole('region', { name: t('install.title') });

/**
 * Chrome's offer, made as Chrome makes it: once, as soon as the page is read, before the app has
 * its session and draws the card, so it must have been caught and kept (ADR 0053 point 1). What
 * the app did with it is kept on the window: how many times it asked, whether it stopped Chrome's
 * own bar at the bottom, and whether the card was already there when the offer came.
 */
async function chromeOffers(page: Page) {
  await page.addInitScript((title) => {
    const seen = window as unknown as { asked: number; barStopped: boolean; cardThere: boolean | null };
    seen.asked = 0;
    seen.barStopped = false;
    seen.cardThere = null;
    document.addEventListener('DOMContentLoaded', () => {
      seen.cardThere = document.body.innerText.includes(title);
      const offer = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
        prompt: () => {
          seen.asked += 1;
          return Promise.resolve();
        },
        userChoice: Promise.resolve({ outcome: 'accepted' }),
      });
      window.dispatchEvent(offer);
      seen.barStopped = offer.defaultPrevented;
    });
  }, t('install.title'));
}

/** Opened from its icon on the home screen, as Chrome and Safari tell it. */
async function asInstalledApp(page: Page) {
  await page.addInitScript(() => {
    const matchMedia = window.matchMedia.bind(window);
    window.matchMedia = (query: string) =>
      query.includes('display-mode: standalone')
        ? ({ matches: true, media: query } as MediaQueryList)
        : matchMedia(query);
    Object.defineProperty(navigator, 'standalone', { value: true });
  });
}

test.describe('Chrome on Android', () => {
  test.use({ userAgent: agents.android });

  test('install-android: Chrome’s offer becomes «نصب برنامه» at the top of his home', async ({ page }) => {
    phoneOnly();
    await onPage(
      page,
      '/',
      { signedIn: true },
      homeLoaded,
      async () => {
        await expect(card(page)).toBeVisible();
        await expect(page).toHaveScreenshot('install-android.png', { fullPage: true });

        // The offer came before the card was there, and the card still shows it: it was kept.
        expect(await page.evaluate(() => (window as unknown as { cardThere: boolean | null }).cardThere)).toBe(false);
        expect(await page.evaluate(() => (window as unknown as { barStopped: boolean }).barStopped)).toBe(true);
        await card(page)
          .getByRole('button', { name: t('install.install') })
          .click();
        expect(await page.evaluate(() => (window as unknown as { asked: number }).asked)).toBe(1);
        // An offer is good for one question: the card goes, whatever he answered Chrome.
        await expect(card(page)).toHaveCount(0);
      },
      () => chromeOffers(page),
    );
  });

  test('under the login form too, while he logs in', async ({ page }) => {
    phoneOnly();
    await onPage(
      page,
      '/login',
      { signedIn: false },
      null,
      async () => {
        await expect(card(page).getByRole('button', { name: t('install.install') })).toBeVisible();
      },
      () => chromeOffers(page),
    );
  });

  test('no card while Chrome makes no offer', async ({ page }) => {
    phoneOnly();
    await onPage(page, '/', { signedIn: true }, homeLoaded, async () => {
      await expect(card(page)).toHaveCount(0);
    });
  });

  test('none in the installed app', async ({ page }) => {
    phoneOnly();
    await onPage(
      page,
      '/',
      { signedIn: true },
      homeLoaded,
      async () => {
        await expect(card(page)).toHaveCount(0);
      },
      async () => {
        await chromeOffers(page);
        await asInstalledApp(page);
      },
    );
  });

  test(`«بعداً» puts it off for ${hiddenForDays} days, on this phone`, async ({ page }) => {
    phoneOnly();
    await onPage(
      page,
      '/',
      { signedIn: true },
      homeLoaded,
      async () => {
        await card(page)
          .getByRole('button', { name: t('install.later') })
          .click();
        await expect(card(page)).toHaveCount(0);
        // Only the moment is kept, nothing of his.
        expect(await page.evaluate((key) => localStorage.getItem(key), dismissedKey)).toBe(
          String(sample.now.getTime()),
        );

        // Chrome offers again on the next opening; the card stays away for the days.
        await page.clock.setFixedTime(sample.now.getTime() + hiddenForDays * day - 60_000);
        await page.reload();
        await expect(page.getByText(homeLoaded).first()).toBeVisible();
        await expect(card(page)).toHaveCount(0);

        await page.clock.setFixedTime(sample.now.getTime() + hiddenForDays * day);
        await page.reload();
        await expect(card(page)).toBeVisible();
      },
      () => chromeOffers(page),
    );
  });
});

test.describe('an iPhone', () => {
  test.use({ userAgent: agents.iPhone });

  test('install-iphone: the Share menu’s steps, under the login form', async ({ page }) => {
    phoneOnly();
    await onPage(page, '/login', { signedIn: false }, null, async () => {
      await expect(card(page).getByRole('listitem')).toHaveText([
        t('install.appleShare'),
        t('install.appleAdd'),
        t('install.appleOpen'),
      ]);
      // An iPhone makes no offer: nothing to press but «بعداً».
      await expect(card(page).getByRole('button')).toHaveText([t('install.later')]);
      await expect(page).toHaveScreenshot('install-iphone.png', { fullPage: true });
    });
  });

  test('none in the installed app', async ({ page }) => {
    phoneOnly();
    await onPage(
      page,
      '/login',
      { signedIn: false },
      null,
      async () => {
        await expect(card(page)).toHaveCount(0);
      },
      () => asInstalledApp(page),
    );
  });
});

test.describe('Samsung Internet', () => {
  test.use({ userAgent: agents.samsung });

  test('install-samsung: sent to Chrome, whose install Play Protect trusts', async ({ page }) => {
    phoneOnly();
    await onPage(page, '/', { signedIn: true }, homeLoaded, async () => {
      // Only the app's host goes into the link, never the page's path.
      await expect(card(page).getByRole('link', { name: t('install.openInChrome') })).toHaveAttribute(
        'href',
        'intent://127.0.0.1:4173/#Intent;scheme=http;package=com.android.chrome;end',
      );
      await expect(page).toHaveScreenshot('install-samsung.png', { fullPage: true });
    });
  });
});

test('none on a computer, even when Chrome offers', async ({ page }) => {
  test.skip(test.info().project.name !== 'desktop', 'a computer');
  await onPage(
    page,
    '/',
    { signedIn: true },
    homeLoaded,
    async () => {
      await expect(card(page)).toHaveCount(0);
      // The offer was caught, so Chrome's own bar stays away too.
      expect(await page.evaluate(() => (window as unknown as { barStopped: boolean }).barStopped)).toBe(true);
    },
    () => chromeOffers(page),
  );
});
