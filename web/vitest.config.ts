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
      { test: { name: 'checks', include: ['checks/**/*.test.ts'], env: farFromTehran } },
    ],
  },
});
