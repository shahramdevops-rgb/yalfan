import { expect, test, type BrowserContext, type Page, type TestInfo } from '@playwright/test';
import { cartCookie } from '../src/cart/cart';
import { cartWords } from '../src/i18n/cart';
import { checkoutWords as words } from '../src/i18n/checkout';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { codes, numbers } from './customers';
import { onPage, phoneOnly, waitUntilDrawn } from './open';
import { ports, storeApiDown } from './ports';

// «تکمیل خرید» (task 12.1, ADR 0099): a buyer logs in with his number and the code sent to it, with no script too; what each step
// says when it does not go on; how many codes one visitor has sent; and that the login is one cookie no script reads.

const fa = messagesFor('fa');
const customerCookie = 'customer';
const path = links.checkout('fa');
const opened = { status: 200, heading: words.title };

const main = (page: Page) => page.getByRole('main');
const button = (page: Page, name: string) => main(page).getByRole('button', { name, exact: true });
const mobile = (page: Page) => main(page).getByLabel(words.mobile);
const code = (page: Page) => main(page).getByLabel(words.code);
const alert = (page: Page) => main(page).getByRole('alert');

const keep = (context: BrowserContext, name: string, value: string) =>
  context.addCookies([{ name, value, url: `http://127.0.0.1:${ports.store}` }]);
/** Three bags in the cart, of two models still sold. */
const withBags = (context: BrowserContext) => keep(context, cartCookie, '108-1_1.106-1_2');

/** The bags in the box drawn, those under a phone's screen too. */
const drawPhotos = (page: Page) =>
  page.evaluate(() =>
    Promise.all(
      Array.from(document.images, (image) => {
        image.loading = 'eager';
        return image.decode();
      }),
    ),
  );

/** A visitor of an address of his own, another each time the test is repeated: the store remembers what one has asked. */
const anAddress =
  (first: number) =>
  // eslint-disable-next-line no-empty-pattern -- Playwright reads what it asks for from the first parameter
  async ({}, use: (headers: Record<string, string>) => Promise<void>, { repeatEachIndex }: TestInfo) =>
    use({ 'X-Forwarded-For': `198.51.100.${first + repeatEachIndex}` });

/** Presses a button of the login and waits for its answer: one pressed again before that does nothing, on purpose. */
async function press(page: Page, name: string) {
  const answered = page.waitForResponse((response) => response.request().method() === 'POST');
  await button(page, name).click();
  await answered;
  await expect(main(page).locator('button[aria-disabled]')).toHaveCount(0);
}

async function askCode(page: Page, number: string) {
  await mobile(page).fill(number);
  await press(page, words.send);
}

test('a number, the code sent to it, and he is logged in; and out again', async ({ page, context }) => {
  await withBags(context);
  // The time left until another code stands still for the pictures.
  await page.clock.setFixedTime(new Date());
  await onPage(page, path, opened, async () => {
    // What is bought is in sight beside it: how many, what they cost, and the way back to them.
    await expect(main(page).getByRole('status')).toHaveText(`${cartWords.total}۶۸٬۰۰۰٬۰۰۰ ریال`);
    await expect(main(page).getByRole('link', { name: cartWords.see })).toHaveAttribute('href', links.cart('fa'));
    await expect(main(page).getByText('۳ کیف')).toBeVisible();
    // Not focused by itself: a phone's keyboard would rise over the page as it opens.
    await expect(mobile(page)).not.toBeFocused();
    await expect(mobile(page)).toHaveAttribute('autocomplete', 'tel');
    await drawPhotos(page);
    await expect(page).toHaveScreenshot('checkout-number-fa.png', { fullPage: true });

    // As a Persian keyboard types it, and sent with the keyboard's own key.
    await mobile(page).fill('۰۹۱۲۱۲۳۴۵۶۷');
    await mobile(page).press('Enter');
    await expect(code(page)).toBeFocused();
    await expect(code(page)).toHaveAttribute('autocomplete', 'one-time-code');
    await expect(main(page).getByText('کد به ۰۹۱۲ ۱۲۳ ۴۵۶۷ پیامک شد.')).toBeVisible();
    await expect(main(page).getByText('فرستادن دوباره تا ۲:۰۰ دیگر')).toBeVisible();
    await expect(page).toHaveScreenshot('checkout-code-fa.png', { fullPage: true });

    await code(page).fill(codes.right);
    await code(page).press('Enter');
    await expect(main(page).getByText('با شمارهٔ ۰۹۱۲ ۱۲۳ ۴۵۶۷ وارد شده‌اید.')).toBeVisible();
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    // Until an order is left here, how the bags are bought.
    await expect(main(page).getByRole('link', { name: fa.shell.contact })).toHaveAttribute('href', links.contact('fa'));
    await expect(page).toHaveScreenshot('checkout-logged-in-fa.png', { fullPage: true });

    const cookie = (await context.cookies()).find(({ name }) => name === customerCookie)!;
    expect(cookie).toMatchObject({ httpOnly: true, sameSite: 'Lax', path: '/' });
    // Thirty days, as the privacy page says.
    expect(Math.round((cookie.expires - Date.now() / 1000) / (24 * 60 * 60))).toBe(30);
    // The cart's here was put in by the test, open to scripts as the store's own never is (cart.spec.ts).
    expect(await page.evaluate(() => document.cookie)).not.toContain(customerCookie);
    expect(await page.evaluate(() => localStorage.length + sessionStorage.length)).toBe(0);

    // Still logged in on another visit, until he logs out.
    await page.reload();
    await button(page, words.logOut).click();
    await expect(mobile(page)).toBeVisible();
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    expect((await context.cookies()).map(({ name }) => name)).toEqual([cartCookie]);

    // Nor does the cookie he had open anything, put back by hand.
    await keep(context, customerCookie, cookie.value);
    await page.reload();
    await expect(mobile(page)).toBeVisible();
  });
});

