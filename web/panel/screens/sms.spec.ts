import { expect, test, type Page } from '@playwright/test';
import { groupName, lastTurnText, stateName } from '../src/features/sms/sms';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, recordRequests } from './open';
import * as sample from './sample';

// Behaviour tests of the owner's SMS page (task 10.1d, ADR 0055): a group turned off and on where it
// stands, with since when and by whom; a refused turn; the messages narrowed to a group, with what the
// list says over a group that is off; found by a name or part of a number; an old group's address; and
// the page for the owner only. The test names are one word each, which is how scripts/check.ps1 names
// a failed one.

const loaded = stateName('notDelivered');
const work = groupName('contractor_work');
const money = groupName('contractor_money');
const late = groupName('late');

const groupSwitch = (page: Page, name: string) => page.getByRole('switch', { name: t('sms.groupOn', { name }) });
const groupsCard = (page: Page) => page.getByRole('region', { name: t('sms.groups') });
const messages = (page: Page) => page.getByRole('list', { name: t('sms.sent') }).getByRole('listitem');
const chip = (page: Page, name: string) =>
  page.getByRole('group', { name: t('sms.filter') }).getByRole('button', { name, exact: true });

/** The line a turn made now by the sample owner leaves under its group. */
const turnedNow = (isOn: boolean) =>
  lastTurnText({
    group: 'contractor_work',
    isOn,
    kinds: [],
    lastChange: { at: sample.now.toISOString(), by: sample.owner.fullName },
  })!;

/** Answers the session as someone of another role. */
async function signedInAs(page: Page, role: 'manager' | 'operator') {
  await page.route('**/panel/auth/refresh', (route) =>
    route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
  );
  await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
}

test('sms-turn', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, '/sms', loaded, async () => {
    const sent = recordRequests(page);
    const workSwitch = groupSwitch(page, work);
    await expect(workSwitch).toHaveAttribute('aria-checked', 'true');

    // Saved as it is turned, with no button and no question, and the line says since when and by whom.
    await workSwitch.click();
    await expect(workSwitch).toHaveAttribute('aria-checked', 'false');
    await expect(groupsCard(page).getByText(turnedNow(false), { exact: true })).toBeVisible();
    expect(sent).toContain('POST /panel/sms/groups/contractor_work/off');

    // And back on with one tap.
    await workSwitch.click();
    await expect(workSwitch).toHaveAttribute('aria-checked', 'true');
    await expect(groupsCard(page).getByText(turnedNow(true), { exact: true })).toBeVisible();
    expect(sent).toContain('POST /panel/sms/groups/contractor_work/on');

    // The other groups are left as they were.
    await expect(groupSwitch(page, money)).toHaveAttribute('aria-checked', 'false');
    await expect(groupSwitch(page, late)).toHaveAttribute('aria-checked', 'true');
  });
});

test('sms-refused', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(
    page,
    '/sms',
    loaded,
    async () => {
      // A refused turn says why under its group, and the switch stays where the API has it.
      await groupSwitch(page, late).click();
      await expect(groupsCard(page).getByText(errorMessage('sms.group_not_found'), { exact: true })).toBeVisible();
      await expect(groupSwitch(page, late)).toHaveAttribute('aria-checked', 'true');
      await expect(groupSwitch(page, late)).toBeEnabled();
    },
    async () => {
      await page.route('**/panel/sms/groups/late/off', (route) =>
        route.fulfill({ status: 404, json: { code: 'sms.group_not_found' } }),
      );
    },
  );
});

test('sms-filter', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, '/sms', loaded, async () => {
    await expect(messages(page)).toHaveCount(sample.sentSms.length);
    await expect(chip(page, t('sms.allGroups'))).toHaveAttribute('aria-pressed', 'true');

    // One group: its messages only, in the address; it is on, so nothing is said over it.
    await chip(page, late).click();
    await expect(page).toHaveURL(/\/sms\?group=late$/);
    await expect(chip(page, late)).toHaveAttribute('aria-pressed', 'true');
    await expect(messages(page)).toHaveCount(sample.sentSms.filter((sms) => sms.group === 'late').length);
    await expect(messages(page).filter({ hasText: sample.users[2]!.fullName })).toHaveCount(1);
    await expect(page.getByText(t('sms.groupOffEver', { name: late }))).toHaveCount(0);

    // A group that is off says since when nothing of it was sent, since the list has no row for it.
    await chip(page, money).click();
    await expect(page).toHaveURL(/\/sms\?group=contractor_money$/);
    await expect(
      page.getByText(t('sms.groupOff', { name: money, when: '۳ آذر ۱۴۰۵، ساعت ۱۷:۰۰' }), { exact: true }),
    ).toBeVisible();

    // All of them again, with a plain address.
    await chip(page, t('sms.allGroups')).click();
    await expect(page).toHaveURL(/\/sms$/);
    await expect(messages(page)).toHaveCount(sample.sentSms.length);
  });
});

test('sms-search', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, '/sms', loaded, async () => {
    const search = page.getByLabel(t('sms.search'));

    // By a name: the manager's summary, which is how a staff user is found.
    await search.fill('کاظمی');
    await expect(page).toHaveURL(/\/sms\?q=/);
    await expect(messages(page)).toHaveCount(1);
    await expect(messages(page).first()).toContainText(sample.users[2]!.fullName);

    // By part of the number, typed in Persian digits: a number nobody has now says so.
    await search.fill('۰۱۹۹');
    await expect(messages(page)).toHaveCount(1);
    await expect(messages(page).first()).toContainText(t('sms.noOwner'));
    await expect(messages(page).first()).toContainText(t('sms.reason.wrongNumber'));

    // A name nobody has.
    await search.fill('ناشناس');
    await expect(page.getByText(t('sms.notFound', { search: 'ناشناس' }), { exact: true })).toBeVisible();
  });
});

test('sms-unknown', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  // An old link to a group the API no longer has shows all of them, with no step for the back button.
  await onPage(page, '/sms?group=payroll', loaded, async () => {
    await expect(page).toHaveURL(/\/sms$/);
    await expect(messages(page)).toHaveCount(sample.sentSms.length);
  });
});

test('sms-owner', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  // The owner has the page in the sidebar.
  await onPage(page, '/sms', loaded, async () => {
    await expect(page.getByRole('link', { name: t('nav.sms') })).toHaveAttribute('aria-current', 'page');
  });
});

for (const role of ['manager', 'operator'] as const) {
  test(`sms-${role}`, async ({ page, isMobile }) => {
    test.skip(isMobile, 'behaviour without a picture: one width is enough');

    // Anyone else neither sees it in the sidebar nor opens it; the API refuses them too (10.1b).
    await onPage(
      page,
      '/sms',
      t('notFound.title'),
      async () => {
        await expect(page.getByRole('link', { name: t('nav.sms') })).toHaveCount(0);
        await expect(page.getByRole('switch')).toHaveCount(0);
      },
      () => signedInAs(page, role),
    );
  });
}
