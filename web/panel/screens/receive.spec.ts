import { expect, test, type Page } from '@playwright/test';
import { payOf } from '../src/features/production/issueSteps';
import { receiveAddress, workOrderAddress } from '../src/features/production/receiveSteps';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of receiving work and of a work order's page (task 2.9b, ADR 0035): the three
// steps from the keyboard alone, nothing sent before the Enter on the save button; every count
// said; a stale page; and the correction, by the owner or the manager only. The names are one word
// each, which is how scripts/check.ps1 names a failed one.

const him = sample.contractorDetails;
const name = him.fullName;
const { workOrder } = sample;
const deliveries = `/panel/production/work-orders/${workOrder.id}/deliveries`;
const title = t('receive.workOrderOf', { number: '۳۱', name });
const out = t('receive.outRework', { out: '۴۰', rework: '۱۰' });
const pageTitle = t('workOrder.title', { number: '۳۱' });

const field = (page: Page, label: 'receive.accepted' | 'receive.rework' | 'receive.rejected') =>
  page.getByRole('textbox', { name: t(label), exact: true });
const correctButton = (page: Page) => page.getByRole('button', { name: t('workOrder.correctLabel', { number: '۳' }) });

/** What was sent to the deliveries and the corrections, in order: the path's end and the body. */
function recordWrites(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && path.startsWith('/panel/production/work-orders/')) {
      sent.push([path.slice(`/panel/production/work-orders/${workOrder.id}`.length), request.postDataJSON()]);
    }
  });
  return sent;
}

/** Answers the work order as something else: settled, cancelled, with nothing with him. */
const answerWorkOrder = (page: Page, change: Partial<typeof workOrder>) =>
  page.route(`**/panel/production/work-orders/${workOrder.id}`, (route) =>
    route.fulfill({ json: { ...workOrder, ...change } }),
  );

