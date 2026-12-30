import { expect, test, type BrowserContext, type Page } from '@playwright/test';
import { cartCookie } from '../src/cart/cart';
import { cartWords } from '../src/i18n/cart';
import { checkoutWords } from '../src/i18n/checkout';
import { messagesFor } from '../src/i18n/messages';
import { orderWords as words } from '../src/i18n/order';
import { links } from '../src/shell/links';
import { codes, numbers } from './customers';
import { onPage, phoneOnly, waitUntilDrawn } from './open';
import { manyOrders, type Change } from './orders';
import { changeUrl, ports } from './ports';

// Leaving an order and its own page (task 12.2, ADR 0100): what the form asks and what a tick of it opens, with no script too; that
// the total follows the way it is sent; what a refusal says, and that the page then shows today's total; and that an order is
// read by the customer it is of alone.

const fa = messagesFor('fa');
const path = links.checkout('fa');
const opened = { status: 200, heading: checkoutWords.title };

const main = (page: Page) => page.getByRole('main');
const field = (page: Page, label: string) => main(page).getByRole('textbox', { name: label });
const tick = (page: Page, name: string) => main(page).getByRole('checkbox', { name });
const way = (page: Page, name: string) => main(page).getByRole('radio', { name });
const place = (page: Page) => main(page).getByRole('button', { name: words.place });
const alert = (page: Page) => main(page).getByRole('alert');
const total = (page: Page) => main(page).getByRole('status');
/** An amount as the pages say it. */
const rial = (amount: number) => `${amount.toLocaleString('fa-IR')} ریال`;
/** The total in sight: that of the way of sending chosen, the other's hidden. */
const comesTo = (page: Page, amount: number) =>
  expect(total(page)).toHaveText(`${words.total} ${rial(amount)}`, { useInnerText: true });
const placed = (number: number) => words.placed.replace('{n}', number.toLocaleString('fa-IR', { useGrouping: false }));

const keep = (context: BrowserContext, cart: string) =>
  context.addCookies([{ name: cartCookie, value: cart, url: `http://127.0.0.1:${ports.store}` }]);

/** The bags of the label drawn, those under a phone's screen too, and the page at its top for a picture. */
async function still(page: Page) {
  await page.evaluate(() =>
    Promise.all(
      Array.from(document.images, (image) => {
        image.loading = 'eager';
        return image.decode();
      }),
    ),
  );
  await page.mouse.move(0, 0);
  await page.evaluate(() => window.scrollTo(0, 0));
}

/** Opens «تکمیل خرید» with these bags in the cart, logs in there with this number, and stands on the order's form. */
async function onForm(page: Page, context: BrowserContext, mobile: string, cart: string, steps: () => Promise<void>) {
  await keep(context, cart);
  await onPage(page, path, opened, async () => {
    await main(page).getByLabel(checkoutWords.mobile).fill(mobile);
    await main(page).getByLabel(checkoutWords.mobile).press('Enter');
    await main(page).getByLabel(checkoutWords.code).fill(codes.right);
    await main(page).getByLabel(checkoutWords.code).press('Enter');
    await expect(place(page)).toBeVisible();
    await steps();
  });
}

async function fillAddress(page: Page) {
  await field(page, words.buyerName).fill('سارا احمدی');
  await field(page, words.city).fill('شیراز');
  await field(page, words.address).fill('خیابان ارم، کوچهٔ ۱۲');
  await field(page, words.houseNumber).fill('۴');
}

/** Changes a bag at the stand-in API, under a page that is open. */
const changeBag = (change: Change) => fetch(changeUrl, { method: 'POST', body: JSON.stringify(change) });

test('an address, and the order is left at the total beside it; its page says what was bought and what comes next', async ({
  page,
  context,
}) => {
  await onForm(page, context, '09121230023', '108-1_1.109-2-00000000-0000-4000-8000-000000000000_1', async () => {
    // The second is in a size the store has not: neither bought nor counted.
    await comesTo(page, 31_000_000);
    await expect(way(page, words.methods.post)).toBeChecked();
    await expect(field(page, words.receiverName)).toBeHidden();
    await expect(field(page, words.giftMessage)).toBeHidden();
    await still(page);
    await expect(page).toHaveScreenshot('order-form-fa.png', { fullPage: true });

    // Paid on receipt by the other two: the total is the bags'.
    await way(page, words.methods.tipax).check();
    await comesTo(page, 29_000_000);
    await expect(main(page).getByRole('definition').filter({ hasText: words.onReceipt })).toBeVisible();
    await way(page, words.methods.post).check();

    await fillAddress(page);
    await place(page).click();
    await waitUntilDrawn(page, placed(1024));
    await expect(page).toHaveURL(links.order('fa', 1024));
    await expect(main(page).getByText('به ۰۹۱۲ ۱۲۳ ۰۰۲۳ زنگ می‌زند')).toBeVisible();
    await expect(main(page).getByText('شیراز، خیابان ارم، کوچهٔ ۱۲، پلاک ۴')).toBeVisible();
    await expect(main(page).getByText('۳۱٬۰۰۰٬۰۰۰ ریال')).toBeVisible();
    await still(page);
    await expect(page).toHaveScreenshot('order-fa.png', { fullPage: true });

    // What was bought left the cart; what could not be stays in it, with why.
    await page.goto(links.cart('fa'));
    await expect(main(page).getByText(cartWords.states.sizeGone)).toBeVisible();
    await expect(main(page).getByRole('listitem')).toHaveCount(1);
  });
});

