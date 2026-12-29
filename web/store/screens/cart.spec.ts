import { expect, test, type BrowserContext, type Page } from '@playwright/test';
import { cartCookie } from '../src/cart/cart';
import { cartWords } from '../src/i18n/cart';
import { messagesFor } from '../src/i18n/messages';
import { fill } from '../src/i18n/numbers';
import { links } from '../src/shell/links';
import { onPage, phoneOnly, waitUntilDrawn } from './open';
import { ports } from './ports';
import { bagOf } from './sample';

// The cart (task 11.7b, ADR 0098): bags put in it from their pages, with no script too; how many, the total and taking one
// out; what it says of a bag that cannot be bought any more; and that it is one cookie of the visitor's own, on the
// Persian pages alone.

const fa = messagesFor('fa');

const main = (page: Page) => page.getByRole('main');
const add = (page: Page) => main(page).getByRole('button', { name: cartWords.add });
const see = (page: Page) => main(page).getByRole('link', { name: cartWords.see });
const sign = (page: Page) => page.getByRole('banner').getByRole('link', { name: new RegExp(`^${cartWords.title}`) });
const row = (page: Page, name: string) => main(page).getByRole('listitem').filter({ hasText: name });
const total = (page: Page) => main(page).getByRole('status').filter({ hasText: cartWords.total });
const rial = (amount: string) => `${cartWords.total}${amount} ریال`;

const [small, large] = bagOf('fa', 109)!.sizes.map(({ id }) => id);
/** Alvand in cream linen, 38,000,000 Rial, made in two sizes; Ganjnameh in green suede, 29,000,000, with none. */
const alvand = { path: links.bag('fa', 109, 2, 2), heading: 'الوند کتان کرم' };
const ganjnameh = { path: links.bag('fa', 108, 1), heading: 'گنجنامه جیر سبز' };
/** Its bag the workshop has said is sold out (screens/sample.ts). */
const soldOut = { path: links.bag('fa', 108, 3), heading: 'گنجنامه جیر سرمه‌ای' };

const keep = (context: BrowserContext, value: string) =>
  context.addCookies([{ name: cartCookie, value, url: `http://127.0.0.1:${ports.store}` }]);
const kept = async (context: BrowserContext) => (await context.cookies()).map(({ name, value }) => `${name}=${value}`);

/** Every photo of the page drawn, those far down it too (pages.spec.ts). */
const drawPhotos = (page: Page) =>
  page.evaluate(() =>
    Promise.all(
      Array.from(document.images, (image) => {
        image.loading = 'eager';
        return image.decode();
      }),
    ),
  );

test('two bags are put in the cart from their pages, and their total is right', async ({ page, context }) => {
  await onPage(page, alvand.path, { status: 200, ...alvand }, async () => {
    await expect(sign(page)).toHaveAccessibleName(cartWords.title);
    // In reach as the page opens, on a phone too, where the choices above it reach past the screen.
    await expect(add(page)).toBeInViewport({ ratio: 1 });
    // And its price, which the box would lie over on a phone, so it is in the box there.
    await expect(main(page).getByText('۳۸٬۰۰۰٬۰۰۰ ریال', { exact: true }).filter({ visible: true })).toBeInViewport({
      ratio: 1,
    });
    await add(page).click();
    // The button gives way to the way to the cart, which has the focus.
    await expect(see(page)).toBeFocused();
    await expect(add(page)).toHaveCount(0);
    await expect(main(page).getByRole('status')).toHaveText('کد کیف: ۱۰۹-۲ اندازه: بزرگ ۱ عدد در سبد شماست');
    await expect(sign(page)).toHaveAccessibleName('سبد خرید، ۱ کیف');
    await expect(page).toHaveScreenshot('bag-in-cart-fa.png');

    // The same bag in its other size is another one, not in the cart yet.
    await main(page).getByRole('link', { name: 'کوچک', exact: true }).click();
    await expect(add(page)).toBeVisible();
  });
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    await add(page).click();
    await expect(see(page)).toBeFocused();
    await sign(page).click();
    await waitUntilDrawn(page, cartWords.title);
    await expect(page).toHaveURL(links.cart('fa'));
    await expect(main(page).getByRole('listitem')).toHaveCount(2);
    await expect(row(page, 'الوند')).toContainText('اندازه: بزرگ');
    await expect(row(page, 'الوند')).toContainText('۳۸٬۰۰۰٬۰۰۰ ریال');
    await expect(row(page, 'گنجنامه')).toContainText('۲۹٬۰۰۰٬۰۰۰ ریال');
    await expect(total(page)).toHaveText(rial('۶۷٬۰۰۰٬۰۰۰'));
    expect(await kept(context)).toEqual([`${cartCookie}=109-2-${large}_1.108-1_1`]);
    // It says how the bags are bought until an order is left here, and leads back to each in its size.
    await expect(main(page).getByRole('link', { name: fa.shell.contact })).toHaveAttribute('href', links.contact('fa'));
    await expect(main(page).getByRole('link', { name: alvand.heading })).toHaveAttribute('href', alvand.path);
    await drawPhotos(page);
    await expect(page).toHaveScreenshot('cart-fa.png', { fullPage: true });
  });
});

