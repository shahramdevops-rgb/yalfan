import { expect, test, type Page } from '@playwright/test';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';
import { bagOf } from './sample';

// A bag's photos on its page (task 11.4f): on a computer the small ones under the large one bring theirs
// into it, by the mouse and the keyboard; on a phone the photos are swiped, a dot for each; each photo is
// downloaded only as it comes near. A card's photo grows into its bag's page, and only that one.

const fa = messagesFor('fa');

const main = (page: Page) => page.getByRole('main');
/** The small photos under the large one, a phone's dots: each brings its photo into the frame. */
const smalls = (page: Page) => main(page).getByRole('group', { name: fa.bag.photos }).getByRole('button');
const photo = (page: Page, name: string) => main(page).getByRole('img', { name, exact: true });
/** In the frame: where the strip of photos stands, not beside it. The page's foot may cut it, not its sides. */
const inFrame = (page: Page, name: string) =>
  expect
    .poll(() =>
      photo(page, name).evaluate((image) => {
        const frame = image.closest('[tabindex="-1"]')!.getBoundingClientRect();
        return Math.abs(image.getBoundingClientRect().left - frame.left) < 1;
      }),
    )
    .toBe(true);
const square = (page: Page, name: string) =>
  main(page).getByRole('group', { name: fa.bag.pattern }).getByRole('link', { name, exact: true });

/** Alvand in cream linen, of three photos, and the ids of its photos in their order (screens/sample.ts). */
const cream = links.bag('fa', 109, 2, 2);
const creamPhotos = bagOf('fa', 109)!.patterns[1]!.photos.map((each) => each.id);
const nth = (n: number) => `الوند کتان کرم، عکس ${'۱۲۳'[n - 1]} از ۳`;

test('a small photo brings its own into the frame, by the mouse and the keyboard', async ({ page }) => {
  desktopOnly();
  await onPage(page, cream, { status: 200, heading: 'الوند کتان کرم' }, async () => {
    await expect(smalls(page)).toHaveCount(3);
    await expect(smalls(page).first()).toHaveAccessibleName('عکس ۱ از ۳');
    await expect(smalls(page).first()).toHaveAttribute('aria-current', 'true');
    await inFrame(page, nth(1));

    // Every small photo the strip's way marks as the one shown, from now on.
    await main(page)
      .getByRole('group', { name: fa.bag.photos })
      .evaluate((group) => {
        const marked: string[] = [];
        (window as unknown as { marked: string[] }).marked = marked;
        new MutationObserver((changes) => {
          for (const { target } of changes) {
            const button = target as HTMLElement;
            if (button.getAttribute('aria-current') === 'true') {
              marked.push(button.getAttribute('aria-label') ?? '');
            }
          }
        }).observe(group, { subtree: true, attributeFilter: ['aria-current'] });
      });
    await smalls(page).nth(2).click();
    await expect(smalls(page).nth(2)).toHaveAttribute('aria-current', 'true');
    await expect(smalls(page).first()).not.toHaveAttribute('aria-current');
    await inFrame(page, nth(3));
    await expect(photo(page, nth(1))).not.toBeInViewport();
    // The strip passed the second on its way, which was never the one shown.
    expect(await page.evaluate(() => (window as unknown as { marked: string[] }).marked)).toEqual(['عکس ۳ از ۳']);

    // The keyboard goes back one from the small photo it is on.
    await page.keyboard.press('Shift+Tab');
    await expect(smalls(page).nth(1)).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(smalls(page).nth(1)).toHaveAttribute('aria-current', 'true');
    await inFrame(page, nth(2));

    // Another bag of the model is its own photos, from its first.
    await square(page, 'کتان سرمه‌ای').click();
    await waitUntilDrawn(page, 'الوند کتان سرمه‌ای');
    await expect(smalls(page)).toHaveCount(2);
    await expect(smalls(page).first()).toHaveAttribute('aria-current', 'true');
    await inFrame(page, 'الوند کتان سرمه‌ای، عکس ۱ از ۲');

    // A bag of one photo has nothing under it to choose, and its photo is named by the bag alone.
    await square(page, 'کتان طوسی').click();
    await waitUntilDrawn(page, 'الوند کتان طوسی');
    await expect(smalls(page)).toHaveCount(0);
    await expect(photo(page, 'الوند کتان طوسی')).toBeInViewport();
  });
});

