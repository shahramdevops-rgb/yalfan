# ADR 0061 — The store's shell: Next.js in the workspace, the language in the address, the drawing's theme, the catalog kept a minute by the store's server

- Status: accepted
- Date: 2026-12-15 (1405/09/24)
- Written in: roadmap task 11.2 (the store's shell)
- Builds on: ADR 0006 (three languages, catalog text in translation rows), ADR 0048 (the frontends
  as one npm workspace), ADR 0060 (the store's API), ADR 0029 (colours by role, a test that fails
  on any other), ADR 0052 (icons drawn from the logo), ADR 0059 (npm packages with a known flaw),
  ADR 0028 (screenshots), `docs/design/store.md` and `docs/design/store-brief.md` (variant B in
  olive, the brief's rules)

## Context

The store (Phase 11) is public, in Persian, Arabic and English, and must be found by search
engines, so its pages are drawn on a server (ARCHITECTURE section 9). Its look was drawn and
chosen in 11.0 and 11.0b, its API built in 11.1. Task 11.2 builds the frame every page is drawn
in: the header, the footer, the languages, the colours and faces, the addresses search engines
read. *Done when:* the same page renders correctly in fa, ar and en.

The plan was approved by the developer on 1405/09/24 («بله انجام بده»), with two tasks split off
in it: 11.2c, the store's screenshots and behaviour tests, and 11.3c, the story and contact pages,
which no task held.

## Decision

### The app

1. **`web/store` is Next.js 16 (App Router) in the frontends' workspace** (ADR 0048), with its own
   `package.json`, on the workspace's one lock file, lint, format and tests. React, TypeScript,
   Tailwind, `openapi-fetch` and the type generator are the other apps' own versions; only Next.js,
   its ESLint plugin, Tailwind's PostCSS plugin and the Cormorant Garamond face are new. Installed
   with the two-week wait (ADR 0059), and no package already in the lock changed version.
   Why Next.js: the store must be drawn on a server for search engines (section 9); Next.js is
   React, so the habits and the code style of the other two apps carry over.
2. **Every page is drawn for each visit, from a copy of the catalog the store's server keeps**
   (points 15 to 18), not built once into files. Why: a model the workshop turns on in the panel
   must appear without a new build or release (Phase 11: everything the store shows is put in by
   the workshop).
3. **No i18n library.** The words are three TypeScript files, `src/i18n/fa.ts`, `ar.ts`, `en.ts`,
   typed by one `Messages` interface, so a missing key fails the build; a test fails on a key that
   is empty or still Persian in Arabic or English. Why: three languages and a few dozen words need
   no runtime, plural rules or loading; one interface is the whole check. The Arabic words are to
   be read by a native reader before the store is public (11.7).

### The language

4. **The language is the address's first part**, `/fa`, `/ar`, `/en`, one root layout under
   `app/[locale]` that sets `lang` and `dir` on `<html>`. Any part of a page reads it on the server
   through Next.js's root parameters (`next/root-params`), so no component is handed it as a prop
   down the tree. Why in the address: each language is a page of its own for search engines, with
   its own `hreflang` (point 11), and a link sent to someone opens in the language it was sent in.
5. **`/` always goes to `/fa`, never to the browser's language** (a 307, not permanent). Why: many
   Iranian visitors' browsers are set to English, and the English pages show no price (ADR 0060
   point 15); the store is first a Persian one. Not permanent, so no browser keeps it if this ever
   changes.
6. **A page reads its language with `currentLocale()`, the frame with `frameLocale()`.** An address
   whose first part is no language of the store's (`/de`) is a page that does not exist: the page
   answers 404, while the layout and the not-found page are drawn in Persian, so the visitor sees
   the store's own not-found inside the store's frame. Why not Next.js's `global-not-found`: every
   address matches `[locale]`, so it is never reached, and Next.js's bare English page would show.
7. **The language switch is three plain links to the same page in each language**, the query
   kept, each name in its own script and marked with its language, a full load. Why links: a
   search engine and a visitor with no script follow them; why a full load: the language and
   direction are on `<html>`.
8. **One stylesheet for both directions**: only logical properties and utilities (`ms-`, `start-`,
   `inset-x-`), so Persian and Arabic mirror English with no second stylesheet. A catalog text that
   is not in the page's language (a Persian group name on an English page, ADR 0060 point 13) is
   marked with its own `lang` and `dir` (`LocalText`), so a screen reader reads it in its language
   and it keeps its own order in the line.

### The look

9. **The store has its own theme, `src/app/globals.css`, not the panel's**: the drawing's values
   (`docs/design/prototypes/store.html`), none new, named by role (`canvas`, `ink`, `olive`,
   `accent`, `gold`, `hair`), with Tailwind's palette, breakpoints, easings and animations switched
   off and replaced by the drawing's own (one breakpoint, `wide`, at 56.25rem; one easing). The
   colour test (ADR 0029) now reads the store too, with its own theme, so a colour written out or
   misspelt in the store's code fails it as in the panel's. Why its own: its cream and ink are the
   hang tag's, a shade apart from the panel's, and its roles are a shop's, not a form's. This is
   the "one file with every token" the brief asked for (`store-brief.md`, "Tools").
10. **The faces are served by the store itself**, from the Fontsource packages in the workspace
    through `next/font/local`: Vazirmatn in two files, Arabic letters and Latin ones, each limited
    to its letters (`unicode-range`), and Cormorant Garamond for the Latin wordmark and English
    headings. Preloaded: the Arabic-letter Vazirmatn (every page, the English ones too, since a
    name with no English row is Persian there) and Cormorant (the wordmark is at the top of every
    page); the Latin Vazirmatn is not, since a Persian page has few Latin letters. Why: Google's
    servers are abroad and may not be reached from Iran (the brief), and a face from a package is
    upgraded and audited like any package.
    *Changed by ADR 0089 (11.6b):* the spaces of a Persian page brought the Latin file whole, so Persian and Arabic
    pages have their Latin letters in two small pieces cut from the same files, and Cormorant whole, no longer
    preloaded, is the English headlines' alone.
11. **The browser's bar is the page's cream** (`theme-color`), written in
    `src/app/browser-colour.json` and held to `--color-canvas` by a test, since a colour in the code
    fails the colour test; the panel's manifests do the same. **The icons** (`icon.png`,
    `apple-icon.png`) are the logo on the store's cream, drawn by `npm run icons` with the other
    apps' (ADR 0052).