test('how many of a bag, the total with it, and a bag taken out', async ({ page, context }) => {
  phoneOnly();
  await keep(context, `109-2-${small}_1.108-1_1`);
  await onPage(page, links.cart('fa'), { status: 200, heading: cartWords.title }, async () => {
    const more = row(page, 'الوند').getByRole('button', { name: cartWords.more });
    const fewer = row(page, 'الوند').getByRole('button', { name: cartWords.fewer });
    const count = row(page, 'الوند').getByRole('status');
    const sum = total(page);
    // Three quick taps are three more.
    await more.click();
    await more.click();
    await more.click();
    await expect(count).toHaveText('۴');
    await expect(sum).toHaveText(rial('۱۸۱٬۰۰۰٬۰۰۰'));
    await expect(row(page, 'الوند')).toContainText('۱۵۲٬۰۰۰٬۰۰۰ ریال');
    await expect(row(page, 'الوند')).toContainText('هر کدام ۳۸٬۰۰۰٬۰۰۰ ریال');
    await expect(sign(page)).toHaveAccessibleName('سبد خرید، ۵ کیف');
    // Down to one by the keyboard, which stays on the button; there it stops.
    await fewer.focus();
    for (let pressed = 0; pressed < 5; pressed++) {
      await page.keyboard.press('Enter');
    }
    await expect(count).toHaveText('۱');
    await expect(sum).toHaveText(rial('۶۷٬۰۰۰٬۰۰۰'));
    await expect(fewer).toBeFocused();
    await expect(fewer).toHaveAttribute('aria-disabled', 'true');

    const takeOut = (name: string) =>
      main(page).getByRole('button', { name: fill(cartWords.removeName, { name }), exact: true });
    await takeOut('الوند کتان کرم').click();
    await expect(main(page).getByRole('listitem')).toHaveCount(1);
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    await expect(sum).toHaveText(rial('۲۹٬۰۰۰٬۰۰۰'));
    expect(await kept(context)).toEqual([`${cartCookie}=108-1_1`]);

    // The last bag out takes the cookie with it, as the privacy page says.
    await takeOut('گنجنامه جیر سبز').click();
    await expect(main(page).getByText(cartWords.empty)).toBeVisible();
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    await expect(sign(page)).toHaveAccessibleName(cartWords.title);
    expect(await kept(context)).toEqual([]);
  });
});

test('an empty cart leads to the bags', async ({ page }) => {
  await onPage(page, links.cart('fa'), { status: 200, heading: cartWords.title }, async () => {
    await expect(main(page).getByText(cartWords.empty)).toBeVisible();
    await expect(page).toHaveScreenshot('cart-empty-fa.png', { fullPage: true });
    await main(page).getByRole('link', { name: fa.home.seeAllBags }).click();
    await waitUntilDrawn(page, fa.shell.all);
  });
});