test('each step says what is wrong with what was typed, in its place', async ({ page, context }) => {
  await withBags(context);
  await page.clock.setFixedTime(new Date());
  await onPage(page, path, opened, async () => {
    for (const typed of ['', '0912', '02188776655']) {
      await askCode(page, typed);
      await expect(alert(page)).toHaveText(words.errors.mobile);
      await expect(mobile(page)).toBeFocused();
      await expect(mobile(page)).toHaveValue(typed);
    }

    await askCode(page, numbers.usual);
    await expect(code(page)).toBeFocused();
    await expect(alert(page)).toHaveCount(0);
    for (const [typed, said] of [
      ['12', words.errors.code],
      [codes.wrong, words.errors.wrong],
      [codes.late, words.errors.expired],
    ] as const) {
      await code(page).fill(typed);
      await press(page, words.check);
      await expect(alert(page)).toHaveText(said);
      await expect(code(page)).toBeFocused();
      await expect(code(page)).toHaveAccessibleDescription(new RegExp(`^${said}`));
    }
    await drawPhotos(page);
    // Playwright's click may scroll the page to reach a button that is rising under its pointer; a mouse's never did.
    await page.mouse.move(0, 0);
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect(page).toHaveScreenshot('checkout-expired-fa.png', { fullPage: true });

    // A number typed wrong is typed again from where it was.
    await button(page, words.change).click();
    await expect(mobile(page)).toBeFocused();
    await expect(mobile(page)).toHaveValue(numbers.usual);
    await askCode(page, numbers.exhausted);
    await expect(alert(page)).toHaveText(words.errors.noMore);
    expect((await context.cookies()).map(({ name }) => name)).toEqual([cartCookie]);
  });
});

test('another code can be asked for when its time comes, and not before', async ({ page, context }) => {
  phoneOnly();
  await withBags(context);
  await onPage(page, path, opened, async () => {
    await askCode(page, numbers.quick);
    await expect(button(page, words.again)).toHaveCount(0);
    await expect(button(page, words.again)).toBeVisible();
    const sent = page.waitForResponse((response) => response.request().method() === 'POST');
    await button(page, words.again).click();
    expect((await sent).status()).toBe(200);
    await expect(main(page).getByText('فرستادن دوباره تا ۰:۰۱ دیگر')).toBeVisible();
    await expect(code(page)).toBeFocused();
  });
});

test.describe('from one address', () => {
  test.use({ extraHTTPHeaders: anAddress(21) });

  test('ten codes are sent one after the other, and no eleventh, whatever the numbers; one mistyped costs nothing', async ({
    page,
    context,
  }) => {
    phoneOnly();
    await withBags(context);
    await onPage(page, path, opened, async () => {
      for (let sent = 1; sent <= 10; sent++) {
        await askCode(page, '0912');
        await expect(alert(page)).toHaveText(words.errors.mobile);
        await askCode(page, `091200000${String(sent).padStart(2, '0')}`);
        await expect(code(page), String(sent)).toBeVisible();
        await button(page, words.change).click();
      }
      await askCode(page, '09120000011');
      await expect(alert(page)).toHaveText(words.errors.noMore);
      await expect(code(page)).toHaveCount(0);
    });
  });
});

test.describe('from another address', () => {
  test.use({ extraHTTPHeaders: anAddress(121) });

  test('a code is tried twenty times, and then two times a minute', async ({ page, context }) => {
    phoneOnly();
    await withBags(context);
    await onPage(page, path, opened, async () => {
      await askCode(page, numbers.usual);
      for (let tried = 1; tried <= 20; tried++) {
        await code(page).fill(tried % 2 ? codes.wrong : codes.late);
        await press(page, words.check);
        await expect(alert(page)).toHaveText(tried % 2 ? words.errors.wrong : words.errors.expired);
      }
      // The right one too, now.
      await code(page).fill(codes.right);
      await press(page, words.check);
      await expect(alert(page)).toHaveText(words.errors.tooMany);
    });
  });
});