/** Answers the session as someone of another role. */
async function signedInAs(page: Page, role: 'manager' | 'operator') {
  await page.route('**/panel/auth/refresh', (route) =>
    route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
  );
  await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('receive-keyboard', async ({ page }) => {
    const sent = recordWrites(page);

    await onPage(page, receiveAddress.who, name, async () => {
      // Step 1: the box has the focus; those with pieces with them come first, a switched-off one too.
      const box = page.getByRole('combobox', { name: t('receive.who') });
      await expect(box).toBeFocused();
      await expect(page.getByRole('option')).toHaveCount(3);
      await page.keyboard.type('علی');
      await expect(page.getByRole('option')).toHaveCount(1);
      await page.keyboard.press('Enter');

      // Step 2: the late one first, with the focus; the one all back is greyed and opens its page.
      await expect(page).toHaveURL(receiveAddress.which(him.id));
      const table = page.getByRole('table', { name: t('receive.whichTitle', { name }) });
      await expect(table.getByRole('row')).toHaveCount(4);
      await expect(table.getByRole('link', { name: t('issue.workOrder', { number: '۲۸' }) })).toBeFocused();
      await expect(table.getByRole('link', { name: t('issue.workOrder', { number: '۲۴' }) })).toHaveAttribute(
        'href',
        workOrderAddress(sample.openWorkOrders.finished[0]!.id),
      );
      await page.keyboard.press('Tab');
      await page.keyboard.press('Enter');

      // Step 3: every count is said; an Enter walks them, and an empty one is refused by name.
      await expect(page).toHaveURL(receiveAddress.count(workOrder.id));
      await expect(page.getByText(out)).toBeVisible();
      await expect(field(page, 'receive.accepted')).toBeFocused();
      await page.keyboard.type('۳۰');
      await page.keyboard.press('Enter');
      await expect(field(page, 'receive.rework')).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(field(page, 'receive.rejected')).toBeFocused();
      await page.keyboard.type('2');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('receive.countMissing'))).toHaveCount(1);
      await expect(field(page, 'receive.rework')).toBeFocused();
      expect(sent).toEqual([]);

      // More than is with him is said as it is typed, and is not sent.
      await page.keyboard.type('9');
      await expect(page.getByText(t('receive.over', { out: '۴۰' }))).toBeVisible();
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      expect(sent).toEqual([]);
      await expect(field(page, 'receive.accepted')).toBeFocused();

      // The focus selects what is there, so typing replaces it. What stays and what goes to his
      // account are said before the save, and the button says what it records.
      await page.keyboard.press('Enter');
      await page.keyboard.type('3');
      await expect(page.getByText(t('receive.staysRework', { count: '۸', rework: '۳' }))).toBeVisible();
      await expect(page.getByText(formatRial(payOf(30, workOrder.rate)))).toBeVisible();
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(
        page.getByRole('button', { name: t('receive.saveCounts', { counts: '۳۰ سالم، ۳ برای تعمیر، ۲ خراب' }) }),
      ).toBeFocused();
      expect(sent).toEqual([]);
      await page.keyboard.press('Enter');

      // Recorded; the page says so, with the focus on his next work order.
      await expect(page.getByText(t('receive.doneTitle', { delivery: '۵', number: '۳۱' }))).toBeVisible();
      expect(sent).toEqual([['/deliveries', { revision: 4, accepted: 30, rework: 3, rejected: 2 }]]);
      await expect(page.getByText(t('receive.wentToAccount', { name }))).toBeVisible();
      await expect(page.getByRole('link', { name: t('receive.another', { name }) })).toBeFocused();

      // The back button goes to his work orders, never to the counts just recorded.
      await page.goBack();
      await expect(page).toHaveURL(receiveAddress.which(him.id));
    });
  });

  test('receive-number', async ({ page }) => {
    // The number on his slip goes straight to its counts; that of one all back, to its page.
    await onPage(page, receiveAddress.who, name, async () => {
      await page.keyboard.type('۲۴');
      await expect(page.getByText(t('receive.finishedWorkOrder'))).toBeVisible();
      await page.keyboard.press('Control+A');
      await page.keyboard.type('31');
      await expect(page.getByRole('option')).toHaveCount(1);
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(receiveAddress.count(workOrder.id));
      await expect(page.getByRole('heading', { name: title })).toBeVisible();
      await expect(field(page, 'receive.accepted')).toBeFocused();
    });
  });

  test('receive-stale', async ({ page }) => {
    const sent = recordWrites(page);

    await onPage(page, receiveAddress.count(workOrder.id), title, async () => {
      // A delivery recorded meanwhile: the save is refused, the work order read again, the counts
      // emptied, and the last delivery shown, since it may be this very one.
      const now = sample.delivered(workOrder, { accepted: 20, rework: 0, rejected: 0 });
      await page.route(`**${deliveries}`, (route) =>
        route.fulfill({ status: 409, json: { code: 'production.work_order_changed' } }),
      );
      await page.route(`**/panel/production/work-orders/${workOrder.id}`, (route) => route.fulfill({ json: now }));
      await field(page, 'receive.accepted').fill('20');
      await field(page, 'receive.rework').fill('0');
      await field(page, 'receive.rejected').fill('0');
      await page.getByRole('button', { name: t('receive.saveCounts', { counts: '۲۰ سالم' }) }).click();

      await expect(page.getByText(t('receive.changed'))).toBeVisible();
      await expect(page.getByText('۲۰ سالم', { exact: false })).toBeVisible();
      await expect(page.getByText(t('receive.out', { out: '۲۰' }))).toBeVisible();
      await expect(field(page, 'receive.accepted')).toHaveValue('');
      await expect(field(page, 'receive.accepted')).toBeFocused();

      // Sent again, it names the new revision.
      await page.unroute(`**${deliveries}`);
      await page.route(`**${deliveries}`, (route) =>
        route.fulfill({ status: 422, json: { code: 'production.delivery_over_outstanding' } }),
      );
      await field(page, 'receive.accepted').fill('5');
      await field(page, 'receive.rework').fill('0');
      await field(page, 'receive.rejected').fill('0');
      await page.getByRole('button', { name: t('receive.saveCounts', { counts: '۵ سالم' }) }).click();
      await expect(page.getByText(errorMessage('production.delivery_over_outstanding'))).toBeVisible();
      expect(sent).toEqual([
        ['/deliveries', { revision: 4, accepted: 20, rework: 0, rejected: 0 }],
        ['/deliveries', { revision: 5, accepted: 5, rework: 0, rejected: 0 }],
      ]);
    });
  });

  test('receive-finished', async ({ page }) => {
    // Nothing with him: cancelled, settled or all back meanwhile; no counts are offered.
    const steps = async () => {
      await expect(page.getByRole('textbox')).toHaveCount(0);
      await expect(page.getByRole('link', { name: t('receive.toWorkOrder', { number: '۳۱' }) })).toBeVisible();
    };
    await onPage(page, receiveAddress.count(workOrder.id), t('receive.nothingOut', { name }), steps, async () => {
      await answerWorkOrder(page, { outstanding: 0, reworkOutstanding: 0 });
    });
  });

  test('work-order-correct', async ({ page }) => {
    const sent = recordWrites(page);

    const steps = async () => {
      // Only the check that stands is corrected, not the reversed one, a reversal or a move.
      await expect(page.getByRole('button', { name: t('workOrder.correct') })).toHaveCount(1);
      await correctButton(page).focus();
      await page.keyboard.press('Enter');

      // Filled in with the counts as typed; nothing changed is refused, and so is no reason.
      await expect(field(page, 'receive.accepted')).toBeFocused();
      await expect(field(page, 'receive.accepted')).toHaveValue('۴۵');
      for (let at = 0; at < 4; at++) {
        await page.keyboard.press('Enter');
      }
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('workOrder.same'))).toBeVisible();
      await expect(page.getByText(t('workOrder.reasonMissing'))).toBeVisible();
      expect(sent).toEqual([]);

      // Escape closes it and gives the focus back to its button.
      await page.keyboard.press('Escape');
      await expect(correctButton(page)).toBeFocused();
      await page.keyboard.press('Enter');

      // The effect on his account is said before the save: five pieces less.
      await page.keyboard.type('40');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await page.keyboard.type('10');
      await expect(page.getByText(t('workOrder.takes', { name }))).toBeVisible();
      await expect(page.getByText(formatRial(payOf(5, workOrder.rate)))).toBeVisible();
      await page.keyboard.press('Enter');
      await page.keyboard.type('پنج تا خراب بود');
      await page.keyboard.press('Enter');
      await expect(
        page.getByRole('button', { name: t('workOrder.saveCorrect', { counts: '۴۰ سالم، ۱۰ برای تعمیر، ۱۰ خراب' }) }),
      ).toBeFocused();
      await page.keyboard.press('Enter');

      // Both stay: the wrong one marked, its reversal with the reason, and the right counts. The
      // page's own save is not said to be someone else's.
      await expect(page.getByText(t('workOrder.corrected', { number: '۳' }))).toBeVisible();
      await expect(page.getByText(t('workOrder.reversal', { number: '۳' }))).toBeVisible();
      await expect(page.getByText(t('workOrder.reason', { reason: 'پنج تا خراب بود' }))).toBeVisible();
      await expect(page.getByText('۴۰ سالم، ۱۰ برای تعمیر، ۱۰ خراب')).toBeVisible();
      await expect(page.getByText(t('workOrder.changed'))).toHaveCount(0);
      const row = workOrder.deliveries[2]!;
      expect(sent).toEqual([
        [
          `/deliveries/${row.id}/correction`,
          { revision: 4, reason: 'پنج تا خراب بود', accepted: 40, rework: 10, rejected: 10 },
        ],
      ]);
    };
    await onPage(page, workOrderAddress(workOrder.id), pageTitle, steps, () => signedInAs(page, 'manager'));
  });

  test('work-order-rework-back', async ({ page }) => {
    // Its rework came back since: it is not filled in again, and the form says why, instead of
    // opening on a refusal (found by the walk on the real API).
    const steps = async () => {
      await correctButton(page).click();
      await expect(field(page, 'receive.accepted')).toHaveValue('۴۵');
      await expect(field(page, 'receive.rework')).toHaveValue('۰');
      await expect(page.getByText(t('workOrder.reworkBack', { rework: '۱۰', back: '۱۰' }))).toBeVisible();
      await expect(page.getByText(t('workOrder.over', { out: '۵۰' }))).toHaveCount(0);
      await field(page, 'receive.accepted').fill('44');
      await field(page, 'receive.rejected').fill('6');
      await expect(
        page.getByRole('button', { name: t('workOrder.saveCorrect', { counts: '۴۴ سالم، ۶ خراب' }) }),
      ).toBeVisible();
    };
    const back = sample.delivered(workOrder, { accepted: 40, rework: 0, rejected: 0 });
    await onPage(page, workOrderAddress(workOrder.id), pageTitle, steps, async () => {
      await answerWorkOrder(page, back);
    });
  });

  test('work-order-take-back', async ({ page }) => {
    const sent = recordWrites(page);

    await onPage(page, workOrderAddress(workOrder.id), pageTitle, async () => {
      // Three zeros only take the check back, and the button says so.
      await correctButton(page).click();
      await field(page, 'receive.accepted').fill('0');
      await field(page, 'receive.rework').fill('0');
      await field(page, 'receive.rejected').fill('0');
      await page.getByLabel(t('workOrder.reasonField')).fill('روی برگهٔ اشتباه زده شد');
      await page.getByRole('button', { name: t('workOrder.takeBack', { number: '۳' }) }).click();
      await expect(page.getByText(t('workOrder.reversal', { number: '۳' }))).toBeVisible();
      expect(sent).toHaveLength(1);
      expect(sent[0]).toMatchObject([expect.any(String), { accepted: 0, rework: 0, rejected: 0 }]);
    });
  });

  test('work-order-stale', async ({ page }) => {
    await onPage(page, workOrderAddress(workOrder.id), pageTitle, async () => {
      // Corrected meanwhile from another page: the form closes on the work order as it is now.
      const row = workOrder.deliveries[2]!;
      const now = sample.corrected(workOrder, row.id, 'اصلاح از جای دیگر', { accepted: 44, rework: 10, rejected: 6 });
      await correctButton(page).click();
      await page.route('**/correction', (route) =>
        route.fulfill({ status: 409, json: { code: 'production.work_order_changed' } }),
      );
      await page.route(`**/panel/production/work-orders/${workOrder.id}`, (route) => route.fulfill({ json: now }));
      await field(page, 'receive.accepted').fill('40');
      await page.getByLabel(t('workOrder.reasonField')).fill('اشتباه بود');
      await page
        .getByRole('button', { name: t('workOrder.saveCorrect', { counts: '۴۰ سالم، ۱۰ برای تعمیر، ۵ خراب' }) })
        .click();

      await expect(page.getByText(t('workOrder.changed'))).toBeVisible();
      await expect(page.getByText(t('workOrder.reason', { reason: 'اصلاح از جای دیگر' }))).toBeVisible();
      await expect(page.getByLabel(t('workOrder.reasonField'))).toHaveCount(0);
    });
  });

  test('work-order-operator', async ({ page }) => {
    // The operator receives but does not correct (ADR 0035 question 1); the API refuses him too.
    const steps = async () => {
      await expect(page.getByRole('link', { name: t('workOrder.receive') })).toBeVisible();
      await expect(page.getByRole('button', { name: t('workOrder.correct') })).toHaveCount(0);
    };
    await onPage(page, workOrderAddress(workOrder.id), pageTitle, steps, () => signedInAs(page, 'operator'));
  });

  for (const [state, change, mark] of [
    ['settled', { settlement: { id: sample.workOrder.id, number: 3 } }, t('workOrder.settled', { number: '۳' })],
    ['cancelled', { isCancelled: true }, t('workOrder.cancelled')],
  ] as const) {
    test(`work-order-${state}`, async ({ page }) => {
      // Closed: marked, read only, for the owner too.
      const steps = async () => {
        await expect(page.getByText(mark, { exact: true })).toBeVisible();
        await expect(page.getByRole('link', { name: t('workOrder.receive') })).toHaveCount(0);
        await expect(page.getByRole('button', { name: t('workOrder.correct') })).toHaveCount(0);
      };
      await onPage(page, workOrderAddress(workOrder.id), pageTitle, steps, async () => {
        await answerWorkOrder(page, { outstanding: 0, reworkOutstanding: 0, ...change });
      });
    });
  }
});

