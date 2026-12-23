import { expect, test, type Locator, type Page } from '@playwright/test';
import { locales, type Locale } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { fill, numberIn } from '../src/i18n/numbers';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly } from './open';
import { bagOf } from './sample';

// A bag's zoom (task 11.4c): its photos on the whole screen, opened from the large photo of its page. A
// click or a tap takes a photo closer and back; closer, the mouse, a finger or the arrow keys move it, and
// two fingers take it closer still; the arrow keys, the bar's buttons and a swipe go from photo to photo.
// Nothing of it is in the page before it opens, and a photo's largest file is asked for only once it is
// taken closer.

/** Alvand in cream linen, of three photos (screens/sample.ts), and its heading in each language. */
const cream = (locale: Locale) => links.bag(locale, 109, 2, 2);
const headings: Record<Locale, string> = { fa: 'الوند کتان کرم', ar: 'ألوند كتان كريمي', en: 'Alvand Cream linen' };
const creamPhotos = bagOf('fa', 109)!.patterns[1]!.photos.map((each) => each.id);
/** The sample's photos are 1600 pixels wide, so that is the widest file of each. */
const largestFile = /\/photos\/([0-9a-f-]{36})\/1600\./;

function zoomOf(page: Page, locale: Locale) {
  const words = messagesFor(locale);
  const which = (n: number) => ({ n: numberIn(locale, n), count: numberIn(locale, 3) });
  const dialog = page.getByRole('dialog', { name: words.bag.photos });
  return {
    /** The large photo of the page, the n-th of the three, which opens the zoom. */
    opener: (n: number) =>
      page.getByRole('main').getByRole('button', { name: fill(words.bag.zoomOf, which(n)), exact: true }),
    dialog,
    /** The photo in view: those beside it, ready for a swipe, are hidden from a screen reader. */
    photo: dialog.getByRole('img'),
    alt: (n: number) => fill(words.bag.photoAlt, { name: headings[locale], ...which(n) }),
    /** «عکس ۲ از ۳» in the bar, said by a screen reader as it changes. */
    count: dialog.locator('[aria-live]'),
    label: (n: number) => fill(words.bag.photoOf, which(n)),
    toggle: dialog.getByRole('button', { name: words.bag.zoom, exact: true }),
    next: dialog.getByRole('button', { name: words.bag.next, exact: true }),
    previous: dialog.getByRole('button', { name: words.bag.previous, exact: true }),
    close: dialog.getByRole('button', { name: words.shell.close, exact: true }),
    /** The arrow key toward the next photo: the left one in Persian and Arabic. */
    ahead: locale === 'en' ? 'ArrowRight' : 'ArrowLeft',
    back: locale === 'en' ? 'ArrowLeft' : 'ArrowRight',
  };
}

/** Where the photo stands on the screen, once it has stopped moving: each side within a few pixels. */
async function expectBox(photo: Locator, expected: Partial<Record<'x' | 'y' | 'width' | 'height', number>>) {
  await expect
    .poll(
      async () => {
        const box = await photo.boundingBox();
        return Object.fromEntries(
          Object.entries(expected).map(([side, value]) => [side, Math.abs((box?.[side as 'x'] ?? NaN) - value) < 3]),
        );
      },
      { message: `the photo's box is ${JSON.stringify(expected)}` },
    )
    .toEqual(Object.fromEntries(Object.keys(expected).map((side) => [side, true])));
}

/** Waits until the photo in view has come, for a picture of it. */
const photoCome = (photo: Locator) =>
  expect
    .poll(() =>
      photo.evaluate((element) => {
        const image = element as HTMLImageElement;
        return image.complete && image.naturalWidth > 0;
      }),
    )
    .toBe(true);

/** The photos whose largest file was asked for, in order, from the moment it is called. */
function watchLargest(page: Page) {
  const asked: string[] = [];
  page.on('request', (request) => {
    const [, id] = largestFile.exec(request.url()) ?? [];
    if (id) {
      asked.push(id);
    }
  });
  return asked;
}

