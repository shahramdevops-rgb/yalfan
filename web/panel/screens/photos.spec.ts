import { expect, test, type Page } from '@playwright/test';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { maxPhotoBytes } from '../src/features/catalog/photos';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, onWholePixel, recordRequests } from './open';
import * as sample from './sample';

// Behaviour tests of a model's place in the store (ADR 0067): its switch; photos chosen, several at
// once, a wrong one refused by its name without stopping the others; dropped from the computer;
// dragged into order with the mouse, a finger and the keyboard, and put back when the API refuses;
// and taken off after a question.

const address = `/models/${sample.model.id}`;
const route = `/panel/catalog/products/${sample.model.id}`;
const canvasBlack = 'برزنت مشکی';
const cottonGrey = 'کتان طوسی';
const [first, second, third] = sample.photos.map((photo) => photo.id) as [string, string, string];

const strip = (page: Page, pattern: string) => page.getByRole('region', { name: pattern, exact: true });
const nameOf = (number: number, pattern: string) =>
  t('photos.name', { number: toPersianDigits(String(number)), pattern });
const photo = (page: Page, number: number, pattern = canvasBlack) =>
  strip(page, pattern).getByRole('img', { name: nameOf(number, pattern), exact: true });
const handle = (page: Page, number: number) =>
  page.getByRole('button', { name: t('sortable.gridHandle', { name: nameOf(number, canvasBlack) }), exact: true });
const picture = (name: string, size = 20) => ({ name, mimeType: 'image/jpeg', buffer: Buffer.alloc(size, 1) });

/** The orders sent for the photos, as the ids in each. */
function recordOrders(page: Page): string[][] {
  const orders: string[][] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/photos/order')) {
      orders.push((request.postDataJSON() as { photoIds: string[] }).photoIds);
    }
  });
  return orders;
}

const middleOf = async (page: Page, number: number) => {
  const target = photo(page, number);
  await target.scrollIntoViewIfNeeded();
  const box = (await target.boundingBox())!;
  return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
};

test.describe('with the mouse and the keyboard', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('store-switch', async ({ page }) => {
    const sent = recordRequests(page);

    await onPage(page, address, canvasBlack, async () => {
      const shown = page.getByRole('switch', { name: t('store.shownLabel', { name: sample.model.name }) });
      await expect(shown).toBeChecked();
      await shown.click();
      await expect(shown).not.toBeChecked();
      await shown.click();
      await expect(shown).toBeChecked();
      expect(sent.filter((each) => each.startsWith('POST') && each.includes('store'))).toEqual([
        `POST ${route}/hide-from-store`,
        `POST ${route}/show-in-store`,
      ]);
    });
  });

  test('photos-choose', async ({ page }) => {
    const sentTo: string[] = [];
    const answers = [422, 200, 200];

    await onPage(
      page,
      address,
      canvasBlack,
      async () => {
        const add = page.getByLabel(t('photos.addLabel', { pattern: cottonGrey }));
        await expect(add).toHaveAttribute('accept', 'image/jpeg,image/png,image/webp');
        await add.setInputFiles([
          picture('خراب.jpg'),
          picture('جلو.jpg'),
          picture('فیلم.jpg', maxPhotoBytes + 1),
          picture('پشت.jpg'),
        ]);

        // The two good ones are there, the first of them the bag's main photo; the other two are named.
        await expect(photo(page, 2, cottonGrey)).toBeVisible();
        await expect(strip(page, cottonGrey).getByText(t('photos.first'), { exact: true })).toHaveCount(1);
        await expect(strip(page, cottonGrey).getByText(t('photos.sending'))).toHaveCount(0);
        const refused = (file: string, code: string) =>
          strip(page, cottonGrey).getByText(t('photos.refused', { file, message: errorMessage(code) }), {
            exact: true,
          });
        await expect(refused('خراب.jpg', 'catalog.photo_unreadable')).toBeVisible();
        await expect(refused('فیلم.jpg', 'catalog.photo_too_large')).toBeVisible();

        // The one too heavy was never sent, and each went to its own fabric and colour as a file.
        const { fabric, colour } = sample.model.variants[4]!;
        const expected = `application/octet-stream ?fabricId=${fabric.id}&colourId=${colour.id}`;
        expect(sentTo).toEqual([expected, expected, expected]);
        await expect(photo(page, 3)).toBeVisible();
        await expect(photo(page, 4)).toHaveCount(0);
      },
      async () => {
        await page.route(`**${route}/photos?*`, async (each) => {
          const request = each.request();
          sentTo.push(`${request.headers()['content-type']} ${new URL(request.url()).search}`);
          await (answers.shift() === 422
            ? each.fulfill({ status: 422, json: { code: 'catalog.photo_unreadable' } })
            : each.fallback());
        });
      },
    );
  });

  test('photos-drop', async ({ page }) => {
    await onPage(page, address, canvasBlack, async () => {
      const files = await page.evaluateHandle(() => {
        const data = new DataTransfer();
        data.items.add(new File(['x'], 'bag.jpg', { type: 'image/jpeg' }));
        return data;
      });
      const grey = strip(page, cottonGrey);
      await grey.dispatchEvent('dragover', { dataTransfer: files });
      await grey.dispatchEvent('drop', { dataTransfer: files });
      await expect(photo(page, 1, cottonGrey)).toBeVisible();

      // Dropped beside its place, a file does nothing: the browser would open it over the panel.
      const heading = page.getByRole('heading', { name: t('store.title'), exact: true });
      const kept = await heading.evaluate(
        (element, dataTransfer) =>
          !element.dispatchEvent(new DragEvent('drop', { dataTransfer, bubbles: true, cancelable: true })),
        files,
      );
      expect(kept).toBe(true);
      await expect(photo(page, 2, cottonGrey)).toHaveCount(0);
    });
  });

  test('photos-drag', async ({ page }) => {
    const orders = recordOrders(page);

    await onPage(page, address, canvasBlack, async () => {
      const from = await middleOf(page, 3);
      const to = await middleOf(page, 1);
      await page.mouse.move(from.x, from.y);
      await page.mouse.down();
      await page.mouse.move(to.x, to.y, { steps: 6 });
      await page.mouse.up();
      await expect.poll(() => orders).toEqual([[third, first, second]]);
      await expect(photo(page, 1).locator('xpath=ancestor::picture/source')).toHaveAttribute(
        'srcset',
        `/photos/${third}/360.avif`,
      );

      // From the keyboard the next place is on the left, and the focus stays on the photo moved.
      await handle(page, 1).focus();
      await page.keyboard.press('ArrowLeft');
      await expect.poll(() => orders.length).toBe(2);
      expect(orders[1]).toEqual([first, third, second]);
      await expect(handle(page, 2)).toBeFocused();
    });
  });

  test('photos-drag-refused', async ({ page }) => {
    await onPage(
      page,
      address,
      canvasBlack,
      async () => {
        await handle(page, 1).focus();
        await page.keyboard.press('ArrowLeft');
        await expect(page.getByText(errorMessage('catalog.photo_order_outdated'))).toBeVisible();
        await expect(photo(page, 1)).toHaveAttribute('src', `/photos/${first}/360.jpg`);
      },
      async () => {
        await page.route(`**${route}/photos/order`, (each) =>
          each.fulfill({ status: 409, json: { code: 'catalog.photo_order_outdated' } }),
        );
      },
    );
  });
});

