import { expect, test, type Page } from '@playwright/test';
import { magnitude } from '@yalfan/shared/format/balance';
import { formatDay } from '@yalfan/shared/format/dates';
import { formatRial } from '@yalfan/shared/format/money';
import { accountAddress } from '../src/features/ledger/account';
import { expenseCategoriesAddress, inOrder } from '../src/features/money/categories';
import { moneyAccountAddress, moneyAddress, movementTitle } from '../src/features/money/money';
import { spendingAddress } from '../src/features/money/spending';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, onWholePixel, recordRequests } from './open';
import * as sample from './sample';

// Behaviour tests of the workshop's own accounts (task 7.1b, ADR 0093): money that came in, went out or went to another
// account, what it went on (task 7.3, ADR 0096), what each month cost (task 7.3b) and what of every month is not recorded (7.3c), a row taken back, an opening balance written again, a page that has gone
// stale, and nobody but the owner and the manager. The names are one word each, which is how scripts/check.ps1 names a failed one.

const [bank, till, saman, old] = sample.moneyAccounts as [
  sample.SampleMoneyAccount,
  sample.SampleMoneyAccount,
  sample.SampleMoneyAccount,
  sample.SampleMoneyAccount,
];
const categoryOf = (which: sample.ExpenseKind, at = 0) =>
  inOrder(sample.expenseCategories).filter((each) => each.kind === which)[at]!;
const rent = categoryOf('expense');
const other = categoryOf('other');
const personal = categoryOf('personal');
const path = (account: sample.SampleMoneyAccount) => moneyAccountAddress(account.id);

const recordButton = (page: Page) => page.getByRole('button', { name: t('moneyForm.open'), exact: true });
const form = (page: Page) => page.getByRole('form', { name: t('moneyForm.title') });
const chip = (page: Page, name: string) => form(page).getByRole('button', { name, exact: true });
const kind = (page: Page, which: 'in' | 'out' | 'transfer') => chip(page, t(`moneyForm.kind.${which}`));
const save = (page: Page, which: 'in' | 'out' | 'transfer') =>
  form(page).getByRole('button', { name: t(`moneyForm.save.${which}`) });
const amount = (page: Page) => page.getByRole('textbox', { name: t('pay.amount') });
/** Why, in words: of money that came in, of «متفرقه», and of any other category, which says enough without them. */
const reason = (page: Page, which: 'in' | 'other' | 'more') =>
  page.getByRole('textbox', { name: t(`moneyForm.reason.${which}`), exact: true });
/** What is in the account, at the top of its page. */
const balance = (page: Page) => page.getByRole('definition').first();
/** What will be in it, in the open form. */
const after = (page: Page) => form(page).getByRole('definition').last();
const table = (page: Page) => page.getByRole('table', { name: t('moneyRows.title') });
const rows = (page: Page) => table(page).getByRole('row');
const dialog = (page: Page) => page.getByRole('dialog');
const takeBackButton = (page: Page, row: sample.SampleMoneyAccount['rows'][number]) =>
  page
    .getByRole('button', {
      name: t('movements.takeBackLabel', {
        title: movementTitle(row),
        amount: formatRial(magnitude(row.amount)),
        date: formatDay(row.occurredOn),
      }),
      exact: true,
    })
    .filter({ visible: true });

/** What was sent to the accounts, or to the address given, in order: the path's last word and the body. */
function recordWrites(page: Page, to = '/panel/money-accounts'): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    const address = new URL(request.url()).pathname;
    if (request.method() !== 'GET' && address.startsWith(to)) {
      sent.push([address.split('/').at(-1), request.postDataJSON()]);
    }
  });
  return sent;
}

/** Answers the reads of an account as another one, as someone else has left it. */
async function answerAs(page: Page, account: sample.SampleMoneyAccount) {
  const items = account.rows.toReversed();
  await page.route(`**/panel/money-accounts/${account.id}`, (route) =>
    route.fulfill({ json: sample.moneyDetails(account) }),
  );
  await page.route(`**/panel/money-accounts/${account.id}/movements?*`, (route) => {
    const asked = Number(new URL(route.request().url()).searchParams.get('page'));
    return route.fulfill({
      json: { items: items.slice((asked - 1) * 20, asked * 20), totalCount: items.length, page: asked, pageSize: 20 },
    });
  });
}

test('money-out', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(bank), bank.name, async () => {
    await expect(balance(page)).toContainText(formatRial(903_500_000));

    // From the keyboard alone: what happened, with nothing chosen, then what it went on, with nothing chosen either, the
    // amount, the day as it stands, and a word about it for whoever wants one.
    await recordButton(page).focus();
    await page.keyboard.press('Enter');
    await expect(kind(page, 'in')).toBeFocused();
    await expect(kind(page, 'in')).toHaveAttribute('aria-pressed', 'false');
    await expect(amount(page)).toHaveCount(0);
    await page.keyboard.press('Tab');
    await page.keyboard.press('Space');
    await expect(chip(page, rent.name)).toBeFocused();
    await expect(chip(page, rent.name)).toHaveAttribute('aria-pressed', 'false');
    await expect(form(page).getByText(t('moneyForm.notPayments'))).toBeVisible();
    await expect(amount(page)).toHaveCount(0);
    await expect(save(page, 'out')).toHaveCount(0);
    await page.keyboard.press('Space');
    await expect(amount(page)).toBeFocused();
    await page.keyboard.type('15500000');
    await expect(after(page)).toContainText(formatRial(888_000_000));
    for (let press = 0; press < 4; press++) {
      await page.keyboard.press('Enter');
    }

    await expect(reason(page, 'more')).toBeFocused();
    await page.keyboard.type('آذر');
    await page.keyboard.press('Enter');
    await expect(save(page, 'out')).toBeFocused();
    expect(sent).toEqual([]);
    await page.keyboard.press('Enter');

    await expect(page.getByText(t('moneyForm.done', { title: rent.name }))).toBeVisible();
    await expect(balance(page)).toContainText(formatRial(888_000_000));
    await expect(rows(page).nth(1)).toContainText(rent.name);
    await expect(rows(page).nth(1)).toContainText('آذر');
    await expect(recordButton(page)).toBeFocused();
    await expect(page.getByRole('alert')).toHaveCount(0);
    expect(sent).toEqual([
      [
        'movements',
        {
          revision: 9,
          kind: 'out',
          amount: 15_500_000,
          occurredOn: sample.today,
          reason: 'آذر',
          expenseCategoryId: rent.id,
        },
      ],
    ]);
  });
});

