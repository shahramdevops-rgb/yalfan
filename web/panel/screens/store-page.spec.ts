import { expect, test, type Locator, type Page } from '@playwright/test';
import { maxPhotoBytes } from '../src/features/catalog/photos';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { focusAsDrawn, onPage, recordRequests } from './open';
import * as sample from './sample';

// Behaviour tests of the store's first page in the panel (task 11.4h, ADR 0087): a photo put in an empty place,
// chosen or dropped, another put over one that is there, each sent to its own place and said to be saved; a wrong
// one refused by its name with the one there left; two at once refused; one dropped on a photo asked about first;
// and one taken off after a question, the focus going to the empty place it left.

const address = '/store';
const [backpacks, handbags, , laptopBags] = sample.storePage.groups.map((group) => group.name) as [
  string,
  string,
  string,
  string,
];
const top = t('storePage.topPlace');
const sewing = t('storePage.sewing');

const photo = (page: Page, place: string) =>
  page.getByRole('img', { name: t('storePage.photoOf', { place }), exact: true });
const put = (page: Page, place: string) => page.getByLabel(t('storePage.putLabel', { place }), { exact: true });
const change = (page: Page, place: string) => page.getByLabel(t('storePage.changeLabel', { place }), { exact: true });
const picture = (name: string, size = 20) => ({ name, mimeType: 'image/jpeg', buffer: Buffer.alloc(size, 1) });

/** The photos sent, each by its place in the address and how it was sent. */
function recordPuts(page: Page): string[] {
  const sent: string[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT') {
      const { pathname, search } = new URL(request.url());
      sent.push(`${request.headers()['content-type']} ${pathname}${search}`);
    }
  });
  return sent;
}

/** Files dropped from the computer's own folder on a place, empty or not. */
async function dropOn(place: Locator, names: string[]) {
  const files = await place.evaluateHandle((_, all) => {
    const data = new DataTransfer();
    all.forEach((name) => data.items.add(new File(['x'], name, { type: 'image/jpeg' })));
    return data;
  }, names);
  await place.dispatchEvent('drop', { dataTransfer: files });
}

test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

test('store-page-put', async ({ page }) => {
  const sent = recordPuts(page);

  await onPage(page, address, backpacks, async () => {
    // Empty: what the store shows meanwhile is said under it.
    await expect(page.getByText(t('storePage.groupEmpty'), { exact: true })).toHaveCount(1);
    await expect(put(page, handbags)).toHaveAttribute('accept', 'image/jpeg,image/png,image/webp');
    await put(page, handbags).setInputFiles(picture('دستی.jpg'));
    await expect(photo(page, handbags)).toBeVisible();
    await expect(page.getByText(t('storePage.groupEmpty'), { exact: true })).toHaveCount(0);
    await expect(page.getByRole('status').filter({ hasText: t('photos.saved') })).toHaveCount(1);

    // Another over the one there, and a step's.
    const before = await photo(page, top).getAttribute('src');
    await change(page, top).setInputFiles(picture('بالا.jpg'));
    await expect(photo(page, top)).not.toHaveAttribute('src', before!);
    await put(page, sewing).setInputFiles(picture('دوخت.jpg'));
    await expect(photo(page, sewing)).toBeVisible();

    // Each says which photo it takes the place of, so another's put there since is not deleted unseen.
    const group = sample.storePage.groups[1]!.categoryId;
    expect(sent).toEqual([
      `application/octet-stream /panel/store-page/photos/group?categoryId=${group}`,
      `application/octet-stream /panel/store-page/photos/top?replaces=${sample.storePage.top!.id}`,
      'application/octet-stream /panel/store-page/photos/sewing',
    ]);
  });
});

test('store-page-drop', async ({ page }) => {
  const sent = recordPuts(page);

  await onPage(page, address, backpacks, async () => {
    // One place takes one photo: which of two is meant is not guessed.
    await dropOn(put(page, handbags), ['یک.jpg', 'دو.jpg']);
    await expect(page.getByText(t('storePage.oneEach'), { exact: true })).toBeVisible();
    await expect(photo(page, handbags)).toHaveCount(0);

    await dropOn(put(page, handbags), ['یک.jpg']);
    await expect(photo(page, handbags)).toBeVisible();
    await expect(page.getByText(t('storePage.oneEach'), { exact: true })).toHaveCount(0);

    // On a photo, which goes for good, a drop that missed its place is asked about first.
    const there = await photo(page, top).getAttribute('src');
    const asked = page.getByRole('alertdialog', { name: t('storePage.replaceTitle'), exact: true });
    await dropOn(change(page, top), ['سه.jpg']);
    await asked.getByRole('button', { name: t('dialog.cancel'), exact: true }).click();
    await expect(asked).toHaveCount(0);
    await expect(photo(page, top)).toHaveAttribute('src', there!);
    expect(sent).toHaveLength(1);

    await dropOn(change(page, top), ['سه.jpg']);
    await asked.getByRole('button', { name: t('storePage.change'), exact: true }).click();
    await expect(photo(page, top)).not.toHaveAttribute('src', there!);
    expect(sent).toHaveLength(2);
  });
});

