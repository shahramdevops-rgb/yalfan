import { expect, test, type APIResponse } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { postSentence } from '../src/order/post';
import { links } from '../src/shell/links';
import { onPage, phoneOnly, waitUntilDrawn } from './open';
import { storeApiDown } from './ports';
import { catalogs } from './sample';

// The terms of purchase and the privacy page (task 11.7, ADR 0097), and that what they say is so.
test.beforeEach(phoneOnly);

for (const locale of locales) {
  test(`every page leads to the terms and the privacy page (${locale})`, async ({ page }) => {
    const words = messagesFor(locale);
    for (const [name, heading] of [
      [words.shell.terms, words.terms.title],
      [words.shell.privacy, words.privacy.title],
    ] as const) {
      await onPage(page, links.bags(locale), { status: 200, heading: words.shell.all }, async () => {
        await page.getByRole('contentinfo').getByRole('link', { name, exact: true }).click();
        await waitUntilDrawn(page, heading);
      });
    }
  });
}

test('the terms say of delivery and returns what the workshop wrote in the panel, in the language it wrote it in', async ({
  page,
}) => {
  const words = messagesFor('en');
  const { delivery, returns } = catalogs.en.notes;
  await onPage(page, links.terms('en'), { status: 200, heading: words.terms.title }, async () => {
    const main = page.getByRole('main');
    await expect(main.getByText(delivery!.text.split('\n')[0]!)).toBeVisible();
    // Not written in English yet.
    await expect(main.getByText(returns!.text)).toHaveAttribute('lang', 'fa');
  });
});

test('what the post costs stands on the Persian terms, the one language a bag is sold in, as an order is asked for it', async ({
  page,
}) => {
  const { post } = catalogs.fa;
  await onPage(page, links.terms('fa'), { status: 200, heading: messagesFor('fa').terms.title }, async () => {
    await expect(page.getByRole('main').getByText(postSentence(post!))).toBeVisible();
  });
  await onPage(page, links.terms('en'), { status: 200, heading: messagesFor('en').terms.title }, async () => {
    await expect(page.getByRole('main').getByText(postSentence(post!))).toHaveCount(0);
  });
});

test('with no catalog to read, the terms fail rather than say nothing of returns, and the privacy page opens', async ({
  request,
}) => {
  expect((await request.get(`${storeApiDown}${links.terms('fa')}`)).status()).toBe(500);
  expect((await request.get(`${storeApiDown}${links.privacy('fa')}`)).status()).toBe(200);
});

test('the store keeps nothing in the browser until a bag is put in the cart (cart.spec.ts), as the privacy page says', async ({
  page,
  context,
}) => {
  const words = messagesFor('fa');
  for (const [path, heading] of [
    [links.home('fa'), words.home.headline],
    [links.bags('fa', { search: 'کتان' }), words.shell.all],
    [links.contact('fa'), words.contact.title],
  ] as const) {
    await onPage(page, path, { status: 200, heading }, async () => {
      expect(await page.evaluate(() => localStorage.length + sessionStorage.length), path).toBe(0);
    });
  }
  expect(await context.cookies()).toEqual([]);
});

test('an address that opens page after page is told to wait, in the page’s language, and no other is', async ({
  request,
}) => {
  const from = (address: string, headers = {}) => ({ headers: { 'X-Forwarded-For': address, ...headers } });
  let refused: APIResponse | undefined;
  for (let tried = 0; tried < 400 && !refused; tried += 20) {
    const answers = await Promise.all(
      Array.from({ length: 20 }, () => request.get(links.contact('ar'), from('198.51.100.7'))),
    );
    refused = answers.find((answer) => answer.status() === 429);
    if (!refused) {
      expect(answers.every((answer) => answer.ok())).toBe(true);
    }
  }
  expect(refused).toBeDefined();
  expect(Number(refused!.headers()['retry-after'])).toBeGreaterThanOrEqual(1);
  const said = await refused!.text();
  expect(said).toContain('<html lang="ar" dir="rtl">');
  expect(said).toContain(messagesFor('ar').busy.text);
  expect((await request.get(links.contact('ar'), from('198.51.100.8'))).status()).toBe(200);

  // Nor does it pass by looking like Next.js's own prefetch, which is not counted: with anything but `1` in both of
  // its headers a whole page is drawn, so it is counted, and carries its nonce. A few of the twenty may be let
  // through, four a second.
  for (const headers of [
    { RSC: '0', 'Next-Router-Prefetch': '0' },
    { RSC: '1', 'Next-Router-Prefetch': '2' },
    { RSC: '1' },
  ]) {
    const answers = await Promise.all(
      Array.from({ length: 20 }, () => request.get(links.contact('ar'), from('198.51.100.7', headers))),
    );
    const told = JSON.stringify(headers);
    expect(answers.filter((answer) => answer.status() === 429).length, told).toBeGreaterThan(10);
  }
  const drawn = await request.get(links.contact('ar'), from('198.51.100.9', { RSC: '0', 'Next-Router-Prefetch': '0' }));
  expect(drawn.headers()['content-security-policy']).toContain("'nonce-");

  // The icon a browser asks for beside a page is no page.
  const icons = await Promise.all(Array.from({ length: 20 }, () => request.get('/icon.png', from('198.51.100.7'))));
  expect(icons.map((icon) => icon.status())).toEqual(icons.map(() => 200));
});