test('money-category', async ({ page }) => {
  const sent = recordWrites(page);
  // Written out, not worked out by the page's own code: the order of the alphabet, the two that are no ordinary expense last.
  const offered = [
    'اجاره',
    'تعمیر چرخ',
    'خرید پارچه و وسایل',
    'دستمزد کارگران',
    'قبض‌ها',
    'کرایه و حمل',
    'متفرقه',
    'برداشت شخصی',
  ];
  const toList = page.getByRole('link', { name: t('moneyForm.categoryEdit') });

  await onPage(page, path(bank), bank.name, async () => {
    // What it went on is asked before the amount: those in use alone, «متفرقه» and what the owner took last, and the
    // way to the list, which goes once one is pressed, or what is typed by then would be lost.
    await recordButton(page).click();
    await kind(page, 'out').click();
    const asked = form(page).getByRole('group', { name: t('moneyForm.category') });
    await expect(asked.getByRole('button')).toHaveText(offered);
    await expect(toList).toBeVisible();
    await page.mouse.move(0, 0);
    await expect(page).toHaveScreenshot('money-category.png', { fullPage: true });
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);

    // What the owner takes home is said to be no expense of the workshop's.
    await chip(page, personal.name).click();
    await expect(toList).toHaveCount(0);
    await expect(form(page)).toContainText(t('moneyForm.personal'));
    await amount(page).fill('3500000');
    // Another one keeps the amount. «متفرقه» has to be said in words, and the others do not.
    await chip(page, other.name).click();
    await expect(form(page)).not.toContainText(t('moneyForm.personal'));
    await expect(amount(page)).toHaveValue('۳٬۵۰۰٬۰۰۰');
    await save(page, 'out').click();
    await expect(form(page)).toContainText(t('moneyForm.reasonMissing'));
    await expect(reason(page, 'other')).toBeFocused();
    expect(sent).toEqual([]);
    await chip(page, personal.name).click();
    await expect(form(page)).not.toContainText(t('moneyForm.reasonMissing'));
    await save(page, 'out').click();

    await expect(page.getByText(t('moneyForm.done', { title: personal.name }))).toBeVisible();
    await expect(balance(page)).toContainText(formatRial(900_000_000));
    expect(sent).toEqual([
      [
        'movements',
        {
          revision: 9,
          kind: 'out',
          amount: 3_500_000,
          occurredOn: sample.today,
          reason: null,
          expenseCategoryId: personal.id,
        },
      ],
    ]);
  });
});

test('money-words', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(till), till.name, async () => {
    // Typed as money that came in, and then seen to have gone out: the amount is the same, and what it was for is not,
    // so it is neither left in the rent's optional box nor saved with it.
    await recordButton(page).click();
    await kind(page, 'in').click();
    await amount(page).fill('2000000');
    await reason(page, 'in').fill('فروش ده کیف');
    await kind(page, 'out').click();
    // The way to the list would lose what is typed, though none is pressed yet.
    await expect(chip(page, rent.name)).toBeVisible();
    await expect(page.getByRole('link', { name: t('moneyForm.categoryEdit') })).toHaveCount(0);
    await chip(page, other.name).click();
    await expect(reason(page, 'other')).toHaveValue('');
    await reason(page, 'other').fill('ناهار کارگاه');
    await chip(page, rent.name).click();
    await expect(amount(page)).toHaveValue('۲٬۰۰۰٬۰۰۰');
    await expect(reason(page, 'more')).toHaveValue('');
    // Back to a question, back to its own words.
    await kind(page, 'in').click();
    await expect(reason(page, 'in')).toHaveValue('فروش ده کیف');
    await kind(page, 'out').click();
    await save(page, 'out').click();
    await expect(page.getByText(t('moneyForm.done', { title: rent.name }))).toBeVisible();
    expect(sent).toEqual([
      [
        'movements',
        {
          revision: 4,
          kind: 'out',
          amount: 2_000_000,
          occurredOn: sample.today,
          reason: null,
          expenseCategoryId: rent.id,
        },
      ],
    ]);
  });
});

test('money-category-gone', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(till), till.name, async () => {
    // One the API does not know, said beside them, with what was typed as it was.
    await recordButton(page).click();
    await kind(page, 'out').click();
    await chip(page, rent.name).click();
    await amount(page).fill('1000000');
    await page.route('**/panel/money-accounts/*/movements', (route) =>
      route.fulfill({ status: 404, json: { code: 'expense_category.not_found' } }),
    );
    await save(page, 'out').click();
    await expect(form(page).getByRole('group', { name: t('moneyForm.category') })).toContainText(
      errorMessage('expense_category.not_found'),
    );
    await expect(chip(page, rent.name)).toBeFocused();
    await expect(amount(page)).toHaveValue('۱٬۰۰۰٬۰۰۰');

    // None in use: nothing to press, and the way to the list, where one is switched on.
    await page.unroute('**/panel/money-accounts/*/movements');
    await page.route('**/panel/expense-categories', (route) =>
      route.fulfill({ json: sample.expenseCategories.map((each) => ({ ...each, isActive: false })) }),
    );
    await page.reload();
    await recordButton(page).click();
    await kind(page, 'out').click();
    await expect(form(page)).toContainText(t('moneyForm.categoryNone'));
    await expect(save(page, 'out')).toHaveCount(0);
    await page.unroute('**/panel/expense-categories');
    await page.getByRole('link', { name: t('moneyForm.categoryEdit') }).click();
    await expect(page).toHaveURL(new RegExp(`${expenseCategoriesAddress}$`));
  });
});

