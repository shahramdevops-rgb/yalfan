# ADR 0062 — The store in the stack: on the Iranian server at yalfan.ir, an image of its own behind the proxy, its own policy with a nonce, two internal networks, on the server since 11.2d and kept from search engines until 11.7

- Status: accepted
- Date: 2026-12-16 (1405/09/25)
- Written in: roadmap task 11.2b (the store in the stack; 11.2d split from it); points 17 to 23 in
  11.2d (1405/10/04), which changes points 12 to 16
- Builds on: ADR 0008 (the proxy, its headers, the stack and its check; point 15 left the store's
  place open), ADR 0052 (the apps' sites from one snippet), ADR 0060 (the store's API, point 8 left
  who reaches `/store` and a request limit open), ADR 0061 (the store's shell; its Consequences
  asked for the image, the site and a policy with a nonce or hashes), docs/ARCHITECTURE.md 13 and
  13.1

## Context

The store (`web/store`, Next.js 16, ADR 0061) ran only on the developer's machine. Task 11.2b puts
it in the production stack behind Caddy, as the panel and the contractors' app are. *Done when:*
the stack check opens the store's page through the proxy.

Three questions were open for it: where the store is served from, for foreign visitors too
(ARCHITECTURE 13, ADR 0008 point 15); who reaches the API's `/store` door from outside, and with
what request limit (ADR 0060 point 8); and how the store's pages pass the proxy's
Content-Security-Policy, whose `script-src 'self'` refuses the inline scripts Next.js writes into
every page (ADR 0061).

The plan, 1405/09/25, split the task, as 10.4d was: this task, proven here and in CI, and 11.2d,
the server. It asked the developer two questions. To "when does the store go on the server" he
answered «فروشگاه تا ۱۱.۷ منتظر بمونه فعلا نیازی به ریلیس نیست»: not until it goes public (11.7),
and no release now (point 15). The other, where it is served from, was not answered apart; the
plan's recommendation (point 1) was approved with the plan («حالا شروع کن»).

## Decision

### Where

1. **The store is served from the same Iranian server, at `yalfan.ir`**, beside the panel and the
   app; `yalfan.com` only holds the brand for now. Why: the buyers who pay are in Iran (Arabic and
   English pages show no price and nobody pays from abroad, ADR 0060 point 15); during a cut of the
   international internet an Iranian server keeps the store open to Iranian buyers; a server abroad
   would be a second machine to pay for and keep, reading the catalog across the border, which a cut
   would break. **Foreign visitors' speed is measured in 11.7**, and if it is poor, a CDN goes in
   front of the store alone (ARCHITECTURE 13.1); the store keeps its own copy of the catalog (ADR
   0061 point 15) and serves its built files with a year's cache, so a CDN needs no change in the
   stack. A CDN can keep the built files, not the pages, which carry a nonce of their own (point 6).
   The `@` record already points to the server (ADR 0008 point 28).

### The image

2. **`yalfan/store`, an image of its own** (`deploy/store/Dockerfile`), the fourth with the one tag
   (ADR 0008 point 16). Built from the repository root in two stages: `npm ci --workspace store`,
   then `npm run build --workspace store`, which generates the API's types and type-checks as CI
   does; the store's unit tests are left out of the build's context (`Dockerfile.dockerignore`),
   since `next build` would type-check them against Vitest, which only the workspace's root
   installs. Why not in the proxy's image: the store is a Node.js server, not files Caddy serves.
3. **Next.js's standalone output** (`output: 'standalone'`, traced from `web/`, the workspace's
   root): the server and only the files its pages need, 42 MB on `node:24-slim`, instead of the
   workspace's packages. Why: the server's uploads are capped at 2 GB a day (ADR 0008 point 32), and
   fewer packages in the image are fewer to hold a flaw. The built files Next.js leaves out of it
   for a CDN are copied in after every build (`web/store/copy-static.mjs`, `postbuild`), so the
   same server sends them. **`npm run start` runs that same server** (`web/store/start.mjs`), since
   `next start` does not serve a standalone build: on port 5175, with the API at
   `http://localhost:5080` unless `YALFAN_API_URL` names another, as in development. So the build
   the developer runs, and 11.2c's screenshots, are the image's.
