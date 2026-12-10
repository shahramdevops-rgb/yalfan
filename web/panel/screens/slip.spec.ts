import { expect, test, type Page } from '@playwright/test';
import { issuedAddress } from '../src/features/production/issueSteps';
import { workOrderAddress } from '../src/features/production/receiveSteps';
import { formatRial } from '@yalfan/shared/format/money';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the work order's slip (task 2.9d, ADR 0003 points 23 to 27): the paper, from the
// two pages that print it, and when there is none. The names are one word each, which is how
// scripts/check.ps1 names a failed one.

const { workOrder, issuedWorkOrder } = sample;
const page31 = workOrderAddress(workOrder.id);
const title31 = t('workOrder.title', { number: '۳۱' });
const issuedPage = issuedAddress(issuedWorkOrder.contractor.id, issuedWorkOrder.id);
const issuedTitle = t('issue.doneTitle', { number: '۳۲' });

const printButton = (page: Page) => page.getByRole('button', { name: t('slip.print') });
const sheet = (page: Page) => page.locator('.print-sheet');

/** Counts how often the page asks the browser to print, in place of its dialog. */
const countPrints = (page: Page) =>
  page.addInitScript(() => {
    Object.assign(window, { prints: 0, print: () => Object.assign(window, { prints: prints(window) + 1 }) });
    function prints(of: object) {
      return (of as { prints: number }).prints;
    }
  });
const prints = (page: Page) => page.evaluate(() => (window as unknown as { prints: number }).prints);

/** Answers the work order as something else: settled, cancelled, with the longest names. */
async function answer(page: Page, of: typeof workOrder, change: Partial<typeof workOrder>) {
  await page.route(`**/panel/production/work-orders/${of.id}`, (route) =>
    route.fulfill({ json: { ...of, ...change } }),
  );
}

