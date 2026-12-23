import { expect, test, type Page } from '@playwright/test';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { maxPhotoBytes } from '../src/features/catalog/photos';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, onWholePixel, recordRequests } from './open';
import * as sample from './sample';

// Behaviour tests of a model's place in the store (ADR 0067, task 11.4i): its switch; a new bag made by
// its photos, several at once, a wrong one refused by its name without stopping the others; photos added
// to a bag, chosen or dropped from the computer; dragged into order with the mouse, a finger and the
// keyboard, and put back when the API refuses; the bag's fabric, one of the list, a new one or none; its
// colours put right, three at most (11.4j); the photos said to be on their way, then saved, the browser asking
// before the page is left meanwhile; and photos taken off after a question, the last taking its bag with it.

const address = `/models/${sample.model.id}`;
const route = `/panel/catalog/products/${sample.model.id}`;
const [firstBag, secondBag] = sample.patterns as [(typeof sample.patterns)[0], (typeof sample.patterns)[0]];
const [first, second, third] = firstBag.photos.map((photo) => photo.id) as [string, string, string];

const bagName = (number: number) => t('patterns.name', { number: toPersianDigits(String(number)) });
const strip = (page: Page, bag: number) => page.getByRole('region', { name: bagName(bag), exact: true });
const nameOf = (number: number, bag: number) =>
  t('photos.name', { number: toPersianDigits(String(number)), pattern: bagName(bag) });
const photo = (page: Page, number: number, bag = 1) =>
  strip(page, bag).getByRole('img', { name: nameOf(number, bag), exact: true });
const handle = (page: Page, number: number) =>
  page.getByRole('button', { name: t('sortable.gridHandle', { name: nameOf(number, 1) }), exact: true });
const fabricChip = (page: Page, bag: number, name: string) =>
  page
    .getByRole('group', { name: t('patterns.fabricLabel', { name: bagName(bag) }), exact: true })
    .getByRole('button', { name, exact: true });
const colour = (page: Page, bag: number, code: string) =>
  page
    .getByRole('group', { name: t('patterns.coloursLabel', { name: bagName(bag) }), exact: true })
    .getByRole('button', { name: t(`colourFamily.${code}` as Parameters<typeof t>[0]), exact: true });
const picture = (name: string, size = 20) => ({ name, mimeType: 'image/jpeg', buffer: Buffer.alloc(size, 1) });

/** Whether leaving the page now would make the browser ask first. */
const asksBeforeLeaving = (page: Page) =>
  page.evaluate(() => {
    const leaving = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(leaving);
    return leaving.defaultPrevented;
  });

/** The orders sent for a bag's photos, as the ids in each. */
function recordOrders(page: Page): string[][] {
  const orders: string[][] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/photos/order')) {
      orders.push((request.postDataJSON() as { photoIds: string[] }).photoIds);
    }
  });
  return orders;
}

/** The colours sent for a bag, in turn. */
function recordColours(page: Page): string[][] {
  const sent: string[][] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/colours')) {
      sent.push((request.postDataJSON() as { colours: string[] }).colours);
    }
  });
  return sent;
}

