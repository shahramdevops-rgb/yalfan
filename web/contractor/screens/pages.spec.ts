import { expect, test } from '@playwright/test';
import { t } from '../src/shared/i18n/fa';
import type { SampleApi } from './api';
import { onPage } from './open';
import * as sample from './sample';

interface Screen {
  /** The picture's file name, before the width: `home` becomes `home-phone.png`. */
  name: string;
  path: string;
  api: SampleApi;
  /** Something the page shows only once its data has loaded; null for the login. */
  shows: string | null;
}

// The app's pages (ADR 0028, ADR 0049). A page added to the app is added here too.
const screens: Screen[] = [
  { name: 'login', path: '/login', api: { signedIn: false }, shows: null },
  // He is owed; a late work order, one with pieces back for rework, a fresh one, and three done.
  { name: 'home', path: '/', api: { signedIn: true }, shows: t('home.workOrder', { number: '۲۸' }) },
  // An advance larger than the work so far: his debt, and the line that says how it is paid back.
  { name: 'home-debt', path: '/', api: { signedIn: true, account: sample.owes }, shows: t('home.owes') },
  // Nothing either way, and nothing with him.
  {
    name: 'home-even',
    path: '/',
    api: { signedIn: true, account: sample.even, work: sample.workDone },
    shows: t('home.noWork'),
  },
];

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    await onPage(page, screen.path, screen.api, screen.shows, async () => {
      await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
    });
  });
}