/** How many pages it prints on, and their size in millimetres. */
async function paper(page: Page) {
  const pdf = (await page.pdf({ preferCSSPageSize: true })).toString('latin1');
  const boxes = [...pdf.matchAll(/\/MediaBox\s*\[\s*0 0 ([\d.]+) ([\d.]+)\s*\]/g)];
  const mm = (points: string | undefined) => Math.round((Number(points) * 25.4) / 72);
  return {
    pages: [...pdf.matchAll(/\/Type\s*\/Page\b/g)].length,
    sizes: boxes.map((box) => [mm(box[1]), mm(box[2])]),
  };
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'the paper does not depend on the screen: one width is enough');

  test('slip', async ({ page }) => {
    await onPage(page, issuedPage, issuedTitle, async () => {
      await expect(sheet(page)).toBeHidden();

      // The sheet alone, at the width of an A5: nothing of the panel, not even what was open on it.
      await page.setViewportSize({ width: 559, height: 794 });
      await page.emulateMedia({ media: 'print' });
      await expect(page.locator('#root')).toBeHidden();
      await expect(sheet(page)).toBeVisible();
      await expect(sheet(page).getByText(issuedWorkOrder.contractor.fullName)).toBeVisible();
      await expect(sheet(page).getByText(formatRial(issuedWorkOrder.rate))).toBeVisible();
      await expect(page).toHaveScreenshot('slip.png');

      expect(await paper(page)).toEqual({ pages: 1, sizes: [[148, 210]] });
    });
  });

  test('slip-issued', async ({ page }) => {
    await countPrints(page);
    await onPage(page, issuedPage, issuedTitle, async () => {
      // Printing is optional: nothing prints by itself, and the focus is where the next job is.
      await expect(
        page.getByRole('link', { name: t('issue.another', { name: issuedWorkOrder.contractor.fullName }) }),
      ).toBeFocused();
      expect(await prints(page)).toBe(0);

      await page.keyboard.press('Tab');
      await page.keyboard.press('Tab');
      await expect(printButton(page)).toBeFocused();
      await page.keyboard.press('Enter');
      expect(await prints(page)).toBe(1);
      await expect(printButton(page)).toBeFocused();
    });
  });

  test('slip-moved', async ({ page }) => {
    await countPrints(page);
    await onPage(page, page31, title31, async () => {
      await printButton(page).click();
      expect(await prints(page)).toBe(1);

      // Ten pieces were moved away: the paper says what is still to come back.
      await page.emulateMedia({ media: 'print' });
      const count = t('slip.takenBack', { taken: '۱۰', given: '۹۰' });
      await expect(sheet(page).getByText(count)).toBeVisible();

      // His own rate, never the model's, and nothing of what came back or was paid.
      await expect(sheet(page).getByText(formatRial(workOrder.rate))).toBeVisible();
      const text = await sheet(page).innerText();
      expect(text).not.toContain(formatRial(workOrder.modelRate));
      expect(text).not.toContain(t('receive.accepted'));
      expect(text.match(new RegExp(t('money.rial'), 'g'))).toHaveLength(1);
    });
  });

  test('slip-long', async ({ page }) => {
    // As long as the Domain lets a name be, once in one word that has nowhere to break.
    const long = 'نام بسیار بلند کنتراتی '.repeat(5).slice(0, 100);
    const unbroken = 'کیف'.repeat(34).slice(0, 100);
    const steps = async () => {
      expect(await paper(page)).toEqual({ pages: 1, sizes: [[148, 210]] });
      await page.setViewportSize({ width: 559, height: 794 });
      await page.emulateMedia({ media: 'print' });
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(559);
    };
    await onPage(page, page31, title31, steps, () =>
      answer(page, workOrder, {
        contractor: { ...workOrder.contractor, fullName: long },
        product: { ...workOrder.product, name: long },
        part: { ...workOrder.part, name: unbroken },
        rate: 987_654_321,
      }),
    );
  });

  test('slip-operator', async ({ page }) => {
    const operator = { ...sample.owner, role: 'operator' as const };
    await onPage(
      page,
      page31,
      title31,
      () => expect(printButton(page)).toBeVisible(),
      async () => {
        await page.route('**/panel/auth/refresh', (route) =>
          route.fulfill({ json: { ...sample.session, user: operator } }),
        );
        await page.route('**/panel/auth/me', (route) => route.fulfill({ json: operator }));
      },
    );
  });

  // The page that says it was issued, opened again from its address after it was cancelled.
  test('slip-issued-cancelled', async ({ page }) => {
    const steps = async () => {
      await expect(printButton(page)).toHaveCount(0);
      await expect(sheet(page)).toHaveCount(0);
    };
    await onPage(page, issuedPage, issuedTitle, steps, () =>
      answer(page, issuedWorkOrder, { isCancelled: true, outstanding: 0, takenBack: 60 }),
    );
  });

  const none: Record<string, Partial<typeof workOrder>> = {
    cancelled: { isCancelled: true, outstanding: 0, reworkOutstanding: 0, takenBack: 100, accepted: 0, rejected: 0 },
    settled: { outstanding: 0, reworkOutstanding: 0, accepted: 85, settlement: { id: workOrder.id, number: 3 } },
    moved: { outstanding: 0, reworkOutstanding: 0, accepted: 0, rejected: 0, takenBack: 100 },
    finished: { outstanding: 0, reworkOutstanding: 0, accepted: 85 },
  };
  for (const [name, change] of Object.entries(none)) {
    test(`slip-none-${name}`, async ({ page }) => {
      const steps = async () => {
        await expect(printButton(page)).toHaveCount(0);
        await expect(sheet(page)).toHaveCount(0);

        // Printed with Ctrl+P, the page itself is on the paper, without the panel's frame.
        await page.emulateMedia({ media: 'print' });
        await expect(page.getByRole('heading', { name: title31 })).toBeVisible();
        await expect(page.getByRole('navigation')).toHaveCount(0);
        await expect(page.getByRole('banner')).toHaveCount(0);
      };
      await onPage(page, page31, title31, steps, () => answer(page, workOrder, change));
    });
  }
});
