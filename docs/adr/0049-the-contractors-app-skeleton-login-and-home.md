# ADR 0049 — The contractors' app: its skeleton, one login form for both doors, and his home

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.4b (the app's skeleton, its login and its home)
- Builds on: ADR 0046 (the app's door, its cookie and its 30-day sessions), ADR 0047 (his own rows,
  the 401 `identity.contractor_inactive`), ADR 0048 (`web/` one workspace, `web/shared`), ADR 0014
  (one origin, one API document per frontend), ADR 0012 (the login, the Development code), ADR 0028
  (the screenshots), ADR 0002 and 0024 (Rial with the Toman words), docs/ARCHITECTURE.md 9

## Context

10.4 was split into four on 1405/09/19: the shared base (10.4, ADR 0048), this task, the other
screens (10.4c) and serving the app at `app.yalfan.ir` (10.4d). 10.4b builds `web/contractor`: its
skeleton, its login with an SMS code and its home, his balance and the work still with him, on the
three read-only routes of 10.3. What it needed beyond the app itself: the app's API document, the
Development login page showing the app's code (the route read only the panel's kind of SMS), and
the panel's UI parts the app uses, moved to `web/shared`.

The plan was approved on 1405/09/19 («شروع کن») without answering its two questions, so their
defaults stand: the line under «یلفان» is «کار و حساب شما» (point 7), and the work is in the order
of its return day, the soonest first (point 11). Either is changed by a word from the developer.

## Decision

### The app and its API

1. **`web/contractor` is built on the panel's stack** (React, Vite, Tailwind, TanStack Query, a
   typed `openapi-fetch` client), with its own pages, words, API types and checks, as
   docs/ARCHITECTURE.md 9 planned. In development it runs on port 5174, beside the panel's 5173.
2. **Vite forwards only `^/app/` to the API, and no page of the app is under `/app/`.** Why the
   pattern and not the prefix `/app`: a prefix forwards every path that starts with those letters,
   and the icon a phone asks for, `/apple-touch-icon.png` (10.4d), is the app's own file.
3. **The app's API document is `app`, holding only the `/app` routes**, committed as
   `web/contractor/openapi/app.json` and kept equal to the API by `ApiDocumentTests`, the panel's
   test made a theory over both documents (it was `PanelDocumentTests`), which also keeps each
   document to its own door's routes. Why a document of its own: the app's types then never show a
   panel route, and the panel's never an app route.
4. **Each door's Development login page shows its own door's code**: `/app/auth/dev/otp` beside
   `/panel/auth/dev/otp`, one route mapped at both doors (`DevelopmentLoginCodeEndpoint`), the kind
   of SMS taken from the door by `LoginDoors.LoginCodeKind`, which the login itself now uses too, so
   the two can never name different kinds. Still Development only, still out of the documents
   (ADR 0012); a number of both doors (ADR 0020) sees at each page only that door's code.

### The login

5. **One login form for both doors** (`web/shared/src/auth/LoginForm.tsx`), built from the panel's
   login page unchanged: the two steps, the countdown, the Development code at the top. Each app
   gives its door's calls, its name line, its heading and its sentence after a code is asked for,
   and maps the API's codes to its own words. The words both doors say alike (the field labels, the
   buttons, the countdown) moved to the shared words. Why: the two doors must behave alike (ADR
   0046), and a fix to one reaches the other; every picture of the panel's login is unchanged.
6. **The app's door is `/app/auth` throughout**: its client asks for, tries and renews at it, the
   session store and `authFetch` are the shared ones given `/app/auth` (ADR 0048 point 6), and its
   refresh cookie is `yalfan_app_refresh` (ADR 0046). Tested in the browser: a whole login sends
   nothing to `/panel/`.
7. **Its words**: the heading «ورود», under the name «کار و حساب شما», and after a code is asked for
   «اگر شمارهٔ … در کارگاه به نام شما ثبت باشد، کدی ۶ رقمی برایش پیامک شد.», which, like the panel's,
   never says whether the number is known (ADR 0012).
8. **Any 401 it cannot renew past shows the login** (ADR 0047 point 2): `identity.contractor_inactive`
   needs no handling of its own; its words exist for the rare answer that is shown.
   `production.work_order_not_found` has its words for 10.4c.
9. **Once signed out, nothing read for him stays in memory** (`queryClient.clear()` whenever the
   session store signs out: «خروج», or a session the API ended). Why: a phone may be shared, and the
   next person to log in on it would otherwise see the last one's balance while his own loads.
   **«خروج» signs the tab out at once, and its session is ended even when the network is not
   there** (changed by the review, below): only the API can end the session behind the HttpOnly
   cookie, so until `/app/auth/logout` answers, a note on the phone (`localStorage`, not a secret:
   only that a logout is pending) makes the next start end the session first and stay signed out,
   instead of renewing it. A login clears the note, since the new cookie took the old one's place.
   Why: with 30-day sessions, a «خروج» on a phone with no data would otherwise leave the cookie alive,
   and whoever opened the app next with data would be signed in as him.

### His home

10. **His balance, as his statement ends it**: «طلب شما از کارگاه», «بدهی شما به کارگاه» or «حساب شما
    صاف است», the figure with no minus since the words say whose it is (ADR 0039), in Rial with the
    Toman words under it, the largest thing on the screen (`Money` `hero`). A debt adds «این بدهی از
    مزد کارهای بعدی‌تان کم می‌شود.», the panel's own sentence said to him. The side is read by
    `sideOf`, moved from the panel to `web/shared`, so both apps read the sign alike.
