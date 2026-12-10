import { expect, test, type Page } from '@playwright/test';
import { payOf } from '../src/features/production/issueSteps';
import { workOrderAddress } from '../src/features/production/receiveSteps';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the changes made on a work order's page (task 2.9c): its pieces moved to someone
// else and a mistaken one cancelled (ADR 0036), an underpaid one made right with a credit (ADR
// 0041), and the page's one form at a time. The names are one word each, which is how
// scripts/check.ps1 names a failed one.

const { workOrder, issuedWorkOrder, account } = sample;
const him = workOrder.contractor.fullName;
const zahra = sample.contractorList[0]!;
const page31 = workOrderAddress(workOrder.id);
const title31 = t('workOrder.title', { number: '۳۱' });
const page32 = workOrderAddress(issuedWorkOrder.id);
const title32 = t('workOrder.title', { number: '۳۲' });

const moveButton = (page: Page) => page.getByRole('button', { name: t('moveWork.open') });
const cancelButton = (page: Page) => page.getByRole('button', { name: t('cancelWork.open'), exact: true });
const creditButton = (page: Page) => page.getByRole('button', { name: t('credit.open'), exact: true });
const correctButton = (page: Page) => page.getByRole('button', { name: t('workOrder.correctLabel', { number: '۳' }) });
const picker = (page: Page) => page.getByRole('combobox', { name: t('moveWork.to') });
const moveForm = (page: Page) => page.getByRole('form', { name: t('moveWork.title', { number: '۳۱' }) });
const creditForm = (page: Page) => page.getByRole('form', { name: t('credit.title', { number: '۳۱' }) });
const saveMove = (page: Page, count: string) =>
  page.getByRole('button', { name: t('moveWork.saveCount', { count, name: zahra.fullName }) });
const amountField = (page: Page) => page.getByLabel(t('credit.amount'));

/** What was sent to the work orders and the accounts, in order: the path's last word and the body. */
function recordWrites(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    const path = new URL(request.url()).pathname;
    if (request.method() === 'POST' && /^\/panel\/(production\/work-orders|ledger)\//.test(path)) {
      sent.push([path.split('/').at(-1), request.postDataJSON()]);
    }
  });
  return sent;
}

/** Answers the work order as something else: settled, its order closed, changed since. */
async function answerWorkOrder(page: Page, change: Partial<typeof workOrder>) {
  await page.route(`**/panel/production/work-orders/${workOrder.id}`, (route) =>
    route.fulfill({ json: { ...workOrder, ...change } }),
  );
}

/** Answers one write with a refusal. */
async function refuse(page: Page, path: string, status: number, code: string) {
  await page.route(path, (route) => route.fulfill({ status, json: { code } }));
}

/** Answers the session as someone of another role. */
async function signedInAs(page: Page, role: 'manager' | 'operator') {
  await page.route('**/panel/auth/refresh', (route) =>
    route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
  );
  await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
}

