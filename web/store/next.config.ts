import { fileURLToPath } from 'node:url';
import type { NextConfig } from 'next';

// The store (ADR 0061): server-rendered pages in Persian, Arabic and English, each language in its
// address. Next.js sends usage data to Vercel unless told not to; the store requests no other
// domain (docs/design/store-brief.md), so it is switched off here, before Next.js reads it, for
// every run of the store: on the developer's machine, in CI and in the image.
process.env.NEXT_TELEMETRY_DISABLED = '1';

const config: NextConfig = {
  // The store's image (deploy/store, ADR 0062) runs the server Next.js writes into .next/standalone
  // with only the files the pages need, not the workspace's packages. The packages are installed
  // once for every frontend in web/ (ADR 0048), so that is where the trace starts; the server is
  // then .next/standalone/store/server.js.
  output: 'standalone',
  outputFileTracingRoot: fileURLToPath(new URL('..', import.meta.url)),
  // Compressed once, by the proxy in front of it, with zstd as well as gzip (deploy/proxy/Caddyfile).
  compress: false,
  // No "X-Powered-By: Next.js": it tells a stranger what to try first and helps no visitor.
  poweredByHeader: false,
  // `next dev` started by a coding agent would write its own AGENTS.md into the store. Off: the
  // project's rules are in CLAUDE.md, and a file nobody asked for shows in every diff.
  agentRules: false,
  // Every page's title and link preview in its head, whoever asks (ADR 0088). Next.js may otherwise
  // send them after the page's first part, into its body, except to the search engines and messengers
  // it knows by name; Eitaa, Bale and Rubika are not among them, and what they read is not promised to
  // run a script. It delays nothing: a page waits for the same bags its title does.
  htmlLimitedBots: /.*/,
  experimental: {
    // What a visitor may send, a fiftieth of Next.js's own limit. The longest is an order (src/order): some nine kilobytes
    // with every field full in Persian, thirty bags, and, with no script, what was typed the time before beside it.
    serverActions: { bodySizeLimit: '20kb' },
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