test('money-categories', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page, '/panel/expense-categories');
  const added = page.getByLabel(t('expenses.add'));
  const tab = (name: string) => page.getByRole('navigation', { name: t('moneyAccounts.title') }).getByText(name);

  await onPage(page, moneyAddress, bank.name, async () => {
    // A tab of the same page, each marked at its own address alone.
    await expect(tab(t('moneyAccounts.tab'))).toHaveAttribute('aria-current', 'page');
    await tab(t('expenses.tab')).click();
    await expect(tab(t('expenses.tab'))).toHaveAttribute('aria-current', 'page');
    await expect(tab(t('moneyAccounts.tab'))).not.toHaveAttribute('aria-current');
    await expect(page.getByRole('link', { name: t('moneyAccounts.new') })).toHaveCount(0);

    // One already there, though switched off, is refused and stays typed; a new one is there at once.
    await added.fill('کارمزد بانک');
    await page.keyboard.press('Enter');
    await expect(page.getByText(errorMessage('expense_category.name_taken'))).toBeVisible();
    await expect(added).toHaveValue('کارمزد بانک');
    await added.fill('بیمه');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('switch', { name: t('list.activeLabel', { name: 'بیمه' }) })).toBeChecked();

    // Renamed where it stands, and one no longer used switched off, which is how it leaves the form.
    await page.getByRole('button', { name: t('list.renameButton', { name: rent.name }) }).click();
    await page.getByLabel(t('list.renameLabel', { name: rent.name })).fill('اجارهٔ کارگاه');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('button', { name: t('list.renameButton', { name: 'اجارهٔ کارگاه' }) })).toBeVisible();
    await page.getByRole('switch', { name: t('list.activeLabel', { name: 'تعمیر چرخ' }) }).click();
    await expect(page.getByRole('switch', { name: t('list.activeLabel', { name: 'تعمیر چرخ' }) })).not.toBeChecked();
    expect(sent).toEqual([
      ['expense-categories', { name: 'کارمزد بانک' }],
      ['expense-categories', { name: 'بیمه' }],
      [rent.id, { name: 'اجارهٔ کارگاه' }],
      ['deactivate', null],
    ]);

    await tab(t('moneyAccounts.tab')).click();
    await page.getByRole('link', { name: bank.name }).filter({ visible: true }).first().click();
    await recordButton(page).click();
    await kind(page, 'out').click();
    await expect(chip(page, 'بیمه')).toBeVisible();
    await expect(chip(page, 'اجارهٔ کارگاه')).toBeVisible();
    await expect(chip(page, 'تعمیر چرخ')).toHaveCount(0);
  });
});

/** The name over the month the page is on, its two ways out of it, and what the month cost in all. */
const monthName = (page: Page) => page.getByRole('heading', { level: 2 });
const monthBefore = (page: Page) => page.getByRole('button', { name: t('spending.previous') });
const monthAfter = (page: Page) => page.getByRole('button', { name: t('spending.next') });
const spendingRow = (page: Page, name: string) =>
  page
    .getByRole('table', { name: t('spending.tab') })
    .getByRole('row')
    .filter({ hasText: name });

test('money-spending', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, moneyAddress, bank.name, async () => {
    await page.getByRole('link', { name: t('spending.tab'), exact: true }).click();
    // 126,500,000 of cloth, 12,000,000 to a contractor, 4,350,000 of «متفرقه» and 2,000,000 of bills; money moved between
    // the accounts is none of it. The month before is the rent alone, the first of its two rows taken back.
    await expect(monthName(page)).toHaveText('آذر ۱۴۰۵');
    await expect(balance(page)).toContainText(formatRial(144_850_000));
    await expect(page.getByText(t('spending.total', { month: 'آذر، تا امروز' }))).toBeVisible();
    await expect(page.getByRole('columnheader')).toHaveText([
      t('spending.columnFor'),
      'آذر، تا امروز',
      'آبان، از روز ۲۳',
    ]);
    await expect(page.getByText(t('spending.since', { date: formatDay('2026-11-14') }))).toBeVisible();
    await expect(spendingRow(page, t('spending.contractors'))).toContainText(formatRial(12_000_000));
    await expect(spendingRow(page, rent.name)).toContainText(formatRial(18_000_000));
    await expect(spendingRow(page, t('account.sum'))).toContainText(formatRial(144_850_000));
    await expect(monthAfter(page)).toBeDisabled();

    // A month back from the keyboard, its own in the address; there is nothing before the accounts were added.
    await monthBefore(page).focus();
    await page.keyboard.press('Enter');
    await expect(balance(page)).toContainText(formatRial(18_000_000));
    await expect(monthName(page)).toHaveText('آبان ۱۴۰۵');
    expect(new URL(page.url()).search).toBe('?month=1405-08');
    await expect(page.getByRole('columnheader')).toHaveText([t('spending.columnFor'), 'آبان، از روز ۲۳']);
    await expect(monthBefore(page)).toBeDisabled();
    await expect(page.getByRole('link', { name: t('spending.tab'), exact: true })).toHaveAttribute(
      'aria-current',
      'page',
    );
    await monthAfter(page).click();
    await expect(balance(page)).toContainText(formatRial(144_850_000));
    expect(new URL(page.url()).search).toBe('');
    await page.goBack();
    await expect(monthName(page)).toHaveText('آبان ۱۴۰۵');
    await page.goBack();
    await expect(monthName(page)).toHaveText('آذر ۱۴۰۵');

    // An expense recorded since the page was last open is in it.
    await page.getByRole('link', { name: t('moneyAccounts.tab'), exact: true }).click();
    await page.getByRole('link', { name: bank.name }).filter({ visible: true }).first().click();
    await recordButton(page).click();
    await kind(page, 'out').click();
    await chip(page, rent.name).click();
    await amount(page).fill('80000000');
    await save(page, 'out').click();
    await expect(page.getByText(t('moneyForm.done', { title: rent.name }))).toBeVisible();
    await page.getByRole('link', { name: t('moneyAccounts.back') }).click();
    await page.getByRole('link', { name: t('spending.tab'), exact: true }).click();
    await expect(balance(page)).toContainText(formatRial(224_850_000));
  });
});

test('money-spending-months', async ({ page }) => {
  const { month, before } = sample.spendingMonths;
  await onPage(
    page,
    `${spendingAddress}?month=1405-08`,
    t('spending.contractors'),
    async () => {
      // Two whole months, and what the owner took apart from what either cost.
      await expect(balance(page)).toContainText(formatRial(1_272_035_000));
      await expect(page.getByRole('region', { name: personal.name })).toContainText(formatRial(100_000_000));
      await expect(page.getByText(t('spending.hint'), { exact: true })).toBeVisible();
      await expect(page).toHaveScreenshot('money-spending-months.png', { fullPage: true });
    },
    async () => {
      await page.route('**/panel/reports/spending?*', (route) =>
        route.fulfill({
          json: new URL(route.request().url()).searchParams.get('from') === '2026-10-23' ? month : before,
        }),
      );
    },
  );
});