11. **The work still with him**: every work order of which pieces are still out with him, the
    soonest return day first, then by number; each with its number, what it sews (the part and the
    model, as the panel names a job), how many of how many are with him and of those how many are
    back for rework, its return day, and «دیر شده» when late, a word as well as a colour. Why that
    order: what he must bring back first is read first, and a late one is on top by itself.
12. **No summary route**: the home reads `/app/account` and `/app/work-orders`, which his account's
    and his work orders' screens read too (10.4c), so going to them is served from memory first;
    both are small (ADR 0047 point 5). ADR 0047 point 4 left this to the home's screen.
13. **What he reads is read again when the app comes back to the front** (`refetchOnWindowFocus`),
    unlike the panel. Why: a phone app is resumed far more often than reloaded, and an old balance
    would mislead him. With no line it says so in the old balance's place (ADR 0094).
14. **One narrow column, the phone's, also on a wider screen, and no menu**: the home is the app.
    Rules of their own in docs/design/UI.md («The contractors' app»).

### The shared parts

15. **The panel's parts the app uses moved to `web/shared/src/ui/`, unchanged** (ADR 0048 point 4):
    `Money`, `Button`, `TextField` with `FieldError` and the Enter keys (`formKeys`), `Card` with
    `CardHeader` and `FormCard`, `StatusBadge`, `Notice`, `BagMark`; `sideOf` and `magnitude` to
    `web/shared/src/format/balance.ts`. A commit of its own before the app's, so the move is reviewed
    apart: every one of the panel's 95 pictures and 192 screen tests unchanged. `Money` then gained
    `hero`, which the panel does not use. `@yalfan/shared` takes React as a peer, and its `exports`
    map `ui/*` and `auth/*` to `.tsx` files, naming the two `.ts` files in `ui`.
16. **The loading and error states stay each app's own** (`QueryStates`): the panel's reads the
    panel's words and its list's retry, the app's its own; about twenty lines each.

### The tools

17. **One screenshot script and one types script for every app** (`web/scripts/screens.mjs`,
    `web/scripts/api-types.mjs`), run from the app's folder: the Playwright image's digest is written
    once. A failed comparison leaves its pictures in `artifacts/check/screens/<app>`.
18. **The app is in every check**: the colour check (its stylesheet names the shared code with
    `@source`), lint, format, build and the unit tests from `web/`, its pictures and behaviour tests
    (`contractor screens` in `check.ps1`, «App screens» in CI). The proxy's image copies only the
    app's `package.json`, which `npm ci` needs for the workspace; the app is built into it and served
    in 10.4d.

## Tested

The API: each document is equal to its committed file and holds only its door's routes, and
neither is served in production; at the app's Development page a contractor's code is shown and
logs him in at the app; a number of a manager and a contractor sees at each page only its door's
code, and each logs in at its own door; the app's page shows nothing for a staff number or a code
two minutes old; the app's route does not exist outside Development. The app, in the browser
against the sample API: a whole login sends only `/app/auth` requests, then reads his work and
account with the token, and asks for no Development code in a production build; a wrong code reads
in the app's words on the code's field; switched off while his token lives, the next read's 401 and
the refused renewal bring the login, with nothing of his on the page; «خروج» ends the session at the
app's door; the next person to log in on the same phone sees nothing of the one who left while his
own account loads (seen red with the clearing taken out); «خروج» with no network signs out at once,
and the next start ends the session and renews nothing, then the start after it renews as usual
(seen red with the note's check taken out); «خروج» on a line that hangs leaves nothing of his on the
screen. Each door's Development route is out of both documents, read in Development. Pictures of the login and of the home owed
(a late work order, one with rework, a fresh one), in debt, and even with no work, at phone and
desktop width. Unit tests: the work still with him and its order, the lines of a work order, whose
the balance is in his words, the balance's sign.

## Review

`reviewer` on opus (approved by the developer, «اجرا کن»: the task touches the login and money on
screen) found no broken rule: the Development route only in Development and only its door's code,
the `app` document holding only ADR 0047's answers, the token only in memory, the door `/app/auth`
throughout, Rial with the Toman words and the sign read as whole numbers. One question and three
points, all acted on:
1. A «خروج» whose request failed left the refresh cookie alive for 30 days, so on a shared phone the
   next start could sign the next person in as him: the pending note (point 9).
2. On a line that hangs, «خروج» kept spinning with his balance on the screen: the tab now signs out
   first and sends the request after (point 9).
3. That the Development route stays out of the documents was not tested, since the documents' test
   runs where the route does not exist: tested in Development.
4. The roadmap still held 10.4b: moved with its report.

## Consequences

- **10.4c** builds his work orders, a work order's page, his account's entries and his settlements on
  the same two routes and `/app/work-orders/{id}`, opened from the home's work list and balance.
- **10.4d** serves the app: the manifest and icons (the panel's too), Caddy's second site forwarding
  `/app/*` from `app.yalfan.ir`, the app built into the proxy's image (its `.dockerignore` entry
  widens from the app's `package.json` to its folder), the API's `AllowedHosts`, the stack check on
  both hosts.
- **A part the app needs later moves to `web/shared` when it first uses it**, unchanged, as here.