/** The move filled in by clicks: so many pieces to Zahra, at the model's rate, in seven days. */
async function fillMove(page: Page, count: string) {
  await moveButton(page).click();
  await page.getByLabel(t('issue.count')).fill(count);
  await page.getByRole('option', { name: zahra.fullName }).click();
  await page.getByRole('button', { name: t('issue.modelRate'), exact: true }).click();
  await page.getByLabel(t('issue.days')).fill('7');
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('move-keyboard', async ({ page }) => {
    const sent = recordWrites(page);

    const steps = async () => {
      await moveButton(page).focus();
      await page.keyboard.press('Enter');

      // The count starts empty with the focus; Escape closes it and gives the focus back.
      await expect(page.getByLabel(t('issue.count'))).toBeFocused();
      await expect(page.getByLabel(t('issue.count'))).toHaveValue('');
      await page.keyboard.press('Escape');
      await expect(moveButton(page)).toBeFocused();
      await page.keyboard.press('Enter');

      // What stays with him is said as the count is typed: the rework stays as long as a piece does.
      await page.keyboard.type('۱۵');
      await expect(page.getByText(t('moveWork.staysRework', { count: '۲۵', rework: '۱۰', name: him }))).toBeVisible();
      await page.keyboard.press('Enter');

      // Only those who do this kind of work, without the one who has the pieces.
      await expect(picker(page)).toBeFocused();
      await expect(page.getByRole('option')).toHaveText([new RegExp(zahra.fullName)]);
      await page.keyboard.type('زه');
      await expect(page.getByRole('listbox')).not.toHaveAttribute('aria-busy', 'true');
      await page.keyboard.press('Enter');

      // The rate is asked for her, neither answer chosen, with the rates given before.
      const model = page.getByRole('button', { name: t('issue.modelRate'), exact: true });
      await expect(model).toBeFocused();
      await expect(model).toHaveAttribute('aria-pressed', 'false');
      await expect(page.getByText(t('issue.lastTo', { name: zahra.fullName, number: '۲۵' }))).toBeVisible();
      await expect(page.getByText(t('issue.lastTo', { name: him, number: '۳۱' }))).toBeVisible();
      await page.keyboard.press('Space');
      await expect(page.getByText(formatRial(payOf(15, 420_000)))).toBeVisible();
      await page.keyboard.press('Enter');
      await expect(page.getByLabel(t('issue.days'))).toBeFocused();
      await page.keyboard.type('7');
      await page.keyboard.press('Enter');
      await expect(saveMove(page, '۱۵')).toBeFocused();
      expect(sent).toEqual([]);
      await page.keyboard.press('Enter');

      // Moved: the page stays, the focus on the new work order's link, and nobody else is blamed.
      const link = page.getByRole('link', { name: t('receive.workOrderOf', { number: '۳۳', name: zahra.fullName }) });
      await expect(link).toBeFocused();
      await expect(page.getByText(t('moveWork.done', { count: '۱۵', name: zahra.fullName }))).toBeVisible();
      await expect(page.getByText(t('workOrder.changed'))).toHaveCount(0);
      await expect(moveForm(page)).toHaveCount(0);
      await expect(moveButton(page)).toBeVisible();
      expect(sent).toEqual([
        [
          'moves',
          {
            revision: 4,
            quantity: 15,
            contractorId: zahra.id,
            dueOn: '2026-12-02',
            rateKind: 'model',
            rate: 420_000,
          },
        ],
      ]);
    };
    // The operator moves work as he issues it (ADR 0036 question 3).
    await onPage(page, page31, title31, steps, () => signedInAs(page, 'operator'));
  });

  test('move-missing', async ({ page }) => {
    const sent = recordWrites(page);

    await onPage(page, page31, title31, async () => {
      await moveButton(page).click();
      await page.getByRole('button', { name: t('moveWork.save'), exact: true }).click();
      await expect(page.getByText(t('issue.countMissing'))).toBeVisible();
      await expect(page.getByText(t('moveWork.toMissing'))).toBeVisible();
      await expect(page.getByText(t('issue.daysMissing'))).toBeVisible();
      await expect(page.getByLabel(t('issue.count'))).toBeFocused();

      // More than is with him, and no answer to the rate question.
      await page.keyboard.type('41');
      await page.getByRole('option', { name: zahra.fullName }).click();
      await page.getByRole('button', { name: t('moveWork.save'), exact: true }).click();
      await expect(page.getByText(t('moveWork.over', { out: '۴۰', name: him }))).toBeVisible();
      await expect(page.getByText(t('issue.rateMissing'))).toBeVisible();

      // Every piece: nothing stays, and the rework goes with it, unpaid to him.
      await page.getByRole('button', { name: t('issue.all', { count: '۴۰' }) }).click();
      await expect(page.getByText(t('moveWork.nothingStays', { name: him }))).toBeVisible();
      await expect(page.getByText(t('moveWork.reworkMoved', { count: '۱۰', name: him }))).toBeVisible();

      // Another rate, a tenth of the model's: warned of, as when issuing. Someone else picked, or the
      // same again, is asked the rate again.
      await page.getByRole('button', { name: t('issue.otherRate') }).click();
      await page.keyboard.type('42000');
      await expect(page.getByText(t('rates.form.muchLower', { rate: t('issue.modelRateName') }))).toBeVisible();
      await page.getByRole('button', { name: t('picker.change') }).click();
      await expect(picker(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(page.getByRole('button', { name: t('issue.otherRate') })).toHaveAttribute('aria-pressed', 'false');
      expect(sent).toEqual([]);
    });
  });

  test('move-rate', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // The model's rate changed meanwhile: the new one is shown and the question asked again.
      await fillMove(page, '15');
      await refuse(page, '**/moves', 409, 'production.rate_changed');
      await page.route('**/issuing?**', (route) =>
        route.fulfill({
          json: { ...sample.movingRates, modelRate: { amount: 440_000, startsOn: '2026-11-25' } },
        }),
      );
      await saveMove(page, '۱۵').click();
      await expect(page.getByText(errorMessage('production.rate_changed'))).toBeVisible();
      await expect(page.getByText(formatRial(440_000))).toBeVisible();
      const model = page.getByRole('button', { name: t('issue.modelRate'), exact: true });
      await expect(model).toHaveAttribute('aria-pressed', 'false');
      await expect(model).toBeFocused();
      await expect(page.getByLabel(t('issue.count'))).toHaveValue('۱۵');

      // The refusal of the whole move stays at its end.
      await page.unroute('**/moves');
      await refuse(page, '**/moves', 409, 'production.order_changed');
      await model.click();
      await saveMove(page, '۱۵').click();
      await expect(page.getByText(t('moveWork.orderMoved'))).toBeVisible();
      await expect(moveForm(page)).toBeVisible();
    });
  });

  test('move-stale', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // Moved meanwhile, perhaps by this very save with its answer lost: the form closes on the work
      // order as it is now, with the row to see, and the keyboard keeps its place.
      await fillMove(page, '15');
      await refuse(page, '**/moves', 409, 'production.work_order_changed');
      await answerWorkOrder(page, sample.moved(workOrder, 15));
      await saveMove(page, '۱۵').click();
      await expect(page.getByText(t('workOrder.changed'))).toBeVisible();
      await expect(moveForm(page)).toHaveCount(0);
      await expect(moveButton(page)).toBeFocused();
      await expect(
        page.getByRole('link', { name: t('receive.workOrderOf', { number: '۳۳', name: zahra.fullName }) }),
      ).toBeVisible();
    });
  });

  test('move-all', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // Nothing is left with him: no more actions, and the badge does not say that work came back.
      await fillMove(page, '40');
      await saveMove(page, '۴۰').click();
      await expect(page.getByText(t('workOrder.finished'), { exact: true })).toBeVisible();
      await expect(moveButton(page)).toHaveCount(0);
      await expect(page.getByRole('link', { name: t('workOrder.receive') })).toHaveCount(0);
    });
  });

  test('move-closed', async ({ page }) => {
    const steps = async () => {
      // A closed order gives nothing out: said before anything is typed, with where it is opened.
      await moveButton(page).click();
      await expect(page.getByText(t('moveWork.orderClosed', { number: '۱۴' }))).toBeVisible();
      await expect(page.getByRole('link', { name: t('moveWork.toOrder', { number: '۱۴' }) })).toBeVisible();
      await expect(page.getByLabel(t('issue.count'))).toHaveCount(0);
      await page.keyboard.press('Enter');
      await expect(moveButton(page)).toBeFocused();
    };
    await onPage(page, page31, title31, steps, () =>
      answerWorkOrder(page, { productionOrder: { ...workOrder.productionOrder, isClosed: true } }),
    );
  });

  test('cancel-keyboard', async ({ page }) => {
    const sent = recordWrites(page);

    const steps = async () => {
      await cancelButton(page).focus();
      await page.keyboard.press('Enter');
      await expect(page.getByLabel(t('cancelWork.reason'))).toBeFocused();

      // No reason is refused, and nothing is sent.
      await page.keyboard.press('Enter');
      const save = page.getByRole('button', { name: t('cancelWork.save', { number: '۳۲' }) });
      await expect(save).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('workOrder.reasonMissing'))).toBeVisible();
      await expect(page.getByLabel(t('cancelWork.reason'))).toBeFocused();
      expect(sent).toEqual([]);

      await page.keyboard.type('تعداد اشتباه بود');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('workOrder.cancelled'), { exact: true })).toBeVisible();
      await expect(page.getByText(t('workOrder.reason', { reason: 'تعداد اشتباه بود' }))).toBeVisible();
      await expect(page.getByRole('listitem').filter({ hasText: 'تعداد اشتباه بود' })).toBeFocused();
      await expect(cancelButton(page)).toHaveCount(0);
      await expect(moveButton(page)).toHaveCount(0);
      expect(sent).toEqual([['cancellation', { revision: 1, reason: 'تعداد اشتباه بود' }]]);
    };
    await onPage(page, page32, title32, steps, () => signedInAs(page, 'operator'));
  });

  test('cancel-delivered', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // A check stands: it is not cancelled, the rest is moved instead.
      await expect(moveButton(page)).toBeVisible();
      await expect(cancelButton(page)).toHaveCount(0);
    });
  });

  test('cancel-refused', async ({ page }) => {
    await onPage(page, page32, title32, async () => {
      await cancelButton(page).click();
      await refuse(page, '**/cancellation', 422, 'production.work_order_settled');
      await page.getByLabel(t('cancelWork.reason')).fill('اشتباه بود');
      await page.getByRole('button', { name: t('cancelWork.save', { number: '۳۲' }) }).click();
      await expect(page.getByText(errorMessage('production.work_order_settled'))).toBeVisible();
      expect(errorMessage('production.work_order_settled')).not.toBe(errorMessage('errors.unknown'));
      await expect(page.getByLabel(t('cancelWork.reason'))).toHaveValue('اشتباه بود');
    });
  });

  test('credit-keyboard', async ({ page }) => {
    const sent = recordWrites(page);

    const steps = async () => {
      // The credits of this work order only, the one taken back marked, and the pay with the rest.
      const list = page.getByRole('list', { name: t('credit.list') });
      await expect(list.getByRole('listitem')).toHaveCount(2);
      await expect(list.getByText(t('workOrder.reversed'))).toHaveCount(1);
      await expect(page.getByText(formatRial(21_600_000))).toBeVisible();

      await creditButton(page).focus();
      await page.keyboard.press('Enter');
      await expect(amountField(page)).toBeFocused();
      await expect(page.getByText(t('credit.openNote'))).toBeVisible();

      // Neither is left out, and nothing is sent in the middle.
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('credit.amountMissing'))).toBeVisible();
      await expect(page.getByText(t('workOrder.reasonMissing'))).toBeVisible();
      await expect(amountField(page)).toBeFocused();

      // A zero too many is warned of, over what all fifty would pay; the right one is not.
      await page.keyboard.type('22500001');
      await expect(page.getByText(t('credit.muchHigher', { count: '۵۰' }))).toBeVisible();
      await page.keyboard.press('Control+A');
      await page.keyboard.type('900000');
      await expect(page.getByText(t('credit.muchHigher', { count: '۵۰' }))).toHaveCount(0);
      await expect(page.getByText(t('credit.adds', { name: him, number: '۳۱' }))).toBeVisible();
      await page.keyboard.press('Enter');
      await page.keyboard.type('نرخ کم بود');
      await page.keyboard.press('Enter');
      await expect(
        page.getByRole('button', { name: t('credit.saveAmount', { amount: formatRial(900_000) }) }),
      ).toBeFocused();
      expect(sent).toEqual([]);
      await page.keyboard.press('Enter');

      await expect(page.getByText(t('credit.done', { number: '۳۱' }))).toBeVisible();
      await expect(list.getByRole('listitem')).toHaveCount(3);
      await expect(page.getByText(formatRial(22_500_000))).toBeVisible();
      await expect(creditButton(page)).toBeFocused();
      await expect(page.getByText(t('credit.changed', { name: him }))).toHaveCount(0);
      expect(sent).toEqual([
        ['credits', { revision: account.revision, workOrderId: workOrder.id, amount: 900_000, reason: 'نرخ کم بود' }],
      ]);
    };
    await onPage(page, page31, title31, steps, () => signedInAs(page, 'manager'));
  });

  test('credit-settled', async ({ page }) => {
    const steps = async () => {
      // Closed to every other change, and still credited, with no word about its counts.
      await expect(page.getByText(t('workOrder.settled', { number: '۳' }), { exact: true })).toBeVisible();
      await expect(moveButton(page)).toHaveCount(0);
      await expect(cancelButton(page)).toHaveCount(0);
      await expect(page.getByRole('button', { name: t('workOrder.correct') })).toHaveCount(0);
      await creditButton(page).click();
      await expect(amountField(page)).toBeFocused();
      await expect(page.getByText(t('credit.openNote'))).toHaveCount(0);
      await page.keyboard.press('Escape');
      await expect(creditButton(page)).toBeFocused();
    };
    await onPage(page, page31, title31, steps, () =>
      answerWorkOrder(page, {
        outstanding: 0,
        reworkOutstanding: 0,
        settlement: { id: workOrder.id, number: 3 },
      }),
    );
  });

  test('credit-operator', async ({ page }) => {
    const steps = async () => {
      // The operator sees the credits, so the pay reads whole, and records none (ADR 0041 point 6).
      await expect(page.getByRole('list', { name: t('credit.list') })).toBeVisible();
      await expect(creditButton(page)).toHaveCount(0);
    };
    await onPage(page, page31, title31, steps, () => signedInAs(page, 'operator'));
  });

  test('credit-stale', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // Recorded meanwhile, perhaps by this very save: the form closes on the credits as they are.
      await creditButton(page).click();
      await amountField(page).fill('900000');
      await page.getByLabel(t('credit.reason')).fill('نرخ کم بود');
      await refuse(page, '**/credits', 409, 'ledger.account_changed');
      const now = sample.withCredit(account, { workOrderId: workOrder.id, amount: 900_000, reason: 'نرخ کم بود' });
      await page.route(`**/panel/ledger/contractors/${account.contractor.id}`, (route) => route.fulfill({ json: now }));
      await page.getByRole('button', { name: t('credit.saveAmount', { amount: formatRial(900_000) }) }).click();

      await expect(page.getByText(t('credit.changed', { name: him }))).toBeVisible();
      await expect(creditForm(page)).toHaveCount(0);
      await expect(page.getByRole('list', { name: t('credit.list') }).getByRole('listitem')).toHaveCount(3);
      await expect(creditButton(page)).toBeFocused();

      // Opened again, it is on the account as it is now, and starts empty.
      await creditButton(page).click();
      await expect(page.getByText(t('credit.changed', { name: him }))).toHaveCount(0);
      await expect(amountField(page)).toHaveValue('');
    });
  });

  test('one-form', async ({ page }) => {
    await onPage(page, page31, title31, async () => {
      // Opening another form closes the one that was open.
      await moveButton(page).click();
      await expect(moveForm(page)).toBeVisible();
      await correctButton(page).click();
      await expect(moveForm(page)).toHaveCount(0);
      await expect(page.getByLabel(t('workOrder.reasonField'))).toBeVisible();
      await creditButton(page).click();
      await expect(page.getByLabel(t('workOrder.reasonField'))).toHaveCount(0);
      await expect(creditForm(page)).toBeVisible();

      // While one is saved the others wait, so two saves of the page never meet.
      await fillMove(page, '15');
      let answer = () => {};
      const held = new Promise<void>((resolve) => (answer = resolve));
      await page.route('**/moves', async (route) => {
        await held;
        await route.fallback();
      });
      await saveMove(page, '۱۵').click();
      await expect(creditButton(page)).toBeDisabled();
      await expect(correctButton(page)).toBeDisabled();
      answer();
      await expect(page.getByText(t('moveWork.done', { count: '۱۵', name: zahra.fullName }))).toBeVisible();
      await expect(creditButton(page)).toBeEnabled();
    });
  });

  test('credits-unread', async ({ page }) => {
    const steps = async () => {
      // The account did not load: the rest of the page is there, and it can be read again.
      await expect(page.getByText(errorMessage('server.unexpected'))).toBeVisible();
      await expect(moveButton(page)).toBeVisible();
      await page.unroute('**/panel/ledger/contractors/*');
      await page.getByRole('button', { name: t('list.retry') }).click();
      await expect(page.getByRole('list', { name: t('credit.list') })).toBeVisible();
    };
    await onPage(page, page31, title31, steps, () =>
      refuse(page, '**/panel/ledger/contractors/*', 500, 'server.unexpected'),
    );
  });
});

test('move-filled', async ({ page }) => {
  await onPage(page, page31, title31, async () => {
    await fillMove(page, '35');
    await page.evaluate(() => document.fonts.ready);
    await expect(page).toHaveScreenshot('work-order-move.png', { fullPage: true });
  });
});

test('cancel-filled', async ({ page }) => {
  await onPage(page, page32, title32, async () => {
    await cancelButton(page).click();
    await page.getByLabel(t('cancelWork.reason')).fill('تعداد را اشتباه نوشته بودیم');
    await expect(page).toHaveScreenshot('work-order-cancel.png', { fullPage: true });
  });
});

test('credit-filled', async ({ page }) => {
  await onPage(page, page31, title31, async () => {
    await creditButton(page).click();
    await amountField(page).fill('1350000');
    await page.getByLabel(t('credit.reason')).fill('نرخ را کم نوشته بودیم');
    await expect(page).toHaveScreenshot('work-order-credit.png', { fullPage: true });
  });
});