test('money-spending-slow', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const { month, before } = sample.spendingMonths;
  let held = Promise.resolve();
  let answer = () => {};
  await onPage(
    page,
    spendingAddress,
    t('spending.contractors'),
    async () => {
      // While another month is read, the figures of the last one do not stand under its name, and the button that was
      // pressed keeps the focus and still answers, for whoever goes back more than one.
      held = new Promise<void>((resolve) => (answer = resolve));
      await monthBefore(page).focus();
      for (const name of ['آبان ۱۴۰۵', 'مهر ۱۴۰۵']) {
        await page.keyboard.press('Enter');
        await expect(monthName(page)).toHaveText(name);
        await expect(balance(page)).toHaveCount(0);
        await expect(page.getByRole('table')).toHaveCount(0);
        await expect(monthBefore(page)).toBeFocused();
        await expect(monthBefore(page)).toBeEnabled();
      }
      answer();
      await expect(balance(page)).toContainText(formatRial(month.total));
      await expect(monthBefore(page)).toBeFocused();
    },
    async () => {
      await page.route('**/panel/reports/spending?*', async (route) => {
        await held;
        const from = new URL(route.request().url()).searchParams.get('from');
        await route.fulfill({ json: from === '2026-09-23' ? month : before });
      });
    },
  );
});

test('money-spending-none', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  // A month before the accounts were added says so, and not that nothing was spent.
  await onPage(page, `${spendingAddress}?month=1405-03`, t('spending.beforeAccounts'), async () => {
    await expect(monthName(page)).toHaveText('خرداد ۱۴۰۵');
    await expect(monthBefore(page)).toBeDisabled();
    await expect(balance(page)).toHaveCount(0);
    await monthAfter(page).click();
    await expect(monthName(page)).toHaveText('تیر ۱۴۰۵');

    // With no account there is nothing yet, and nowhere to go back to.
    await page.route('**/panel/reports/spending?*', (route) =>
      route.fulfill({ json: sample.spending([], '2026-11-22', '2026-12-21') }),
    );
    await page.getByRole('link', { name: t('spending.tab'), exact: true }).click();
    await expect(page.getByText(t('spending.noAccounts'))).toBeVisible();
    await expect(monthBefore(page)).toBeDisabled();
    await expect(monthAfter(page)).toBeDisabled();
  });
});

/** The dashboard's card of what comes every month and is not recorded (7.3c), and a category's day under its name. */
const unrecordedCard = (page: Page) => page.getByRole('region', { name: t('dashboard.unrecorded') });
const unrecordedRows = (page: Page) => unrecordedCard(page).getByRole('row');
const reminder = (page: Page, name: string) => page.getByRole('group', { name: t('expenses.reminder', { name }) });

test('money-reminder', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page, '/panel/expense-categories');
  const wages = sample.expenseCategories[3]!;
  const repairs = sample.expenseCategories[4]!;
  const dashboard = page.getByRole('link', { name: t('nav.dashboard'), exact: true });
  const type = async (name: string, day: string) => {
    await reminder(page, name).getByRole('button').click();
    await reminder(page, name).getByRole('textbox').fill(day);
    await page.keyboard.press('Enter');
  };

  await onPage(page, '/', wages.name, async () => {
    // Of the month before, whose day has not come again, and of this one; the bills are recorded.
    await expect(unrecordedRows(page)).toHaveText([
      /./,
      new RegExp(`${wages.name}.*${formatDay('2026-11-19')}`),
      new RegExp(`${rent.name}.*${formatDay('2026-11-22')}`),
    ]);

    // A day typed under a name: what is no day is refused where it stands, and never read as an emptied box.
    await unrecordedCard(page)
      .getByRole('link', { name: t('nav.money') })
      .click();
    await page.getByRole('link', { name: t('expenses.tab'), exact: true }).click();
    const outOfRange = reminder(page, repairs.name).getByText(
      errorMessage('expense_category.reminder_day_out_of_range'),
    );
    await expect(reminder(page, repairs.name).getByRole('button')).toHaveText(t('expenses.reminderEmpty'));
    await type(repairs.name, 'دو');
    await expect(outOfRange).toBeVisible();
    expect(sent).toEqual([]);
    await reminder(page, repairs.name).getByRole('textbox').fill('32');
    await page.keyboard.press('Enter');
    await expect(outOfRange).toBeVisible();
    await reminder(page, repairs.name).getByRole('textbox').fill('۲');
    await page.keyboard.press('Enter');
    await expect(reminder(page, repairs.name).getByRole('button')).toHaveText(t('expenses.reminderFrom', { day: '۲' }));

    // Emptied, it is asked for no more; and neither is one switched off, nor one that is no expense.
    await type(wages.name, '');
    await expect(reminder(page, wages.name).getByRole('button')).toHaveText(t('expenses.reminderEmpty'));
    for (const name of [sample.expenseCategories[6]!.name, other.name, personal.name]) {
      await expect(reminder(page, name)).toHaveCount(0);
    }
    expect(sent).toEqual([
      ['reminder', { day: 32 }],
      ['reminder', { day: 2 }],
      ['reminder', { day: null }],
    ]);
    await dashboard.click();
    await expect(unrecordedRows(page)).toHaveText([/./, new RegExp(rent.name), new RegExp(repairs.name)]);

    // The month says so too, until it is recorded; then neither does.
    await page.goto(spendingAddress);
    const notRecorded = (...names: string[]) =>
      page.getByText(t('spending.unrecorded', { names: names.join(t('list.separator')) }), { exact: true });
    await expect(notRecorded(rent.name, repairs.name)).toBeVisible();
    await page.getByRole('link', { name: t('moneyAccounts.tab'), exact: true }).click();
    await page.getByRole('link', { name: bank.name }).filter({ visible: true }).first().click();
    await recordButton(page).click();
    await kind(page, 'out').click();
    await chip(page, rent.name).click();
    await amount(page).fill('80000000');
    await save(page, 'out').click();
    await expect(page.getByText(t('moneyForm.done', { title: rent.name }))).toBeVisible();
    await page.getByRole('link', { name: t('moneyAccounts.back') }).click();
    await page.getByRole('link', { name: t('spending.tab'), exact: true }).click();
    await expect(balance(page)).toContainText(formatRial(224_850_000));
    await expect(notRecorded(repairs.name)).toBeVisible();
    await dashboard.click();
    await expect(unrecordedRows(page)).toHaveText([/./, new RegExp(repairs.name)]);
  });
});

