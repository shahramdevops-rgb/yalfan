import { expect, test, type Page } from '@playwright/test';
import { findTopic, helpAddress, topicAddress } from '../src/features/help/help';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { helpTopics } from '../src/shared/i18n/help.fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the how-to (task 3.5b, ADR 0091): each piece opens at its address and leads to a
// page that is there, a question typed as people ask it finds its piece and is still in the box on the
// way back, and an operator, whom it is written for, finds it in the menu. The test names are one word
// each, which is how scripts/check.ps1 names a failed one.

const pay = findTopic('pay')!;
const heading = (page: Page, name: string) => page.getByRole('heading', { level: 1, name, exact: true });
const box = (page: Page) => page.getByRole('searchbox', { name: t('help.search') });
/** The pieces listed in the page itself, not the menu's links. */
const pieces = (page: Page) => page.getByRole('main').getByRole('link');

test('help-pieces', async ({ page }) => {
  await onPage(page, helpAddress, t('help.title'), async () => {
    await expect(pieces(page)).toHaveText(helpTopics.map((topic) => topic.title));

    for (const topic of helpTopics) {
      await page.goto(topicAddress(topic.slug));
      await expect(heading(page, topic.title)).toBeVisible();
      await page.getByRole('link', { name: t('help.open', { page: t(topic.opens.page) }), exact: true }).click();
      await expect(page).toHaveURL(new RegExp(`${topic.opens.to}$`));
      // A page of the panel, with its own title, and never «not found».
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      await expect(page.getByText(t('notFound.title'))).toHaveCount(0);
      await page.waitForLoadState('networkidle');
    }
  });
});

test('help-question', async ({ page }) => {
  await onPage(page, helpAddress, t('help.title'), async () => {
    await box(page).fill('پول پیمانکارو چجوری بدم');
    await expect(pieces(page).first()).toHaveText(pay.title);
    // The question goes to the address once the typing pauses, so the back button brings it back.
    await expect(page).toHaveURL(/\?q=/);

    await pieces(page).first().click();
    await expect(heading(page, pay.title)).toBeVisible();
    await page.goBack();
    await expect(box(page)).toHaveValue('پول پیمانکارو چجوری بدم');
    await expect(pieces(page).first()).toHaveText(pay.title);

    await box(page).fill('هواپیما');
    await expect(page.getByText(t('help.notFound', { search: 'هواپیما' }))).toBeVisible();
    await expect(pieces(page)).toHaveCount(helpTopics.length);
  });
});

// What the box does not find is asked of the assistant (task 3.11, ADR 0092), by its button alone.
const ask = (page: Page) => page.getByRole('button', { name: t('help.ask'), exact: true });
const questions = '**/panel/assistant/questions';

test('help-ask', async ({ page }) => {
  let sent = 0;
  page.on('request', (request) => (sent += request.url().endsWith('/panel/assistant/questions') ? 1 : 0));
  const [first, other] = sample.asked.answer.pieces.map((slug) => findTopic(slug)!);

  await onPage(page, helpAddress, t('help.title'), async () => {
    // Nothing to ask before a job is said, and Enter, pressed from habit in a search, sends nothing out.
    await expect(ask(page)).toHaveCount(0);
    await box(page).fill('چطور');
    await expect(ask(page)).toHaveCount(0);
    await box(page).fill(sample.asked.question);
    await box(page).press('Enter');
    await expect(page.getByText(t('help.askHint'))).toBeVisible();
    expect(sent).toBe(0);

    await ask(page).click();
    await expect(page.getByText(sample.asked.answer.answer)).toBeVisible();
    await expect(page.getByRole('heading', { name: first!.title, exact: true })).toBeVisible();
    await expect(page.getByRole('listitem').filter({ hasText: first!.steps[0]!.slice(0, 12) })).toBeVisible();
    await expect(page.getByRole('link', { name: other!.title, exact: true })).toBeVisible();
    // The button is gone, and the keyboard goes on from the answer.
    await expect(ask(page)).toHaveCount(0);
    await page.keyboard.press('Tab');
    await expect(page.getByRole('main').getByRole('link').first()).toBeFocused();
    await expect(page).toHaveURL(/\?q=/);
    await page.evaluate(() => (document.activeElement as HTMLElement).blur());
    await expect(page).toHaveScreenshot('help-answer.png', { fullPage: true });

    // Back from the piece, the answer is still there, and was paid for once.
    await page.getByRole('link', { name: t('help.more'), exact: true }).click();
    await expect(heading(page, first!.title)).toBeVisible();
    await page.goBack();
    await expect(page.getByText(sample.asked.answer.answer)).toBeVisible();
    expect(sent).toBe(1);

    // Another question is another search, until it is asked.
    await box(page).fill('هواپیما');
    await expect(page.getByText(sample.asked.answer.answer)).toHaveCount(0);
    await ask(page).click();
    await expect(page.getByText(t('help.unknown', { search: 'هواپیما' }))).toBeVisible();
    await expect(pieces(page)).toHaveCount(helpTopics.length);
    expect(sent).toBe(2);
  });
});

