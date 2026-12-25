import { expect, test, type Page } from '@playwright/test';
import { findTopic, helpAddress, topicAddress } from '../src/features/help/help';
import { t } from '../src/shared/i18n/fa';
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