test('money-reminder-none', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const answer = async (categories: typeof sample.expenseCategories) => {
    await page.route('**/panel/expense-categories', (route) => route.fulfill({ json: categories }));
  };
  const asked = recordRequests(page);

  // All recorded: the card stays and says so.
  await onPage(
    page,
    '/',
    t('dashboard.noneUnrecorded'),
    async () => {
      await expect(unrecordedRows(page)).toHaveCount(0);

      // With no account there was nowhere to record it.
      await page.route('**/panel/reports/spending?*', (route) =>
        route.fulfill({ json: sample.spending([], '2026-11-22', '2026-12-21') }),
      );
      await page.reload();
      await expect(unrecordedCard(page)).toContainText(t('dashboard.noAccounts'));

      // A workshop that has given nothing a day is shown no card.
      await answer(sample.expenseCategories.map((each) => ({ ...each, reminderDay: null, remindedSince: null })));
      asked.length = 0;
      await page.reload();
      await expect.poll(() => asked.filter((each) => each.includes('expense-categories'))).toHaveLength(1);
      await page.waitForLoadState('networkidle');
      await expect(page.getByRole('region', { name: t('dashboard.low') })).toBeVisible();
      await expect(unrecordedCard(page)).toHaveCount(0);
    },
    () => answer([sample.expenseCategories[1]!]),
  );
});

test('money-refused', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, path(till), till.name, async () => {
    await recordButton(page).click();
    await kind(page, 'out').click();
    await chip(page, other.name).click();
    await save(page, 'out').click();
    await expect(form(page)).toContainText(t('pay.amountMissing'));
    await expect(form(page)).toContainText(t('moneyForm.reasonMissing'));
    await expect(amount(page)).toBeFocused();

    // More than there is: told, and not refused.
    await amount(page).fill('40000000');
    await reason(page, 'other').fill('خرید پنکه');
    await expect(after(page)).toContainText(t('moneyAccounts.belowZero'));
    await expect(form(page)).toContainText(t('moneyForm.belowZero'));

    // The day the account was added says what is in its balance already; one before it is refused, none sent.
    await form(page).getByLabel(t('date.month')).selectOption('8');
    await form(page).getByLabel(t('date.day')).selectOption('23');
    await expect(form(page)).toContainText(t('moneyForm.firstDay', { name: till.name }));
    await form(page).getByLabel(t('date.day')).selectOption('22');
    await expect(form(page)).not.toContainText(t('moneyForm.firstDay', { name: till.name }));
    await save(page, 'out').click();
    await expect(form(page)).toContainText(errorMessage('money_account.occurred_before_opening'));
    await expect(form(page).getByLabel(t('date.day'))).toBeFocused();
    await page.mouse.move(0, 0);
    await expect(page).toHaveScreenshot('money-refused.png', { fullPage: true });
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);
    expect(sent).toEqual([]);

    await amount(page).press('Escape');
    await expect(form(page)).toHaveCount(0);
    await expect(recordButton(page)).toBeFocused();
  });
});

test('money-transfer', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, path(bank), bank.name, async () => {
    await recordButton(page).click();

    // Money from another account of the workshop's is not typed as money that came in: it would stay in both.
    await kind(page, 'in').click();
    await expect(form(page)).toContainText(
      t('moneyForm.fromOwn', { transfer: t('moneyForm.kind.transfer') }).slice(0, 30),
    );

    // The one switched off is not offered, and with two to choose from none is chosen.
    await kind(page, 'transfer').click();
    await expect(chip(page, old.name)).toHaveCount(0);
    await expect(chip(page, till.name)).toHaveAttribute('aria-pressed', 'false');
    await amount(page).fill('5500000');
    await save(page, 'transfer').click();
    await expect(form(page)).toContainText(t('moneyForm.toMissing'));
    await chip(page, till.name).click();
    await expect(after(page)).toContainText(formatRial(898_000_000));
    await page.mouse.move(0, 0);
    await expect(page).toHaveScreenshot('money-transfer.png', { fullPage: true });
    await save(page, 'transfer').click();

    const title = t('moneyRows.transferTo', { name: till.name });
    await expect(page.getByText(t('moneyForm.done', { title }))).toBeVisible();
    await expect(balance(page)).toContainText(formatRial(898_000_000));
    expect(sent).toEqual([
      ['transfers', { revision: 9, toAccountId: till.id, amount: 5_500_000, occurredOn: sample.today }],
    ]);

    // Its row opens the other account, where the other side is.
    await page.getByRole('link', { name: title }).filter({ visible: true }).first().click();
    await expect(page).toHaveURL(new RegExp(`${path(till)}$`));
    await expect(balance(page)).toContainText(formatRial(43_150_000));
  });
});

test('money-transfer-one', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(bank), bank.name, async () => {
    // One place it can go shows as chosen; none, and it is not offered.
    await page.route('**/panel/money-accounts', (route) =>
      route.fulfill({ json: [bank, till].map(sample.moneyDetails) }),
    );
    await page.reload();
    await recordButton(page).click();
    await kind(page, 'transfer').click();
    await expect(chip(page, till.name)).toHaveAttribute('aria-pressed', 'true');

    await page.route('**/panel/money-accounts', (route) => route.fulfill({ json: [bank].map(sample.moneyDetails) }));
    await page.reload();
    await recordButton(page).click();
    await expect(kind(page, 'out')).toBeVisible();
    await expect(kind(page, 'transfer')).toHaveCount(0);
  });
});

test('money-transfer-day', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);
  const day = (date: string) => form(page).getByLabel(t('date.day')).selectOption(date);
  const words = (message: 'beforeOther' | 'firstDayOther', which: 'in' | 'out') =>
    t(`moneyForm.${message}.${which}`, {
      name: saman.name,
      other: bank.name,
      kind: t(`moneyForm.kind.${which}`),
    });

  // An account added a week after the other: what moved before it is in its opening balance, and is still to be written
  // in the older one, so the person is not told that there is nothing to write.
  await onPage(page, path(bank), bank.name, async () => {
    await recordButton(page).click();
    await kind(page, 'transfer').click();
    await chip(page, saman.name).click();
    await amount(page).fill('4000000');
    await form(page).getByLabel(t('date.month')).selectOption('8');
    await day('30');
    await expect(form(page)).toContainText(words('firstDayOther', 'out'));
    await day('29');
    await expect(form(page)).not.toContainText(words('firstDayOther', 'out'));
    await save(page, 'transfer').click();
    await expect(form(page)).toContainText(words('beforeOther', 'out'));
    // It was of that account alone, so choosing another takes it away.
    await chip(page, till.name).click();
    await expect(form(page)).not.toContainText(words('beforeOther', 'out'));

    await page.goto(path(saman));
    await recordButton(page).click();
    await kind(page, 'transfer').click();
    await chip(page, bank.name).click();
    await amount(page).fill('4000000');
    await form(page).getByLabel(t('date.month')).selectOption('8');
    await day('29');
    await save(page, 'transfer').click();
    await expect(form(page)).toContainText(words('beforeOther', 'in'));
    expect(sent).toEqual([]);
  });
});

