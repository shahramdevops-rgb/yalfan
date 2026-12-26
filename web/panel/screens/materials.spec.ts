import { expect, test, type Page } from '@playwright/test';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// The materials (6.1, ADR 0004): dozens typed one after another from the keyboard alone, and one put right on its
// own page. Behaviour without a picture, so one width is enough.

test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

const lining = sample.materialList[1]!;
/** Nothing was bought or counted of it yet, so its unit can still be changed (ADR 0004 point 23). */
const zip = sample.materialList[3]!;
const path = '/panel/inventory/materials';

/** The bodies of the writes to the materials, in the order they were sent. */
function recordWrites(page: Page): unknown[] {
  const bodies: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() !== 'GET' && new URL(request.url()).pathname.startsWith(path)) {
      bodies.push(request.postDataJSON());
    }
  });
  return bodies;
}

const chip = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

test('materials-keyboard', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, '/materials/new', t('newMaterial.title'), async () => {
    const name = page.getByLabel(t('newMaterial.name'));
    const save = page.getByRole('button', { name: t('newMaterial.save') });
    await expect(name).toBeFocused();
    await page.keyboard.type('سگک کمری');
    await page.keyboard.press('Enter');

    // The units are one field: Space picks one, Enter leaves them for the low level, which names the unit now.
    await expect(chip(page, t('unit.piece'))).toBeFocused();
    await page.keyboard.press('Space');
    await page.keyboard.press('Enter');
    await expect(page.getByLabel(t('newMaterial.lowLevelIn', { unit: t('unit.piece') }))).toBeFocused();
    await page.keyboard.type('150');
    await page.keyboard.press('Enter');
    await expect(save).toBeFocused();
    expect(sent).toEqual([]);
    await page.keyboard.press('Enter');

    // Saved, it empties the form for the next one, whose unit is as it was.
    await expect(page.getByText(t('newMaterial.saved', { name: 'سگک کمری' }))).toBeVisible();
    await expect(name).toBeFocused();
    await expect(name).toHaveValue('');
    await expect(chip(page, t('unit.piece'))).toHaveAttribute('aria-pressed', 'true');
    await page.keyboard.type('آویز چرمی');
    for (let press = 0; press < 4; press++) {
      await page.keyboard.press('Enter');
    }

    await expect(page.getByText(t('newMaterial.saved', { name: 'آویز چرمی' }))).toBeVisible();
    expect(sent).toEqual([
      { name: 'سگک کمری', unit: 'piece', lowLevel: 150 },
      { name: 'آویز چرمی', unit: 'piece', lowLevel: null },
    ]);
  });
});

test('materials-refused', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, '/materials/new', t('newMaterial.title'), async () => {
    const name = page.getByLabel(t('newMaterial.name'));
    const save = page.getByRole('button', { name: t('newMaterial.save') });

    // No unit is given beforehand, so forgetting it is said, and nothing is sent.
    await name.fill(lining.name);
    await save.click();
    await expect(chip(page, t('unit.piece'))).toBeFocused();
    expect(sent).toEqual([]);

    // Half a piece is refused before it is sent; as metres it goes, and the name taken is said at the name.
    await chip(page, t('unit.piece')).click();
    const level = page.getByLabel(t('newMaterial.lowLevelIn', { unit: t('unit.piece') }));
    await level.fill('2.5');
    await save.click();
    await expect(page.getByText(t('materials.amountWhole', { unit: t('unit.piece') }))).toBeVisible();
    await expect(level).toBeFocused();
    expect(sent).toEqual([]);

    await chip(page, t('unit.metre')).click();
    await save.click();
    await expect(name).toBeFocused();
    await expect(name).toHaveAttribute('aria-invalid', 'true');
    await expect(name).toHaveValue(lining.name);
    expect(sent).toEqual([{ name: lining.name, unit: 'metre', lowLevel: 2.5 }]);
  });
});

test('materials-page', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, `/materials/${zip.id}`, zip.name, async () => {
    // The low level is typed where it stands, and emptied to take it off.
    const level = page.getByRole('group', { name: t('materials.lowLevel') });
    // What is no number is refused, and never read as an empty box, which would take the warning off.
    await level.getByRole('button').click();
    await level.getByRole('textbox').fill('بیست');
    await page.keyboard.press('Enter');
    await expect(level.getByText(t('materials.amountUnread'))).toBeVisible();
    expect(sent).toEqual([]);
    await level.getByRole('textbox').fill('20/25');
    await page.keyboard.press('Enter');
    await expect(level.getByRole('button')).toHaveText(
      t('materials.amount', { amount: '۲۰٫۲۵', unit: t('unit.metre') }),
    );

    // A unit the level is too fine for is refused, and the sentence goes with the level that caused it.
    await page.route(`**${path}/${zip.id}`, (route) =>
      route.request().method() === 'PUT' && (route.request().postDataJSON() as { unit: string }).unit === 'pack'
        ? route.fulfill({
            status: 400,
            json: { code: 'validation.failed', errors: [{ field: 'lowLevel', code: 'quantity.too_precise' }] },
          })
        : route.fallback(),
    );
    const unitRefused = page.getByText(t('materials.unitRefused', { unit: t('unit.pack') }));
    await chip(page, t('unit.pack')).click();
    await expect(unitRefused).toBeVisible();
    await expect(chip(page, t('unit.metre'))).toHaveAttribute('aria-pressed', 'true');

    await level.getByRole('button').click();
    await level.getByRole('textbox').fill('');
    await page.keyboard.press('Enter');
    await expect(level.getByRole('button')).toHaveText(t('materials.lowLevelEmpty'));
    await expect(unitRefused).toHaveCount(0);

    await chip(page, t('unit.roll')).click();
    await expect(chip(page, t('unit.roll'))).toHaveAttribute('aria-pressed', 'true');
    expect(sent).toEqual([
      { name: zip.name, unit: 'metre', lowLevel: 20.25 },
      { name: zip.name, unit: 'pack', lowLevel: 20.25 },
      { name: zip.name, unit: 'metre', lowLevel: null },
      { name: zip.name, unit: 'roll', lowLevel: null },
    ]);
  });
});
