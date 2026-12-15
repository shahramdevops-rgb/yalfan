import type { NextConfig } from 'next';

// The store (ADR 0061): server-rendered pages in Persian, Arabic and English, each language in its
// address. Next.js sends usage data to Vercel unless told not to; the store requests no other
// domain (docs/design/store-brief.md), so it is switched off here, before Next.js reads it, for
// every run of the store: on the developer's machine, in CI and in the image.
process.env.NEXT_TELEMETRY_DISABLED = '1';

const config: NextConfig = {
  // No "X-Powered-By: Next.js": it tells a stranger what to try first and helps no visitor.
  poweredByHeader: false,
  experimental: {
    // Next.js 16 asks npm's registry for advisories against itself on every build and start, to
    // offer an upgrade (`security`, its default). Off: the store requests no other domain, and a flaw
    // in Next.js is already found by `web audit` over every package of the workspace (ADR 0059).
    agentUpgrade: false,
  },
  redirects: () =>
    // Persian always, never the browser's language: many Iranians' browsers are in English, and the
    // English pages show no price (ADR 0060 point 15). Not permanent, so a browser keeps no copy of
    // it if the first language ever changes.
    Promise.resolve([{ source: '/', destination: '/fa', permanent: false }]),
};

export default config;