test('money-from-closed', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(
    page,
    path(bank),
    bank.name,
    async () => {
      // The only other account is switched off: nothing is moved to it, and what is left in it is still moved from it.
      await recordButton(page).click();
      await expect(kind(page, 'transfer')).toHaveCount(0);
      await kind(page, 'in').click();
      await expect(form(page)).toContainText(t('moneyForm.fromOwn', { transfer: t('moneyForm.kind.transfer') }));
    },
    async () => {
      await page.route('**/panel/money-accounts', (route) =>
        route.fulfill({ json: [bank, old].map(sample.moneyDetails) }),
      );
    },
  );
});

test('money-take-back', async ({ page }) => {
  const sent = recordWrites(page);
  const transfer = bank.rows[7]!;

  await onPage(page, path(bank), bank.name, async () => {
    await takeBackButton(page, transfer).click();
    await expect(page.getByLabel(t('movements.takeBackReason'))).toBeFocused();
    await expect(dialog(page)).toContainText(t('moneyRows.takeBackTransfer', { name: till.name }));
    await expect(dialog(page)).toContainText(formatRial(883_500_000));
    const confirm = dialog(page).getByRole('button', {
      name: t('movements.takeBackSave', { title: movementTitle(transfer) }),
    });
    await confirm.click();
    await expect(dialog(page)).toContainText(t('movements.takeBackReasonMissing'));
    expect(sent).toEqual([]);
    await page.getByLabel(t('movements.takeBackReason')).fill('دو بار ثبت شده بود');
    await onWholePixel(page, dialog(page));
    await expect(page).toHaveScreenshot('money-take-back.png');
    await confirm.click();

    await expect(page.getByText(t('movements.takenBack', { title: movementTitle(transfer) }))).toBeVisible();
    await expect(page.getByRole('heading', { name: t('moneyRows.title') })).toBeFocused();
    await expect(balance(page)).toContainText(formatRial(883_500_000));
    await expect(takeBackButton(page, transfer)).toHaveCount(0);
    expect(sent).toEqual([['reversal', { revision: 9, reason: 'دو بار ثبت شده بود' }]]);
  });
});

test('money-rows', async ({ page, isMobile }) => {
  test.skip(isMobile, 'the table is for a wide screen');

  await onPage(page, path(bank), bank.name, async () => {
    // The head, then the last written first; money in one column or the other, and only a row that stands taken back.
    await expect(rows(page)).toHaveCount(10);
    const cells = (row: number) => rows(page).nth(row).getByRole('cell');
    // A contractor's payment says whom it went to and leads to their account, where it is taken back, and not here (7.1c).
    await expect(cells(1).nth(2)).toBeEmpty();
    await expect(cells(1).nth(3)).toContainText(formatRial(12_000_000));
    await expect(cells(1).nth(1)).toContainText('۱۴۰۵۰۹۰۳۱۲۰۰۴۵۷');
    await expect(cells(1).nth(1).getByRole('button')).toHaveCount(0);
    await expect(
      cells(1)
        .nth(1)
        .getByRole('link', { name: movementTitle(bank.rows.at(-1)!) }),
    ).toHaveAttribute('href', accountAddress(sample.account.contractor.id));
    await expect(cells(2).nth(2)).toContainText(formatRial(20_000_000));
    await expect(cells(2).nth(3)).toBeEmpty();
    await expect(cells(3).nth(2)).toBeEmpty();
    await expect(cells(3).nth(3)).toContainText(formatRial(126_500_000));
    // The row that takes one back stands in its column, with a minus, and says why.
    await expect(cells(5).nth(2)).toBeEmpty();
    await expect(cells(5).nth(3)).toContainText(formatRial(-180_000_000));
    await expect(cells(5).nth(1)).toContainText(t('workOrder.reason', { reason: 'یک صفر زیادی زدم' }));
    await expect(cells(6).nth(1)).toContainText(t('workOrder.reversed'));
    await expect(table(page).getByRole('button')).toHaveCount(6);
  });
});

test('money-opening', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);
  const write = page.getByRole('button', { name: t('moneyAccount.openingWrite') });
  const openingForm = page.getByRole('form', { name: t('moneyRows.opening') });

  await onPage(page, path(saman), t('moneyAccount.openingWrite'), async () => {
    await expect(page.getByText(t('moneyAccount.belowZeroNote'))).toBeVisible();
    await write.click();
    await expect(amount(page)).toBeFocused();
    await openingForm.getByRole('button', { name: t('openingForm.save') }).click();
    await expect(openingForm).toContainText(t('pay.amountMissing'));
    await amount(page).fill('30000000');
    await openingForm.getByRole('button', { name: t('openingForm.save') }).click();
    await expect(balance(page)).toContainText(formatRial(28_000_000));
    await expect(page.getByText(t('moneyAccount.belowZeroNote'))).toHaveCount(0);
    await expect(write).toHaveCount(0);

    // A wrong one is taken back, and the focus goes to where the right one is written, which is in sight.
    await page
      .getByRole('button', { name: new RegExp(`^${t('movements.takeBack')} ${t('moneyRows.opening')}`) })
      .filter({ visible: true })
      .click();
    await expect(dialog(page)).toContainText(t('moneyRows.takeBackOpening'));
    await page.getByLabel(t('movements.takeBackReason')).fill('مبلغ اشتباه بود');
    await dialog(page)
      .getByRole('button', { name: t('movements.takeBackSave', { title: t('moneyRows.opening') }) })
      .click();
    await expect(write).toBeFocused();
    await expect(write).toBeInViewport();
    expect(sent).toEqual([
      ['opening', { revision: 1, amount: 30_000_000 }],
      ['reversal', { revision: 2, reason: 'مبلغ اشتباه بود' }],
    ]);
  });
});