test('for someone else and as a gift, by the post alone, whichever way was chosen before', async ({
  page,
  context,
}) => {
  await onForm(page, context, '09121230040', '108-1_1.106-1_2', async () => {
    // Free from sixty million on.
    await comesTo(page, 68_000_000);
    await way(page, words.methods.vatan).check();
    await tick(page, words.someoneElse).check();
    await tick(page, words.gift).check();
    await expect(way(page, words.methods.vatan)).toBeHidden();
    await expect(main(page).getByText(words.giftByPost.replace('{cost}', words.free))).toBeVisible();
    await fillAddress(page);
    await field(page, words.receiverName).fill('مریم رضایی');
    await field(page, words.receiverMobile).fill('09187654321');
    await field(page, words.giftMessage).fill('تولدت مبارک مریم جان\nسارا');
    await still(page);
    await expect(page).toHaveScreenshot('order-form-gift-fa.png', { fullPage: true });

    await place(page).click();
    await waitUntilDrawn(page, placed(1041));
    // The buyer is the one who is called.
    await expect(main(page).getByText('به ۰۹۱۲ ۱۲۳ ۰۰۴۰ زنگ می‌زند')).toBeVisible();
    await expect(main(page).getByText('مریم رضایی')).toBeVisible();
    await expect(main(page).getByText('۰۹۱۸ ۷۶۵ ۴۳۲۱')).toBeVisible();
    await still(page);
    await expect(page).toHaveScreenshot('order-gift-fa.png', { fullPage: true });
    expect((await context.cookies()).map(({ name }) => name)).toEqual(['customer']);
  });
});

test('every field that is wrong is said at once, in its place, and what was typed stays', async ({ page, context }) => {
  await onForm(page, context, '09121230050', '108-1_1', async () => {
    await tick(page, words.someoneElse).check();
    await field(page, words.receiverMobile).fill('0912');
    await field(page, words.postalCode).fill('۱۲۳');
    await field(page, words.address).fill('خیابان ارم');
    await place(page).click();

    await expect(field(page, words.buyerName)).toBeFocused();
    for (const [label, said] of [
      [words.buyerName, words.missing.buyerName],
      [words.receiverName, words.missing.receiverName],
      [words.receiverMobile, words.wrong.receiverMobile],
      [words.city, words.missing.city],
      [words.houseNumber, words.missing.houseNumber],
      [words.postalCode, words.wrong.postalCode],
    ] as const) {
      await expect(field(page, label)).toHaveAttribute('aria-invalid', 'true');
      await expect(field(page, label)).toHaveAccessibleDescription(new RegExp(`^${said}`));
    }
    await expect(field(page, words.address)).toHaveValue('خیابان ارم');
    await expect(field(page, words.address)).not.toHaveAttribute('aria-invalid');
    await still(page);
    await expect(page).toHaveScreenshot('order-form-faults-fa.png', { fullPage: true });

    // One put right at a time: the next has the focus.
    await field(page, words.buyerName).fill('سارا');
    await place(page).click();
    await expect(field(page, words.receiverName)).toBeFocused();
    await tick(page, words.someoneElse).uncheck();
    await place(page).click();
    await expect(field(page, words.city)).toBeFocused();
    await expect(field(page, words.receiverName)).toBeHidden();
  });
});

