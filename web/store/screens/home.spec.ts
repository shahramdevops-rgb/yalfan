import { expect, test, type Page } from '@playwright/test';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';
import { catalogs, named } from './sample';

// The first page (task 11.4h, ADR 0087): each part filled from the bags until the workshop puts its own photo
// in, each photo leading where it says, and nothing shown twice.

const fa = messagesFor('fa');
const en = messagesFor('en');

const part = (page: Page, name: string) => page.getByRole('main').getByRole('region', { name, exact: true });
const cards = (page: Page) => part(page, fa.home.latest).locator('ul.bag-grid > li');
/** The ids of the photos a part shows, in their order. */
const photosIn = (page: Page, name: string) =>
  part(page, name)
    .locator('img')
    .evaluateAll((images) =>
      images.map((image) => /\/photos\/([0-9a-f-]{36})\//.exec((image as HTMLImageElement).src)?.[1]),
    );
const photoOf = (number: number, key: number) =>
  catalogs.fa.bags.find((bag) => bag.number === number)!.patterns.find((each) => each.key === key)!.photos[0]!.id;

test('the newest bags are eight, of every model before a second of any, without the one at the top', async ({
  page,
}) => {
  desktopOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    await expect(cards(page)).toHaveCount(8);
    await expect(cards(page).first().getByRole('link')).toHaveAccessibleName('الوند کتان کرم');
    for (const bag of catalogs.fa.bags.slice(0, 8)) {
      await expect(cards(page).filter({ hasText: bag.name.text })).toHaveCount(1);
    }
    await part(page, fa.home.latest).getByRole('link', { name: fa.home.seeAll, exact: true }).click();
    await expect(page).toHaveURL('/fa/bags');
  });
});

test('a group shows its two newest bags, of two models, and opens its list', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    // By hand: Alvand's second, since its first is at the top of the page, and Hegmataneh's; then the shoulder
    // bags', then the backpacks'.
    expect(await photosIn(page, fa.home.groups)).toEqual(
      [
        [109, 2],
        [101, 1],
        [108, 1],
        [106, 1],
        [107, 1],
        [105, 1],
      ].map(([number, key]) => photoOf(number!, key!)),
    );
    await part(page, fa.home.groups).getByRole('link', { name: 'کیف دوشی ۲۲ کیف' }).click();
    await expect(page).toHaveURL(links.bags('fa', { group: named.group('shoulder') }));
    await waitUntilDrawn(page, 'کیف دوشی');
  });
});

test('a photo that opens something comes closer under the keyboard as under the pointer', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const newest = part(page, fa.home.headline).getByRole('link', { name: `${fa.home.newestBag} الوند`, exact: true });
    const group = part(page, fa.home.groups).getByRole('link').first();
    for (const [link, photo] of [
      [newest, newest.locator('div:has(> picture)')],
      [group, group.locator('img').first()],
    ] as const) {
      await expect(photo).toHaveCSS('scale', 'none');
      await link.focus();
      await expect(photo).toHaveCSS('scale', '1.04');
    }
  });
});

test('a print is a close look at its cloth, and opens the bags of it', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const prints = part(page, fa.home.prints).getByRole('link');
    // The one on the most bags first. Two are on the same bags alone, and each still has a photo of its own.
    await expect(prints).toHaveText(['گلیم', 'پلنگی', 'گل‌دار', 'بته‌جقه']);
    const shown = await photosIn(page, fa.home.prints);
    expect(new Set(shown).size).toBe(4);

    await prints.first().click();
    await expect(page).toHaveURL(links.bags('fa', { prints: [named.print('kilim')] }));
    const chosen = page.getByRole('main').getByRole('group', { name: fa.list.print });
    await expect(chosen.getByRole('link', { name: 'گلیم', exact: true })).toHaveAttribute('aria-current', 'true');
  });
});

test('the photos the workshop puts in stand in their places, and the one at the top opens nothing', async ({
  page,
}) => {
  phoneOnly();
  const { page: own, groups } = catalogs.en;
  await onPage(page, '/en', { status: 200, heading: en.home.headline }, async () => {
    const top = part(page, en.home.headline);
    await expect(top.getByRole('img', { name: en.home.topPhoto })).toBeVisible();
    await expect(top.getByRole('link')).toHaveText([en.home.seeAllBags, en.home.meet]);
    expect(await photosIn(page, en.home.headline)).toEqual([own.top!.id]);

    const shoulder = groups.find((group) => group.photo)!;
    expect(await photosIn(page, en.home.groups)).toContain(shoulder.photo!.id);
    expect(await photosIn(page, en.workshop.title)).toEqual([own.cutting!.id, own.sewing!.id]);

    // On its side in a tall frame, it is asked for wider than the frame, so its middle is as sharp.
    const { asked, frame } = await top.locator('img').evaluate((image: HTMLImageElement) => ({
      asked: Number(/\/(\d+)\.\w+$/.exec(image.currentSrc)?.[1]),
      frame: image.getBoundingClientRect().width * devicePixelRatio,
    }));
    expect(asked).toBeGreaterThan(frame * 1.5);

    // And the story's steps show them too.
    await top.getByRole('link', { name: en.home.meet }).click();
    await waitUntilDrawn(page, en.story.title);
    expect(await photosIn(page, en.workshop.title)).toEqual([own.cutting!.id, own.sewing!.id]);
  });
});