test('money-stale', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(bank), bank.name, async () => {
    await page.route('**/panel/money-accounts/*/movements', (route) =>
      route.fulfill({ status: 409, json: { code: 'money_account.changed' } }),
    );

    // Refused for the other account's sake alone, or for a row that did not land: nothing new to look at, so the form
    // stays as it was typed and says to send it again.
    await recordButton(page).click();
    await kind(page, 'in').click();
    await amount(page).fill('7000000');
    await reason(page, 'in').fill('فروش دو کیف');
    await save(page, 'in').click();
    await expect(form(page).getByRole('alert')).toHaveText(errorMessage('money_account.changed'));
    await expect(amount(page)).toHaveValue('۷٬۰۰۰٬۰۰۰');
    await expect(page.getByText(t('moneyAccount.changed'))).toHaveCount(0);

    // Someone else wrote a row meanwhile: the form closes on the account as it is now, and it is said.
    const [now] = sample.withMoneyRow(sample.moneyAccounts, bank.id, {
      kind: 'in',
      amount: 7_000_000,
      occurredOn: sample.today,
      reason: 'فروش دو کیف',
    });
    await answerAs(page, now!);
    await save(page, 'in').click();
    await expect(page.getByRole('alert')).toContainText(t('moneyAccount.changed'));
    await expect(form(page)).toHaveCount(0);
    await expect(balance(page)).toContainText(formatRial(910_500_000));
    await expect(rows(page).nth(1)).toContainText('فروش دو کیف');
  });
});

test('money-unread', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(till), till.name, async () => {
    // Saved, and the line went before its rows could be read again: what is in the account is right all the same, the
    // rows say they are not, and the form has closed, so it is not sent twice.
    await recordButton(page).click();
    await kind(page, 'in').click();
    await amount(page).fill('2350000');
    await reason(page, 'in').fill('فروش یک کیف');
    await page.route('**/panel/money-accounts/*/movements?*', (route) => route.abort());
    await save(page, 'in').click();
    await expect(page.getByText(t('moneyForm.done', { title: t('moneyRows.in') }))).toBeVisible({ timeout: 10_000 });
    await expect(form(page)).toHaveCount(0);
    await expect(balance(page)).toContainText(formatRial(40_000_000));
    await expect(page.getByRole('alert').filter({ hasText: t('moneyAccount.unread') })).toBeVisible();
    await expect(page.getByRole('alert').filter({ hasText: errorMessage('network.unreachable') })).toBeVisible();

    // Nothing more is typed beside rows that lack the last one: they are read first, by the button that has the focus.
    const read = page.getByRole('button', { name: t('moneyAccount.readRows') });
    await expect(recordButton(page)).toHaveCount(0);
    await expect(takeBackButton(page, till.rows.at(-1)!)).toBeDisabled();
    await expect(read).toBeFocused();
    await page.unroute('**/panel/money-accounts/*/movements?*');
    await page.keyboard.press('Enter');
    await expect(rows(page).nth(1)).toContainText('فروش یک کیف');
    await expect(recordButton(page)).toBeFocused();
    await expect(page.getByRole('alert')).toHaveCount(0);
    // Its own row, so nobody else's is told of.
    await expect(page.getByText(t('moneyAccount.changed'))).toHaveCount(0);
  });
});

test('money-refused-unread', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(bank), bank.name, async () => {
    // Refused for a row written meanwhile, and the line went before it could be read: it may be this very one, saved with
    // its answer lost, so the person is told of the line and not to send it again.
    await recordButton(page).click();
    await kind(page, 'in').click();
    await amount(page).fill('7000000');
    await reason(page, 'in').fill('فروش دو کیف');
    await page.route('**/panel/money-accounts/*/movements', (route) =>
      route.fulfill({ status: 409, json: { code: 'money_account.changed' } }),
    );
    await page.route('**/panel/money-accounts/*/movements?*', (route) => route.abort());
    await save(page, 'in').click();
    await expect(form(page)).toContainText(errorMessage('network.unreachable'), { timeout: 10_000 });
    await expect(form(page)).not.toContainText(errorMessage('money_account.changed'));
    await expect(amount(page)).toHaveValue('۷٬۰۰۰٬۰۰۰');
  });
});

test('money-kept', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const asked = recordRequests(page);

  await onPage(page, moneyAddress, bank.name, async () => {
    // An account is read once as it opens.
    const before = asked.length;
    await page.getByRole('link', { name: bank.name }).filter({ visible: true }).first().click();
    await expect(rows(page)).toHaveCount(10);
    await page.waitForLoadState('networkidle');
    expect(asked.slice(before).filter((each) => each.includes('/movements'))).toHaveLength(1);

    // With the line down, what was there when the pages were last open is not shown as what is there now.
    await page.route('**/panel/money-accounts**', (route) => route.abort());
    await page.route('**/panel/money-accounts/**', (route) => route.abort());
    await page.getByRole('link', { name: t('moneyAccounts.back') }).click();
    await expect(page.getByRole('alert')).toHaveText(errorMessage('network.unreachable'), { timeout: 10_000 });
    await expect(page.getByText(formatRial(939_150_000))).toHaveCount(0);
    await page.goBack();
    await expect(page.getByRole('heading', { level: 1 })).toHaveCount(0);
    await expect(page.getByRole('alert')).toHaveText(errorMessage('network.unreachable'), { timeout: 10_000 });
    await expect(page.getByText(formatRial(903_500_000))).toHaveCount(0);

    await page.unroute('**/panel/money-accounts**');
    await page.unroute('**/panel/money-accounts/**');
    await page.getByRole('button', { name: t('list.retry') }).click();
    await expect(balance(page)).toContainText(formatRial(903_500_000));
  });
});

test('money-left', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const { longMoneyAccount: long } = sample;

  await onPage(
    page,
    `${path(long)}?page=2`,
    long.name,
    async () => {
      // Left while a row is being taken back: the page opened meanwhile keeps its own address.
      let answer = () => {};
      const answered = new Promise<void>((resolve) => (answer = resolve));
      await page.route('**/reversal', async (route) => {
        await answered;
        await route.fulfill({ json: { ...sample.moneyDetails(long), revision: 26 } });
      });
      await takeBackButton(page, long.rows[1]!).click();
      await page.getByLabel(t('movements.takeBackReason')).fill('اشتباه بود');
      await dialog(page)
        .getByRole('button', { name: t('movements.takeBackSave', { title: t('moneyRows.out') }) })
        .click();
      // The dialog holds the page while it saves, so the person leaves by the address of a list, within the app.
      await page.evaluate(() => {
        window.history.pushState(null, '', '/contractors?page=1&search=a');
        window.dispatchEvent(new PopStateEvent('popstate'));
      });
      await expect(page).toHaveURL(/search=a/);
      answer();
      await expect(page.getByText(t('movements.takenBack', { title: t('moneyRows.out') }))).toBeVisible();
      await expect(page).toHaveURL(/search=a/);
    },
    () => answerAs(page, long),
  );
});