test('a bag’s code and size are read out as they change: the place that says them stays', async ({ page }) => {
  phoneOnly();
  await onPage(page, alvand.path, { status: 200, ...alvand }, async () => {
    const said = main(page).getByRole('status');
    await said.evaluate((element) => element.setAttribute('data-seen', ''));
    await main(page).getByRole('link', { name: 'کوچک', exact: true }).click();
    await expect(said).toHaveText('کد کیف: ۱۰۹-۲ اندازه: کوچک');
    await expect(said).toHaveAttribute('data-seen', '');
  });
});

test('a call made by hand, which is no form, changes nothing and breaks nothing', async ({
  page,
  context,
  request,
}) => {
  phoneOnly();
  await keep(context, '108-1_2');
  await onPage(page, links.cart('fa'), { status: 200, heading: cartWords.title }, async () => {
    const buttons = [cartWords.more, /^برداشتن/];
    for (const name of buttons) {
      const sent = page.waitForRequest((each) => each.method() === 'POST');
      await main(page).getByRole('button', { name }).first().click();
      const action = (await sent).headers()['next-action']!;
      for (const data of ['[]', '["x"]', '[null]', '[{"get":1}]']) {
        const answer = await request.post(links.cart('fa'), {
          headers: { 'next-action': action, accept: 'text/x-component', 'content-type': 'text/plain;charset=UTF-8' },
          data,
        });
        expect(answer.status(), `${name} ${data}`).toBe(200);
      }
    }
  });
});

test('a bag sold out is shown, says so, and cannot be put in the cart by any way', async ({ page, context }) => {
  await onPage(page, soldOut.path, { status: 200, ...soldOut }, async () => {
    await expect(main(page).getByText(fa.bag.soldOut)).toBeVisible();
    await expect(add(page)).toHaveCount(0);
    await expect(main(page).getByRole('link', { name: fa.shell.contact })).toHaveAttribute('href', links.contact('fa'));
    const square = main(page).getByRole('group', { name: fa.bag.pattern }).locator('[aria-current=true]');
    await expect(square).toHaveAccessibleName('جیر سرمه‌ای، تمام شد');
    await drawPhotos(page);
    await expect(page).toHaveScreenshot('bag-sold-out-fa.png', { fullPage: true });
  });
  // Nor by a form that names it, one with no price, one the store has not, or a size of another bag.
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    for (const bag of ['108-3', '107-1', '999-1', `108-1-${small}`, '109-1', '<script>']) {
      await page.locator('input[name=bag]').evaluate((input: HTMLInputElement, value) => (input.value = value), bag);
      const answered = page.waitForResponse((response) => response.request().method() === 'POST');
      await add(page).click();
      expect((await answered).status(), bag).toBe(200);
      expect(await kept(context), bag).toEqual([]);
    }
  });
  // On its card, in place of its price.
  await page.goto(links.bags('fa', { colours: ['navy'] }));
  await expect(main(page).getByRole('listitem').filter({ hasText: 'جیر سرمه‌ای' }).first()).toContainText('تمام شد');
});

test('the cart says of each bag why it cannot be bought any more, and leaves it out of the total', async ({
  page,
  context,
}) => {
  // Sold out since; no price; a size the model has not; a model gone from the store; and one still sold, twice.
  await keep(context, `108-3_2.107-1_1.109-1_1.999-1_1.106-1_2`);
  await onPage(page, links.cart('fa'), { status: 200, heading: cartWords.title }, async () => {
    const { states } = cartWords;
    await expect(row(page, 'گنجنامه')).toContainText(states.soldOut);
    await expect(row(page, 'کولهٔ دانش‌آموزی')).toContainText(states.unpriced);
    await expect(row(page, 'الوند')).toContainText(states.sizeGone);
    await expect(row(page, 'کیف ۹۹۹-۱')).toContainText(states.gone);
    await expect(total(page)).toHaveText(rial('۳۹٬۰۰۰٬۰۰۰'));
    // Only the one that is sold has a number to change.
    await expect(main(page).getByRole('button', { name: cartWords.more })).toHaveCount(1);
    await expect(main(page).getByRole('button', { name: /^برداشتن/ })).toHaveCount(5);
    await drawPhotos(page);
    await expect(page).toHaveScreenshot('cart-not-sold-fa.png', { fullPage: true });
  });
});

