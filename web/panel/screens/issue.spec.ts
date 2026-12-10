import { expect, test, type Page } from '@playwright/test';
import { addressOf, jobTitle } from '../src/features/production/issueSteps';
import { formatWeekdayDay } from '@yalfan/shared/format/dates';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of issuing work (task 2.9, ADR 0003 "The screens"): the five steps from the
// keyboard alone, nothing sent before the Enter on the issue button; a refusal taking the operator
// back to its step; and the pictures of the two steps reached only by typing, at both widths. The
// names are one word each, which is how scripts/check.ps1 names a failed one.

const him = sample.contractorDetails;
const firstJob = sample.jobs.jobs[0]!;
const firstJobTitle = jobTitle(firstJob.part, firstJob.product);
const countAddress = addressOf('count', { contractor: him.id, order: firstJob.order.id, part: firstJob.part.id });
const issueButton = (page: Page) =>
  page.getByRole('button', { name: t('issue.issue', { count: '۶۰', name: him.fullName }) });

/** The bodies of the issues sent, in the order they were sent. */
function recordIssues(page: Page): unknown[] {
  const bodies: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'POST' && new URL(request.url()).pathname === '/panel/production/work-orders') {
      bodies.push(request.postDataJSON());
    }
  });
  return bodies;
}

/** From the count of the first job to the last step by clicks: 60 pieces, 7 days, the model's rate. */
async function toCheck(page: Page) {
  await page.getByLabel(t('issue.count')).fill('60');
  await page.getByLabel(t('issue.days')).fill('7');
  await page.getByRole('button', { name: t('issue.toRate', { count: '۶۰', days: '۷' }) }).click();
  await page.getByRole('button', { name: t('issue.modelRate') }).click();
  await page.getByRole('button', { name: t('issue.toCheck') }).click();
  await expect(issueButton(page)).toBeVisible();
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('issue-keyboard', async ({ page }) => {
    const sent = recordIssues(page);

    await onPage(page, '/work-orders/new', sample.contractorList[0]!.fullName, async () => {
      // Step 1: the picker has the focus; a few letters find him, Enter picks him.
      const picker = page.getByRole('combobox', { name: t('issue.contractor') });
      await expect(picker).toBeFocused();
      await page.keyboard.type('علی');
      await expect(page.getByRole('option')).toHaveCount(1);
      await page.keyboard.press('Enter');

      // Step 2: his jobs, oldest order first; the first job has the focus. A job with no rate opens
      // nothing and links to its model's page; his late and rework pieces are said.
      await expect(page).toHaveURL(addressOf('job', { contractor: him.id }));
      const jobs = page.getByRole('table', { name: t('issue.jobsTitle', { name: him.fullName }) });
      await expect(jobs.getByRole('row')).toHaveCount(5);
      await expect(jobs.getByRole('link', { name: t('issue.writeRate') })).toHaveCount(2);
      await expect(page.getByText(t('issue.rework', { name: him.fullName, count: '۱۰' }))).toBeVisible();
      await expect(page.getByRole('link', { name: firstJobTitle }).filter({ visible: true })).toBeFocused();
      await page.keyboard.press('Enter');

      // Step 3: the count, then the days; too many is said on the count, which gets the focus back.
      await expect(page).toHaveURL(countAddress);
      const count = page.getByLabel(t('issue.count'));
      await expect(count).toBeFocused();
      await page.keyboard.type('70');
      await page.keyboard.press('Enter');
      await expect(page.getByLabel(t('issue.days'))).toBeFocused();
      await page.keyboard.type('7');
      await expect(page.getByText(t('issue.daysHint', { date: formatWeekdayDay('2026-12-02') }))).toBeVisible();
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('issue.countOver', { left: '۶۰' }))).toBeVisible();
      await expect(count).toBeFocused();
      await page.keyboard.press('Control+A');
      await page.keyboard.type('۶۰');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByRole('button', { name: t('issue.toRate', { count: '۶۰', days: '۷' }) })).toBeFocused();
      await page.keyboard.press('Enter');

      // Step 4: nothing chosen; going on without an answer says so on the question. Space ticks.
      const modelRate = page.getByRole('button', { name: t('issue.modelRate') });
      await expect(modelRate).toBeFocused();
      await expect(modelRate).toHaveAttribute('aria-pressed', 'false');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('issue.rateMissing'))).toBeVisible();
      await expect(modelRate).toBeFocused();
      await page.keyboard.press('Space');
      await expect(modelRate).toHaveAttribute('aria-pressed', 'true');
      await page.keyboard.press('Enter');
      await expect(page.getByRole('button', { name: t('issue.toCheck') })).toBeFocused();
      await page.keyboard.press('Enter');

      // Step 5: the focus is on the summary, not the button, so an Enter more issues nothing.
      await expect(page.getByText(t('issue.pieces', { count: '۶۰' }), { exact: true })).toBeVisible();
      await page.keyboard.press('Enter');
      expect(sent).toEqual([]);
      await page.keyboard.press('Tab');
      await expect(issueButton(page)).toBeFocused();
      await page.keyboard.press('Enter');

      // Issued at the model's rate as shown, due in seven days; the page says so.
      await expect(page.getByText(t('issue.doneTitle', { number: '۳۲' }))).toBeVisible();
      expect(sent).toEqual([
        {
          productionOrderId: firstJob.order.id,
          partId: firstJob.part.id,
          contractorId: him.id,
          quantity: 60,
          dueOn: '2026-12-02',
          rateKind: 'model',
          rate: sample.issuing.modelRate!.amount,
        },
      ]);
      const another = page.getByRole('link', { name: t('issue.another', { name: him.fullName }) });
      await expect(another).toBeFocused();

      // The next work order for him starts at his jobs, the days typed last offered again.
      await page.keyboard.press('Enter');
      await page.getByRole('link', { name: firstJobTitle }).filter({ visible: true }).click();
      await expect(page.getByLabel(t('issue.count'))).toHaveValue('');
      await expect(page.getByLabel(t('issue.days'))).toHaveValue('۷');
    });
  });

  test('issue-refused', async ({ page }) => {
    const sent = recordIssues(page);

    await onPage(page, countAddress, t('issue.countHint', { left: '۶۰' }), async () => {
      // The model's rate changed while the page was open: back to the rate, with nothing chosen.
      await page.route('**/panel/production/work-orders', (route) =>
        route.fulfill({ status: 409, json: { code: 'production.rate_changed' } }),
      );
      await toCheck(page);
      // The rate read again is the new one, and slow: the step must not show the old one first.
      const newRate = 470_000;
      await page.route('**/panel/production/orders/*/issuing**', async (route) => {
        await new Promise((resolve) => setTimeout(resolve, 400));
        await route.fulfill({ json: { ...sample.issuing, modelRate: { amount: newRate, startsOn: sample.today } } });
      });
      await issueButton(page).click();
      await expect(page.getByText(errorMessage('production.rate_changed'))).toBeVisible();
      expect(await page.getByText(formatRial(newRate), { exact: true }).count()).toBe(1);
      // The old rate is left only as another contractor's last rate.
      expect(await page.getByText(formatRial(sample.issuing.modelRate!.amount), { exact: true }).count()).toBe(1);
      await expect(page.getByRole('button', { name: t('issue.modelRate') })).toHaveAttribute('aria-pressed', 'false');

      // Another rate five times the model's warns, as a rate does on the model's page (ADR 0031).
      await page.getByRole('button', { name: t('issue.otherRate') }).click();
      const amount = page.getByLabel(`${t('issue.otherAmount', { name: him.fullName })} (${t('money.rial')})`);
      await expect(amount).toBeFocused();
      await page.keyboard.type('2350000');
      await expect(page.getByText(t('rates.form.muchHigher', { rate: t('issue.modelRateName') }))).toBeVisible();

      // Too many pieces since: back to the count, its pieces left read again.
      await page.unroute('**/panel/production/work-orders');
      await page.route('**/panel/production/work-orders', (route) =>
        route.fulfill({ status: 422, json: { code: 'production.quantity_over_remaining' } }),
      );
      await page.getByRole('button', { name: t('issue.toCheck') }).click();
      await issueButton(page).click();
      await expect(page).toHaveURL(countAddress);
      await expect(page.getByText(errorMessage('production.quantity_over_remaining'))).toBeVisible();

      expect(sent).toHaveLength(2);
      expect(sent[1]).toMatchObject({ rateKind: 'other', rate: 2_350_000 });
    });
  });

  test('issue-reload', async ({ page }) => {
    // An address of the last step alone, as after a reload, lands on the count: nothing is issued
    // from an address, and nothing typed is kept in it.
    await onPage(
      page,
      addressOf('check', { contractor: him.id, order: firstJob.order.id, part: firstJob.part.id }),
      t('issue.countHint', { left: '۶۰' }),
      async () => {
        await expect(page.getByLabel(t('issue.count'))).toHaveValue('');
        await expect(issueButton(page)).toHaveCount(0);
      },
    );
  });
});

test('issue-steps', async ({ page }) => {
  await onPage(page, countAddress, t('issue.countHint', { left: '۶۰' }), async () => {
    await page.getByLabel(t('issue.count')).fill('60');
    await page.getByLabel(t('issue.days')).fill('7');
    await page.getByRole('button', { name: t('issue.toRate', { count: '۶۰', days: '۷' }) }).click();
    await expect(page.getByText(t('issue.lastTo', { name: him.fullName, number: '۲۲' }))).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    await expect(page).toHaveScreenshot('issue-rate.png', { fullPage: true });

    await page.getByRole('button', { name: t('issue.modelRate') }).click();
    await page.getByRole('button', { name: t('issue.toCheck') }).click();
    await expect(issueButton(page)).toBeVisible();
    await expect(page).toHaveScreenshot('issue-check.png', { fullPage: true });

    await issueButton(page).click();
    await expect(page.getByText(t('issue.doneTitle', { number: '۳۲' }))).toBeVisible();
    await expect(page).toHaveScreenshot('issue-done.png', { fullPage: true });
  });
});
