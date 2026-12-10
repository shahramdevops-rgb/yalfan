import { expect, test, type Page, type Route } from '@playwright/test';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, recordRequests } from './open';
import * as sample from './sample';

// The app's door (ADR 0046, ADR 0047, ADR 0049): it logs in, reads and logs out only at /app, never
// at the panel's /panel, and a 401 it cannot renew past sends him to the login page.

const oneWidth = () => test.skip(test.info().project.name !== 'phone', 'the behaviour is the same at every width');

async function typeCode(page: Page) {
  await page.getByLabel(t('login.mobileLabel')).fill(sample.mobile);
  await page.getByRole('button', { name: t('login.sendCode') }).click();
  await page.getByLabel(t('login.codeLabel')).fill('123456');
  await page.getByRole('button', { name: t('login.submit') }).click();
}

test("logs in at the app's door and lands on his home", async ({ page }) => {
  oneWidth();
  const sent = recordRequests(page);
  const authorized: string[] = [];

  await onPage(
    page,
    '/login',
    { signedIn: false },
    null,
    async () => {
      page.on('request', (request) => {
        if (request.headers().authorization === `Bearer ${sample.session.accessToken}`) {
          authorized.push(new URL(request.url()).pathname);
        }
      });
      await typeCode(page);

      await expect(
        page.getByRole('heading', { name: t('home.greeting', { name: sample.contractor.fullName }) }),
      ).toBeVisible();
      await expect(page.getByText(t('home.owed'))).toBeVisible();
      await expect(page).toHaveURL('/');
      await page.waitForLoadState('networkidle');

      // The login's own requests, then his work and account with the token; nothing at the panel's
      // door, and no Development code route in a production build.
      expect(sent.toSorted()).toEqual(
        [
          'POST /app/auth/refresh',
          'POST /app/auth/otp',
          'POST /app/auth/login',
          'GET /app/account',
          'GET /app/work-orders',
        ].toSorted(),
      );
      expect(authorized.toSorted()).toEqual(['/app/account', '/app/work-orders']);
    },
    async () => {
      await page.route('**/app/auth/login', (route) => {
        expect(route.request().postDataJSON()).toEqual({ mobileNumber: sample.mobile, code: '123456' });
        return route.fulfill({ json: sample.session });
      });
    },
  );
});

test("a wrong code says so, in the app's words", async ({ page }) => {
  oneWidth();
  await onPage(
    page,
    '/login',
    { signedIn: false },
    null,
    async () => {
      await typeCode(page);
      await expect(page.getByText(errorMessage('identity.otp_invalid'))).toBeVisible();
      await expect(page.getByLabel(t('login.codeLabel'))).toHaveAttribute('aria-invalid', 'true');
    },
    async () => {
      await page.route('**/app/auth/login', (route) =>
        route.fulfill({ status: 400, json: { code: 'identity.otp_invalid' } }),
      );
    },
  );
});

test('switched off by the office, he is sent to the login and nothing of his stays on the page', async ({ page }) => {
  oneWidth();
  let renewals = 0;
  await onPage(
    page,
    '/',
    { signedIn: true },
    t('work.workOrder', { number: '۲۸' }),
    async () => {
      // The office switches him off: his token still lives, his session is ended (ADR 0046 point 5).
      await page.unroute('**/app/account');
      await page.route('**/app/account', (route) =>
        route.fulfill({ status: 401, json: { code: 'identity.contractor_inactive' } }),
      );
      // Read again when the app comes back to the front, as on a phone: the browser's own event
      // bubbles from the document to the window, where TanStack Query listens for it.
      await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange', { bubbles: true })));

      await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();
      await expect(page).toHaveURL('/login');
      await expect(page.getByText(sample.contractor.fullName)).toHaveCount(0);
      expect(renewals).toBe(2);
    },
    async () => {
      // The first renewal is the start-up's; the one after the 401 is refused, as his ended session is.
      await page.route('**/app/auth/refresh', (route) => {
        renewals++;
        return renewals === 1
          ? route.fulfill({ json: sample.session })
          : route.fulfill({ status: 401, json: { code: 'identity.refresh_invalid' } });
      });
      await page.route('**/app/account', (route) => route.fulfill({ json: sample.owed }));
    },
  );
});

