# ADR 0048 — The frontends as one npm workspace: `web/shared` as source each app compiles, one set of checks

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.4 (the two apps' shared base)
- Builds on: ADR 0014 point 7 (`web/shared` waits for the second app), ADR 0015 (lint and format),
  ADR 0017 (the local checks), ADR 0028 (the screenshots), ADR 0029 (the colours by role),
  ADR 0046 (the two doors), docs/ARCHITECTURE.md 4 and 9

## Context

The contractors' app (10.4b) is the second frontend. It shows money as the panel does (Rial, with
the Toman words under it), dates in Jalali in Tehran's time, Persian digits; it logs in and renews
its session as the panel does, at its own door (ADR 0046); it reads the API's problems the same
way; and it has the workshop's colours. ADR 0014 point 7 kept `web/shared` until this second app,
because a workspace for one app is only overhead.

10.4 was split on its plan into four (10.4 to 10.4d) so that moving the panel's tools is one diff
and the new app's code another. The plan was approved on 1405/09/19 («شروع کن»).

## Decision

### The workspace

1. **`web/` is one npm workspace**: `web/package.json` lists `shared` and `panel` (and the app
   from 10.4b), with one lock file, `web/package-lock.json`, and one `web/node_modules`. Why: the
   shared code that draws (`Money`, a button) imports React, and it finds the apps' React only when
   all share one `node_modules`; separate installs would need an alias each in Vite, TypeScript and
   ESLint, each a place to break. Why not the app as a second entry of the panel's own project,
   which is cheaper: `web/panel` would then hold an app that is not the panel, both apps'
   dependencies and builds would be one, and nothing would keep the app from importing a panel
   page.
2. **The lock file was moved, not made again.** The panel's lock became the workspace's, and every
   package kept its version: 271 locked before, the same 271 at the same versions after, and only
   the two workspace links added. Why: a lock made from nothing takes the newest versions the
   ranges allow, which ADR 0014 refuses for a package published in the last days.
3. **`@yalfan/shared` is TypeScript source with no build of its own.** Its `exports` map
   `@yalfan/shared/<path>` to `src/<path>.ts`, and `@yalfan/shared/theme.css` to its stylesheet;
   each app's Vite and TypeScript compile it as their own source, with their own strict settings.
   Why: no build step, no output to keep in step with the source, and every app's checks apply to
   it. Its own `tsconfig.json` type-checks it, tests included, in `npm run build`.

### What is shared

4. **Only what the app surely needs moved, with its tests**: money (`formatRial`, `tomanLine`)
   and the number words; dates and the Jalali calendar; digits; a mobile number as it is read
   aloud; the API's problems (`toProblem`, `ProblemError`, `unwrap`); `authFetch`; the session
   store; and the theme (the font, the colours by role, the page's ground). The panel's own
   helpers (the amount and IBAN fields' input, typed numbers, Persian names) stay in the panel. The
   panel's UI parts move in 10.4b, each when the app first uses it, since only then is it known
   which the app needs.
5. **The shared code's own words live with it** (`web/shared/src/i18n/fa.ts`: «ریال», «تومان»),
   and each app spreads them into its own messages, so its one `t()` still finds every word it
   shows and each word is written once. API error codes are still mapped by each app to its own
   words (CLAUDE.md).
6. **The session store is generic over the door's session** (`createSessionStore<SessionResponse>`,
   the type from each app's own API document), and **`authFetch` takes the door's login prefix**
   (`/panel/auth`, `/app/auth`), whose `otp`, `login`, `refresh` and `logout` answer without a
   session, so a 401 from them is an answer, not an expired token (ADR 0046). Tested at both doors.

### One set of checks

7. **Lint, format, build and the unit tests run once from `web/` over every package**: one
   `eslint.config.js` (logical CSS only, no Persian in a component, for every package's `src`), one
   Prettier configuration, `npm run build` (the workspace's own files, then each package), and
   `npm test` (Vitest's projects: `panel`, `shared`, `checks`). Why: the rules are the same for
   every frontend, a new app cannot be left out of one, and one command checks all. `npm run dev`
   and the screenshots stay in each app's folder.
8. **The colour check moved to `web/checks/colours.test.ts`** and checks each app with its own
   stylesheet, over its own code and the shared code. Found by the move: the check's own sample
   strings (`bg-[#fff]`, `hover:bg-ink/40` and six more) lived inside `web/panel`, so Tailwind's
   automatic scan built eight rules from them into the panel's production CSS. Outside `web/panel`
   they no longer do; no page used them.
9. **Each app's stylesheet names the shared code with `@source`**, since Tailwind scans only the
   app's own folder by itself, and the colour check fails on an app whose stylesheet leaves out a
   source outside its folder. Why: the check hands the classes to Tailwind's compiler directly, so
   a class in the shared code would pass it while the app's build made no CSS for it (found by the
   review). Added now, though the shared code has no classes yet: the panel's CSS came out byte for
   byte the same with it.
10. **The tools follow the workspace**: `check.ps1` runs `web install`, `web lint`, `web format`,
    `web build` and `web test` from `web/`, then `panel screens` from `web/panel` (`-Only web`
    replaces `-Only panel`); CI's job is `web`; the screenshots mount `web/` and run from `panel/`;
    the proxy's image installs the workspace and builds the panel; the stack check drives Chrome
    with the workspace's Playwright. Node's version is `web/.nvmrc`.

## Tested

Nothing of the panel changed: every picture of the screenshots is the same (95 pictures; 192
passed and 106 skipped, as before), and the panel's unit tests are the same tests (298 before,
299 after: one added, `authFetch` at the app's door). The panel built before and after: the CSS is
the same but the eight stray rules of point 8, and the JS differs only in its minified names and
order (93 bytes more, the door's prefix). Every locked version is unchanged (point 2). The lint
reads the shared code and the checks. The colour check's new guard (point 9) fails when the
panel's `@source` line is taken out. The production stack from its images, with its browser
check.

## Review

`reviewer` on sonnet (approved by the developer, «اره»; the task moves the login's browser code
only by a parameter and its types, and the API decides access) found no broken rule: the token is
still only in memory, the door's four login routes never renew, the session store behaves as
before, the words of money are the same, the lint's rules reach every package, and the proxy's
image lets in nothing new. Two points, both acted on:
1. Tailwind did not scan `web/shared` while the colour check did: `@source` and the guard (point 9).
2. The new files must be committed with the moves (`mobile.test.ts`, the panel's `session.ts`, the
   shared words and theme, this ADR): they are.

## Consequences

- **After pulling, `npm ci` runs once in `web/`**, and an old `web/panel/node_modules` from before
  is deleted (on the developer's machine it was, in this task).
- **10.4b** adds `contractor` to the workspace, to the colour check's apps (its stylesheet with
  `@source` for the shared code, point 9), to `check.ps1` (its screenshots), to CI and to the
  proxy's image; and moves the UI parts the app uses.
- **An app's dependency is added from `web/`** with `--workspace <app>`, into the one lock file.