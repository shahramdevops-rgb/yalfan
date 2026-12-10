import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// The API answers on the app's own origin, as on the panel's (ADR 0014, ADR 0049): in development
// Vite forwards the app's API routes to it, in production the reverse proxy does the same (10.4d).
// So the app needs no CORS and the refresh cookie (SameSite=Strict, Path /app/auth) works as it is.
// Only paths under /app/ are forwarded, never every path that starts with "/app": the icon the
// phone asks for, /apple-touch-icon.png, is the app's own file. No page of the app may have a path
// under /app/: those requests belong to the API.
const apiUrl = process.env.YALFAN_API_URL ?? 'http://localhost:5080';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    // Beside the panel's 5173, so both run at once.
    port: 5174,
    strictPort: true,
    proxy: {
      '^/app/': apiUrl,
    },
  },
  // Run with every frontend's tests from web/ (`npm test`, ADR 0048).
  test: {
    name: 'contractor',
    include: ['src/**/*.test.ts'],
    // Far from Tehran on purpose: a formatter that leaned on the machine's time zone instead
    // of Asia/Tehran fails here (ADR 0005).
    env: { TZ: 'America/Los_Angeles' },
  },
});