4. **Run as its own user, uid 10002**, no account on the server and not the proxy's (10001); its
   filesystem read only, `/tmp` in memory, no capability, `no-new-privileges`, as every service.
   Seen: the server writes nothing, its pages drawn with the filesystem read only. `HOSTNAME` is
   `0.0.0.0`, since Docker sets it to the container's name and Next.js would listen only there.
5. **A health check of its own, `/health`** (`src/app/health/route.ts`), answered with nothing read
   from the API, asked by Node.js, since the image has no curl or wget. Why not a page: a page
   needs the catalog, and the store's server is up while the API is not (ADR 0061 point 16). The
   proxy does not forward it, as it does not the API's.

### The Content-Security-Policy

6. **The store sends its own policy, with a nonce made for each page** (`src/proxy.ts`, Next.js's
   proxy, once its middleware; `src/security/policy.ts`): `script-src 'self' 'nonce-…'`, every other
   directive the panel's. Next.js reads the nonce from the request's header and writes it on each of
   its scripts. Why a nonce and not hashes: Next.js's inline scripts carry the page's own data and
   change from visit to visit, so their hashes cannot be known before; every page is drawn for each
   visit already (ADR 0061 point 2), so a nonce costs nothing. 128 random bits a page. No
   `'strict-dynamic'`: the scripts Next.js loads later are the store's own files, which `'self'`
   allows, so a nonce'd script cannot pass trust to a script from elsewhere. No `'unsafe-eval'`
   outside development, where React's development build needs it. `style-src` stays `'self'`:
   seen in Chrome, the store writes no inline style. **A test holds every other directive equal
   to the panel's**, read from the Caddyfile (`policy.test.ts`), so the two cannot drift apart.
7. **The proxy's policy is written once** (the Caddyfile's `policy` snippet): set on every answer
   at the apps' sites, and at the store's only on an answer that comes without one, `?` in Caddy (a
   built file, Next.js's own 404 of a missing one, Caddy's error), so a page that ever lacked its own
   would be blocked, not left without one. The other headers (HSTS, `nosniff`, `no-referrer`, at the store `same-origin` since 11.7b (ADR 0098), no
   `Server`) are one snippet for all three sites, `common_headers`. Each is set as the answer is
   written (`defer`), as before: the one block they were was deferred by its `-Server` (read from
   Caddy's adapted configuration of both). **Every page the store draws gets its nonce**, a
   browser's own prefetch (`Purpose: prefetch`) included, since it fetches the whole page; only
   Next.js's prefetch of a link's data (`Next-Router-Prefetch`) and the built files pass without
   (found by the review).

### The site

8. **`STORE_HOST` is Caddy's third site: everything to the store's server**, `store:3000`, nothing
   to the API. **The API's `/store` door is not forwarded at any host**: only the store's server
   reads it, from inside the stack; the browser never calls it (ADR 0061 point 13). At the store's
   host `/store/...` is one more of the store's addresses, a page that does not exist. **So no
   request limit on the door**: the public cannot reach it, and the store's server asks for the
   catalog about once a minute per language (ADR 0061 point 15). **None on the store's pages
   either, for now**: Caddy has no limit built in, a plugin means building Caddy ourselves, and
   before 11.7 nobody visits; decided in 11.7, with the CDN. **Still none from 11.2d on**, though bots will come
   once the name is public with its certificate (asked by its review): accepted until 11.7, because the memory it can take is
   bounded (point 21) and the worst left is a slow panel while the workshop has not started its work there. If the
   server check or the panel shows it before then, the limit does not wait for 11.7.
   *Built in 11.7 (ADR 0097 points 8 to 12):* in the store's own code, for each visitor's address; the CDN is left for 11.7c.
   *Changed by ADR 0078 (3.10):* Caddy calls the store's server `yalfan-store` and the API `yalfan-api`, names no
   other project on the server has.
9. **Compressed by Caddy** (`encode zstd gzip`), the store's server compressing nothing
   (`compress: false`). Why: zstd as well, and in one place. The API's answers stay uncompressed
   for BREACH (ADR 0008); the store's pages hold no token or secret, and the nonce, the one value a
   stranger cannot know, is new on every answer, so no length can be compared across answers.

### The networks

10. **Two internal networks of the store's own**: `store-front` (the proxy and the store's server)
    and `store-api` (the store's server and the API). The store's server is on these two alone.
    Why: it is the one process facing the public that runs a large tree of packages; with no
    route out and no network shared with the database, a flaw in one of those packages finds no
    way out of the stack and no data but what the store shows anyway. Why two and not one: on one,
    the proxy and the API would share a second network, and the API would no longer know the proxy
    by the proxy's network alone (`Proxy:KnownNetworks`); and on the proxy's network itself, the
    API would believe an `X-Forwarded-For` the store's server sent. Checked: the store's server has
    no default route and cannot find the database's name, and the proxy and the API still go out by
    the proxy's network, their only one that leads out (Let's Encrypt, the SMS provider).