test('a phone swipes the photos, and downloads each only as it comes near', async ({ page }) => {
  phoneOnly();
  const [first = '', second = '', third = ''] = creamPhotos;
  /** Each photo asked for, by its id and width: `id/1080`. */
  const asked = new Set<string>();
  page.on('request', (request) => {
    const [, id, width] = /\/photos\/([0-9a-f-]{36})\/(\d+)\./.exec(request.url()) ?? [];
    if (id) {
      asked.add(`${id}/${width}`);
    }
  });
  const widthsOf = (id: string) => [...asked].filter((each) => each.startsWith(`${id}/`));
  // The small photos under the large one, a computer's: their smallest width.
  const small = '/360';

  await onPage(page, cream, { status: 200, heading: 'الوند کتان کرم' }, async () => {
    // The first at once, the second once the page has loaded; not the third, nor the computer's small ones.
    // (The first's smallest is its square among the model's bags.)
    await expect.poll(() => widthsOf(second).length).toBe(1);
    expect(widthsOf(first).length).toBeGreaterThan(0);
    expect(widthsOf(second)).not.toContain(`${second}${small}`);
    expect(widthsOf(third)).toEqual([]);
    await expect(smalls(page).first()).toHaveAttribute('aria-current', 'true');

    // Swiped to the second: its dot, and the third is on its way.
    await photo(page, nth(2)).scrollIntoViewIfNeeded();
    await expect(smalls(page).nth(1)).toHaveAttribute('aria-current', 'true');
    await expect.poll(() => widthsOf(third).length).toBe(1);
    expect(widthsOf(third)).not.toContain(`${third}${small}`);

    // A finger that cannot swipe taps a dot, wide enough for it.
    const dot = smalls(page).first();
    expect((await dot.boundingBox())?.width).toBeGreaterThanOrEqual(24);
    await dot.tap();
    await expect(dot).toHaveAttribute('aria-current', 'true');
    await inFrame(page, nth(1));
  });
});

/** Records the bags' photos that take part in a view transition, by their names, from the page's start. */
async function watchTransitions(page: Page) {
  await page.addInitScript(() => {
    const names = new Set<string>();
    (window as unknown as { photosMoved: Set<string> }).photosMoved = names;
    const look = () => {
      for (const animation of document.getAnimations()) {
        const pseudo = (animation.effect as KeyframeEffect | null)?.pseudoElement ?? '';
        const [, name] = /^::view-transition-group\((\w+-bag-[\d-]+)\)$/.exec(pseudo) ?? [];
        if (name) {
          names.add(name);
        }
      }
      requestAnimationFrame(look);
    };
    requestAnimationFrame(look);
  });
}
const photosMoved = (page: Page) =>
  page.evaluate(() => [...(window as unknown as { photosMoved: Set<string> }).photosMoved]);

test("a card's photo grows into its bag's page, and no other photo moves", async ({ page }) => {
  desktopOnly();
  await watchTransitions(page);
  const [first = '', second = ''] = creamPhotos;
  // The page has long loaded when a card opens a bag: its second photo, large, still waits for the first.
  // (Its small one is under the large one, and on the card under the pointer.)
  const order: string[] = [];
  page.on('request', (request) => request.url().includes(`/photos/${second}/720.`) && order.push('second asked'));
  page.on('requestfinished', (request) => request.url().includes(`/photos/${first}/720.`) && order.push('first came'));
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    await main(page).getByRole('link', { name: 'الوند کتان کرم' }).click();
    await waitUntilDrawn(page, 'الوند کتان کرم');
    await expect.poll(() => photosMoved(page)).toEqual(['list-bag-109-2']);
    await expect.poll(() => order).toEqual(['first came', 'second asked']);
  });
});

test('the photo at the top of the first page grows into the page of its bag', async ({ page }) => {
  desktopOnly();
  await watchTransitions(page);
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    await main(page)
      .getByRole('region', { name: fa.home.headline })
      .getByRole('link', { name: `${fa.home.newestBag} الوند`, exact: true })
      .click();
    await waitUntilDrawn(page, 'الوند کتان طوسی');
    await expect(page).toHaveURL(links.bag('fa', 109, 1));
    await expect.poll(() => photosMoved(page)).toEqual(['home-bag-109-1']);
  });
});

test('between the first page and the list, which show the same bags, no photo moves', async ({ page }) => {
  desktopOnly();
  await watchTransitions(page);
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    await page.getByRole('navigation', { name: fa.shell.nav }).getByRole('link', { name: 'کیف دستی' }).click();
    await waitUntilDrawn(page, 'کیف دستی');
    // Long enough for a transition to have begun.
    await page.waitForTimeout(600);
    expect(await photosMoved(page)).toEqual([]);
  });
});