/**
 * Fingers on a phone's screen, through Chrome's own touch input: Playwright taps, but neither drags nor
 * pinches. Each point is in the page's pixels.
 */
async function fingersOn(page: Page) {
  const chrome = await page.context().newCDPSession(page);
  type Spot = { x: number; y: number };
  const touch = (type: 'touchStart' | 'touchMove' | 'touchEnd', spots: Spot[]) =>
    chrome.send('Input.dispatchTouchEvent', { type, touchPoints: spots.map((spot, id) => ({ ...spot, id })) });
  const steps = 8;
  const between = (from: Spot, to: Spot, step: number) => ({
    x: from.x + ((to.x - from.x) * step) / steps,
    y: from.y + ((to.y - from.y) * step) / steps,
  });
  return {
    async drag(from: Spot, to: Spot) {
      await touch('touchStart', [from]);
      for (let step = 1; step <= steps; step++) {
        await touch('touchMove', [between(from, to, step)]);
      }
      await touch('touchEnd', []);
    },
    /** Two fingers either side of `centre`, across, from `from` pixels apart to `to`. */
    async pinch(centre: Spot, from: number, to: number) {
      const pair = (apart: number) => [
        { x: centre.x - apart / 2, y: centre.y },
        { x: centre.x + apart / 2, y: centre.y },
      ];
      await touch('touchStart', pair(from));
      for (let step = 1; step <= steps; step++) {
        await touch('touchMove', pair(from + ((to - from) * step) / steps));
      }
      await touch('touchEnd', []);
    },
  };
}

const smalls = (page: Page, locale: Locale) =>
  page
    .getByRole('main')
    .getByRole('group', { name: messagesFor(locale).bag.photos })
    .getByRole('button');

test('a click takes the photo closer and the mouse moves it; nothing of the zoom is asked for before', async ({
  page,
}) => {
  desktopOnly();
  const largest = watchLargest(page);
  const zoom = zoomOf(page, 'fa');
  await onPage(page, cream('fa'), { status: 200, heading: headings.fa }, async () => {
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await zoom.opener(1).click();
    await expect(zoom.dialog).toBeVisible();
    await expect(zoom.close).toBeFocused();
    await expect(zoom.count).toHaveText(zoom.label(1));
    await expect(zoom.photo).toHaveAccessibleName(zoom.alt(1));
    // Whole, with room above and below it for the buttons: 512 by 640 on a screen of 1280 by 800.
    await expectBox(zoom.photo, { x: 384, y: 80, width: 512, height: 640 });
    await page.waitForLoadState('networkidle');
    expect(largest).toEqual([]);

    // Closer at the click, two and a half times; its largest file asked for, and only its own.
    await page.mouse.click(640, 400);
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'true');
    await expectBox(zoom.photo, { x: 0, y: -400, width: 1280, height: 1600 });
    await expect.poll(() => largest).toEqual([creamPhotos[0]]);
    // The mouse at the top of the screen shows the photo's top, at its foot the photo's foot.
    await page.mouse.move(640, 0);
    await expectBox(zoom.photo, { y: 0 });
    await page.mouse.move(640, 799);
    await expectBox(zoom.photo, { y: -800 });
    // Another click: whole again.
    await page.mouse.click(640, 400);
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'false');
    await expectBox(zoom.photo, { x: 384, y: 80, width: 512, height: 640 });

    // A trackpad's pinch, the wheel with Ctrl: closer by e for each 100 of it, and back to whole.
    await page.keyboard.down('Control');
    await page.mouse.wheel(0, -100);
    await expectBox(zoom.photo, { width: 512 * Math.E });
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'true');
    await page.mouse.wheel(0, 300);
    await page.keyboard.up('Control');
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'false');
    await expectBox(zoom.photo, { width: 512 });
  });
});