test('a full cart takes no other bag, and says so where it would be put in', async ({ page, context }) => {
  phoneOnly();
  await keep(context, Array.from({ length: 30 }, (_, index) => `${200 + index}-1_1`).join('.'));
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    await expect(main(page).getByRole('alert')).toHaveText(fill(cartWords.full, { n: '۳۰' }));
    await expect(add(page)).toHaveCount(0);
    await expect(see(page)).toBeVisible();
  });
});

test('a line that breaks is said beside the button, and the page stays', async ({ page, context }) => {
  phoneOnly();
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    await context.setOffline(true);
    await add(page).click();
    await expect(main(page).getByRole('alert')).toHaveText(cartWords.failed);
    await context.setOffline(false);
    await add(page).click();
    await expect(see(page)).toBeVisible();
    await expect(main(page).getByRole('alert')).toHaveCount(0);
  });
});

test('a page open since before a release is loaded again when its button is one the server no longer has', async ({
  page,
}) => {
  phoneOnly();
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    await page.route(
      '**/bags/108?p=1',
      async (route) => {
        const headers = route.request().headers();
        await route.continue({ headers: { ...headers, 'next-action': '00'.repeat(21) } });
      },
      { times: 1 },
    );
    const again = page.waitForEvent('load');
    await add(page).click();
    await again;
    await waitUntilDrawn(page, ganjnameh.heading);
    await add(page).click();
    await expect(see(page)).toBeVisible();
  });
});

test('it is one cookie of the visitor’s own, which no script reads, and its page is kept from search engines', async ({
  page,
  context,
}) => {
  phoneOnly();
  await onPage(page, ganjnameh.path, { status: 200, ...ganjnameh }, async () => {
    expect(await context.cookies()).toEqual([]);
    await add(page).click();
    await expect(see(page)).toBeVisible();
    const [cookie, ...others] = await context.cookies();
    expect(others).toEqual([]);
    expect(cookie).toMatchObject({ name: cartCookie, value: '108-1_1', httpOnly: true, sameSite: 'Lax', path: '/' });
    // Thirty days, as the privacy page says.
    expect(Math.round((cookie!.expires - Date.now() / 1000) / (24 * 60 * 60))).toBe(30);
    expect(await page.evaluate(() => [document.cookie, localStorage.length + sessionStorage.length])).toEqual(['', 0]);
  });
  await page.goto(links.cart('fa'));
  await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
  await expect(page.locator('link[rel=canonical], link[rel=alternate][hreflang]')).toHaveCount(0);
});

test('Arabic and English have no cart: its address leads to how a bag is ordered in them', async ({
  page,
  context,
}) => {
  phoneOnly();
  await keep(context, '108-1_1');
  for (const locale of ['ar', 'en'] as const) {
    const words = messagesFor(locale);
    const path = links.bag(locale, 108, 1);
    const heading = locale === 'ar' ? 'كنجنامه شمواه أخضر' : 'Ganjnameh Green suede';
    await onPage(page, path, { status: 200, heading }, async () => {
      await expect(main(page).getByText(words.bag.order, { exact: true })).toBeVisible();
      await expect(page.locator(`a[href$="/cart"]`)).toHaveCount(0);
    });
    await onPage(page, links.cart(locale), { status: 200, heading: words.contact.title }, async () => {
      await expect(page).toHaveURL(links.contact(locale));
    });
  }
});

test.describe('with no script', () => {
  test.use({ javaScriptEnabled: false });

  test('a bag is put in the cart, and more of it, and taken out', async ({ page, context }) => {
    phoneOnly();
    await page.goto(ganjnameh.path);
    await add(page).click();
    await expect(see(page)).toBeVisible();
    await see(page).click();
    await expect(page).toHaveURL(links.cart('fa'));
    await main(page).getByRole('button', { name: cartWords.more }).click();
    await expect(total(page)).toHaveText(rial('۵۸٬۰۰۰٬۰۰۰'));
    expect(await kept(context)).toEqual([`${cartCookie}=108-1_2`]);
    await main(page)
      .getByRole('button', { name: /^برداشتن/ })
      .click();
    await expect(main(page).getByText(cartWords.empty)).toBeVisible();
    expect(await kept(context)).toEqual([]);
  });
});