11. **The API answers the name `api`** (`AllowedHosts`: `PANEL_HOST;APP_HOST;api`), which the
    store's server reaches it by (`http://api:8080`); the panel's stays first for the health check.
    Only the stack's own containers can send that name: Caddy picks a site by the visitor's host and
    forwards the visitor's host. The store's own host is not in the list: nothing there reaches the
    API. *(Since ADR 0068 it is: Caddy hands the API the bags' photos at the store's host, and them alone.)* **Under that name the store's server could ask any route, not only `/store`** (asked by the
    review), and that is accepted: every other route asks for a login it has no token for, and the
    login and its codes are what any visitor reaches through the panel's site, counted by the
    store's own address there, one address's limits (ADR 0008 point 11). Refusing other paths under
    `api` would add code to the API and take nothing from a flaw in the store that a visitor does not
    already have.

### Off the server until 11.7

*Points 12 to 15 held until 11.2d; points 17 to 20 say what took their place.*

12. **The store's service is behind the compose profile `store`**, on where `COMPOSE_PROFILES=store`
    is in `.env`: the checks set it, the server does not until 11.7. Why: the developer keeps the
    store off the server until it goes public, and one compose serves both; without the profile,
    every release before 11.7, for anything else, would need the store's image.
13. **`STORE_HOST` falls back to `store.localhost`** while `.env` names none: Caddy's site is then a
    name no visitor's DNS gives the server, with a certificate from Caddy's own authority, never a
    public one, and with no store's server there, it could only answer 502. `deploy/.env.example`
    has both lines empty, with what 11.7 puts in them.
14. **The store's image is built and checked but not shipped** (`build-images.ps1`: four built, the
    three the server runs in the file), so `deploy.ps1` is unchanged and a release sends nothing the
    server does not run. CI's `-Ship` check loads the three back from the file, and runs the store
    from its build.
15. **No release for this task** (the developer). The next release, whatever it carries, changes
    on the server only what points 11 and 13 add: the API answers `api`, and Caddy has a site
    `store.localhost` and the two networks. The server check reads what it read before.

### The check

16. **`stack-check.ps1` checks the store's site** (`Invoke-StoreChecks`): the headers, the policy
    with a nonce that every script of the page carries and the next page does not share, the three
    languages with their directions, `/` to `/fa` with a 307, a built file cached a year under the
    panel's policy, a missing one, a page that does not exist as the store's own with `noindex`,
    neither `/health` nor `/store/` reached from outside, compression, plain HTTP redirected; from
    inside, the store's server reads the door, has no way out and cannot find the database, and
    runs as its own user; the proxy and the API go out by the proxy's network; the store's server
    logs no error. **Chrome opens `/fa` at a phone's width** (`stack-browser.mjs`, its store mode):
    the language and direction, the stylesheet and the face, nothing refused, and the menu opens,
    which only the page's own scripts do, so a script refused for its nonce shows there. The
    memory the store's server holds is printed as a note, for the server's size. Not with
    `-Server`: the server runs no store. *(Since 11.2d with `-Server` too, point 22.)*

### On the server (11.2d)