test('the keyboard and the bar go from photo to photo, and Esc leaves the page on the last one seen', async ({
  page,
}) => {
  desktopOnly();
  const zoom = zoomOf(page, 'fa');
  await onPage(page, cream('fa'), { status: 200, heading: headings.fa }, async () => {
    await zoom.opener(1).click();
    await expect(zoom.close).toBeFocused();
    // The next photo is to the left in Persian; the first has none before it.
    await expect(zoom.previous).toHaveAttribute('aria-disabled', 'true');
    await page.keyboard.press(zoom.ahead);
    await expect(zoom.count).toHaveText(zoom.label(2));
    await expect(zoom.photo).toHaveAccessibleName(zoom.alt(2));
    await expect(zoom.previous).not.toHaveAttribute('aria-disabled');
    await page.keyboard.press(zoom.back);
    await expect(zoom.count).toHaveText(zoom.label(1));
    await zoom.next.click();
    await zoom.next.click();
    await expect(zoom.count).toHaveText(zoom.label(3));
    await expect(zoom.next).toHaveAttribute('aria-disabled', 'true');
    // Clicked though Playwright waits for a button said to be disabled: it does nothing.
    await zoom.next.click({ force: true });
    await expect(zoom.count).toHaveText(zoom.label(3));

    // Closer from the bar's button, by the keyboard; the arrow keys then move the photo, not to another.
    await zoom.toggle.focus();
    await page.keyboard.press('Enter');
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'true');
    await expectBox(zoom.photo, { x: 0, y: -400, width: 1280 });
    await page.keyboard.press('ArrowUp');
    await expectBox(zoom.photo, { y: -400 + 0.15 * 800 });
    await page.keyboard.press(zoom.back);
    await expect(zoom.count).toHaveText(zoom.label(3));

    // Closed on the third: the page's photo is the third too, and the focus on it.
    await page.keyboard.press('Escape');
    await expect(zoom.dialog).toBeHidden();
    await expect(zoom.opener(3)).toBeFocused();
    await expect(smalls(page, 'fa').nth(2)).toHaveAttribute('aria-current', 'true');
    await expect(page.getByRole('main').getByRole('img', { name: zoom.alt(3), exact: true })).toBeInViewport();
  });
});

for (const locale of locales) {
  test(`the arrow toward the next photo is the language's own, ${locale}`, async ({ page }) => {
    desktopOnly();
    const zoom = zoomOf(page, locale);
    await onPage(page, cream(locale), { status: 200, heading: headings[locale] }, async () => {
      await zoom.opener(1).click();
      await page.keyboard.press(zoom.back);
      await expect(zoom.count).toHaveText(zoom.label(1));
      await page.keyboard.press(zoom.ahead);
      await expect(zoom.count).toHaveText(zoom.label(2));
    });
  });
}

test('a bag of one photo has nothing to go to, only the way closer', async ({ page }) => {
  desktopOnly();
  const words = messagesFor('fa');
  await onPage(page, links.bag('fa', 109, 1), { status: 200, heading: 'الوند کتان طوسی' }, async () => {
    await page.getByRole('main').getByRole('button', { name: words.bag.zoom, exact: true }).click();
    const dialog = page.getByRole('dialog', { name: words.bag.photos });
    // The close button and the way closer: no photo before or after, and no count.
    await expect(dialog.getByRole('button')).toHaveCount(2);
    await expect(dialog.getByRole('button', { name: words.bag.zoom })).toBeVisible();
    await expect(dialog.locator('[aria-live]')).toHaveCount(0);
  });
});

