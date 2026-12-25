# ADR 0063 — The store's screenshots: built and served inside the Playwright image, its API stood in for on its server, its "not found" and error pages drawn by their scripts

- Status: accepted
- Date: 2026-12-16 (1405/09/25)
- Written in: roadmap task 11.2c (the store's screenshots and behaviour tests)
- Builds on: ADR 0028 (the panel's screenshots, the pinned image, no tolerance), ADR 0049 (one
  script for every app), ADR 0061 (the store's shell; its Consequences asked for this, with a
  stand-in API), ADR 0062 (the standalone server, the nonce; its Consequences handed the bare
  "not found" here)

## Context

The store (`web/store`, ADR 0061) was checked by eye and by its stack check (ADR 0062), but nothing
compared its pages from one change to the next, as the panel's and the app's screenshots do. Task
11.2c puts them under the same pinned Playwright image. *Done when:* the store's screens run in
`check.ps1` and CI, and a page changed on purpose needs its pictures updated.

Two things differ from the other apps:
- the store reads its API from its own server, never from the browser (ADR 0061 point 13), so the
  way the panel's and the app's tests answer the API, `page.route` in the browser, never sees it;
- the store is Next.js, built and served by its standalone server (ADR 0062 point 3), not a bundle
  `vite preview` can serve.

And one finding was handed here by 11.2b: the server sends a page that does not exist as Next.js's
bare shell, `<html id="__next_error__">` with an empty body, drawn by its scripts.

## Decision

1. **The store is built and served inside the pinned image, as its image does it:** `npm run build`,
   then the standalone server (`.next/standalone/store/server.js`), never `next dev`. Why: the
   pictures are then of the build a visitor gets, its policy with a nonce included (ADR 0062 point
   6). Its `.next` is a Docker volume of its own (`yalfan-screens-store-next`, given by
   `web/scripts/screens.mjs` to any app with a `next.config.ts`), as `node_modules` is: the PC's own
   build is never touched, and Next.js's build cache is kept from run to run (a run takes about
   sixteen seconds). The one difference from the image: Node 26, the Playwright image's, against the
   image's 24.
2. **A stand-in API on the store's server's side** (`screens/serve.ts`), run by Node itself (the
   types stripped). It answers `GET /store/{locale}/catalog` from a made-up catalog
   (`screens/sample.ts`: the drawing's three groups, one with no English, so the English pages show
   it in Persian), typed by the store's contract, so an API change it no longer fits fails the build.
   A request it has no answer for is answered 500 and fails every test, named
   (`screens/open.ts`). Why not `page.route`: it answers only the browser's requests, and the
   browser asks the API nothing.
3. **Two stores from the one build:** one reading the stand-in, one reading an API that answers 503
   to everything (`screens/ports.ts`): the store fails on any answer but the catalog as it does on
   none (`src/catalog/catalog.ts`), and an answer comes at once. Why: the error page
   appears only when the catalog cannot be read, and the store keeps the last copy it read (ADR 0061
   point 16), so one store cannot show both. The stand-in opens its door last, once both stores
   answer, and Playwright waits for that door.
4. **21 pictures:** the first page, "not found" and the error page, each in Persian, Arabic and
   English at the computer's and the phone's width (18), and the phone's menu open in each language
   (3). Same widths and no tolerance as ADR 0028 points 3 and 4. A page added to the store is added
   to `screens/pages.spec.ts`.
5. **Behaviour tests:** the menu (it takes the focus; the keyboard never reaches the page behind it;
   Esc, a tap outside it, its close button and its links close it; the focus returns to its
   button); the language switch (the page and its query kept, `lang`, `dir` and the current language
   changed; `/` always Persian); "not found" (404, `noindex` in the server's own HTML, `/de` in
   Persian, the way home); the error page (500, its language, «دوباره امتحان کنید» asks the server
   again). **On every page:** no error thrown, nothing refused by the page's Content-Security-Policy
   (the nonce of ADR 0062 checked in a browser on each page, where until now only the stack check
   read the header), and no request to any address but the store's (the brief: the store asks no
   other domain).
6. **The screens are type-checked with the store** (its `tsconfig.json` includes them, so
   `next build` checks them) and left out of the store's image (`Dockerfile.dockerignore`).
   `@playwright/test` is a development package of the store's at the version of the image, already in
   the lock file.
