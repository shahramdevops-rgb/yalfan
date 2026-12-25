import { defineConfig } from '@playwright/test';
import { ports } from './screens/ports';

// Screenshots of the store's pages in each of its languages at a phone's and a computer's width, and
// tests of how they behave, compared with the pictures committed in screens/__screenshots__ (ADR 0028,
// ADR 0063). They run only inside the pinned Playwright image, through `npm run screens`: fonts render
// differently on Windows and Linux, so a picture taken outside the image would never match one taken
// inside it.
if (!process.env.SCREENS_IN_IMAGE) {
  throw new Error(
    'Run the screenshots with `npm run screens` (or `npm run screens:update`), not with playwright directly.',
  );
}

/** What the store's pages weigh and how soon they show, apart from the tests that look at them. */
const speed = 'speed.spec.ts';

export default defineConfig({
  testDir: 'screens',
  // One picture per page and width, with no operating system in the name: there is only one.
  snapshotPathTemplate: '{testDir}/__screenshots__/{arg}-{projectName}{ext}',
  // artifacts/check/screens/store, mounted by web/scripts/screens.mjs; never a folder inside
  // web/store, where the pictures of a failed run could be committed by mistake.
  outputDir: '/out',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  // A picture that differs is a finding, not bad luck: no retries.
  retries: 0,
  reporter: [['list']],
  expect: {
    // Any changed pixel fails, as in the panel (ADR 0028 point 4); the animations stopped (the menu's
    // sheet rising) and the caret hidden.
    toHaveScreenshot: { threshold: 0, maxDiffPixels: 0, animations: 'disabled', caret: 'hide', scale: 'css' },
  },
  use: {
    baseURL: `http://127.0.0.1:${ports.store}`,
    // A visitor in Iran; the store's language is its address's, never the browser's (ADR 0061).
    locale: 'fa-IR',
    timezoneId: 'Asia/Tehran',
    colorScheme: 'light',
    // Every tile of the page drawn whole. Chrome otherwise redraws only the changed part of one over
    // what it had, and the soft edges in a row that scrolls sideways (the list's filters on a phone)
    // came out up to 2 of 255 different, by when the picture was taken (ADR 0063 point 8).
    launchOptions: { args: ['--disable-partial-raster'] },
  },
  projects: [
    { name: 'desktop', testIgnore: speed, use: { browserName: 'chromium', viewport: { width: 1280, height: 800 } } },
    {
      name: 'phone',
      testIgnore: speed,
      use: { browserName: 'chromium', viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true },
    },
    // How soon a page's photo shows is measured with nothing else running, one page after the other (ADR 0089).
    {
      name: 'speed',
      testMatch: speed,
      dependencies: ['desktop', 'phone'],
      workers: 1,
      use: { browserName: 'chromium' },
    },
  ],
  // The production build, the one the store's image runs (ADR 0062), started with the stand-in API by
  // screens/serve.ts. Its .next is a Docker volume of its own (web/scripts/screens.mjs), so the PC's
  // own build is never touched.
  webServer: {
    command: 'npm run build && node screens/serve.ts',
    url: `http://127.0.0.1:${ports.api}/ready`,
    reuseExistingServer: false,
    timeout: 300_000,
    stdout: 'ignore',
  },
});