test('receive-filled', async ({ page }) => {
  await onPage(page, receiveAddress.count(workOrder.id), title, async () => {
    await field(page, 'receive.accepted').fill('30');
    await field(page, 'receive.rework').fill('3');
    await field(page, 'receive.rejected').fill('2');
    await page.evaluate(() => document.fonts.ready);
    await expect(page).toHaveScreenshot('receive-filled.png', { fullPage: true });

    await page
      .getByRole('button', { name: t('receive.saveCounts', { counts: '۳۰ سالم، ۳ برای تعمیر، ۲ خراب' }) })
      .click();
    await expect(page.getByText(t('receive.doneTitle', { delivery: '۵', number: '۳۱' }))).toBeVisible();
    await expect(page.getByRole('link', { name: t('receive.another', { name }) })).toBeVisible();
    await expect(page).toHaveScreenshot('receive-done.png', { fullPage: true });
  });
});

test('work-order-correction', async ({ page }) => {
  await onPage(page, workOrderAddress(workOrder.id), pageTitle, async () => {
    await correctButton(page).click();
    await field(page, 'receive.accepted').fill('40');
    await field(page, 'receive.rejected').fill('10');
    await page.getByLabel(t('workOrder.reasonField')).fill('پنج تا خراب را سالم زده بودیم.');
    await expect(page).toHaveScreenshot('work-order-correction.png', { fullPage: true });
  });
});