test('store-page-one-group', async ({ page }) => {
  // One group alone is no choice, so the store's first page has none: said here, whether it has a photo or not.
  const one = { ...sample.storePage, groups: sample.storePage.groups.slice(0, 1) };
  await onPage(
    page,
    address,
    backpacks,
    async () => {
      await expect(photo(page, backpacks)).toBeVisible();
      await expect(page.getByText(t('storePage.groupAlone'), { exact: true })).toBeVisible();
    },
    async () => {
      await page.route('**/panel/store-page', (each) => each.fulfill({ json: one }));
    },
  );
});

test('store-page-refused', async ({ page }) => {
  const sent = recordPuts(page);
  const code = 'catalog.page_photo_put_meanwhile';

  await onPage(
    page,
    address,
    backpacks,
    async () => {
      const there = await photo(page, top).getAttribute('src');
      await change(page, top).setInputFiles(picture('فیلم.jpg', maxPhotoBytes + 1));
      const refused = (file: string, why: string) =>
        page.getByText(t('photos.refused', { file, message: errorMessage(why) }), { exact: true });
      await expect(refused('فیلم.jpg', 'catalog.photo_too_large')).toBeVisible();
      expect(sent).toEqual([]);

      // Another put one there in the same moment: said, and the page is read again.
      const read = recordRequests(page);
      await change(page, top).setInputFiles(picture('بالا.jpg'));
      await expect(refused('بالا.jpg', code)).toBeVisible();
      await expect.poll(() => read.filter((each) => each === 'GET /panel/store-page')).toHaveLength(1);
      await expect(photo(page, top)).toHaveAttribute('src', there!);
    },
    async () => {
      await page.route('**/panel/store-page/photos/top*', (each) => each.fulfill({ status: 409, json: { code } }));
    },
  );
});

test('store-page-remove', async ({ page }) => {
  const sent = recordRequests(page);

  await onPage(page, address, backpacks, async () => {
    const cross = page.getByRole('button', {
      name: t('photos.removeLabel', { name: t('storePage.photoOf', { place: top }) }),
      exact: true,
    });
    await cross.click();
    const asked = page.getByRole('alertdialog', { name: t('storePage.removeTitle'), exact: true });
    await expect(asked).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(asked).toHaveCount(0);
    await expect(photo(page, top)).toBeVisible();
    expect(sent.filter((each) => each.startsWith('DELETE'))).toEqual([]);

    await cross.click();
    const onTile = await focusAsDrawn(page, `input[aria-label="${t('storePage.putLabel', { place: top })}"]`);
    await asked.getByRole('button', { name: t('photos.remove'), exact: true }).click();
    await expect(photo(page, top)).toHaveCount(0);
    await expect(page.getByText(t('storePage.topEmpty'), { exact: true })).toBeVisible();
    await onTile();
    await expect(put(page, top)).toBeFocused();
    expect(sent.filter((each) => each.startsWith('DELETE'))).toEqual([
      `DELETE /panel/store-page/photos/${sample.storePage.top!.id}`,
    ]);
  });
});

test('store-page-remove-inactive', async ({ page }) => {
  await onPage(page, address, backpacks, async () => {
    // A group switched off is here only for its photo: with it the place goes too, and the focus to the card.
    const name = t('photos.removeLabel', { name: t('storePage.photoOf', { place: laptopBags }) });
    await page.getByRole('button', { name, exact: true }).click();
    await page
      .getByRole('alertdialog')
      .getByRole('button', { name: t('photos.remove'), exact: true })
      .click();
    await expect(page.getByRole('heading', { name: laptopBags, exact: true })).toHaveCount(0);
    await expect(page.getByRole('heading', { name: t('storePage.groups'), exact: true })).toBeFocused();
  });
});
