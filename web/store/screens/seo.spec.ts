import { expect, test, type Page } from '@playwright/test';
import { messagesFor } from '../src/i18n/messages';
import { email, postalCode } from '../src/shell/contact';
import { links } from '../src/shell/links';
import { phoneOnly } from './open';
import { storeApiDown } from './ports';
import { bagOf, catalogs, named } from './sample';

// What the store tells a search engine and a messenger of its pages (task 11.6, ADR 0088), read from the
// server's own answer with no script run, as they read it.
test.use({ javaScriptEnabled: false });
test.beforeEach(phoneOnly);

type Told = Record<string, unknown> & { '@type': string };

/** Everything a page says in a search engine's terms, by its kind. */
async function told(page: Page): Promise<Record<string, Told>> {
  const texts = await page.locator('script[type="application/ld+json"]').allTextContents();
  return Object.fromEntries(texts.map((text) => JSON.parse(text) as Told).map((data) => [data['@type'], data]));
}

/** The names of the steps to a page, as a search engine shows them. */
const steps = (data: Told | undefined) =>
  (data?.itemListElement as { name: string; position: number }[]).map((step) => step.name);

const meta = (page: Page, property: string) => page.locator(`meta[property="${property}"]`);

test('a bag with a price is a product in Persian, and elsewhere only the way to it', async ({ page, request }) => {
  await page.goto(links.bag('fa', 109, 2, 2));
  const persian = await told(page);
  expect(persian.Product).toMatchObject({
    name: 'الوند، کیف پارچه‌ای',
    sku: '109',
    // The model's one address, whichever of its bags is open.
    url: 'https://yalfan.ir/fa/bags/109',
    offers: { '@type': 'Offer', price: 38_000_000, priceCurrency: 'IRR' },
  });
  expect(steps(persian.BreadcrumbList)).toEqual(['همهٔ کیف‌ها', 'کیف دستی', 'الوند']);
  // A photo of each of its bags, each an address that answers.
  const photos = persian.Product!.image as string[];
  expect(photos).toHaveLength(bagOf('fa', 109)!.patterns.length);
  for (const photo of photos) {
    expect((await request.get(new URL(photo).pathname)).status(), photo).toBe(200);
  }

  // No price there (ADR 0060 point 15), nor yet for this model.
  for (const address of [links.bag('en', 109, 2), links.bag('ar', 109, 2), '/fa/bags/107']) {
    await page.goto(address);
    expect(Object.keys(await told(page)), address).toEqual(['BreadcrumbList']);
  }
});

test('the title and the link preview are in the page’s head for a messenger Next.js does not know', async ({
  request,
}) => {
  for (const path of [
    links.home('fa'),
    links.bags('fa'),
    links.bag('fa', 109, 2),
    links.story('ar'),
    links.contact('en'),
  ]) {
    const answer = await request.get(path, { headers: { 'User-Agent': 'AMessengerOfItsOwn/1.0' } });
    const html = await answer.text();
    const head = html.slice(0, html.indexOf('</head>'));
    for (const part of ['<title>', 'property="og:title"', 'property="og:image"', 'rel="canonical"']) {
      expect(head, `${path}: ${part}`).toContain(part);
    }
  }
});

test('a list says the way to it, and a search nothing', async ({ page }) => {
  const wayTo = async (path: string) => {
    await page.goto(path);
    return steps((await told(page)).BreadcrumbList);
  };
  expect(await wayTo('/en/bags')).toEqual(['Home', 'All bags']);
  expect(await wayTo(links.bags('en', { group: named.group('hand') }))).toEqual(['Home', 'All bags', 'Handbags']);
  expect(await wayTo(links.bags('en', { colours: ['navy'] }))).toEqual(['Home', 'All bags', 'Navy bags']);
  await page.goto(links.bags('fa', { search: 'کتان' }));
  expect(await told(page)).toEqual({});
});

test('a page named in Persian alone is kept from search engines in English, and offered in Persian', async ({
  page,
}) => {
  const kept = page.locator('meta[name=robots]');
  const own = page.locator('link[rel=canonical]');
  const [backpacks, paisley] = [{ group: named.group('backpack') }, { prints: [named.print('paisley')] }];
  for (const path of ['/en/bags/107', links.bags('en', backpacks), links.bags('en', paisley)]) {
    await page.goto(path);
    await expect(kept, path).toHaveAttribute('content', 'noindex');
    await expect(own, path).toHaveCount(0);
  }
  for (const path of ['/fa/bags/107', '/en/bags/109', links.bags('fa', backpacks), '/en/bags']) {
    await page.goto(path);
    await expect(kept, path).toHaveCount(0);
    await expect(own, path).toHaveAttribute('href', `https://yalfan.ir${path}`);
  }
});

test('the contact page says how the workshop is reached', async ({ page }) => {
  await page.goto(links.contact('fa'));
  expect((await told(page)).Organization).toMatchObject({
    name: 'یلفان',
    telephone: '+989124250954',
    email,
    address: { streetAddress: messagesFor('fa').contact.addressText, postalCode },
  });
});

test('a link sent to someone opens with the photo and the name of what it leads to', async ({ page, request }) => {
  /** The picture a messenger shows, checked to answer. */
  const picture = async () => {
    const address = (await meta(page, 'og:image').getAttribute('content'))!;
    expect(address).toMatch(/^https:\/\/yalfan\.ir\/photos\/.+\/1080\.jpg$/);
    expect((await request.get(new URL(address).pathname)).status()).toBe(200);
    return address;
  };
  const bagPhoto = (key: number) => {
    const { id } = bagOf('fa', 109)!.patterns.find((pattern) => pattern.key === key)!.photos[0]!;
    return `https://yalfan.ir/photos/${id}/1080.jpg`;
  };

  // The second bag of the model: its own photo and name, not the first's.
  await page.goto(links.bag('fa', 109, 2));
  expect(await picture()).toBe(bagPhoto(2));
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /^الوند کتان کرم/);
  await expect(meta(page, 'og:description')).toHaveAttribute('content', /^ساکی جادار برای هر روز/);
  await expect(meta(page, 'og:site_name')).toHaveAttribute('content', 'یلفان');
  await expect(meta(page, 'og:url')).toHaveCount(0);

  // A list by its first bag's.
  await page.goto(links.bags('fa', { group: named.group('shoulder') }));
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /^کیف دوشی/);
  expect(await picture()).toContain(catalogs.fa.bags[1]!.patterns[0]!.photos[0]!.id);

  // The first page by the photo at its top: the workshop's own when it has put one there, else the newest bag's.
  await page.goto(links.home('en'));
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /Yalfan/);
  expect(await picture()).toContain(catalogs.en.page.top!.id);
  await page.goto(links.home('fa'));
  expect(await picture()).toBe(bagPhoto(1));

  // A choice that leaves no bag, and a page with none of its own, by the newest one's, the title still their own.
  await page.goto(links.bags('fa', { group: named.group('hand'), colours: ['green'] }));
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /^کیف دستی/);
  expect(await picture()).toBe(bagPhoto(1));
  await page.goto(links.story('en'));
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /^Our story/);
  await expect(meta(page, 'og:locale')).toHaveAttribute('content', 'en_US');
  expect(await picture()).toBe(bagPhoto(1));

  // With no catalog to read, still by its words.
  await page.goto(`${storeApiDown}${links.contact('fa')}`);
  await expect(meta(page, 'og:title')).toHaveAttribute('content', /^تماس با یلفان/);
  await expect(meta(page, 'og:image')).toHaveCount(0);
});