// By default a question asked with the line down would wait without a word, and go out when the line is back.
test('help-ask-offline', async ({ page, context }) => {
  await onPage(page, `${helpAddress}?q=${encodeURIComponent(sample.asked.question)}`, t('help.ask'), async () => {
    await page.route(questions, (route) => route.abort());
    await context.setOffline(true);
    await ask(page).click();
    await expect(page.getByRole('alert')).toHaveText(errorMessage('network.unreachable'));
    await expect(ask(page)).toBeEnabled();
    await context.setOffline(false);
  });
});

test('help-ask-fails', async ({ page }) => {
  let code = 'assistant.unavailable';
  await onPage(
    page,
    `${helpAddress}?q=${encodeURIComponent(sample.asked.question)}`,
    t('help.ask'),
    async () => {
      const found = await pieces(page).allTextContents();
      for (const each of ['assistant.unavailable', 'assistant.out_of_credit', 'assistant.day_limit']) {
        code = each;
        await ask(page).click();
        await expect(page.getByRole('alert')).toHaveText(errorMessage(each));
        // What the search found stays, and the question can be asked again.
        await expect(pieces(page)).toHaveText(found);
        await expect(ask(page)).toBeEnabled();
      }

      await page.unroute(questions);
      await ask(page).click();
      await expect(page.getByText(sample.asked.answer.answer)).toBeVisible();
      await expect(page.getByRole('alert')).toHaveCount(0);
    },
    async () => {
      await page.route(questions, (route) => route.fulfill({ status: 422, json: { code } }));
    },
  );
});

// Off until a service is chosen, or out of reach: the how-to is as it was without it.
test('help-ask-off', async ({ page }) => {
  let answer: { status?: number; json: unknown } = { json: { isOn: false } };
  await onPage(
    page,
    helpAddress,
    t('help.title'),
    async () => {
      for (const next of [answer, { status: 500, json: { code: 'errors.unknown' } }]) {
        answer = next;
        await page.reload();
        await box(page).fill('پول پیمانکارو چجوری بدم');
        await expect(pieces(page).first()).toHaveText(pay.title);
        await page.waitForLoadState('networkidle');
        await expect(ask(page)).toHaveCount(0);
        await expect(page.getByRole('alert')).toHaveCount(0);
      }
    },
    async () => {
      await page.route('**/panel/assistant', (route) => route.fulfill(answer));
    },
  );
});

test('help-operator', async ({ page, isMobile }) => {
  await onPage(
    page,
    '/',
    t('nav.dashboard'),
    async () => {
      if (isMobile) {
        await page.getByRole('button', { name: t('nav.openMenu') }).click();
      }
      await page.getByRole('link', { name: t('nav.help'), exact: true }).click();
      await expect(heading(page, t('help.title'))).toBeVisible();

      // What is not for them says whom to ask.
      await pieces(page)
        .filter({ hasText: findTopic('correct-delivery')!.title })
        .click();
      await expect(page.getByText(t('help.managersOnly'))).toBeVisible();
      await expect(page.getByRole('link', { name: t('help.open', { page: t('reports.tab.work-out') }) })).toBeVisible();

      // Nor are they led to a page they have no way into.
      await page.goto(topicAddress('record-money'));
      await expect(page.getByText(t('help.managersOnly'))).toBeVisible();
      await expect(page.getByRole('link', { name: t('help.open', { page: t('nav.money') }) })).toHaveCount(0);
    },
    async () => {
      await page.route('**/panel/auth/refresh', (route) =>
        route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role: 'operator' } } }),
      );
      await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role: 'operator' } }));
    },
  );
});

test('help-unknown', async ({ page }) => {
  await onPage(page, `${helpAddress}/nothing`, t('notFound.title'), async () => {
    await expect(page.getByText(t('notFound.title'))).toBeVisible();
  });
});
