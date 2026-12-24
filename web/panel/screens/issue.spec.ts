import { expect, test, type Page } from '@playwright/test';
import { addressOf, giveAddress, jobTitle } from '../src/features/production/issueSteps';
import { modelTitle } from '../src/features/production/orderForm';
import { formatWeekdayDay } from '@yalfan/shared/format/dates';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { focusAsDrawn, onPage, recordDrawings } from './open';
import * as sample from './sample';

// Behaviour tests of issuing work (task 2.9, ADR 0003 "The screens"): the five steps from the
// keyboard alone, nothing sent before the Enter on the issue button; a refusal taking the operator
// back to its step; and the pictures of the two steps reached only by typing, at both widths. The
// names are one word each, which is how scripts/check.ps1 names a failed one. The «give-» ones open the
// same steps from an order's page, beside the part (task 2.12b, ADR 0003 points 28 to 34).

const him = sample.contractorDetails;
const firstJob = sample.jobs.jobs[0]!;
const firstJobTitle = jobTitle(firstJob.part, firstJob.product);
const countAddress = addressOf('count', { contractor: him.id, order: firstJob.order.id, part: firstJob.part.id });
const issueButton = (page: Page) =>
  page.getByRole('button', { name: t('issue.issue', { count: '۶۰', name: him.fullName }) });

// Order 12, whose body is that first job: opened from the order's own page.
const order = sample.orderToGive;
const bodyOf12 = { order: order.id, part: firstJob.part.id };
const orderTitle = t('order.title', { number: '۱۲' });
const giveLink = (page: Page, part = firstJob.part.name) =>
  page
    .getByRole('link', { name: `${t('progress.give')} ${t('progress.partSpoken', { part })}` })
    .filter({ visible: true });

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

  test('issue-focus', async ({ page }) => {
    // Each step is drawn with the focus already where its keyboard goes on. A moment later is too late: it
    // took the focus back from the issue button between a fast Tab and Enter, and nothing was issued (2.12d).
    await onPage(page, '/work-orders/new', sample.contractorList[0]!.fullName, async () => {
      await page.keyboard.type('علی');
      await expect(page.getByRole('option')).toHaveCount(1);
      const onFirstJob = await focusAsDrawn(page, 'main section a');
      await page.keyboard.press('Enter');
      await onFirstJob();
      await page.keyboard.press('Enter');

      await expect(page.getByLabel(t('issue.count'))).toBeFocused();
      await page.keyboard.type('60');
      await page.keyboard.press('Enter');
      await page.keyboard.type('7');
      await page.keyboard.press('Enter');
      const onRate = await focusAsDrawn(page, 'main button[aria-pressed]');
      await page.keyboard.press('Enter');
      await onRate();

      await page.keyboard.press('Space');
      await page.keyboard.press('Enter');
      const onSummary = await focusAsDrawn(page, 'main section[tabindex="-1"]');
      await page.keyboard.press('Enter');
      await onSummary();

      const onAnother = await focusAsDrawn(page, 'main section a');
      await page.keyboard.press('Tab');
      await page.keyboard.press('Enter');
      await onAnother();
    });
  });

  for (const [name, address] of [
    ['issue-straight', countAddress],
    ['give-straight', giveAddress('count', { ...bodyOf12, contractor: him.id })],
  ] as const) {
    test(name, async ({ page }) => {
      // From the issue button straight to the page that says it was issued. The count's step was drawn
      // between them, empty and with the focus, as if nothing had been issued (2.12e).
      await onPage(page, address, t('issue.countHint', { left: '۶۰' }), async () => {
        await toCheck(page);
        const drawings = await recordDrawings(page, 'main h2');
        await issueButton(page).click();
        const done = t('issue.doneTitle', { number: '۳۲' });
        await expect(page.getByText(done)).toBeVisible();
        expect(await drawings()).toEqual([t('issue.summary'), done]);
      });
    });
  }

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