The developer kept the store off the server until it went public (point 15), took 11.2d up on 1405/10/02 and set it
aside the same day, and approved it on 1405/10/04, with nothing else of Phase 11 ready to build before the public
store: some faults show only there (a phone on its own line, the server's memory, how long a photo takes to
make), and the workshop can put its photos, names and prices in and see them where buyers will.

17. **The store is always on: no compose profile, and `STORE_HOST` is required.** Why no profile: a release's own
    compose now says whether it runs a store. A rollback takes the older release's compose with it, whose profile
    is off while `.env` switches none on, so it asks for no image it never had; with
    the profile kept and switched on in `.env`, every release from before this one would have asked for a store's
    image that was never shipped, and not started. **And the store's container goes with such a rollback**: compose
    neither starts nor stops a service whose profile is off, so the newer one ran on in the rehearsal, behind the older proxy that sends
    no `noindex` (point 20). `deploy.ps1` stops and removes, before a release comes up, each container of the stack
    whose service that release does not run; no volume, and nothing `docker compose run` made. Why required: with a fallback, a forgotten line would start the
    store at a name nobody reaches, and say nothing.
18. **`deploy.ps1` asks each release what it runs**, instead of holding a list of three or four images: on the
    server, `docker compose config --images` over the release's compose with the `.env` there. So a deploy needs
    the store's image and a rollback past it does not; the running release lends the layers of whichever images it
    has, so the first release with four is lent what it shares with the three; and a setting `.env` lacks is
    named before anything is sent, where it was named after the upload. **Only its name comes back, never compose's own
    error**: for a line of `.env` it cannot read (a quote lost in an edit) compose prints that line, and the key on it
    (found by the review, and tried). The two scripts that run compose there over ssh hide such a line too.
19. **The store's image is shipped with the other three** (point 14 ends): 93 MB packed, beside their 296.
20. **Kept from search engines until 11.7, by the proxy**: `X-Robots-Tag: noindex` on every answer of the store's
    site, its photos and Caddy's own errors included. The developer chose this over a password
    (1405/10/04): a password is one more secret to keep, and would stand between the store and everyone it is shown to
    while it is filled. **The price, said to him: whoever types `yalfan.ir` sees the trial models**, and the name
    becomes public with its certificate. Not by `robots.txt`: a search engine that may not open a page never reads
    that it is not to be kept, and can list its bare address. In the proxy and not in the store's code, because it
    covers the photos, which never pass the store's server, and leaves as three lines, with no page touched. Written in and not
    a setting in `.env`: going public is a release anyway, and a setting could be forgotten either way.
21. **The store's server may hold 512 MB of memory and no swap** (`mem_limit`, `memswap_limit`), and the server check reads the machine's memory:
    `WARN` with less than 1 GB available. Why a limit on this one: it is the one service anybody on the internet makes work,
    on a server of 3.8 GiB where ARCHITECTURE 13.1 planned 8 with the store; past its limit it is
    stopped and started again alone, and the database keeps its memory. Why no swap: with the first setting alone Docker
    gives as much again in swap, so it would not be stopped at 512 MB but slow the disk the database writes to
    (found by the review). Why the plan is not raised first: the store
    was planned at 300 to 500 MB and held 65 in 11.2b, so the need is measured there before it is paid for. The
    developer decides the upgrade, with its price, if the check warns.
22. **`stack-check.ps1 -Server` checks the store's site as it is checked here** (point 16), with its own
    certificate and its server's errors of the last day; and here and there, that every answer keeps it from search
    engines. The check that the bare domain gets neither app is of a made-up name now, `no-such-site.yalfan.ir`, led to
    the server by hand, since the bare domain is the store; over HTTPS the proxy itself must refuse it, not a connection that fails. A release with no store in its compose, the
    one running before this and any gone back to, is said in a note and its store is not checked; one that has a store
    that does not run fails, and so does a `compose.yml` here that starts none. Here the store's server is also stopped
    once, to read Caddy's own error.
23. **What is entered on the server from this release on is kept**: the photos, names and prices the workshop puts
    in. No more wiping it, a backup before a release that changes the database, and the backups pulled to this
    machine after each day content was put in, until 3.3c does it unattended (the developer, 1405/10/04; it ends ADR
    0008 point 3). Why: until now everything there was a trial, entered again after a wipe; the store's content is
    the workshop's own work, and the photos the hardest to make again.

