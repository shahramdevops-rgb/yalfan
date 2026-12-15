import { defineConfig } from 'vitest/config';

// The unit tests of every frontend in one run (ADR 0048): `npm test` from web/. Each app keeps
// its own setup in its vite.config.ts; the shared code and the checks over every frontend are set
// up here.
// Far from Tehran on purpose: a formatter that leaned on the machine's time zone instead of
// Asia/Tehran fails here (ADR 0005).
const farFromTehran = { TZ: 'America/Los_Angeles' };

export default defineConfig({
  test: {
    projects: [
      'panel',
      'contractor',
      { test: { name: 'shared', root: 'shared', include: ['src/**/*.test.ts'], env: farFromTehran } },
      // The store's own code that needs no browser and no Next.js: its languages, its addresses and
      // its copy of the catalog (ADR 0061). Its pages are checked in a browser (11.2c).
      { test: { name: 'store', root: 'store', include: ['src/**/*.test.ts'], env: farFromTehran } },
      { test: { name: 'checks', include: ['checks/**/*.test.ts'], env: farFromTehran } },
    ],
  },
});