test('a finger swipes, taps closer, drags the photo, and two fingers take it closer still', async ({ page }) => {
  phoneOnly();
  const largest = watchLargest(page);
  const zoom = zoomOf(page, 'fa');
  const fingers = await fingersOn(page);
  await onPage(page, cream('fa'), { status: 200, heading: headings.fa }, async () => {
    await zoom.opener(1).tap();
    // As wide as the phone, in the middle of its height.
    await expectBox(zoom.photo, { x: 0, y: (844 - 487.5) / 2, width: 390, height: 487.5 });

    // The next photo is to the left in Persian: a finger brings it by moving to the right.
    await fingers.drag({ x: 80, y: 420 }, { x: 300, y: 420 });
    await expect(zoom.count).toHaveText(zoom.label(2));
    await expect(zoom.photo).toHaveAccessibleName(zoom.alt(2));
    await expectBox(zoom.photo, { x: 0 });

    // A tap at the middle: two and a half times closer there; a finger then drags the photo.
    await page.touchscreen.tap(195, 422);
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'true');
    await expectBox(zoom.photo, { x: (390 - 975) / 2, width: 975 });
    await fingers.drag({ x: 195, y: 422 }, { x: 135, y: 362 });
    await expectBox(zoom.photo, { x: (390 - 975) / 2 - 60, y: (844 - 1218.75) / 2 - 60 });
    // Dragged, not swiped: still the second.
    await expect(zoom.count).toHaveText(zoom.label(2));
    await page.touchscreen.tap(195, 422);
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'false');
    await expectBox(zoom.photo, { x: 0, width: 390 });

    // Two fingers three times as far apart: three times closer, about the point between them.
    await fingers.pinch({ x: 195, y: 422 }, 60, 180);
    await expect(zoom.toggle).toHaveAttribute('aria-pressed', 'true');
    await expectBox(zoom.photo, { x: (390 - 1170) / 2, width: 1170 });
    await expect.poll(() => largest).toEqual([creamPhotos[1]]);

    await zoom.close.tap();
    await expect(zoom.dialog).toBeHidden();
    await expect(smalls(page, 'fa').nth(1)).toHaveAttribute('aria-current', 'true');
  });
});

test('in English a finger brings the next photo by moving to the left, and none comes before the first', async ({
  page,
}) => {
  phoneOnly();
  const zoom = zoomOf(page, 'en');
  const fingers = await fingersOn(page);
  await onPage(page, cream('en'), { status: 200, heading: headings.en }, async () => {
    await zoom.opener(1).tap();
    await expectBox(zoom.photo, { x: 0, width: 390 });
    // Toward the photo before the first: the strip gives a little and comes back to it.
    await fingers.drag({ x: 80, y: 420 }, { x: 300, y: 420 });
    await expectBox(zoom.photo, { x: 0 });
    await expect(zoom.photo).toHaveAccessibleName(zoom.alt(1));
    await fingers.drag({ x: 300, y: 420 }, { x: 80, y: 420 });
    await expect(zoom.count).toHaveText(zoom.label(2));
    await expect(zoom.photo).toHaveAccessibleName(zoom.alt(2));
    await expectBox(zoom.photo, { x: 0 });
  });
});

test('for a visitor who asked for less motion the photo comes closer at once', async ({ page }) => {
  desktopOnly();
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const zoom = zoomOf(page, 'fa');
  await onPage(page, cream('fa'), { status: 200, heading: headings.fa }, async () => {
    await zoom.opener(1).click();
    await expectBox(zoom.photo, { width: 512 });
    await page.mouse.click(640, 400);
    // A tenth of the half-second it glides otherwise: already there.
    await page.waitForTimeout(50);
    const box = await zoom.photo.boundingBox();
    expect(Math.abs((box?.width ?? 0) - 1280)).toBeLessThan(3);
  });
});

// The zoom open, whole, in each language at both widths: the photo, the close button, the bar.
for (const locale of locales) {
  test(`zoom-${locale}`, async ({ page }) => {
    const zoom = zoomOf(page, locale);
    await onPage(page, cream(locale), { status: 200, heading: headings[locale] }, async () => {
      await zoom.opener(1).click();
      await expect(zoom.dialog).toBeVisible();
      await photoCome(zoom.photo);
      await expect(page).toHaveScreenshot(`zoom-${locale}.png`);
    });
  });
}
