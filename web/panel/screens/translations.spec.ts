import { expect, test, type Page } from '@playwright/test';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the store's Arabic and English texts (ADR 0084): a line for each language on a model's
// page, opened by a tap, its texts typed together; a size another model has named offered; a refusal shown at
// its box. And a fabric's names, each edited where it stands in its list.

const { model } = sample;
const address = `/models/${model.id}`;
const [small, large] = model.sizes as [(typeof model.sizes)[0], (typeof model.sizes)[0]];
const [english, arabic] = [t('language.en'), t('language.ar')];

const group = (page: Page) => page.getByRole('group', { name: t('translations.label') });
const line = (page: Page, language: string) =>
  group(page).getByRole('button', { name: new RegExp(t('translations.change', { name: model.name, language })) });
const form = (page: Page, language: string) =>
  page.getByRole('form', { name: t('translations.form.title', { name: model.name, language }) });
const nameLabel = t('translations.form.name', { name: model.name });
const descriptionLabel = t('translations.form.description', { text: model.description! });
const sizeLabel = (size: { name: string }) => t('translations.form.size', { name: size.name });

/** The texts sent, each with the address it was sent to. */
function recordTexts(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().includes('/translations/')) {
      sent.push([new URL(request.url()).pathname.split('/translations/')[1], request.postDataJSON()]);
    }
  });
  return sent;
}

test('translations-form', async ({ page }) => {
  const sent = recordTexts(page);
  await onPage(page, address, model.name, async () => {
    await expect(line(page, english)).toContainText('City Backpack');
    await expect(line(page, english)).toContainText(t('translations.partly'));
    await expect(line(page, arabic)).toContainText(t('translations.none'));

    await line(page, english).click();
    const boxes = form(page, english);
    await expect(boxes.getByLabel(nameLabel)).toBeFocused();
    await expect(boxes.getByLabel(nameLabel)).toHaveValue('City Backpack');

    // Its own name stands, whatever another model calls that size; one with none is offered the other's.
    await expect(boxes.getByLabel(sizeLabel(small))).toHaveValue('Small');
    await expect(boxes.getByLabel(sizeLabel(large))).toHaveValue('Large');
    await expect(boxes.getByText(t('translations.form.offered'))).toHaveCount(1);
    await page.evaluate(() => document.fonts.ready);
    await expect(boxes).toHaveScreenshot('translations-form.png');

    await boxes.getByLabel(descriptionLabel).fill('A light backpack.');
    await boxes.getByRole('button', { name: t('translations.form.save') }).click();
    await expect(boxes).toHaveCount(0);
    await expect(line(page, english)).toBeFocused();
    await expect(line(page, english)).not.toContainText(t('translations.partly'));
    expect(sent).toEqual([
      [
        'en',
        {
          name: 'City Backpack',
          description: 'A light backpack.',
          sizes: [
            { id: small.id, name: 'Small' },
            { id: large.id, name: 'Large' },
          ],
        },
      ],
    ]);

    // Nothing changed now, nothing sent.
    await line(page, english).click();
    await boxes.getByRole('button', { name: t('translations.form.save') }).click();
    await expect(boxes).toHaveCount(0);
    expect(sent).toHaveLength(1);
  });
});

test('translations-keyboard', async ({ page }) => {
  const sent = recordTexts(page);
  await onPage(page, address, model.name, async () => {
    // Escape leaves the form with nothing kept of it.
    await line(page, arabic).click();
    const boxes = form(page, arabic);
    await expect(boxes.getByLabel(nameLabel)).toBeFocused();
    await page.keyboard.type('حقيبة');
    await page.keyboard.press('Escape');
    await expect(boxes).toHaveCount(0);
    await expect(line(page, arabic)).toBeFocused();
    expect(sent).toEqual([]);

    // Enter opens it and moves on from the name; the sizes no model has named in Arabic are empty.
    await page.keyboard.press('Enter');
    await expect(boxes.getByLabel(nameLabel)).toHaveValue('');
    await expect(boxes.getByLabel(sizeLabel(large))).toHaveValue('');
    await page.keyboard.type('حقيبة ظهر');
    await page.keyboard.press('Enter');
    await expect(boxes.getByLabel(descriptionLabel)).toBeFocused();
    await boxes.getByRole('button', { name: t('translations.form.save') }).click();
    await expect(line(page, arabic)).toContainText('حقيبة ظهر');
    await expect(line(page, arabic).locator('[lang="ar"]')).toHaveAttribute('dir', 'rtl');
  });
});