## Tested

`check.ps1` green, 11 checks: 1,194 .NET tests (the API's hosts now the list compose passes, `api:8080`
answered, the store's host refused), 402 web tests (four new: the store's policy equal to the
panel's but for the nonce, nothing unsafe, a nonce of 128 bits never the same), 204 and 51
screenshots, 74 stack checks (20 new, the store's). Seen while building: the image runs with its
filesystem read only and writes nothing; Next.js's 4xx and 5xx answers keep the store's policy; the
store's page in Chrome under the nonce, its menu opened, nothing refused, no inline style; the
store's server held about 65 MB after the checks; Caddy's adapted configuration sets the panel's
policy at the store only where the answer has none. Not checked: on the server (11.2d).

Found while building, not caused here (the same without `proxy.ts`): the server sends a page that
does not exist as Next.js's bare shell (`<html id="__next_error__">`), drawn by its scripts; the
404 and `noindex` are right. The root layout under the language's segment is the case Next.js's docs
name for `global-not-found`; handed to 11.2c, which holds the not-found pages. *(Looked at in ADR
0063 point 7: not the root layout's doing but how Next.js 16 recovers from any page that throws
before its first byte, the error page's 500 too; left as it is, with the reason.)*

**11.2d (1405/10/04):** the stack's 115 checks; `deploy.ps1` itself against a throwaway server (Docker in Docker, over
ssh): refused without `STORE_HOST` before anything was sent, deployed with it, back to the release the real server runs
and forward again; the limit of point 21 and the stop of point 17 on real containers; with the store's service off, 21
checks red. Not checked: on the real server, until its release.

## Review

`reviewer` on sonnet (the developer's choice, 1405/09/25) found no broken rule and raised three
points:
1. The store's server reaches every API route under `api`, not only `/store`: accepted, with the
   reason, in point 11.
2. The proxy's matcher passed a request marked `Purpose: prefetch` without its nonce; a browser's
   prefetch of a whole page would have carried the proxy's policy and, if kept, run none of its
   scripts. Fixed: only Next.js's own prefetch of a link's data passes without (point 7).
3. The apps' policy now set with `defer`: no change, since the one block it was in before was
   deferred by its `-Server`, as Caddy's adapted configuration of the old Caddyfile shows (point 7).

**11.2d**, `reviewer` on opus (the developer's word, 1405/10/04): no blocker. Its findings changed points 8, 17, 18, 21 and
22, where each is told with its reason; the list is in docs/roadmap-done.md under 11.2d.

## Consequences

- *Since 11.2d:* a browser that has opened `yalfan.ir` keeps HTTPS for a year for every name under it (HSTS,
  `includeSubDomains`), so a new name there needs its certificate from the first day. **Left for 11.7:** the three lines
  of point 20 taken out, `www`, the request limit and the CDN (point 8). *(`www` and the limit done in 11.7, ADR 0097; the
  lines of point 20 and the CDN are 11.7c's.)*
- **11.2d, the store on the server** *(done, points 17 to 23)*, before 11.7, at the developer's word: `STORE_HOST=yalfan.ir`
  and `COMPOSE_PROFILES=store` in the server's `.env` (or the profile and the fallback removed from
  compose, the store then always on); the store's image shipped and `deploy.ps1`'s lists (its
  lending, its survey, the releases kept) given the fourth image; the server check's store site,
  its certificate, and its check that the bare domain "gets neither app" changed, since the bare
  domain is then the store; docs/server.md. With it, the server's memory: it has 3.8 GiB, and
  ARCHITECTURE 13.1 planned 8 GB from Phase 11.
- 11.2c builds the store and runs it in the Playwright image the same way: `npm run build`, then
  the standalone server. *(Done in ADR 0063, with a stand-in API.)*
- 11.4 decides the images: Next.js's image optimizer and `sharp` (19 MB of the image) are in the
  standalone output, unused until then.
- A CDN in 11.7 can keep the built files, not the pages (point 6).