test("«خروج» ends his session at the app's door and shows the login", async ({ page }) => {
  oneWidth();
  const sent = recordRequests(page);
  await onPage(page, '/', { signedIn: true }, t('work.workOrder', { number: '۲۸' }), async () => {
    await page.getByRole('button', { name: t('header.logout') }).click();

    await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();
    expect(sent).toContain('POST /app/auth/logout');
    expect(sent.filter((each) => each.includes('/panel/'))).toEqual([]);
  });
});

test('the next person on the same phone sees nothing of the one who left', async ({ page }) => {
  oneWidth();
  const balance = formatRial(sample.owed.balance);
  const next = {
    ...sample.session,
    user: { ...sample.contractor, id: sample.contractor.id.replace(/1$/, '2'), fullName: 'علی کریمی' },
  };

  await onPage(
    page,
    '/',
    { signedIn: true },
    balance,
    async () => {
      await page.getByRole('button', { name: t('header.logout') }).click();
      await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();

      // His account is held unanswered: had the first one's been kept in memory, it would show at once.
      let held: Route | undefined;
      await page.route('**/app/account', (route) => {
        held = route;
      });
      await typeCode(page);

      await expect(page.getByRole('heading', { name: t('home.greeting', { name: next.user.fullName }) })).toBeVisible();
      await expect(page.locator('.animate-pulse').first()).toBeVisible();
      await expect(page.getByText(balance)).toHaveCount(0);

      await expect.poll(() => held).toBeDefined();
      await held!.fulfill({ json: sample.even });
      await expect(page.getByText(t('home.even'))).toBeVisible();
    },
    async () => {
      await page.route('**/app/auth/login', (route) => route.fulfill({ json: next }));
    },
  );
});

test('«خروج» with no network signs out at once, and the next start ends his session before anything else', async ({
  page,
}) => {
  oneWidth();
  const sent = recordRequests(page);
  await onPage(page, '/', { signedIn: true }, t('work.workOrder', { number: '۲۸' }), async () => {
    // The phone has no data when he leaves: the request never reaches the API.
    await page.route('**/app/auth/logout', (route) => route.abort('internetdisconnected'));
    await page.getByRole('button', { name: t('header.logout') }).click();
    await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();
    await expect(page.getByText(sample.contractor.fullName)).toHaveCount(0);

    // Later, with data, someone opens the app: his cookie is ended first and never renewed.
    await page.unroute('**/app/auth/logout');
    await page.route('**/app/auth/logout', (route) => route.fulfill({ status: 204 }));
    sent.length = 0;
    await page.reload();
    await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(sent).toEqual(['POST /app/auth/logout']);

    // Once ended, the note is gone: the start after it renews as usual.
    sent.length = 0;
    await page.reload();
    await expect(
      page.getByRole('heading', { name: t('home.greeting', { name: sample.contractor.fullName }) }),
    ).toBeVisible();
    expect(sent[0]).toBe('POST /app/auth/refresh');
  });
});

test('«خروج» on a line that hangs does not keep his balance on the screen', async ({ page }) => {
  oneWidth();
  const balance = formatRial(sample.owed.balance);
  await onPage(page, '/', { signedIn: true }, balance, async () => {
    await page.route('**/app/auth/logout', () => {
      // Never answered, as on a line that hangs.
    });
    await page.getByRole('button', { name: t('header.logout') }).click();

    await expect(page.getByRole('heading', { name: t('login.title') })).toBeVisible();
    await expect(page.getByText(balance)).toHaveCount(0);
  });
});