7. **"Not found" and the error page stay drawn by their scripts (the developer, 1405/09/25:
   «باشه»).** Found in this task's plan, from Next.js 16's own code and a run of the built store: any
   page that throws before its first byte, `notFound()` or an error, is sent as the bare shell, and
   the page is drawn from the data inlined in it once its scripts run; the store's error page (500)
   too. So it is not caused by the root layout under the language's segment, as ADR 0062 supposed:
   it is how Next.js recovers from an error outside a `<Suspense>`. Why it stays: the status (404,
   500) and `noindex` are in the server's answer, so a search engine keeps neither page; a visitor
   who follows the store's own links never reaches either; and the one fix, `global-not-found`, is
   experimental in Next.js, answers only addresses no route matches (the store's catch-all would go,
   and `/de` would need its routes listed) and does nothing for the error page. The cost, a moment
   of cream before the page on a slow phone, and nothing without scripts. The pictures are taken
   once the page is drawn.
8. **Chrome draws every tile whole in these tests** (`--disable-partial-raster` in
   `playwright.config.ts`; 1405/09/29, task 11.3). One full check failed on `list-fa` at the phone's
   width and the next runs passed: 99 pixels, at most 2 of 255 apart, all on the soft edges in the
   list's two rows that are swiped sideways. Chrome redraws only the changed part of a tile over what
   it had, so those edges depended on when the picture was taken: in a probe of 738 pictures under
   load there were three versions of the same page, the failed one among them, byte for byte, and two
   of the committed pictures were of a late version. Tried and not enough: an opaque ground on the
   row, whole-pixel places, a layer of its own, waiting, two pictures taken first and thrown away.
   With the switch, 310 pictures gave one version, and the store's tests of pictures, 14 times over,
   passed 462 of 462, where before it 9 of 144 had failed. The other way, a small allowance of
   differing pixels, would break ADR 0028's rule that any changed pixel fails. The panel and the
   contractors' app keep theirs as they are, since neither has failed this way; the same line is the
   fix if one does.
9. **A page counts as drawn once it stands where it opens** (added 1405/10/04, task 2.12d). When a card's
   photo grows into its page (ADR 0072), React puts the new page in place and waits for its photos, half a
   second at most, before Next.js takes it to its top: a test that scrolled in between was found at 0.
   `waitUntilDrawn` waits for the transition's update (`document.activeViewTransition`). The store itself is
   not changed: a page just opened going to its top is what a visitor expects.
10. **What the pages weigh and how soon they show is measured after them** (added 1405/10/04, task 11.6b): a third
   project, `speed`, alone and through a door that compresses as Caddy does, with limits of its own (ADR 0089). For it
   each drawing weighs what a photo of that width does.

Checked: `check.ps1` green (12 checks; the store's 30 tests, 21 pictures and 9 behaviour tests, in
about fifteen seconds); the pictures taken twice gave the same pixels; one Persian sentence of the
first page changed on purpose failed `home-fa` at both widths and the Persian menu (236 pixels each),
and the sentence was put back; the retry test, its click taken out on purpose, failed on its own.

## Review

`reviewer` on sonnet (the developer's choice, 1405/09/25) found no broken rule and raised three
points:
1. `@playwright/test` had gone into the store's `dependencies`, not its development ones (installed
   without `--save-dev`), which also took `devOptional` off three Playwright packages in the lock:
   fixed; the lock now only adds the store's development package (and corrects the store's
   `typescript` range, which it still recorded as `^5.9.3` against the `~5.9.3` of its
   `package.json`).
2. The retry test counted any request for the page, which a link's prefetch could also send: it now
   waits for the request the click sends, with the router's `rsc` header and no prefetch header.
3. The checks after a test's steps threw over a step's own error: now soft (`expect.soft`), so the
   first error is reported, with them beside it. The list of unanswered requests stays shared by
   every test, as point 2 meant: any one of them fails the run, named.

## Consequences

- A change that moves a pixel of the store's pages is committed with its new pictures
  (`npm run screens:update` in `web/store`), as the other apps' are.
- `check.ps1` has a step `store screens`, and CI a step "Store screens", whose differences join the
  `screens` artifact.
- A page of the store that reads a new API route needs its answer in `screens/serve.ts`, or every
  test fails naming the request.
- 11.3 adds the lists and a bag's page to `screens/pages.spec.ts`, with the bags' sample; 11.3c the
  story and contact pages, whose links now lead to "not found".
- `next.config.ts`'s experimental `globalNotFound` is looked at again if Next.js makes it stable or
  draws a page's `not-found` on the server.
