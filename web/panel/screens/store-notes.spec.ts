import { expect, test, type Page } from '@playwright/test';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the workshop's texts on every bag's page (task 11.5e, ADR 0095): each shown as the store has it and
// opened by a tap into its three languages; only a language that was changed sent, since another may have written the
// others meanwhile; one emptied taken off; a refusal shown at its box; Escape leaving it as it was.

const address = '/store';
const shown = sample.storePage.groups[0]!.name;
const { care, delivery } = sample.storePage.notes;
const [persian, arabic, english] = [t('language.fa'), t('language.ar'), t('language.en')];

type Kind = 'care' | 'delivery' | 'returns';
const change = (kind: Kind) => t('storeNotes.change', { note: t(`storeNotes.${kind}`) });
const line = (page: Page, kind: Kind) => page.getByTitle(change(kind), { exact: true });
const form = (page: Page, kind: Kind) => page.getByRole('form', { name: change(kind), exact: true });
const box = (page: Page, kind: Kind, language: string) => form(page, kind).getByLabel(language, { exact: true });
const save = (page: Page, kind: Kind) =>
  form(page, kind)
    .getByRole('button', { name: t('translations.form.save') })
    .click();

/** The texts sent, each with the one it was sent for. */
function recordNotes(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().includes('/notes/')) {
      sent.push([new URL(request.url()).pathname.split('/notes/')[1], request.postDataJSON()]);
    }
  });
  return sent;
}

test('store-notes-form', async ({ page }) => {
  const sent = recordNotes(page);
  await onPage(page, address, shown, async () => {
    // Each as the store has it: whole, without its English, and not there.
    await expect(line(page, 'care')).toContainText('در سایه و هوای آزاد');
    await expect(line(page, 'care')).not.toContainText(t('storeNotes.missing', { languages: '' }).trim());
    await expect(line(page, 'delivery')).toContainText(t('storeNotes.missing', { languages: english }));
    await expect(line(page, 'returns')).toContainText(t('storeNotes.none'));

    await line(page, 'delivery').click();
    await expect(box(page, 'delivery', persian)).toBeFocused();
    await expect(box(page, 'delivery', persian)).toHaveValue(delivery.fa!);
    await expect(box(page, 'delivery', arabic)).toHaveValue(delivery.ar!);
    await page.evaluate(() => document.fonts.ready);
    await expect(form(page, 'delivery')).toHaveScreenshot('store-notes-form.png');

    // Enter starts a new line in a text; only the language written is sent.
    await box(page, 'delivery', english).pressSequentially('By post.');
    await page.keyboard.press('Enter');
    await box(page, 'delivery', english).pressSequentially('You pay for it.');
    await save(page, 'delivery');
    await expect(form(page, 'delivery')).toHaveCount(0);
    await expect(line(page, 'delivery')).toBeFocused();
    await expect(line(page, 'delivery')).not.toContainText(t('storeNotes.missing', { languages: english }));
    expect(sent).toEqual([['delivery', { fa: null, ar: null, en: 'By post.\nYou pay for it.' }]]);

    // Nothing changed now, nothing sent.
    await line(page, 'delivery').click();
    await save(page, 'delivery');
    await expect(form(page, 'delivery')).toHaveCount(0);
    expect(sent).toHaveLength(1);
  });
});

test('store-notes-taken-off', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordNotes(page);
  await onPage(page, address, shown, async () => {
    // Escape leaves it as it was.
    await line(page, 'care').click();
    await box(page, 'care', persian).fill('');
    await page.keyboard.press('Escape');
    await expect(form(page, 'care')).toHaveCount(0);
    await expect(line(page, 'care')).toBeFocused();
    await expect(line(page, 'care')).toContainText(care.fa!.split('\n')[0]!);
    expect(sent).toEqual([]);

    // The Persian alone taken off: the store still has it in the others, and the line says so.
    await line(page, 'care').click();
    await box(page, 'care', persian).fill('');
    await save(page, 'care');
    const others = `${arabic}${t('storeNotes.and')}${english}`;
    await expect(line(page, 'care')).toContainText(t('storeNotes.noPersian', { languages: others }));

    await line(page, 'care').click();
    await box(page, 'care', arabic).fill('');
    await box(page, 'care', english).fill(' ');
    await save(page, 'care');
    await expect(line(page, 'care')).toContainText(t('storeNotes.none'));
    expect(sent).toEqual([
      ['care', { fa: '', ar: null, en: null }],
      ['care', { fa: null, ar: '', en: ' ' }],
    ]);
  });
});

test('store-notes-refused', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const code = 'catalog.text_not_english';
  await onPage(
    page,
    address,
    shown,
    async () => {
      await line(page, 'returns').click();
      await box(page, 'returns', english).fill('پس می‌گیریم.');
      await save(page, 'returns');
      await expect(form(page, 'returns').getByText(errorMessage(code), { exact: true })).toBeVisible();
      await expect(box(page, 'returns', english)).toBeFocused();
      await expect(box(page, 'returns', english)).toHaveValue('پس می‌گیریم.');
      await box(page, 'returns', english).fill('We take it back.');
      await expect(form(page, 'returns').getByText(errorMessage(code), { exact: true })).toHaveCount(0);
    },
    async () => {
      await page.route('**/panel/store-page/notes/returns', (each) =>
        each.fulfill({ status: 400, json: { code: 'validation.failed', errors: [{ field: 'en', code }] } }),
      );
    },
  );
});

test('store-notes-changed-meanwhile', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const code = 'catalog.store_note_changed';
  const others = 'By courier.';
  let saved = false;
  await onPage(
    page,
    address,
    shown,
    async () => {
      // Another wrote the English in the same moment: said, what was typed stays, and closing it shows the other's.
      await line(page, 'delivery').click();
      await box(page, 'delivery', english).fill('By post.');
      await save(page, 'delivery');
      await expect(form(page, 'delivery').getByText(errorMessage(code), { exact: true })).toBeVisible();
      await expect(box(page, 'delivery', english)).toHaveValue('By post.');
      await form(page, 'delivery')
        .getByRole('button', { name: t('translations.form.cancel') })
        .click();
      await expect(form(page, 'delivery')).toHaveCount(0);
      await expect(line(page, 'delivery')).not.toContainText(t('storeNotes.missing', { languages: english }));
      await line(page, 'delivery').click();
      await expect(box(page, 'delivery', english)).toHaveValue(others);
    },
    async () => {
      await page.route('**/panel/store-page/notes/delivery', (each) => {
        saved = true;
        return each.fulfill({ status: 409, json: { code } });
      });
      const { notes, ...rest } = sample.storePage;
      await page.route('**/panel/store-page', (each) =>
        each.fulfill({
          json: saved ? { ...rest, notes: { ...notes, delivery: { ...delivery, en: others } } } : sample.storePage,
        }),
      );
    },
  );
});