test('with nothing to buy it goes back to the cart; whoever is logged in can still log out', async ({
  page,
  context,
}) => {
  phoneOnly();
  // Nothing, or nothing that can be bought: one sold out.
  for (const cart of [null, '108-3_1']) {
    if (cart) {
      await keep(context, cartCookie, cart);
    }
    await onPage(page, path, { status: 200, heading: cartWords.title }, async () => {
      await expect(page).toHaveURL(links.cart('fa'));
    });
  }
  await withBags(context);
  await onPage(page, path, opened, async () => {
    await askCode(page, numbers.usual);
    await code(page).fill(codes.right);
    await button(page, words.check).click();
    await expect(button(page, words.logOut)).toBeVisible();
    await context.clearCookies({ name: cartCookie });
    await page.reload();
    await expect(main(page).getByRole('link', { name: fa.home.seeAllBags })).toBeVisible();
    await button(page, words.logOut).click();
    // Logged out with nothing to buy, he is in the cart.
    await waitUntilDrawn(page, cartWords.title);
    expect(await context.cookies()).toEqual([]);
  });
});

test('nothing leads to it until the payment is there, and search engines are kept from it', async ({
  page,
  context,
}) => {
  phoneOnly();
  await withBags(context);
  for (const [address, heading] of [
    [links.cart('fa'), cartWords.title],
    [links.bag('fa', 108, 1), 'گنجنامه جیر سبز'],
  ] as const) {
    await onPage(page, address, { status: 200, heading }, async () => {
      await expect(page.locator('a[href*="checkout"]')).toHaveCount(0);
    });
  }
  await page.goto(path);
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
  await expect(page.locator('link[rel=canonical], link[rel=alternate][hreflang]')).toHaveCount(0);
});

test('Arabic and English sell nothing: its address leads to how a bag is ordered in them', async ({
  page,
  context,
}) => {
  phoneOnly();
  await withBags(context);
  for (const locale of ['ar', 'en'] as const) {
    await onPage(
      page,
      links.checkout(locale),
      { status: 200, heading: messagesFor(locale).contact.title },
      async () => {
        await expect(page).toHaveURL(links.contact(locale));
      },
    );
  }
});

test('a line that breaks is said beside the button, and what was typed stays', async ({ page, context }) => {
  phoneOnly();
  await withBags(context);
  await onPage(page, path, opened, async () => {
    await context.setOffline(true);
    await mobile(page).fill(numbers.usual);
    await button(page, words.send).click();
    await expect(alert(page)).toHaveText(words.errors.failed);
    await expect(mobile(page)).toHaveValue(numbers.usual);
    await context.setOffline(false);
    await button(page, words.send).click();
    await expect(code(page)).toBeVisible();
  });
});

test('a call made by hand, which is no form, sends no code and breaks nothing', async ({ page, context, request }) => {
  phoneOnly();
  await withBags(context);
  await onPage(page, path, opened, async () => {
    const sent = page.waitForRequest((each) => each.method() === 'POST');
    await askCode(page, numbers.usual);
    const action = (await sent).headers()['next-action']!;
    for (const data of ['[]', '["x"]', '[null,null]', '[null,{"get":1}]']) {
      const answer = await request.post(path, {
        headers: { 'next-action': action, accept: 'text/x-component', 'content-type': 'text/plain;charset=UTF-8' },
        data,
      });
      expect(answer.status(), data).toBe(200);
      expect(await answer.text(), data).toContain('"error":"mobile"');
      expect(answer.headers()['set-cookie'], data).toBeUndefined();
    }
  });
});

test('what someone wrote in the cookie himself logs nobody in, and is not asked of the API', async ({ request }) => {
  phoneOnly();
  // At the store whose API is down: a secret of the right shape would be asked about, and the page would fail.
  const visit = (value: string) =>
    request.get(`${storeApiDown}${path}`, { headers: { Cookie: `${customerCookie}=${value}` }, maxRedirects: 0 });
  expect((await visit('x'.repeat(43))).status()).toBe(500);
  const said = await request.get(path, {
    headers: { Cookie: `${cartCookie}=108-1_1; ${customerCookie}=../../store` },
  });
  expect(said.status()).toBe(200);
  expect(await said.text()).toContain(words.mobile);
});

test.describe('with no script', () => {
  test.use({ javaScriptEnabled: false });

  test('a number, a wrong code, the right one, and out', async ({ page, context }) => {
    phoneOnly();
    await withBags(context);
    await page.goto(path);
    await askCode(page, '0912');
    await expect(alert(page)).toHaveText(words.errors.mobile);
    await askCode(page, numbers.usual);
    await code(page).fill(codes.wrong);
    await code(page).press('Enter');
    await expect(alert(page)).toHaveText(words.errors.wrong);
    // Another code is asked for by its button, always there: what is too soon the server says.
    await button(page, words.again).click();
    await expect(alert(page)).toHaveCount(0);
    await button(page, words.change).click();
    await expect(mobile(page)).toHaveValue(numbers.usual);
    await button(page, words.send).click();
    await code(page).fill(codes.right);
    await button(page, words.check).click();
    await expect(main(page).getByText('با شمارهٔ ۰۹۱۲ ۱۲۳ ۴۵۶۷ وارد شده‌اید.')).toBeVisible();
    await button(page, words.logOut).click();
    await expect(mobile(page)).toBeVisible();
    expect((await context.cookies()).map(({ name }) => name)).toEqual([cartCookie]);
  });
});