### Search engines

12. **Each page names its own address and its other languages** (`canonical` and `hreflang` for
    fa, ar and en, `x-default` pointing to Persian), absolute on `YALFAN_STORE_URL` (default
    `https://yalfan.ir`). **`/sitemap.xml`** lists each page in each language with its
    alternates; for now it has the first page only, and each page task adds its own. A page that
    does not exist answers 404 with `noindex`.

### The catalog

13. **The store's server reads the API, never the browser**, at `YALFAN_API_URL` (in the stack,
    the API's name on the stack's network, 11.2b; on the developer's machine
    `http://localhost:5080`; a production start without it fails at the first page rather than
    asking localhost). Why: the API's address stays on the server, and a visitor's page arrives
    whole.
14. **A request to the API is given up after 5 seconds**, so a hung API cannot hold a page or the
    next renewal.
15. **The catalog is kept one minute per language by the store's own server** (`src/catalog/shelf.ts`,
    `catalogIn`), as the API allows (ADR 0060 point 19): the first visit reads it; later visits
    are answered from the copy; once it is older than a minute, the visit is still answered from it
    at once and one renewal runs behind it; two visits at once share one request. Why our own and
    not Next.js's data cache: its rules change between versions and are hard to see in a test; this
    is some 50 lines with their own tests, and the whole catalog of a workshop's models is small.
    *(Since ADR 0066 point 10, a copy older than ten minutes is renewed before it is shown.)*
16. **When a renewal fails, the last copy stays** and the failure goes to the log; the visitors see
    the catalog as it was a minute ago rather than an error. The API is then asked again after ten
    seconds, not on the next visit, so an API that is down is not asked once a visit and the log
    gets a line every ten seconds, not one a visit (found by the review). Only a store with no copy
    yet (just started, with the API down) cannot draw a page that needs the catalog; it asks again
    on each visit, since it has nothing else to show.
17. **The frame does not fail with the catalog**: when it cannot be read, the header and footer are
    drawn without the groups, and the page fails on its own inside them, with the store's error
    page in the visitor's language and a button to try again. Why: an error in the layout would skip
    the store's error page and show Next.js's bare one; and a page that needs no catalog (the story,
    the contact page, 11.3c) still opens. What failed is in the server's log, never on the page.

### Requests to other domains

18. **The store requests no other domain**, its server included: Next.js's usage data is off
    (`NEXT_TELEMETRY_DISABLED`, set in `next.config.ts` itself, so it holds on every machine and in
    the image), and so is Next.js 16's check of npm's registry for advisories on every build and
    start (`experimental.agentUpgrade: false`); a flaw in Next.js is found by `web audit` (ADR 0059).
    Proven by logging every request of the store's processes during builds and the browser checks:
    the only one left was the API's catalog, once per language a minute. Without the setting, the
    build sent its usage to `telemetry.nextjs.org`.
19. **No `X-Powered-By` header**: it tells a stranger what to try first and helps no visitor.

### Left out, each with its reason

20. Search comes with the list it searches (11.3; *split from it into 11.3d, ADR 0064, and built there, ADR 0065*). The groups' lists, the story and contact answer
    404 until their tasks (11.3, 11.3c); the store is not public before 11.7. No year in the
    copyright line, since it goes stale. No place held for the trust seal (after 11.7, O.13) or
    Instagram (its address is asked in 11.3c): an empty box reads as unfinished to a buyer.

### Tooling

21. **Lint, format and tests run once from `web/` over the store as over the other apps**: ESLint
    with Next.js's own rules (`core-web-vitals`) and fast refresh's Next.js preset for the store,
    Vite's for the others; Prettier sorts the store's classes against its own stylesheet; Vitest
    has a `store` project; `npm run lint` first generates the store's API types and its route
    types (`next typegen`). The proxy's image installs only the panel and the app
    (`npm ci --workspace panel --workspace contractor`), so Next.js stays out of it.
22. **`npm run dev` in `web/store` runs it on port 5175**, beside the panel (5173) and the app (5174).
    *(ADR 0062 point 3: the build is Next.js's standalone output, and `npm run start` runs that
    server, as the image does.)*

## Consequences

- A change of a model in the panel shows in the store about a minute later, with no release.
- The store's server can run on with the API down for as long as its copy is the latest.
- Arabic and English pages show Persian catalog text, marked as Persian, until 11.5 adds the
  fields.
- 11.2b must serve the store: its image (Node.js, `next start`), its site behind the proxy, and its
  own security headers, since the proxy's Content-Security-Policy (`script-src 'self'`) refuses the
  inline scripts Next.js writes into each page; a nonce or hashes are decided there. *(Done in ADR
  0062: the standalone server in an image of its own, a nonce per page.)*
- 11.2c puts the store's pages under screenshots and behaviour tests in the pinned Playwright image,
  as the other apps' (ADR 0028), with a stand-in API for the store's server; until then the store
  was checked by eye and by a script in the installed Chrome (`docs/roadmap-done.md`, 11.2).
  *(Done in ADR 0063.)*