test('translations-refused', async ({ page }) => {
  const refusals = [
    {
      status: 400,
      json: {
        code: 'errors.validation',
        errors: [
          { field: 'name', code: 'catalog.text_not_english' },
          { field: 'sizes[1].name', code: 'catalog.text_not_english' },
        ],
      },
    },
    { status: 409, json: { code: 'catalog.name_taken' } },
    { status: 400, json: { code: 'catalog.size_name_duplicate' } },
  ];
  await onPage(
    page,
    address,
    model.name,
    async () => {
      await line(page, english).click();
      const boxes = form(page, english);
      const save = boxes.getByRole('button', { name: t('translations.form.save') });

      // At each box it names, the first of them focused, and gone from a box once it is typed in again.
      await boxes.getByLabel(nameLabel).fill('کوله');
      await save.click();
      await expect(boxes.getByText(errorMessage('catalog.text_not_english'))).toHaveCount(2);
      await expect(boxes.getByLabel(nameLabel)).toBeFocused();
      await boxes.getByLabel(nameLabel).fill('Tote');
      await expect(boxes.getByText(errorMessage('catalog.text_not_english'))).toHaveCount(1);

      // Another model's name is the name's; what names no box stands over the buttons.
      await save.click();
      await expect(boxes.getByText(errorMessage('catalog.name_taken'))).toBeVisible();
      await expect(boxes.getByLabel(nameLabel)).toHaveAttribute('aria-invalid', 'true');
      await save.click();
      await expect(boxes.getByText(errorMessage('catalog.size_name_duplicate'))).toBeVisible();
      await expect(boxes.getByLabel(nameLabel)).toHaveValue('Tote');
    },
    async () => {
      await page.route('**/translations/en', (route) =>
        route.request().method() === 'PUT' && refusals.length > 0 ? route.fulfill(refusals.shift()) : route.fallback(),
      );
    },
  );
});

test('translations-list', async ({ page }) => {
  const sent = recordTexts(page);
  const cotton = sample.fabrics.find((fabric) => fabric.name === 'کتان')!;
  await onPage(page, '/lists/fabrics', cotton.name, async () => {
    const nameIn = (language: string) =>
      page.getByRole('group', { name: t('lists.nameIn', { language, name: cotton.name }) });
    const field = nameIn(english).getByRole('textbox');

    // Another fabric's name is refused where it was typed, and stays to be put right.
    await nameIn(english)
      .getByRole('button', { name: t('lists.nameInEmpty') })
      .click();
    await field.fill('Canvas');
    await field.press('Enter');
    await expect(nameIn(english).getByText(errorMessage('catalog.name_taken'))).toBeVisible();
    await expect(field).toHaveAttribute('dir', 'ltr');
    await field.fill('Cotton');
    await field.press('Enter');
    await expect(nameIn(english).getByRole('button')).toHaveText('Cotton');

    // Emptied, it is taken off.
    await nameIn(english).getByRole('button').click();
    await field.fill('');
    await field.press('Enter');
    await expect(nameIn(english).getByRole('button')).toHaveText(t('lists.nameInEmpty'));
    expect(sent).toEqual([
      ['en', { name: 'Canvas' }],
      ['en', { name: 'Cotton' }],
      ['en', { name: '' }],
    ]);
  });
});