test.describe('from an order, one width', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('give-keyboard', async ({ page }) => {
    const sent = recordIssues(page);

    await onPage(page, `/orders/${order.id}`, orderTitle, async () => {
      // From the order's page: its one part, not given yet, has the link; the menu stays on the orders.
      await giveLink(page).focus();
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(giveAddress('who', bodyOf12));
      await expect(page.getByText(t('issue.step', { step: '۱', count: '۴', name: t('issue.step.who') }))).toBeVisible();
      await expect(page.getByRole('link', { name: t('nav.orders') })).toHaveAttribute('aria-current', 'page');
      await expect(page.getByRole('heading', { name: firstJobTitle })).toBeVisible();

      // Only the two in use who sew: not the cutter, nor the one switched off.
      const picker = page.getByRole('combobox', { name: t('issue.contractor') });
      await expect(picker).toBeFocused();
      await expect(page.getByRole('option')).toHaveCount(2);
      await page.keyboard.type('علی');
      await expect(page.getByRole('option')).toHaveCount(1);
      await page.keyboard.press('Enter');

      // Straight to the count: the job is not asked; his rework and his work still out are said here.
      await expect(page).toHaveURL(giveAddress('count', { ...bodyOf12, contractor: him.id }));
      await expect(page.getByLabel(t('issue.count'))).toBeFocused();
      await expect(page.getByText(t('issue.rework', { name: him.fullName, count: '۱۰' }))).toBeVisible();
      await expect(page.getByRole('table', { name: t('issue.openTitle', { name: him.fullName }) })).toBeVisible();
      await page.keyboard.type('60');
      await page.keyboard.press('Enter');
      await page.keyboard.type('7');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');

      const modelRate = page.getByRole('button', { name: t('issue.modelRate') });
      await expect(modelRate).toBeFocused();
      await page.keyboard.press('Space');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(issueButton(page)).toBeVisible();
      expect(sent).toEqual([]);
      await page.keyboard.press('Tab');
      await page.keyboard.press('Enter');

      // Issued exactly as from «صدور کار»; the focus is on the way back to the order.
      await expect(page.getByText(t('issue.doneTitle', { number: '۳۲' }))).toBeVisible();
      expect(sent).toEqual([
        {
          productionOrderId: order.id,
          partId: firstJob.part.id,
          contractorId: him.id,
          quantity: 60,
          dueOn: '2026-12-02',
          rateKind: 'model',
          rate: sample.issuing.modelRate!.amount,
        },
      ]);
      await expect(page.getByRole('link', { name: t('issue.another', { name: him.fullName }) })).toHaveAttribute(
        'href',
        addressOf('job', { contractor: him.id }),
      );
      await expect(page.getByRole('link', { name: t('give.toOrder', { number: '۱۲' }) })).toBeFocused();

      // Back on the order, read again: all of the part is out, so nothing is offered beside it.
      const allGiven = order.progress.parts.map((row) => ({ ...row, given: 60, left: 0, out: 60 }));
      await page.route(`**/panel/production/orders/${order.id}`, (route) =>
        route.fulfill({
          json: { ...order, revision: 3, isStarted: true, progress: { ...order.progress, parts: allGiven } },
        }),
      );
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(`/orders/${order.id}`);
      await expect(page.getByText(t('order.startedNote'))).toBeVisible();
      await expect(giveLink(page)).toHaveCount(0);
    });
  });

  test('give-back', async ({ page }) => {
    await onPage(page, giveAddress('count', { ...bodyOf12, contractor: him.id }), firstJobTitle, async () => {
      // One step back at a time, and from the first to the order.
      await page.getByRole('link', { name: t('issue.back') }).click();
      await expect(page).toHaveURL(giveAddress('who', bodyOf12));
      await page.getByRole('link', { name: t('give.back'), exact: true }).click();
      await expect(page).toHaveURL(`/orders/${order.id}`);
    });
  });

  test('give-refused', async ({ page }) => {
    await onPage(page, giveAddress('count', { ...bodyOf12, contractor: him.id }), firstJobTitle, async () => {
      const refuse = async (code: string) => {
        await page.unroute('**/panel/production/work-orders');
        await page.route('**/panel/production/work-orders', (route) => route.fulfill({ status: 422, json: { code } }));
      };

      // His kind of work was unticked since: back to who, where someone else is picked.
      await refuse('production.contractor_stage_missing');
      await toCheck(page);
      await issueButton(page).click();
      await expect(page).toHaveURL(giveAddress('who', bodyOf12));
      await expect(page.getByText(errorMessage('production.contractor_stage_missing'))).toBeVisible();
      await expect(page.getByRole('option')).toHaveCount(2);

      // The order was closed since: the first step reads it again and says so, offering nobody.
      await page.getByRole('option').filter({ hasText: him.fullName }).click();
      await refuse('production.order_closed');
      await toCheck(page);
      await page.route(`**/panel/production/orders/${order.id}`, (route) =>
        route.fulfill({ json: { ...order, status: 'closed', closedAt: sample.now.toISOString() } }),
      );
      await issueButton(page).click();
      await expect(page.getByText(t('give.closed', { number: '۱۲' }))).toBeVisible();
      await expect(page.getByRole('combobox')).toHaveCount(0);
      await expect(page.getByRole('link', { name: t('give.back'), exact: true })).toBeVisible();
    });
  });

  test('give-cached', async ({ page }) => {
    // His jobs as they were before this order: read on «صدور کار», and still in the page's memory.
    const jobsRoute = `**/panel/production/contractors/${him.id}/jobs`;
    const before = async () => {
      await page.route(jobsRoute, (route) => route.fulfill({ json: { ...sample.jobs, jobs: [] } }));
    };

    await onPage(
      page,
      addressOf('job', { contractor: him.id }),
      t('issue.noJobs'),
      async () => {
        // Read again as he is picked, slowly: what the old copy lacks is not said to be gone.
        let answer = () => {};
        const waiting = new Promise<void>((resolve) => (answer = resolve));
        await page.unroute(jobsRoute);
        await page.route(jobsRoute, async (route) => {
          await waiting;
          await route.fulfill({ json: sample.jobs });
        });
        await page.getByRole('link', { name: t('nav.orders') }).click();
        await page
          .getByRole('link', { name: modelTitle(order.product) })
          .filter({ visible: true })
          .click();
        await giveLink(page).click();
        await page.getByRole('option').filter({ hasText: him.fullName }).click();
        await expect(page).toHaveURL(giveAddress('count', { ...bodyOf12, contractor: him.id }));
        await expect(page.locator('.animate-pulse').first()).toBeVisible();
        await expect(page.getByText(t('issue.jobGone'))).toHaveCount(0);

        answer();
        await expect(page.getByLabel(t('issue.count'))).toBeFocused();
      },
      before,
    );
  });

  test('give-unsaved', async ({ page }) => {
    const { unstartedOrder } = sample;
    await onPage(page, `/orders/${unstartedOrder.id}`, t('order.title', { number: '۱۵' }), async () => {
      // Two parts have a rate and are given out here; the third's is written on the model's page.
      const writeRate = page
        .getByRole('link', { name: `${t('issue.writeRate')} ${t('progress.partSpoken', { part: 'جیب جلو' })}` })
        .filter({ visible: true });
      await expect(giveLink(page, 'تنه')).toHaveCount(1);
      await expect(giveLink(page, 'دسته')).toHaveCount(1);
      await expect(writeRate).toHaveAttribute('href', `/models/${unstartedOrder.product.id}`);

      // Pieces typed and not saved: work given out now would freeze the order at the old number.
      const first = page.getByRole('textbox', { name: sample.model.sizes[0]!.name, exact: true });
      const saveFirst = page.getByText(t('progress.saveFirst')).filter({ visible: true });
      await first.fill('120');
      await expect(saveFirst).toHaveCount(3);
      await expect(giveLink(page, 'تنه')).toHaveCount(0);
      // The cut count saved meanwhile raises the order's revision, and saves none of the pieces.
      await page.getByRole('button', { name: `${t('progress.cut')} ۲۵۰`, exact: true }).click();
      await page.getByRole('textbox', { name: t('progress.cutField') }).fill('260');
      await page.keyboard.press('Enter');
      await expect(page.getByRole('button', { name: `${t('progress.cut')} ۲۶۰`, exact: true })).toBeVisible();
      await expect(first).toHaveValue('۱۲۰');
      await expect(saveFirst).toHaveCount(3);
      // Typed back as it was, nothing is unsaved.
      await first.fill('150');
      await expect(giveLink(page, 'تنه')).toHaveCount(1);

      await first.fill('120');
      await page.getByRole('button', { name: t('order.save') }).click();
      await expect(page.getByText(t('order.saved', { number: '۱۵' }))).toBeVisible();
      await expect(saveFirst).toHaveCount(0);
      await expect(giveLink(page, 'تنه')).toHaveCount(1);
    });
  });
});

test('give-steps', async ({ page }) => {
  await onPage(page, giveAddress('who', bodyOf12), sample.contractorList[0]!.fullName, async () => {
    await expect(page).toHaveScreenshot('give-who.png', { fullPage: true });

    await page.getByRole('option').filter({ hasText: him.fullName }).click();
    await expect(page.getByText(t('issue.countHint', { left: '۶۰' }))).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    await expect(page).toHaveScreenshot('give-count.png', { fullPage: true });

    await toCheck(page);
    await issueButton(page).click();
    await expect(page.getByText(t('issue.doneTitle', { number: '۳۲' }))).toBeVisible();
    await expect(page).toHaveScreenshot('give-done.png', { fullPage: true });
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