/** The fabrics sent for a bag, in turn. */
function recordFabrics(page: Page): (string | null)[] {
  const sent: (string | null)[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/fabric')) {
      sent.push((request.postDataJSON() as { fabricId: string | null }).fabricId);
    }
  });
  return sent;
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

    await onPage(page, address, bagName(1), async () => {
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

  test('patterns-new', async ({ page }) => {
    const sentTo: string[] = [];
    const answers = [422, 200, 200];

    await onPage(
      page,
      address,
      bagName(1),
      async () => {
        const add = page.getByLabel(t('patterns.newLabel'), { exact: true });
        await expect(add).toHaveAttribute('accept', 'image/jpeg,image/png,image/webp');
        await add.setInputFiles([
          picture('خراب.jpg'),
          picture('جلو.jpg'),
          picture('فیلم.jpg', maxPhotoBytes + 1),
          picture('پشت.jpg'),
        ]);

        // The first good one made the third bag and the next joined it, the first its main photo; the
        // other two are named.
        await expect(photo(page, 2, 3)).toBeVisible();
        await expect(strip(page, 3).getByText(t('photos.first'), { exact: true })).toHaveCount(1);
        await expect(page.getByText(t('photos.sending'))).toHaveCount(0);
        const refused = (file: string, code: string) =>
          page.getByText(t('photos.refused', { file, message: errorMessage(code) }), { exact: true });
        await expect(refused('خراب.jpg', 'catalog.photo_unreadable')).toBeVisible();
        await expect(refused('فیلم.jpg', 'catalog.photo_too_large')).toBeVisible();
        await expect(strip(page, 3).getByText(toPersianDigits(`${sample.model.number}-3`))).toBeVisible();

        // The one too heavy was never sent; each went as a file, the refused one making no bag.
        const made = sentTo.at(-1)!;
        expect(sentTo).toEqual([
          `application/octet-stream ${route}/patterns`,
          `application/octet-stream ${route}/patterns`,
          made,
        ]);
        expect(made).toMatch(new RegExp(`^application/octet-stream ${route}/patterns/[0-9a-f-]{36}/photos$`));
        await expect(photo(page, 3, 1)).toBeVisible();
        await expect(photo(page, 2, 2)).toHaveCount(0);
      },
      async () => {
        await page.route(new RegExp(`${route}/patterns(/[^/]+/photos)?$`), async (each) => {
          const request = each.request();
          if (request.method() !== 'POST') {
            return each.fallback();
          }
          sentTo.push(`${request.headers()['content-type']} ${new URL(request.url()).pathname}`);
          await (answers.shift() === 422
            ? each.fulfill({ status: 422, json: { code: 'catalog.photo_unreadable' } })
            : each.fallback());
        });
      },
    );
  });

  test('photos-choose', async ({ page }) => {
    const sent = recordRequests(page);

    await onPage(page, address, bagName(1), async () => {
      await page
        .getByLabel(t('photos.addLabel', { pattern: bagName(2) }), { exact: true })
        .setInputFiles([picture('بغل.jpg')]);

      await expect(photo(page, 2, 2)).toBeVisible();
      expect(sent).toContain(`POST ${route}/patterns/${secondBag.id}/photos`);
    });
  });

  test('photos-saved', async ({ page }) => {
    let answer: () => void = () => undefined;
    const held = new Promise<void>((resolve) => (answer = resolve));

    await onPage(
      page,
      address,
      bagName(1),
      async () => {
        const bag = strip(page, 2);
        await expect(bag.getByRole('status').filter({ hasText: t('photos.saved') })).toHaveCount(0);
        expect(await asksBeforeLeaving(page)).toBe(false);

        await page
          .getByLabel(t('photos.addLabel', { pattern: bagName(2) }), { exact: true })
          .setInputFiles([picture('بغل.jpg'), picture('پشت.jpg')]);

        // On their way: said, and the browser asks before the page is closed or reloaded.
        await expect(
          bag.getByText(t('photos.onTheWay', { count: toPersianDigits('2') }), { exact: true }),
        ).toBeVisible();
        expect(await asksBeforeLeaving(page)).toBe(true);

        answer();
        await expect(photo(page, 3, 2)).toBeVisible();
        await expect(bag.getByRole('status').filter({ hasText: t('photos.saved') })).toHaveCount(1);
        await expect(bag.getByText(t('photos.saved'), { exact: true })).toHaveCount(2);
        expect(await asksBeforeLeaving(page)).toBe(false);
      },
      async () => {
        await page.route(new RegExp(`${route}/patterns/[^/]+/photos$`), async (each) => {
          await held;
          await each.fallback();
        });
      },
    );
  });

  test('photos-drop', async ({ page }) => {
    await onPage(page, address, bagName(1), async () => {
      const files = await page.evaluateHandle(() => {
        const data = new DataTransfer();
        data.items.add(new File(['x'], 'bag.jpg', { type: 'image/jpeg' }));
        return data;
      });
      const bag = strip(page, 2);
      await bag.dispatchEvent('dragover', { dataTransfer: files });
      await bag.dispatchEvent('drop', { dataTransfer: files });
      await expect(photo(page, 2, 2)).toBeVisible();

      // Dropped beside its place, a file does nothing: the browser would open it over the panel.
      const heading = page.getByRole('heading', { name: t('store.title'), exact: true });
      const kept = await heading.evaluate(
        (element, dataTransfer) =>
          !element.dispatchEvent(new DragEvent('drop', { dataTransfer, bubbles: true, cancelable: true })),
        files,
      );
      expect(kept).toBe(true);
      await expect(photo(page, 3, 2)).toHaveCount(0);
    });
  });

  test('photos-drag', async ({ page }) => {
    const orders = recordOrders(page);

    await onPage(page, address, bagName(1), async () => {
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
      bagName(1),
      async () => {
        await handle(page, 1).focus();
        await page.keyboard.press('ArrowLeft');
        await expect(page.getByText(errorMessage('catalog.photo_order_outdated'))).toBeVisible();
        await expect(photo(page, 1)).toHaveAttribute('src', `/photos/${first}/360.jpg`);
      },
      async () => {
        await page.route(`**${route}/patterns/${firstBag.id}/photos/order`, (each) =>
          each.fulfill({ status: 409, json: { code: 'catalog.photo_order_outdated' } }),
        );
      },
    );
  });

  test('pattern-fabric', async ({ page }) => {
    const fabrics = recordFabrics(page);
    const canvas = sample.fabrics[0]!;

    await onPage(page, address, bagName(1), async () => {
      // Said by pressing one, taken off by pressing it again; a switched-off one is not offered.
      await expect(fabricChip(page, 1, canvas.name)).toHaveAttribute('aria-pressed', 'true');
      await expect(fabricChip(page, 2, 'مخمل')).toHaveCount(0);
      await fabricChip(page, 2, canvas.name).click();
      await expect(fabricChip(page, 2, canvas.name)).toHaveAttribute('aria-pressed', 'true');
      await fabricChip(page, 2, canvas.name).click();
      await expect(fabricChip(page, 2, canvas.name)).toHaveAttribute('aria-pressed', 'false');

      // One not on the list yet is added there, for every bag, and said for this one.
      const bag = strip(page, 2);
      await bag.getByRole('button', { name: t('patterns.addFabric'), exact: true }).click();
      const field = bag.getByLabel(t('patterns.newFabricLabel'), { exact: true });
      await expect(field).toBeFocused();
      await field.fill('جیر');
      await field.press('Enter');
      await expect(fabricChip(page, 2, 'جیر')).toHaveAttribute('aria-pressed', 'true');
      await expect(fabricChip(page, 1, 'جیر')).toHaveAttribute('aria-pressed', 'false');
      expect(fabrics).toEqual([canvas.id, null, sample.newFabric('جیر').id]);
    });
  });
});

test.describe("a bag's colours", () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('pattern-colours', async ({ page }) => {
    const sent = recordColours(page);
    let refuse = false;

    await onPage(
      page,
      address,
      bagName(1),
      async () => {
        const bag = strip(page, 1);
        // The guess of its first photo, ticked and said to be one; the second bag's put right before.
        await expect(colour(page, 1, 'navy')).toHaveAttribute('aria-pressed', 'true');
        await expect(colour(page, 1, 'pink')).toHaveAttribute('aria-pressed', 'true');
        await expect(colour(page, 1, 'cream')).toHaveAttribute('aria-pressed', 'false');
        await expect(bag.getByText(t('patterns.coloursGuessed'), { exact: true })).toBeVisible();
        await expect(strip(page, 2).getByText(t('patterns.coloursChosen'), { exact: true })).toBeVisible();

        // Tapped where it is wrong: taken off, two added after the one kept; the fourth cannot be.
        await colour(page, 1, 'navy').click();
        await expect(colour(page, 1, 'navy')).toHaveAttribute('aria-pressed', 'false');
        await expect(bag.getByText(t('patterns.coloursChosen'), { exact: true })).toBeVisible();
        await colour(page, 1, 'yellow').click();
        await colour(page, 1, 'red').click();
        await expect(colour(page, 1, 'red')).toHaveAttribute('aria-pressed', 'true');
        await expect(colour(page, 1, 'navy')).toBeDisabled();
        await expect(colour(page, 1, 'yellow')).toBeEnabled();
        await expect(bag.getByText(t('patterns.coloursFull'), { exact: false })).toBeVisible();
        expect(sent).toEqual([['pink'], ['pink', 'yellow'], ['pink', 'yellow', 'red']]);

        // Refused by the API: said, and what the API has shown again.
        refuse = true;
        await colour(page, 1, 'red').click();
        await expect(bag.getByText(errorMessage('catalog.pattern_not_found'), { exact: true })).toBeVisible();
        await expect(colour(page, 1, 'red')).toHaveAttribute('aria-pressed', 'true');
      },
      async () => {
        await page.route(new RegExp(`${route}/patterns/[^/]+/colours$`), async (each) => {
          await (refuse ? each.fulfill({ status: 404, json: { code: 'catalog.pattern_not_found' } }) : each.fallback());
        });
      },
    );
  });
});

test('photos-remove', async ({ page }) => {
  const sent = recordRequests(page);

  await onPage(page, address, bagName(1), async () => {
    const remove = page.getByRole('button', { name: t('photos.removeLabel', { name: nameOf(2, 1) }), exact: true });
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
    await expect(page.getByRole('heading', { name: bagName(1), exact: true })).toBeFocused();

    // The last photo of a bag takes the bag with it, which the question says.
    await page.getByRole('button', { name: t('photos.removeLabel', { name: nameOf(1, 2) }), exact: true }).click();
    await expect(question.getByText(t('photos.removeLastBody', { pattern: bagName(2) }))).toBeVisible();
    await question.getByRole('button', { name: t('photos.remove') }).click();
    await expect(strip(page, 2)).toHaveCount(0);
    await expect(page.getByLabel(t('patterns.newLabel'), { exact: true })).toBeFocused();
  });
});

test('photos-finger', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a finger, on the phone alone');
  const orders = recordOrders(page);

  await onPage(page, address, bagName(1), async () => {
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