test('money-pages', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const { longMoneyAccount: long } = sample;
  const sent = recordWrites(page);

  await onPage(
    page,
    path(long),
    long.name,
    async () => {
      await expect(rows(page)).toHaveCount(21);
      await page.getByRole('button', { name: t('pager.next') }).click();
      await expect(rows(page)).toHaveCount(6);
      await expect(page).toHaveURL(/page=2$/);
      await expect(page.getByRole('heading', { name: t('moneyRows.title') })).toBeInViewport();

      // An old row is taken back from its own page, by the number of the last row of all.
      await takeBackButton(page, long.rows[1]!).click();
      await page.getByLabel(t('movements.takeBackReason')).fill('اشتباه بود');
      await dialog(page)
        .getByRole('button', { name: t('movements.takeBackSave', { title: t('moneyRows.out') }) })
        .click();
      await expect.poll(() => sent).toEqual([['reversal', { revision: 25, reason: 'اشتباه بود' }]]);
      await expect(dialog(page)).toContainText(errorMessage('money_account.changed'));
      await page.keyboard.press('Escape');

      // A new row is typed beside the last ones, or one already there would be typed again.
      await page.goto(`${path(long)}?page=2`);
      await expect(rows(page)).toHaveCount(6);
      await recordButton(page).click();
      await expect(rows(page)).toHaveCount(21);
      await expect(kind(page, 'in')).toBeVisible();
      await expect(page).not.toHaveURL(/page=/);
    },
    () => answerAs(page, long),
  );
});

test('money-new', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);
  const saveNew = page.getByRole('button', { name: t('newMoneyAccount.save') });
  const name = page.getByLabel(t('newMoneyAccount.name'));
  const opening = page.getByRole('textbox', { name: t('newMoneyAccount.opening') });

  await onPage(page, moneyAddress, bank.name, async () => {
    // What is in all of them, the one below zero and the one switched off counted too.
    await expect(balance(page)).toContainText(formatRial(939_150_000));
    await page.getByRole('link', { name: t('moneyAccounts.new') }).click();
    await expect(name).toBeFocused();
    await saveNew.click();
    await expect(page.getByText(errorMessage('money_account.name_required'))).toBeVisible();
    await expect(page.getByText(t('newMoneyAccount.kindMissing'))).toBeVisible();
    await expect(page.getByText(t('newMoneyAccount.openingMissing'))).toBeVisible();
    expect(sent).toEqual([]);

    await name.fill(till.name);
    // Of a bank account alone: what went to the contractors today and is still to be recorded (7.1c).
    await page.getByRole('button', { name: t('moneyKind.bank') }).click();
    await expect(page.getByText(t('newMoneyAccount.openingPaid'))).toBeVisible();
    await page.getByRole('button', { name: t('moneyKind.cash') }).click();
    await expect(page.getByText(t('newMoneyAccount.openingPaid'))).toHaveCount(0);
    // An empty one is said to be: zero is an answer, and nothing is not.
    await opening.fill('0');
    await saveNew.click();
    await expect(page.getByText(errorMessage('money_account.name_taken'))).toBeVisible();
    await expect(name).toBeFocused();
    await name.fill('صندوق فروشگاه');
    await saveNew.click();

    await expect(page.getByRole('heading', { level: 1 })).toHaveText('صندوق فروشگاه');
    await expect(page.getByText(t('moneyRows.empty'))).toBeVisible();
    await expect(page.getByRole('button', { name: t('moneyAccount.openingWrite') })).toBeVisible();
    expect(sent.at(-1)).toEqual(['money-accounts', { name: 'صندوق فروشگاه', kind: 'cash', openingBalance: 0 }]);
    // The form is not a step to go back to.
    await page.goBack();
    await expect(page).toHaveURL(new RegExp(`${moneyAddress}$`));
  });
});

test('money-settings', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(bank), bank.name, async () => {
    await page.getByRole('heading', { level: 1 }).getByRole('button').click();
    await page.getByLabel(t('list.renameLabel', { name: bank.name })).fill('ملت ۴۵۲۱');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('ملت ۴۵۲۱');
    const cash = page.getByRole('button', { name: t('moneyKind.cash'), exact: true });
    await cash.click();
    await expect(cash).toHaveAttribute('aria-pressed', 'true');
    await page.getByRole('switch', { name: t('list.activeLabel', { name: 'ملت ۴۵۲۱' }) }).click();
    await expect(page.getByText(t('moneyAccount.inactiveNote'))).toBeVisible();
    // A closed account's last money still goes somewhere (ADR 0093 point 15).
    await expect(recordButton(page)).toBeEnabled();
    expect(sent).toEqual([
      [bank.id, { name: 'ملت ۴۵۲۱', kind: 'bank' }],
      [bank.id, { name: 'ملت ۴۵۲۱', kind: 'cash' }],
      ['deactivate', null],
    ]);
  });
});

test('money-roles', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const signedInAs = async (role: 'manager' | 'operator') => {
    await page.route('**/panel/auth/refresh', (route) =>
      route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
    );
    await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
  };
  const inMenu = page.getByRole('link', { name: t('nav.money'), exact: true });
  const sent = recordRequests(page);

  await onPage(
    page,
    moneyAddress,
    t('notFound.title'),
    async () => {
      // Nothing of it for the operator: not in the menu, no page, and nothing asked of the API.
      await expect(page.getByRole('link', { name: t('nav.reports'), exact: true })).toBeVisible();
      await expect(inMenu).toHaveCount(0);
      for (const address of [path(bank), `${moneyAddress}/new`, expenseCategoriesAddress, spendingAddress]) {
        await page.goto(address);
        await expect(page.getByText(t('notFound.title'))).toBeVisible();
      }

      // Nor what is not recorded, on the page the panel opens at.
      await page.goto('/');
      await expect(page.getByRole('region', { name: t('dashboard.low') })).toContainText(sample.lowMaterials[0]!.name);
      await expect(unrecordedCard(page)).toHaveCount(0);

      expect(sent.filter((each) => /money-accounts|expense-categories|spending/.test(each))).toEqual([]);

      await signedInAs('manager');
      await page.goto('/');
      await inMenu.click();
      await expect(balance(page)).toContainText(formatRial(939_150_000));
    },
    () => signedInAs('operator'),
  );
});
