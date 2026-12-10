import { expect, test } from '@playwright/test';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { workOrderAddress } from '../src/features/work/work';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, recordRequests, waitUntilLoaded } from './open';
import * as sample from './sample';

// His work orders (10.4c, ADR 0050): each opens from his home and from the list of all of them,
// «بازگشت» goes back where he came from, and an id that is not his reads as one that does not exist.

const oneWidth = () => test.skip(test.info().project.name !== 'phone', 'the behaviour is the same at every width');

const title = (number: number) => t('work.workOrder', { number: toPersianDigits(String(number)) });

test('a work order opens from his home, and «بازگشت» goes back to it', async ({ page }) => {
  oneWidth();
  await onPage(page, '/', { signedIn: true }, title(28), async () => {
    const sent = recordRequests(page);
    await page.getByRole('link', { name: new RegExp(title(33)) }).click();

    await expect(page).toHaveURL(workOrderAddress(sample.workOrderOf(33).id));
    await expect(page.getByRole('heading', { level: 1, name: title(33) })).toBeVisible();
    await expect(page.getByText('۵ تکه برای تعمیر بود، همه را سالم زده بودیم', { exact: false })).toBeVisible();
    await page.waitForLoadState('networkidle');
    // The work order itself, and only at the app's door.
    expect(sent).toContain(`GET /app/work-orders/${sample.workOrderOf(33).id}`);
    expect(sent.filter((each) => !each.startsWith('GET /app/'))).toEqual([]);

    await page.getByRole('link', { name: t('nav.back') }).click();
    await expect(page).toHaveURL('/');
    await expect(page.getByText(t('home.owed'))).toBeVisible();
  });
});

test('every work order opens from the list of all of them, and «بازگشت» goes back to the list', async ({ page }) => {
  oneWidth();
  await onPage(page, '/', { signedIn: true }, title(28), async () => {
    await page.getByRole('link', { name: t('home.allWork') }).click();
    await expect(page).toHaveURL('/work');
    await expect(page.getByRole('heading', { level: 1, name: t('work.title') })).toBeVisible();

    // A cancelled one, all back, is under the finished ones and opens with the office's reason.
    const done = page.getByRole('region', { name: t('work.done') });
    await done.getByRole('link', { name: new RegExp(title(25)) }).click();
    await expect(page.getByRole('heading', { level: 1, name: title(25) })).toBeVisible();
    await expect(page.getByText(t('workOrder.reason', { reason: 'تعداد را اشتباه نوشته بودیم' }))).toBeVisible();

    await page.getByRole('link', { name: t('nav.back') }).click();
    await expect(page).toHaveURL('/work');
    await expect(page.getByRole('heading', { level: 1, name: t('work.title') })).toBeVisible();
  });
});

test('opened from outside the app, «بازگشت» leads to the list of his work orders', async ({ page }) => {
  oneWidth();
  await onPage(page, workOrderAddress(sample.workOrderOf(31).id), { signedIn: true }, t('workOrder.rows'), async () => {
    const back = page.getByRole('link', { name: t('nav.back') });
    await expect(back).toHaveAttribute('href', '/work');
    await back.click();
    await expect(page).toHaveURL('/work');
  });
});

test('a work order that is not his reads as one that does not exist, asked for once', async ({ page }) => {
  oneWidth();
  const other = '00000000-0000-4000-8000-000000000999';
  const sent = recordRequests(page);
  await onPage(
    page,
    workOrderAddress(other),
    { signedIn: true },
    errorMessage('production.work_order_not_found'),
    async () => {
      await expect(
        page.getByRole('heading', { level: 1, name: errorMessage('production.work_order_not_found') }),
      ).toBeVisible();
      expect(sent.filter((each) => each.startsWith('GET /app/work-orders/'))).toEqual([
        `GET /app/work-orders/${other}`,
      ]);
    },
  );
});

test('an address that is not a work order asks the API nothing for it', async ({ page }) => {
  oneWidth();
  const sent = recordRequests(page);
  await onPage(page, '/work/31', { signedIn: true }, errorMessage('production.work_order_not_found'), async () => {
    await page.waitForLoadState('networkidle');
    expect(sent.filter((each) => each.startsWith('GET /app/work-orders'))).toEqual([]);
  });
});

test('a page opens at its top, and the list he goes back to where he left it', async ({ page }) => {
  oneWidth();
  await onPage(page, '/work', { signedIn: true }, t('work.done'), async () => {
    const done = page.getByRole('region', { name: t('work.done') });
    const last = done.getByRole('link', { name: new RegExp(title(22)) });
    await last.scrollIntoViewIfNeeded();
    const left = await page.evaluate(() => window.scrollY);
    expect(left).toBeGreaterThan(0);

    await last.click();
    await waitUntilLoaded(page, t('workOrder.rows'));
    expect(await page.evaluate(() => window.scrollY)).toBe(0);

    await page.getByRole('link', { name: t('nav.back') }).click();
    await expect(page).toHaveURL('/work');
    await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(left);
  });
});