test('photos-remove', async ({ page }) => {
  const sent = recordRequests(page);

  await onPage(page, address, canvasBlack, async () => {
    const remove = page.getByRole('button', {
      name: t('photos.removeLabel', { name: nameOf(2, canvasBlack) }),
      exact: true,
    });
    await remove.click();
    const question = page.getByRole('alertdialog', { name: t('photos.removeTitle') });
    await expect(question.getByRole('img')).toBeVisible();
    await onWholePixel(page, question);
    await expect(page).toHaveScreenshot('photos-remove.png');

    await question.getByRole('button', { name: t('dialog.cancel') }).click();
    await expect(photo(page, 3)).toBeVisible();
    expect(sent.some((each) => each.startsWith('DELETE'))).toBe(false);

    await remove.click();
    await question.getByRole('button', { name: t('photos.remove') }).click();
    await expect(photo(page, 3)).toHaveCount(0);
    await expect(photo(page, 2)).toHaveAttribute('src', `/photos/${third}/360.jpg`);
    expect(sent).toContain(`DELETE ${route}/photos/${second}`);
    await expect(page.getByRole('heading', { name: canvasBlack, exact: true })).toBeFocused();
  });
});

test('photos-finger', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a finger, on the phone alone');
  const orders = recordOrders(page);

  await onPage(page, address, canvasBlack, async () => {
    const touch = await page.context().newCDPSession(page);
    const drag = async (from: { x: number; y: number }, to: { x: number; y: number }) => {
      await touch.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [from] });
      for (const part of [0.3, 0.6, 1]) {
        const point = { x: from.x + (to.x - from.x) * part, y: from.y + (to.y - from.y) * part };
        await touch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [point] });
      }
      await touch.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    };

    // On the photo itself a finger scrolls the page or does nothing; by its handle it drags.
    const to = await middleOf(page, 1);
    await drag(await middleOf(page, 2), to);
    expect(orders).toEqual([]);
    const box = (await handle(page, 2).boundingBox())!;
    await drag({ x: box.x + box.width / 2, y: box.y + box.height / 2 }, await middleOf(page, 1));
    await expect.poll(() => orders).toEqual([[second, first, third]]);
  });
});