test('a price that changed meanwhile leaves no order: the page shows today’s total, and the next press takes it', async ({
  page,
  context,
}) => {
  phoneOnly();
  await onForm(page, context, '09121230060', '104-1_1', async () => {
    // Another each time the test is run.
    const price = 20_000_000 + (Date.now() % 9_000) * 1_000;
    await changeBag({ number: 104, price });
    await fillAddress(page);
    await place(page).click();
    await expect(alert(page)).toHaveText(words.errors.pricesChanged);
    await comesTo(page, price + 2_000_000);
    await expect(field(page, words.buyerName)).toHaveValue('سارا احمدی');
    await place(page).click();
    await waitUntilDrawn(page, placed(1061));
    await expect(main(page).getByText(rial(price + 2_000_000))).toBeVisible();
  });
});

test('a bag sold out meanwhile leaves the order; when it was the only one, the cart says why', async ({
  page,
  context,
}, { repeatEachIndex }) => {
  phoneOnly();
  const key = 1 + repeatEachIndex;
  await onForm(page, context, '09121230070', `102-${key}_1.108-1_1`, async () => {
    await comesTo(page, 24_500_000 + 29_000_000 + 2_000_000);
    await changeBag({ number: 102, soldOut: [key, key + 1] });
    await fillAddress(page);
    await place(page).click();
    await expect(alert(page)).toHaveText(words.errors.bagNotSold);
    await comesTo(page, 29_000_000 + 2_000_000);
    await place(page).click();
    await waitUntilDrawn(page, placed(1071));

    // It is still in the cart, alone and not for sale. One that seems so, sold out a moment ago:
    await keep(context, `101-${key}_1`);
    await page.goto(path);
    await fillAddress(page);
    await changeBag({ number: 101, soldOut: [key] });
    await place(page).click();
    await waitUntilDrawn(page, cartWords.title);
    await expect(main(page).getByText(cartWords.states.soldOut)).toBeVisible();
  });
});

test('pressed twice it leaves one order, and a line that breaks says so and keeps what was typed', async ({
  page,
  context,
}) => {
  phoneOnly();
  await onForm(page, context, '09121230080', '108-1_1', async () => {
    await fillAddress(page);
    await context.setOffline(true);
    await place(page).click();
    await expect(alert(page)).toHaveText(words.errors.failed);
    await expect(field(page, words.city)).toHaveValue('شیراز');
    await context.setOffline(false);

    const sent: string[] = [];
    page.on('request', (request) => {
      if (request.method() === 'POST') {
        sent.push(request.url());
      }
    });
    await place(page).dblclick();
    await waitUntilDrawn(page, placed(1081));
    expect(sent).toHaveLength(1);
  });
});

test('an answer lost on its way leaves no second order, and what is put right after it is said not to be in the first', async ({
  page,
  context,
}) => {
  phoneOnly();
  await onForm(page, context, '09121230130', '108-1_1', async () => {
    await fillAddress(page);
    // The store takes the order, and the browser never hears of it.
    await page.route(
      `**${path}`,
      async (route) => {
        await route.fetch({ maxRedirects: 0 });
        await route.abort();
      },
      { times: 1 },
    );
    await place(page).click();
    await expect(alert(page)).toHaveText(words.errors.failed);
    await field(page, words.houseNumber).fill('۵');
    await place(page).click();
    await waitUntilDrawn(page, placed(1131));
    await expect(main(page).getByText(words.sentOtherwise)).toBeVisible();
    await expect(main(page).getByText('پلاک ۴')).toBeVisible();
    // Opened again by its number it is an order like any other.
    await page.goto(links.order('fa', 1131));
    await expect(main(page).getByText(words.ask)).toBeVisible();
  });
});

test('one number leaves so many orders in a day, and is then told to call', async ({ page, context }) => {
  phoneOnly();
  await onForm(page, context, manyOrders, '108-1_1', async () => {
    await fillAddress(page);
    await place(page).click();
    await expect(alert(page)).toHaveText(words.errors.tooMany);
  });
});

test('a login that is over in the middle asks for the number again, and leaves no order', async ({ page, context }) => {
  phoneOnly();
  await onForm(page, context, '09121230090', '108-1_1', async () => {
    await fillAddress(page);
    await context.clearCookies({ name: 'customer' });
    await place(page).click();
    await expect(main(page).getByLabel(checkoutWords.mobile)).toBeVisible();
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    expect((await context.cookies()).map(({ name }) => name)).toEqual([cartCookie]);
  });
});

