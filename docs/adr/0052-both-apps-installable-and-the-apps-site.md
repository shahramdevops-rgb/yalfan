# ADR 0052 — Both apps installable from a manifest, with no service worker; the app's site beside the panel's

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.4d (installable, and the app's site in the stack; 10.4f split from it)
- Builds on: ADR 0008 (the proxy, its headers, the stack and its check), ADR 0046 (the app's door
  `/app/*`, its host `APP_HOST`, Consequences), ADR 0049 (the app, its paths never under `/app/`,
  what is read again on resuming, nothing of his left on a shared phone), ADR 0029 (the colours by
  role), docs/ARCHITECTURE.md 9 (two apps, each at its own address; the panel is the managers' app
  on the phone) and 13

## Context

10.4d was planned as the last of the app's four tasks: a manifest and the icons for the app and
the panel, Caddy's second site at `app.yalfan.ir`, the API's hosts, the proxy's image with both
apps, the stack check on both hosts, the DNS record, the certificate, the deploy and a real phone.
On its plan, 1405/09/19, it was split in two («شروع کن»): this task, proven whole here and in CI,
and 10.4f, the server, which waits for two steps of the developer's (the DNS record in ParsPack's
panel, a real phone) and is proven only there.

The plan asked two questions, unanswered, so their defaults were built: no service worker (point 2),
and the icons drawn from the bag mark, the panel's reversed. Shown the pictures before the commit,
the developer chose the workshop's logo for the icons instead («نه ایکون برنامه نمیخام این باشه، از
این استفاده کن»), sending a picture of it (points 3 to 5). No service worker stands; it is changed
by a word from him.

