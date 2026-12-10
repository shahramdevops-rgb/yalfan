import { expect, test, type Page } from '@playwright/test';
import { accountAddress } from '../src/features/ledger/account';
import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { ibanLastFour } from '@yalfan/shared/format/iban';
import { formatRial } from '@yalfan/shared/format/money';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of a contractor's printed statement and a settlement's receipt (task 2.10c, ADR 0040
// points 31 to 38): what each paper says, on which paper, one at a time, and that the statement of a busy
// month prints on one page. The names are one word each, which is how scripts/check.ps1 names a failed one.

const { account, settling } = sample;
const him = account.contractor.fullName;
const path = accountAddress(account.contractor.id);
const title = t('account.title', { name: him });

const statementButton = (page: Page) => page.getByRole('button', { name: t('statement.print') });
const receiptButton = (page: Page, number: string) =>
  page.getByRole('button', { name: t('receipt.printLabel', { number }) });
const sheet = (page: Page) => page.locator('.print-sheet');
const lines = (page: Page) => sheet(page).locator('tbody tr');

/** Settlement 8 of work orders 33 and 35, made just now, after settlement 7. */
const twoSettled = sample.settled(settling, [settling.unsettledWorkOrders[1]!.id, settling.unsettledWorkOrders[2]!.id]);

/** Answers his account as given. */
async function answerAccount(page: Page, with_: typeof account) {
  await page.route(`**/panel/ledger/contractors/${account.contractor.id}`, (route) => route.fulfill({ json: with_ }));
}

/**
 * Stands in for the browser's print dialog: records each print with the sheets in the page then, and, as a
 * browser does once the dialog is closed, says the printing is over, unless asked to keep it open.
 */
const recordPrints = (page: Page, { closes = true } = {}) =>
  page.addInitScript((closes) => {
    const printed: { sheets: number; paper: string | undefined; text: string }[] = [];
    Object.assign(window, {
      printed,
      print: () => {
        const sheets = document.querySelectorAll<HTMLElement>('.print-sheet');
        printed.push({ sheets: sheets.length, paper: sheets[0]?.dataset.paper, text: sheets[0]?.innerText ?? '' });
        if (closes) {
          window.dispatchEvent(new Event('afterprint'));
        }
      },
    });
  }, closes);
const printed = (page: Page) =>
  page.evaluate(() => (window as unknown as { printed: { sheets: number; paper: string; text: string }[] }).printed);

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

/** The page as it prints, at the width of the paper, in CSS pixels. */
async function asPrinted(page: Page, size: 'a4' | 'a5') {
  await page.setViewportSize(size === 'a4' ? { width: 794, height: 1123 } : { width: 559, height: 794 });
  await page.emulateMedia({ media: 'print' });
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'the paper does not depend on the screen: one width is enough');

  test('statement', async ({ page }) => {
    const steps = async () => {
      await expect(sheet(page)).toBeHidden();
      await asPrinted(page, 'a4');
      await expect(page.locator('#root')).toBeHidden();
      await expect(sheet(page)).toHaveCount(1);
      await expect(sheet(page)).toHaveAttribute('data-paper', 'a4');
      await expect(sheet(page)).toBeVisible();

      // From settlement 7, its balance brought forward, then his entries since, the oldest first.
      const from = t('statement.fromSettlement', {
        number: '۷',
        from: formatDate(settling.settlements[0]!.recordedAt),
        to: formatDate(sample.now),
      });
      await expect(sheet(page).getByText(from)).toBeVisible();
      await expect(lines(page)).toHaveCount(11);
      await expect(lines(page).first()).toContainText(t('statement.broughtForward', { number: '۷' }));
      await expect(lines(page).first()).toContainText(formatRial(2_200_000));
      expect(settling.settlements[0]!.balance).toBe(2_200_000);
      await expect(lines(page).nth(1)).toContainText(t('account.workOf', { number: '۳۱' }));
      await expect(lines(page).nth(9)).toContainText(t('account.workOf', { number: '۳۵' }));

      // A credit taken back stays, struck through, beside its reversal; a credit names its work order.
      await expect(lines(page).nth(2)).toContainText(t('account.creditOf', { number: '۳۱' }));
      await expect(lines(page).nth(2)).toContainText(t('workOrder.reversed'));
      await expect(lines(page).nth(2).locator('.line-through')).toHaveCount(1);
      await expect(lines(page).nth(3)).toContainText(
        t('account.reversalOf', {
          title: t('account.creditOf', { number: '۳۱' }),
          date: formatDate('2026-11-22T09:00:00Z'),
        }),
      );

      // The payment with its day, masked IBAN and the bank's number.
      const payment = lines(page).nth(8);
      await expect(payment).toContainText(t('account.kind.payment'));
      await expect(payment).toContainText(t('account.sentOn', { date: formatDay('2026-11-24') }));
      await expect(payment).toContainText(`•••• ${ibanLastFour(sample.contractorDetails.maskedIban ?? '')}`);
      await expect(payment).toContainText('۱۴۰۵۰۹۰۳۱۲۰۰۴۵۷');

      // What they come to: brought forward + earned − taken is the account's balance, named by whose it is.
      const sums = lines(page).last();
      await expect(sums).toContainText(t('statement.sumSince', { number: '۷' }));
      await expect(sums).toContainText(formatRial(28_100_000));
      await expect(sums).toContainText(formatRial(12_400_000));
      expect(2_200_000 + 28_100_000 - 12_400_000).toBe(settling.balance);
      await expect(sheet(page).getByText(t('account.owed', { name: him }))).toBeVisible();
      await expect(sheet(page).getByText(formatRial(settling.balance), { exact: true }).last()).toBeVisible();

      // Every amount with its words, and nothing of his mobile.
      const text = await sheet(page).innerText();
      expect(text.match(new RegExp(t('money.rial'), 'g'))?.length).toBe(
        text.match(new RegExp(t('money.toman'), 'g'))?.length,
      );
      expect(text).not.toContain(sample.contractorDetails.mobileNumber);

      await expect(page).toHaveScreenshot('statement.png', { fullPage: true });
      expect(await paper(page)).toEqual({ pages: 1, sizes: [[210, 297]] });
    };
    await onPage(page, path, title, steps, () => answerAccount(page, settling));
  });

  test('statement-full', async ({ page }) => {
    // The roadmap's check: ten entries since his last settlement, one with the longest reason and an entry
    // taken back beside its reversal, print on one page.
    const steps = async () => {
      await asPrinted(page, 'a4');
      await expect(lines(page)).toHaveCount(12);
      await expect(sheet(page).getByText(sample.longestReason, { exact: false })).toBeVisible();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(794);
      expect(await paper(page)).toEqual({ pages: 1, sizes: [[210, 297]] });
    };
    await onPage(page, path, title, steps, () => answerAccount(page, sample.onePage));
  });

  test('statement-long', async ({ page }) => {
    // Eighteen go on to a second page: no row cut in two, the column heads at the top of each page, and
    // nothing wider than the paper.
    const steps = async () => {
      await asPrinted(page, 'a4');
      await expect(lines(page)).toHaveCount(20);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(794);
      const repeats = await sheet(page)
        .locator('thead')
        .evaluate((head) => getComputedStyle(head).display);
      expect(repeats).toBe('table-header-group');
      const unbroken = await lines(page).evaluateAll((rows) => rows.map((row) => getComputedStyle(row).breakInside));
      expect(new Set(unbroken)).toEqual(new Set(['avoid']));
      expect(await paper(page)).toEqual({
        pages: 2,
        sizes: [
          [210, 297],
          [210, 297],
        ],
      });
    };
    await onPage(page, path, title, steps, () => answerAccount(page, sample.busyMonth));
  });

  test('statement-first', async ({ page }) => {
    // Before his first settlement it starts at his first entry, with nothing brought forward.
    await onPage(page, path, title, async () => {
      await asPrinted(page, 'a4');
      const first = t('statement.fromStart', {
        from: formatDate(account.entries[0]!.recordedAt),
        to: formatDate(sample.now),
      });
      await expect(sheet(page).getByText(first)).toBeVisible();
      await expect(lines(page)).toHaveCount(account.entries.length + 1);
      await expect(lines(page).first()).toContainText(t('account.kind.advance'));
      await expect(lines(page).last()).toContainText(t('account.sum'));
      await expect(sheet(page).getByText(t('statement.broughtForward', { number: '۷' }))).toHaveCount(0);
    });
  });

  test('statement-empty', async ({ page }) => {
    // An account with nothing in it has no paper: no button, and Ctrl+P prints the page as it is.
    const empty = { ...account, balance: 0, revision: 0, reworkOutstanding: 0, entries: [], unsettledWorkOrders: [] };
    const steps = async () => {
      await expect(page.getByText(t('account.noEntries'))).toBeVisible();
      await expect(statementButton(page)).toHaveCount(0);
      await expect(sheet(page)).toHaveCount(0);
      await page.emulateMedia({ media: 'print' });
      await expect(page.locator('#root')).toBeVisible();
    };
    await onPage(page, path, title, steps, () => answerAccount(page, empty));
  });

  test('statement-print', async ({ page }) => {
    await recordPrints(page);
    const steps = async () => {
      // Printing is optional: nothing prints by itself, and the button keeps the focus after it.
      expect(await printed(page)).toEqual([]);
      await statementButton(page).focus();
      await page.keyboard.press('Enter');
      const [print] = await printed(page);
      expect(print).toMatchObject({ sheets: 1, paper: 'a4' });
      expect(print!.text).toContain(t('statement.title'));
      await expect(statementButton(page)).toBeFocused();
    };
    await onPage(page, path, title, steps, () => answerAccount(page, settling));
  });

  test('receipt-print', async ({ page }) => {
    await recordPrints(page);
    const steps = async () => {
      // The receipt takes the statement's place for its print, alone, and gives it back after.
      await receiptButton(page, '۸').click();
      const [print] = await printed(page);
      expect(print).toMatchObject({ sheets: 1, paper: 'a5' });
      expect(print!.text).toContain(t('receipt.title', { number: '۸' }));
      expect(print!.text).not.toContain(t('statement.broughtForward', { number: '۸' }));
      await expect(receiptButton(page, '۸')).toBeFocused();
      await expect(sheet(page)).toHaveCount(1);
      await expect(sheet(page)).toHaveAttribute('data-paper', 'a4');

      // Each settlement prints its own.
      await receiptButton(page, '۷').click();
      const [, seven] = await printed(page);
      expect(seven).toMatchObject({ sheets: 1, paper: 'a5' });
      expect(seven!.text).toContain(t('receipt.title', { number: '۷' }));
      expect(seven!.text).toContain(t('workOrder.title', { number: '۲۹' }));
    };
    await onPage(page, path, title, steps, () => answerAccount(page, twoSettled));
  });

  test('receipt-unclosed', async ({ page }) => {
    // A browser that never says the printing is over leaves the receipt in place; the statement's button
    // still prints the statement.
    await recordPrints(page, { closes: false });
    const steps = async () => {
      await receiptButton(page, '۸').click();
      await statementButton(page).click();
      const [receipt, statement] = await printed(page);
      expect(receipt).toMatchObject({ sheets: 1, paper: 'a5' });
      expect(statement).toMatchObject({ sheets: 1, paper: 'a4' });
      expect(statement!.text).toContain(t('statement.broughtForward', { number: '۸' }));
    };
    await onPage(page, path, title, steps, () => answerAccount(page, twoSettled));
  });

  test('receipt', async ({ page }) => {
    // The dialog left open, so the receipt is still the page's paper.
    await recordPrints(page, { closes: false });
    const steps = async () => {
      await receiptButton(page, '۸').click();
      await asPrinted(page, 'a5');
      await expect(page.locator('#root')).toBeHidden();
      await expect(sheet(page)).toHaveAttribute('data-paper', 'a5');

      // Its day, never today's; each work order with what it sews, its pieces, rate and work.
      const settlement = twoSettled.settlements[1]!;
      await expect(sheet(page).getByText(formatDate(settlement.recordedAt))).toBeVisible();
      await expect(lines(page)).toHaveCount(3);
      await expect(lines(page).first()).toContainText(t('workOrder.title', { number: '۳۳' }));
      await expect(lines(page).first()).toContainText(settlement.workOrders[0]!.product.name);
      await expect(lines(page).first()).toContainText('۳۰');
      await expect(lines(page).first()).toContainText(formatRial(100_000));
      await expect(lines(page).first()).toContainText(formatRial(3_000_000));
      await expect(lines(page).last()).toContainText(formatRial(5_700_000));
      expect(settlement.work).toBe(5_700_000);

      // The balance at its moment, named by whose it is, and that no money moved.
      await expect(sheet(page).getByText(t('account.owed', { name: him }))).toBeVisible();
      await expect(sheet(page).getByText(formatRial(settlement.balance))).toBeVisible();
      await expect(sheet(page).getByText(t('receipt.note'))).toBeVisible();

      // Every amount with its words: two rates, two works, their sum and the balance.
      const text = await sheet(page).innerText();
      expect(text.match(new RegExp(t('money.rial'), 'g'))).toHaveLength(6);
      expect(text.match(new RegExp(t('money.toman'), 'g'))).toHaveLength(6);

      await expect(page).toHaveScreenshot('receipt.png', { fullPage: true });
      expect(await paper(page)).toEqual({ pages: 1, sizes: [[148, 210]] });
    };
    await onPage(page, path, title, steps, () => answerAccount(page, twoSettled));
  });

  test('receipt-full', async ({ page }) => {
    // Eight work orders, a settlement of a busy fortnight, print on one A5.
    await recordPrints(page, { closes: false });
    const settlement = twoSettled.settlements[1]!;
    const eight = Array.from({ length: 8 }, (_, index) => ({
      ...settlement.workOrders[index % 2]!,
      id: `${settlement.workOrders[0]!.id.slice(0, -2)}${String(10 + index)}`,
      number: 40 + index,
    }));
    const full = { ...twoSettled, settlements: [twoSettled.settlements[0]!, { ...settlement, workOrders: eight }] };
    const steps = async () => {
      await receiptButton(page, '۸').click();
      await asPrinted(page, 'a5');
      await expect(lines(page)).toHaveCount(9);
      expect(await paper(page)).toEqual({ pages: 1, sizes: [[148, 210]] });
    };
    await onPage(page, path, title, steps, () => answerAccount(page, full));
  });

  test('receipt-long', async ({ page }) => {
    // As long as the Domain lets the names be, on six work orders: nothing is wider than the paper, and what
    // does not fit goes on to a second A5, no row cut in two.
    await recordPrints(page, { closes: false });
    const long = 'نام بسیار بلند کنتراتی '.repeat(5).slice(0, 100);
    const model = 'کیف مدرسه‌ای دو زیپ با جیب جلو '.repeat(4).slice(0, 100);
    const part = 'تنهٔ اصلی با زیپ '.repeat(4).slice(0, 50);
    const settlement = twoSettled.settlements[1]!;
    const six = Array.from({ length: 6 }, (_, index) => ({
      ...settlement.workOrders[0]!,
      id: `${settlement.workOrders[0]!.id.slice(0, -2)}${String(10 + index)}`,
      number: 40 + index,
      product: { ...settlement.workOrders[0]!.product, name: model },
      part: { ...settlement.workOrders[0]!.part, name: part },
    }));
    const longest = {
      ...twoSettled,
      contractor: { ...twoSettled.contractor, fullName: long },
      settlements: [{ ...settlement, workOrders: six, work: 18_000_000 }],
    };
    const steps = async () => {
      await receiptButton(page, '۸').click();
      await asPrinted(page, 'a5');
      await expect(lines(page)).toHaveCount(7);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(559);
      const unbroken = await lines(page).evaluateAll((rows) => rows.map((row) => getComputedStyle(row).breakInside));
      expect(new Set(unbroken)).toEqual(new Set(['avoid']));
      expect(await paper(page)).toEqual({
        pages: 2,
        sizes: [
          [148, 210],
          [148, 210],
        ],
      });
    };
    await onPage(page, path, t('account.title', { name: long }), steps, () => answerAccount(page, longest));
  });
});