test('an order is read by its own customer alone; whoever is not logged in is asked for his number on it', async ({
  page,
  context,
}) => {
  phoneOnly();
  await onForm(page, context, '09121230100', '108-1_1', async () => {
    await fillAddress(page);
    await place(page).click();
    await waitUntilDrawn(page, placed(1101));
    await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
    await expect(page.locator('link[rel=canonical], link[rel=alternate][hreflang]')).toHaveCount(0);

    await context.clearCookies();
    await page.reload();
    await expect(main(page).getByText(words.logIn)).toBeVisible();
    await expect(page.getByText('شیراز')).toHaveCount(0);
    // Another's number, then his own.
    for (const [mobile, status] of [
      [numbers.usual, 404],
      ['09121230100', 200],
    ] as const) {
      await context.clearCookies();
      await page.goto(links.order('fa', 1101));
      await main(page).getByLabel(checkoutWords.mobile).fill(mobile);
      await main(page).getByLabel(checkoutWords.mobile).press('Enter');
      await main(page).getByLabel(checkoutWords.code).fill(codes.right);
      await main(page).getByLabel(checkoutWords.code).press('Enter');
      await waitUntilDrawn(page, status === 200 ? placed(1101) : fa.notFound.title);
      expect((await page.request.get(links.order('fa', 1101))).status()).toBe(status);
      await expect(page.getByText('شیراز')).toHaveCount(status === 200 ? 1 : 0);
    }
    for (const address of ['0', '01101', '1101x', '99999999999', '-1']) {
      expect((await page.request.get(`/fa/orders/${address}`)).status(), address).toBe(404);
    }
    for (const locale of ['ar', 'en'] as const) {
      await page.goto(links.order(locale, 1101));
      await expect(page).toHaveURL(links.contact(locale));
    }
  });
});

test('a call made by hand, which is no form, leaves no order and breaks nothing', async ({ page, context }) => {
  phoneOnly();
  await onForm(page, context, '09121230110', '108-1_1', async () => {
    const sent = page.waitForRequest((each) => each.method() === 'POST');
    await place(page).click();
    const action = (await sent).headers()['next-action']!;
    await expect(field(page, words.buyerName)).toBeFocused();
    for (const data of ['[]', '["x"]', '[null,null]', '[null,{"get":1}]']) {
      const answer = await page.request.post(path, {
        headers: { 'next-action': action, accept: 'text/x-component', 'content-type': 'text/plain;charset=UTF-8' },
        data,
      });
      expect(answer.status(), data).toBe(200);
      expect(await answer.text(), data).toContain('"faults"');
    }
    expect((await page.request.get(links.order('fa', 1111))).status()).toBe(404);
  });
});

test.describe('with no script', () => {
  test.use({ javaScriptEnabled: false });

  test('what a tick opens, the total, what is wrong, and the longest form there is', async ({ page, context }) => {
    phoneOnly();
    // Thirty bags, each with a size's id, most of them made up: not bought, but as long as a cart gets.
    const cart = Array.from({ length: 29 }, (_, key) => `109-${key + 20}-00000000-0000-4000-8000-000000000000_1`);
    await keep(context, ['108-1_1', ...cart].join('.'));
    await page.goto(path);
    await main(page).getByLabel(checkoutWords.mobile).fill('09121230120');
    await main(page).getByLabel(checkoutWords.mobile).press('Enter');
    await main(page).getByLabel(checkoutWords.code).fill(codes.right);
    await main(page).getByLabel(checkoutWords.code).press('Enter');

    await way(page, words.methods.tipax).check();
    await comesTo(page, 29_000_000);
    await tick(page, words.someoneElse).check();
    await tick(page, words.gift).check();
    await comesTo(page, 31_000_000);

    await place(page).click();
    await expect(main(page).getByText(words.missing.buyerName)).toBeVisible();
    // Ticked still, so what they open is still there.
    await expect(main(page).getByText(words.missing.receiverMobile)).toBeVisible();

    // Every field filled to its end, twice over: the answer that failed goes back with the form.
    const long = (length: number) => 'نشانی‌ '.repeat(length).slice(0, length - 1) + 'ی';
    await field(page, words.buyerName).fill(long(100));
    await field(page, words.receiverName).fill(long(100));
    await field(page, words.receiverMobile).fill('0918');
    await field(page, words.giftMessage).fill(long(300));
    await field(page, words.city).fill(long(50));
    await field(page, words.address).fill(long(300));
    await field(page, words.houseNumber).fill(long(20));
    await field(page, words.unit).fill(long(20));
    await field(page, words.postalCode).fill('1234567890');
    await place(page).click();
    await expect(main(page).getByText(words.wrong.receiverMobile)).toBeVisible();
    await expect(field(page, words.address)).toHaveValue(long(300));
    await field(page, words.receiverMobile).fill('09187654321');
    await place(page).click();
    await waitUntilDrawn(page, placed(1121));
    await expect(main(page).getByText(rial(31_000_000))).toBeVisible();
  });
});