What Chrome needs to install a site (Chrome's "Revisiting Chrome's installability criteria" and
web.dev's "install criteria", read 1405/09/19): HTTPS, a manifest with a name, a start page, a
display of its own and an icon large enough. Since version 108 on Android and 112 on the desktop,
installing from Chrome's menu needs no service worker; the prompt Chrome offers by itself still
needs one with a `fetch` handler.

## Decision

### Installing

1. **Each app has a manifest, `public/manifest.webmanifest`**, named by its page with the iPhone's
   icon and name and the colour of the bar above the page: «یلفان» for the app and «پنل یلفان» for
   the panel (the names its page and header already give), Persian and right-to-left, `id`,
   `start_url` and `scope` all `/`, `display: standalone`, so it opens like an app with no address
   bar. `theme_color` is the header's ground (`surface`), `background_color`, behind the start-up,
   the page's (`page`). No orientation is fixed: the panel's tables are read sideways too.
2. **No service worker.** Installed from the browser's menu: Chrome's ⋮ → «نصب برنامه» (or «افزودن
   به صفحهٔ اصلی»), the iPhone's Share → «افزودن به صفحهٔ اصلی»; the first time by the office or the
   developer, when the contractor first gets the link. Why: a service worker stands in front of
   every request of the app, and one that keeps anything can show an old app or an old balance
   after a deploy (what ADR 0049 point 13 reads again on resuming) or leave one person's pages on a
   shared phone for the next (ADR 0049 point 9); and the apps are of no use offline, since all
   they show is read from the API. What it would buy is only Chrome's own prompt. If contractors
   are found not to keep the app, a service worker whose `fetch` handler only passes the request
   on, keeping nothing, brings that prompt; that is a task of its own. *(ADR 0053, 10.4g: the app
   now offers to install itself in a card of its own, and Chrome 158 makes its offer with no
   service worker, so still none.)*
3. **The icons are the workshop's logo: its bag and leaves, on the theme's cream** (chosen by the
   developer, above). The picture he sent, 772 × 701 on its own paper, is kept as
   `web/shared/brand/logo.png`; `web/scripts/icons.mjs` (`npm run icons` from `web/`) takes the bag
   and its leaves from it, lifts them off the paper (each pixel's opacity from how far its colour is
   from the paper's, its colour without the paper showing through, so no halo of the old paper is
   left) and sets them on the theme's `page`, with the installed Chrome, into each app's `public/`:
   `favicon.png`, 64 pixels, for the tab; `icon-192.png` and `icon-512.png`, a rounded square;
   `icon-maskable-512.png`, the ground filling the square and the mark inside the circle Android may
   cut it to; and `apple-touch-icon.png`, 180 pixels, the ground filling the square, which the
   iPhone rounds itself. Why not the whole logo: «Yalfan» and «FABRIC BAGS» cannot be read at an
   icon's size, and the phone writes the app's name under its icon anyway. Why the theme's cream and
   not the picture's paper: the icon, the start-up screen behind it (`background_color`) and the
   app's page are then one colour. Why committed, not made by the build: the proxy image's build has
   no Chrome to draw with. The picture is a render, not the designer's own file (O.12b), and the top
   of the handle touches its edge, so it is a little flat at the top; when the designer's file
   comes, the script draws from it instead.
4. **Both apps have the same icon**; their names under it, «یلفان» and «پنل یلفان», tell them apart.
   Why not a reversed one for the panel, as first built from the bag mark: the logo is a picture
   with the fabric's light and shade, which do not reverse; and only the developer's phone is
   likely to hold both. The mark beside each app's name inside the app (`BagMark`) is unchanged:
   changing it changes every screen's picture, a change of its own if wanted.
5. **The favicon is a PNG**, the logo's like the rest; each `favicon.svg`, still the teal of before
   1.7b (ADR 0029), is gone.
6. **`web/checks/manifests.test.ts`**: each manifest's name, language, direction, start, scope and
   display; its colours equal to the theme's and to its page's `theme-color`; the favicon and the
   iPhone's icon named by the page, 64 and 180 pixels; a 192 and a 512 pixel icon and a maskable
   one, each a PNG of the size it says; no file and no path under `/panel/` or `/app/`, which a
   door forwards to the API; and the ground of the icons that fill their square equal to the
   theme's `page`, read from the PNG's first pixel. Why a test: nothing in a browser says that an
   icon is missing or the wrong size; the phone installs a blank icon, or offers nothing.

### The app's site

7. **Caddy serves two sites from one snippet, `app_site`, given the app's folder and its door**:
   `PANEL_HOST` with `/srv/panel` and `/panel/*`, `APP_HOST` with `/srv/app` and `/app/*`. Why one
   snippet: the headers, the errors, the caching and the API's lack of compression stay the same
   at both, and cannot drift apart.
8. **Each site forwards only its own door.** At the app's host `/panel/auth/me` is no more than a
   client-side route of the app, which gets its `index.html`, and the same at the panel's for
   `/app/`. Why the API does not also refuse a door on the other host: only Caddy publishes a port,
   so nothing reaches the API but what a site forwards; and a door's tokens, cookies and policies
   open nothing at the other (ADR 0046 points 7, 9, 11 and 12). The door's pattern ends with a
   slash, so the app's own `/apple-touch-icon.png` is served as a file.
9. **The manifest and the icons are served as `index.html` is, never cached**: they have no hash in
   their names, and a phone reads them again when it checks the installed app for an update. The
   manifest goes out as `application/manifest+json`, the icons as `image/png`.
10. **The Content-Security-Policy is unchanged**: a manifest is fetched under `default-src`
    (`manifest-src`), `'self'` at both sites, and so are its icons.
11. **The proxy's image builds both apps**, the app into `/srv/app`, and its build validates the
    Caddyfile with both hosts.
12. **`APP_HOST` is required by the stack**: the API's `AllowedHosts` is `PANEL_HOST;APP_HOST`, the
    proxy gets both, `Sms__AppHost` no longer falls back to nothing, and compose refuses to start
    without it. The API's health check sends the first of `AllowedHosts`, the panel's host, since the
    whole list is no host at all. A server whose `.env` predates 10.2 lacks the line: 10.4f adds it
    before its deploy. **`scripts/deploy.ps1` checks first that the release's compose reads the
    server's `.env` as it is** (`docker compose --file compose.yml.new config --quiet`), before
    anything is loaded or replaced, and stops naming the missing setting. Why: compose refuses every
    command once `compose.yml` asks for what `.env` lacks, the nightly backup's included, and the
    deploy had already put the new compose and tag in place before its `up` refused, leaving the old
    release running unnamed (found by the review). The integration test of the API's hosts is now the list as compose passes
    it: both hosts answered, any other refused.
13. **The restore's throwaway stack** (`scripts/restore.ps1`) is given `app.localhost`, as the
    stack check's is, never the example's real host.

### The check

14. **`scripts/stack-check.ps1` checks both sites alike** (`Invoke-SiteChecks`): the security headers
    on the app, a built file, a client-side route, a missing file and the API's two answers at the
    site's door; a built file cached for a year and a route never; the other door not forwarded;
    the manifest served as one, never cached, and each icon it names and the iPhone's as a PNG;
    the manifest the app's own, equal to its file in `web/<app>/public`, because the two apps'
    pages, login forms and manifests look alike to every other check, so the other app's build at a
    host, or the hosts swapped, shows only there (found by the review); plain HTTP redirected. The login limit per IP and the checks from inside stay the panel's,
    since both doors are one API. Locally the hosts are `panel.localhost` and `app.localhost`; with
    `-Server`, `-PanelHost` and the new `-AppHost` (`app.yalfan.ir`).
15. **Each app is opened in Chrome through the proxy, and Chrome's own verdict on installing it is
    read** (`web/scripts/stack-browser.mjs`, moved there from the panel, since it serves both):
    the login form under the policy, as before, with a 4xx ignored only under the site's own door,
    since under the other door it means the wrong app is served (found by the review), then the
    manifest Chrome found and its errors, and
    what would stop installing it, through the DevTools protocol (`Page.getAppManifest`,
    `Page.getInstallabilityErrors`), as Chrome's Application panel shows them. It runs in a
    profile of its own, thrown away afterwards, because Playwright's usual context is incognito,
    where Chrome installs nothing (seen: `in-incognito`). Each app's picture is
    `artifacts/check/stack-login-<app>.png`, kept by CI when the stack fails.
16. **On the server, each site's certificate is checked on its own** (added in 10.4f): trusted by
    this machine's store, with at least 20 days left, for `PANEL_HOST` and `APP_HOST` alike; and the
    bare domain redirects into neither site. Why: Caddy gets and renews the two apart, and the
    app's alone fails if its DNS record goes; the site checks verify its certificate only while it
    is valid, so without this the app would lock its phones out, under HSTS, on the day it expired
    with no warning before.

## Tested

The stack check passes, 53 of 53, here: both sites with every check of point 14, both apps up in
Chrome under the policy and installable by Chrome's own verdict, and every earlier check, the
backups and the restore included. Chrome's verdict was seen red against the app's development
server with its manifest broken: `display: browser` gives `manifest-display-not-supported`, icons
that do not exist `no-acceptable-icon (minimum-icon-size-in-pixels=144)`; with only the 192 pixel
icon left, Chrome still installs, its minimum being 144 pixels, so the 512 pixel icon web.dev asks
for is kept by the unit test, not by Chrome. The unit test of point 6 for both apps. The API's
hosts as compose passes them. The Caddyfile validated with both hosts in the image's build.

## Review

`reviewer` on opus (approved by the developer, «بکن»: the task decides which host reaches which
door of the API) found no broken rule: each site forwards only its own door, every response at both
gets the headers from the one snippet, the refresh cookies stay each on its own host and door, the
health check's escape is right. Four points, all acted on:
1. Nothing told which app a site served: the panel's build at the app's host would have passed
   every check, and its calls to `/panel/` were hidden by the console filter. The manifest is now
   compared with the app's own, and only the site's own door's 4xx is ignored (points 14, 15).
2. A server `.env` without `APP_HOST` left the deploy half done and stopped the nightly backups:
   the deploy now checks the release's compose against `.env` first (point 12).
3. Stale words: two point numbers in comments, the API's summary of its hosts, and ADR 0008 points
   13 and 19, now noted as changed by this ADR.
4. The browser's throwaway profile was left behind when Chrome did not start, and its removal could
   fail the check on Windows: Chrome starts inside the `try`, and the removal retries and only
   notes a failure.

## Consequences

- **10.4f deployed it on 1405/09/19**: the DNS record `app` (an A record to the server, the CDN
  off, as `panel`'s), then `APP_HOST=app.yalfan.ir` appended to the server's `.env` without
  reading it, then the deploy; Caddy got the app's certificate on its first start
  (docs/server.md, steps 12, 14 and 16).
- **A contractor's first install is a person's step**, from the browser's menu (point 2). **On
  Android it needs Google's server** (seen in 10.4f on the developer's phone, as on his gym app on
  1405/08/03): Chrome has a Google server build the app (a WebAPK), which does not answer from
  Iran, and Chrome then quietly makes a shortcut with its own badge on the icon instead, missing
  from the phone's list of apps. Installed with a VPN on for the install alone, it is the app, and
  runs without one afterwards; «افزودن به صفحهٔ اصلی» always makes the shortcut. The VPN must still
  let `.ir` sites through: the developer's at first opened none, though the server answers from
  abroad (Let's Encrypt reached it for the app's certificate), and once that was sorted on the
  phone the app installed with no badge. Nothing in the
  manifest causes it: the icon and the name under it are ours either way. What a contractor with
  no VPN gets is 10.4g's question. *(Answered there, ADR 0053 point 9: the office installs it the
  first time with a VPN on; an Android package of our own is a task of its own if needed.)*
- **The designer's own file of the logo** (O.12b), when it comes, replaces `web/shared/brand/logo.png`;
  `npm run icons` draws again from it, after its crop (`mark` in the script) is measured again.
- **A third app** (the wholesale buyers' panel, Phase 13) is a third site from the same snippet.
