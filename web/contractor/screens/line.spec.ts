import { expect, test, type Page, type Route } from '@playwright/test';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { formatRial } from '@yalfan/shared/format/money';
import { accountAddress } from '../src/features/account/account';
import { workAddress } from '../src/features/work/work';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, waitUntilLoaded } from './open';
import * as sample from './sample';

// A lost line (task 7.1e, ADR 0094): what he read before is not shown as what is there now, whether the request fails or
// the phone knows it is offline and by default would send none, and it is read by itself when the line is back.

const oneWidth = () => test.skip(test.info().project.name !== 'phone', 'the behaviour is the same at every width');

const title = (number: number) => t('work.workOrder', { number: toPersianDigits(String(number)) });
const balance = (page: Page) => page.getByText(formatRial(sample.owed.balance)).first();
const unreachable = (page: Page) => page.getByText(errorMessage('network.unreachable'));
const retry = (page: Page) => page.getByRole('button', { name: t('home.retry') });

const everything = '**/app/{account,work-orders}{,/**}';
const refuse = (route: Route) => route.abort('internetdisconnected');

async function lineDown(page: Page, offline: boolean) {
  await page.route(everything, refuse);
  await page.context().setOffline(offline);
}

async function lineBack(page: Page) {
  await page.unroute(everything, refuse);
  await page.context().setOffline(false);
}

for (const offline of [false, true]) {
  const how = offline ? 'the phone is offline' : 'the requests fail';

  test(`the balance of before is not shown on his home when ${how}`, async ({ page }) => {
    oneWidth();
    await onPage(page, '/', { signedIn: true }, title(28), async () => {
      await page.getByRole('link', { name: t('home.account') }).click();
      await expect(page).toHaveURL(accountAddress);
      await waitUntilLoaded(page, t('account.ledger'));

      await lineDown(page, offline);
      await page.getByRole('link', { name: t('nav.back') }).click();
      // His balance and his work, each saying so in its own place.
      await expect(unreachable(page)).toHaveCount(2, { timeout: 10_000 });
      await expect(balance(page)).toHaveCount(0);
      await expect(page.getByText(title(28))).toHaveCount(0);

      await lineBack(page);
      if (!offline) {
        await retry(page).first().click();
        await expect(retry(page)).toHaveCount(1);
        await retry(page).click();
      }
      await expect(balance(page)).toBeVisible({ timeout: 10_000 });
      await expect(page.getByText(title(28))).toBeVisible();
      await expect(unreachable(page)).toHaveCount(0);
    });
  });
}

test('the app brought back to the front with no line says so, and reads when the line is back', async ({ page }) => {
  oneWidth();
  await onPage(page, workAddress, { signedIn: true }, title(28), async () => {
    await lineDown(page, true);
    await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange', { bubbles: true })));
    await expect(unreachable(page)).toBeVisible({ timeout: 10_000 });
    await expect(page.getByText(title(28))).toHaveCount(0);

    await lineBack(page);
    await expect(page.getByText(title(28))).toBeVisible({ timeout: 10_000 });
  });
});
