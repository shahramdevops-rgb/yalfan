# ADR 0008 — Deployment: the API behind the reverse proxy, two database roles, and where the store is served from

- Status: accepted (the deployment); the store's place is decided in 11.2
- Date: 2026-12-08 (1405/09/17)
- Written in: roadmap task 3.1 (points 1 to 15), 3.1b (points 16 to 23, the images, the stack and
  the proxy), 3.1c (points 24 to 31, the server), 3.1d (points 32 to 39, only the missing layers
  shipped), 3.2 (points 40 to 44, the server's runbook), 3.9 (points 45 to 50, the monthly rebuild),
  3.9b (points 51 to 56, old releases and the disk), 3.9c (points 57 to 60, the login limit checked
  without shutting anyone out)
- Builds on: ADR 0011 (error responses, request logging), ADR 0012 (SMS login, the limits per
  number, the log provider refused outside Development), ADR 0013 (the append-only audit),
  ADR 0019 (the IBAN key), docs/ARCHITECTURE.md 13 and docs/server.md (the server as bought)

## Context

Task 3.1 asked for production images, a production compose, a reverse proxy with HTTPS and secrets
outside the repository, with the check: the stack runs from images on a clean machine, and from
outside the security headers are on every response, plain HTTP redirects to HTTPS, a burst of login
requests from one IP is refused, and the API's database user cannot drop a table. A checklist of
1405/09/02 added forwarded headers before a per-IP limit, two database users, `AllowedHosts` and
fresh keys. The roadmap also asked how the stack runs in Production before the SMS adapter (3.0),
since the log provider is refused there (ADR 0012).

When the plan was made, `yalfan.ir` had no name servers in public DNS yet (IRNIC had not activated
it), so nothing could be proven from outside on the real domain. The developer accepted the plan
on 1405/09/17 («تأیید است، شروع کن»), changed the login limits to five codes and ten tries
(«اونم بشه ۵ کد و ۱۰ ورود»), and replaced the plan's answer to the SMS question (point 2).

## Decision

### The task

1. **Split before building into three tasks.** 3.1 is the API's side, proven by integration
   tests; 3.1b the images and the stack, proven on a clean machine with Caddy's own certificate on
   `localhost` and in CI; 3.1c the server: Docker, fresh keys, the first deploy, the real
   certificate and the checks from outside. Why: each diff and each review stays small, and the
   inactive domain holds back only 3.1c.
2. **No SMS change in 3.1.** The plan proposed an `Off` provider so the server could run before
   3.0; the developer chose instead that 3.0 no longer waits for the service line: the adapter is
   built against a mock of the provider's API, and at the end he gives the API key and a real send
   is tested. Each message gets an on/off switch, as in his gym project, except the login code,
   always on: switched off, nobody, the owner included, could log in to switch it back. The login
   code is the only message for now. Order: 3.1, 3.0, 3.1b, 3.1c. Why 3.1 needs nothing: its tests
   use the test sender, and only 3.1c runs Production, by then with 3.0's adapter.
3. *(Ended by ADR 0062 point 23, 1405/10/04: from the release that brings the store on, what is entered is kept.)*
   **The server holds test data only** until the developer says real data is going on
   (1405/09/17): it may be wiped and redeployed freely, and no step of 3.1b to 3.3 waits for a
   backup. 3.3 must be finished before real data goes on.

### The database

4. **Two roles.** The table owner (the database container's own user, `yalfan`) runs migrations
   and nothing else (and, since 3.3, the nightly backup, which must read every table: ADR 0045
   point 7); the running API connects as `yalfan_app`, which may read, insert, update and
   delete rows and take sequence numbers, and holds nothing else: no TRUNCATE, no schema change,
   no rights on `__EFMigrationsHistory`, which it never reads. Why: the owner of `audit_entries` can
   drop its append-only trigger (ADR 0013), so while the API connected as the owner, a bug or a
   break-in could still erase the audit. A refused statement is `42501`, before any trigger.
5. **The rights are granted by a migration** (`GrantApplicationRole`), with default privileges
   for what later migrations make, and only where the role exists. The deployed database creates
   the role with its password on its first start, before any migration (3.1b), and so do the
   tests; Development keeps one user for everything and the migration does nothing there. Why a
   migration and not an SQL file beside the compose: it is versioned with the schema and runs by
   the same path everywhere (tests, the server, a database restored and migrated); why default
   privileges: a table added next year is open to the API without anyone remembering a grant, and
   a test proves it (a table made by the owner afterwards takes inserts, updates and deletes from
   the role).
6. **Migrations are a step of their own: `dotnet Yalfan.Api.dll migrate`**, run with the table
   owner's connection string; it applies pending migrations and exits without starting the API,
   so it needs no other key. In the compose (3.1b) it is a one-shot service the API waits for. Why
   not an EF migrations bundle: it is another build and another image to ship over a slow link,
   while this is the same image and the same code Development runs on every start.
7. **`Database:MigrateOnStartup` is refused outside Development and Testing**: on, it means the
   running API holds the owner's password.
8. **The API refuses to start outside Development as a role that could change the schema**: a
   superuser, the owner of its database, or the owner of a table in `public`, or a member of any of
   them. The database owner counts because it holds the `public` schema and could drop it with
   everything in it; a member counts because it holds the role's power by inheritance or with
   `SET ROLE` (found by the review of 3.1). Why a
   check: the rule that the running API never holds the owner's password then does not depend on
   someone remembering it, as the log provider's refusal does not (ADR 0012). Cost: one query at
   start; an API whose database is down at start does not start, as it already did not when owner
   accounts are configured.
9. **The tests run on a database set up like the deployed one**: each test class's database is
   migrated by its owner through the same code as `migrate`, and the API connects as
   `yalfan_app`, so every integration test also proves the role's rights are enough. A guard in
   the database (a trigger, a foreign key) is still proven with the owner's connection, because it
   must stop the owner too. The test container allows 500 connections and the owner's pool is
   emptied after migrating, because the role cannot use the slots PostgreSQL keeps for superusers. (300 until 1405/10/08, when a run
   reached 298 at once and a test was red for want of one.)

### Behind the proxy

10. **The API believes the proxy, and only the proxy.** `X-Forwarded-For` and `X-Forwarded-Proto`
    are read from one hop, and only from the networks in `Proxy:KnownNetworks` (CIDR; the default
    trust of the loopback address is dropped). Outside Development and Testing the list must not be
    empty, and an invalid entry stops the start everywhere. Why first in the pipeline and before the
    limit: until then every request seems to come from the proxy, so a limit per IP would block
    everyone at once and the logged IP would be useless. Caddy replaces any `X-Forwarded-For` a
    client sends, so a client cannot choose the IP it is counted under; a client that reaches the
    API from anywhere else cannot either, which a test proves. The compose network between Caddy and
    the API gets a fixed subnet for this (3.1b).
11. **A limit per client IP on login**: five code requests (`/panel/auth/otp`) and ten code tries
    (`/panel/auth/login`) in a sliding window of ten minutes in ten steps, counted apart. Why these
    numbers: the developer's (the plan proposed six and twelve); five staff share the office's one
    IP, and a machine trying many numbers gets at most thirty paid SMS an hour instead of no limit.
    It adds to the limits per number (ADR 0012), which stop one number being tried many times. An
    IPv6 client is counted by its /64, which one connection usually holds whole. `/refresh`,
    `/logout` and `/me` are not limited: every open tab renews itself on its own, and a refresh token
    cannot be guessed. A refusal is a 429 with the code `request.too_many` and `Retry-After` of the
    whole window, because a sliding window cannot tell when its next permit frees; the panel says
    «ده دقیقه صبر کنید». Why sliding and not fixed: a fixed window lets twice the limit through
    across its edge. The limiter measures intervals with its own monotonic timer, not `IClock`:
    there is no business time in it. Development allows 100 and 200, for the developer's own checks
    from one machine; the tests' API allows a million, because the test server gives a request no
    IP, and the limit's own tests set five and ten with an IP per request.
12. **A refusal and a wrong code are warnings with the IP** («Too many login requests to … from …»,
    «A login code that does not work was sent at the … door from …», its words since ADR 0046), not
    the number, which is personal data (ADR 0011); an unknown number gets the same answer as a wrong
    code, so it is logged the same.
13. **`AllowedHosts` must name the panel's domain outside Development and Testing**; `*` stops the
    start. A request with another `Host` gets a bare 400 from ASP.NET Core's host filtering, which
    runs before the error pipeline; nobody using the panel ever gets it. The compose sets the value,
    and its health check sends that `Host` (3.1b). **Changed by ADR 0052 (task 10.4d):** the
    panel's and the app's domains, `PANEL_HOST;APP_HOST`; the health check sends the first. **Changed by ADR
    0068 (task 11.4d):** the store's, `STORE_HOST`, joins them, since Caddy hands the API the bags'
    photos at the store's host too.

### Left to 3.1b and 3.1c

14. Inputs already decided (docs/ARCHITECTURE.md 13, docs/server.md): images built on the
    developer's machine and shipped with `docker save` / `docker load`, because Docker Hub and
    GitHub can drop from an Iranian data centre; only Caddy publishes ports, because Docker bypasses
    ufw; the database on a network the proxy cannot reach; the security headers and HTTPS in Caddy,
    one place for the panel's files and the API; keys made new for the server.
15. **Where the store is served from** stays open until Phase 11 (11.2): the panel and the API stay
    on the Iranian server, under `yalfan.ir`. **Decided by ADR 0062 (task 11.2b):** the same server,
    at `yalfan.ir`, its own image behind the proxy, off the server until it goes public (11.7);
    foreign visitors' speed measured then, a CDN in front of the store alone if needed. **Changed by
    ADR 0062 (task 11.2d):** on the server before that, kept from search engines (points 17 to 23 there).

### The images and the stack (3.1b)

The developer accepted the plan on 1405/09/17 («انجام بده»), with its two changes to the roadmap's
text: the host name `panel.localhost` (point 22) and the copy to the server moved to 3.1c
(point 18).

16. **Three images with one tag, the commit:** `yalfan/api` (the API's Dockerfile, run as the
    migrate step and as the API), `yalfan/db` (PostgreSQL 18 that creates `yalfan_app`, point 17)
    and `yalfan/proxy` (Caddy with the built panel), built by `scripts/build-images.ps1` for
    `linux/amd64`, which refuses a tree with uncommitted changes unless another tag is named. Why
    the commit: the tag in the server's `.env` says exactly what runs, each image also carries it
    as its `org.opencontainers.image.revision` label, and rolling back is naming the previous tag.
    Why `yalfan/` and not `yalfan-`: compose names the development stack's own image `yalfan-api`.
    Why the panel inside the proxy's image: only Caddy serves it and the Content-Security-Policy is
    written for it, so they change together, and there is one image fewer to build and ship. The
    Caddyfile is validated while the image is built, so a mistake fails there, not on the server.
    **Changed by ADR 0062 (tasks 11.2b and 11.2d):** four since the store's, `yalfan/store`, is built
    (11.2b) and shipped (11.2d) with them; so in points 18, 24, 32, 47 and 52.
17. **The database image's first start creates `yalfan_app`** (`deploy/db/create-app-role.sh`),
    from `YALFAN_APP_PASSWORD`, which psql reads from the environment itself (`\getenv`) and
    quotes, so the password is in neither the script nor a command line, which any process list
    would show. The statement psql sends does carry it, and PostgreSQL logs a failing statement,
    so that session turns `log_min_error_statement` off: a failure logs no password (found by the
    review). Why in the image and not a script mounted beside the compose:
    the server then holds only the images, `compose.yml` and `.env`. It runs only on an empty data
    directory, before the migrate step (point 5); a later change of the password is an `ALTER ROLE`
    as well.
18. **The shipped file:** `build-images.ps1 -Save` pulls the base images fresh, for their security
    fixes, and writes the three images with `docker save`, gzipped, to
    `artifacts/images/yalfan-<tag>.tar.gz`. The base images' layers are inside, so the server
    pulls nothing (point 14). Every service in the compose has `pull_policy: never`, because
    `yalfan/api` means Docker Hub's `yalfan` namespace, which is not the workshop's: an image
    missing on the server (a mistyped tag, a pruned rollback, a load cut short) would otherwise be
    fetched from whoever owns that name and handed the keys and the database; now the deploy stops
    (found by the review). No provenance attestation is built: only a registry reads it, and it
    makes the file bigger. **The copy to the server, `docker load` and `up` there move to 3.1c**:
    they cannot run before the server has Docker, and a script never run here would be committed
    unproven. CI proves the file itself (point 22).
19. **The stack (`deploy/compose.yml`):**
    - the one-shot `migrate` service runs as the table owner, and the API starts only after it
      succeeded, with `yalfan_app`'s password alone. The database counts as healthy only when it
      answers over TCP: on its first start the image runs a temporary server on the socket alone
      while it creates `yalfan_app`, a check through the socket passed then, and the migrate step,
      which does not retry, was refused (found by the review; the development compose had the
      same check and was fixed with it);
    - two networks. `data` is internal: it has no way out, and Caddy is not on it, so the proxy
      cannot even resolve the database's name. `proxy` joins Caddy and the API; its subnet,
      `10.201.88.0/24`, is written once (a YAML anchor) and read by both the network and
      `Proxy:KnownNetworks`, so the two cannot drift apart and leave the API seeing every visitor
      as the proxy. It lies outside the ranges Docker hands out by itself (172.17-31.x,
      192.168.x), so no other network takes it first. Only the API is on both, and only `proxy`
      leads out, for the SMS provider;
    - only Caddy publishes ports: 80, 443 and 443/udp for HTTP/3;
    - one variable, `PANEL_HOST`, names Caddy's site, `AllowedHosts`, `Sms:PanelHost` and the
      `Host` the API's health check sends. **Changed by ADR 0052 (task 10.4d):** a second,
      `APP_HOST`, names the app's site and joins `AllowedHosts` (`PANEL_HOST;APP_HOST`); the
      health check sends the first of them;
    - each service keeps at most five log files of 10 MB, because Docker keeps a container's log
      without limit and the server's disk is 58 GB;
    - `restart: unless-stopped`, because the server's security updates sometimes need a reboot.
      After one, Docker restarts the containers without compose's order; an API that comes up
      before its database fails its start and is restarted until it succeeds;
    - `no-new-privileges` on every service. The API, the migrate step and Caddy also run with no
      capabilities and a read-only filesystem with `/tmp` in memory, so a break-in finds less to
      use. The database keeps its capabilities, because the image's entrypoint changes its data
      folder's owner and then drops to `postgres`;
    - no process that faces a request runs as root: the API as its image's user (1654), Caddy as
      its own (10001, made in `deploy/proxy/Dockerfile`; the base image runs it as root). Caddy is
      the only process facing the internet and holds the TLS keys, and without a user namespace a
      break-out of the container lands as the same user on the host; the uid is one no account on
      the server has. It binds 80 and 443 with no capability, because Docker lets any user bind
      ports below 1024 inside a container (`net.ipv4.ip_unprivileged_port_start`, written in the
      compose so it does not rest on the engine's default). Raised by the review and decided
      before the first deploy, while the server has no volume whose files root owns;
    - Npgsql's GSS encryption is off (`GSS Encryption Mode=Disable`): by default it tries Kerberos
      first, which the runtime image cannot load (an error at every start), and the database takes
      passwords only.
20. **Caddy (`deploy/proxy/Caddyfile`):**
    - `/panel/*` goes to the API, everything else to the panel's files, a client-side route getting
      `index.html` (ADR 0014). `/health` is not forwarded: only the stack's own health check needs
      it; the uptime monitor decides when it comes;
    - on every HTTPS response, the API's and Caddy's own errors included (`handle_errors`, found by
      the stack check: a missing file's 404 had none): `Strict-Transport-Security:
      max-age=31536000; includeSubDomains`, `X-Content-Type-Options: nosniff`, `Referrer-Policy:
      no-referrer` (the panel links nowhere outside), the `Server` header removed, and
      `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; img-src
      'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'none';
      form-action 'self'; frame-ancestors 'none'`. Why so strict: the built panel has no inline
      script or style and no outside script, font or address (checked 1405/09/17), and React sets
      `style` props through the DOM, which the policy allows. `data:` only for images, because Vite
      inlines a file under 4 KB and an image runs no code. A library that injects `<style>` or an
      inline script would be blocked. The stack check's browser step shows it only on the login
      page, since nobody can log in to the check's stack; on a page behind the login it shows
      only on the server. The screens' run visits every page but does not send the policy, which
      would then be written in two places that can drift apart; making it send it is left open.
      Until then, whoever adds a library that draws its own UI (a date picker, a chart, a toast)
      checks it under the policy (corrected by the review);
    - compression only for the panel's files: a compressed answer that carries a token next to text
      a caller chose can give the token away by its length (BREACH), and the API's answers are
      small;
    - built files (`/assets/`, with their content's hash in the name) are cached for a year;
      `index.html` and the rest are `no-cache`, so a deploy reaches every browser on its next
      visit; a missing built file is a 404, not `index.html`, which an old tab would try to run as
      a script;
    - the admin endpoint is off, because the configuration is part of the image, and the local
      root is not installed into the container's trust store.
21. **The API's DataProtection keys stay in memory.** ASP.NET Core sets DataProtection up by
    itself and warns at start that its keys are kept in memory, since the filesystem is read-only.
    Nothing in the API uses it (no cookie authentication, no antiforgery; the refresh cookie holds
    a random token), so a restart loses nothing. A feature that starts using it must give it a key
    store first.
22. **The checks (`scripts/stack-check.ps1`)** run the stack as the project `yalfan-check` with
    secrets made fresh and deleted afterwards, the proxy on `127.0.0.1:8480` and `8443` only, an
    owner account (so the API's start writes as `yalfan_app`), and a placeholder SMS key: nobody can
    log in, and no check needs to. The host is `panel.localhost`, not `localhost`, because a browser
    keeps HSTS per host for every port, and after `https://localhost` it would force the
    developer's Vite (5173) and API (5080) onto https; Chrome and curl send `*.localhost` to the
    machine all the same, and Caddy makes its own certificate for it. Checked:
    - from outside, with curl trusting Caddy's own root, so TLS is verified: the headers on the
      panel, a built file, a client-side route, a missing file, the API's 401 and its validation
      400, the API's `Cache-Control: no-store` left alone (ADR 0025); plain HTTP redirected to HTTPS
      with the path and query; ten code tries pass the limit and the eleventh is a 429
      `request.too_many` with `Retry-After`, and so is one sent with a forged `X-Forwarded-For`.
      Code tries and a malformed number are used, so nothing reaches the SMS provider;
    - from inside: a login sent to the API from the proxy's network with another client in
      `X-Forwarded-For` gets through to the wrong-code answer, which proves the API believes
      Caddy (the two limit checks above pass just as well when it believes no one and counts
      every visitor as the proxy; found by the review); `yalfan_app` cannot
      `DROP TABLE audit_entries`; the proxy cannot resolve `db`; only the proxy publishes a port;
      every service has `pull_policy: never`; Caddy and the API do not run as root; the migrate
      step exited 0 (the first run of the `migrate`
      command, left open by 3.1); neither it nor the API logged an error, except EF Core's own
      failed read of `__EFMigrationsHistory` on a new database, which it logs before making the
      table;
    - in Chrome, with the panel's Playwright: the login page comes up with its stylesheet and
      Vazirmatn, and the browser refuses nothing.
    `check.ps1` runs it last (`-Only stack`), and CI's `stack` job runs it with `-Ship`: on a clean
    machine, from the shipped file, after removing the images it was made from.
23. **Left to 3.1c** (done there, points 24 to 31):
    - the copy to the server, `docker load` and `up` there (point 18);
    - the client's real IP over IPv6. Port publishing keeps a client's IPv4 address, but if the
      server has IPv6, Docker's own proxy carries those connections, and the API would see all of
      them as the network's gateway and limit them together. Check the logged IP of a request over
      each, and give the `proxy` network IPv6 if needed;
    - the SMS key, as left open in the roadmap;
    - the first real certificate proves Let's Encrypt reaches the server from abroad. With HSTS a
      browser refuses an expired certificate with no way past the warning; Caddy renews 30 days
      ahead and keeps retrying, so only a cut of the international internet longer than that could
      stop the panel.

### The server (3.1c)

The developer accepted the plan on 1405/09/18 with one change, the log provider until Kavenegar's
key (point 27), set up the DNS in ParsPack's panel step by step, installed Docker himself (sudo asks
for his password), and opened access through an ssh agent on his machine.

24. **The ship script's remote half, `scripts/deploy.ps1`.** The tag is the commit (a tree with
    uncommitted changes is refused unless `-Tag` names another); if the server already holds the
    three images with that tag, nothing is uploaded; otherwise the file made by `build-images.ps1
    -Save` is copied, its SHA-256 compared there, loaded and deleted. `compose.yml` is copied every
    time, as it is in the commit the tag names, so a rollback gets the compose its images were
    made with (found by the review); `.env` never, and a rollback runs the old images with today's
    `.env`, so a setting they refuse stops them (before 3.1c, `SMS_PROVIDER=Log`). The tag is written into the server's `.env`, so a `docker compose up` by
    hand later runs the same images instead of quietly going back to the last ones; then `up -d
    --wait`, the services' state, and a note when the server waits for a reboot. Rolling back is the
    same command with the previous tag. The server is named only as a host in the developer's
    `~/.ssh/config` (`yalfan`), never by its address, because the repository is on GitHub.
    **The copy resumes where it broke off** (sftp `reput`, up to 30 breaks), because the first
    copy, from the developer's home connection at about 2 Mbit/s up, was reset after 141 of 295 MB
    and nine minutes; one that starts again from nothing could fail the same way every time. The
    name it travels under carries the start of its hash, so a copy is only ever resumed onto the
    same file. sftp in batch mode cannot ask for a passphrase, so the key must be in an agent.
    "Skipping an image the server already holds" is taken for the three images of one tag, not
    layer by layer: the revision label makes all three new at every commit, and the one file is
    what CI proves. A whole file takes about 20 minutes to upload from the office's kind of
    connection; since 3.1d only the layers the server lacks travel (points 32 to 39).
25. **The application's directory and its `.env`.** `/opt/yalfan`, owned by `yalfan`, mode 750,
    holds `compose.yml` and `.env`, mode 600. The `.env` was written on the server by a script sent
    over ssh, every password and key made there by `openssl rand`, never printed, never on the
    developer's machine or in this conversation: the fresh keys item carried over from 3.1. The
    owner accounts' lines were copied from the developer's own `.env` without being shown, because
    they hold real numbers, which live only in the two `.env` files and user-secrets. A copy of
    `IBAN_ENCRYPTION_KEY` off the server is owed before real data goes on (losing it loses every
    stored IBAN); until then the server holds test data only (point 3).
26. **Docker from Ubuntu's packages** (`docker.io` 29.1.3, `docker-compose-v2` 2.40.3), not Docker's
    repository as docs/server.md had planned: `download.docker.com` answered the server with `403`
    on 1405/09/18, since Docker refuses Iranian addresses. Ubuntu's packages come through the
    provider's mirror and get their security fixes with the daily unattended upgrades. The
    developer ran the root steps (the install, `yalfan` into the `docker` group, the directory);
    nothing after needs sudo, and no passwordless sudo was set up even for a while, because a
    forgotten one gives root to whoever reaches the account.
27. **Until Kavenegar's key, the login code goes to the API's log, until a date** (ADR 0044 point
    16): `SMS_PROVIDER=Log` and `SMS_LOG_UNTIL` in the server's `.env`. The compose reads
    `SMS_PROVIDER` with `Kavenegar` as its default, so every `.env` without the line runs as before
    (the checks' too, until 3.2 made theirs from the example, which writes `SMS_PROVIDER=Kavenegar`
    out; point 41), and no longer requires `KAVENEGAR_API_KEY` itself: the API refuses
    Kavenegar without its key and Log without its date, so the guard stays in one place.
28. **DNS in ParsPack's CDN service, on its free plan, with the CDN switched off on every record**
    (docs/server.md, DNS). ParsPack keeps DNS records only there; the plans differ in what the CDN
    does, none of which the panel uses. Off, because behind the CDN ParsPack would end TLS and see
    login codes and tokens in clear, and every visitor would reach the API from the CDN's address,
    so one stranger's ten wrong tries would refuse the whole office (point 11); the panel is small
    and browsers cache its files. Records: `panel` A and, because ParsPack refuses a zone without
    one, `@` A, both to the server, TTL 5 minutes while it is new; no `www`, no wildcard. The
    domain's name servers were moved to the pair ParsPack gave this zone; it answered from abroad
    about 15 minutes later. Whether the store goes behind a CDN is decided in Phase 11.
29. **IPv6: the server has no public IPv6 address** (checked 1405/09/18), so the panel has no AAAA
    record and no visitor arrives over IPv6; point 23's IPv6 item has nothing to check. If the
    provider adds one, the AAAA waits until the API is seen logging an IPv6 visitor's own address
    (the `proxy` network may need IPv6 for that), because Let's Encrypt prefers IPv6 when an AAAA
    exists and an unproven path would also stop renewals.
30. **The checks on the server: `stack-check.ps1 -Server yalfan`**, the same checks as 3.1b rather
    than a second copy that could drift from them: from outside against `https://panel.yalfan.ir`
    with its real certificate checked by the machine's own trust store, over IPv4; from inside
    through ssh. Nothing is built, started or stopped. Four more are the server's own: the
    certificate is publicly trusted with at least 20 days left (Caddy renews at 30, so fewer means
    renewal is failing); the API logs this machine's own address, compared with the address the
    server sees its ssh connection come from, so no outside service is asked; the server listens
    on nothing but 22, 80 and 443 beyond its loopback addresses; and the bare domain gets no
    panel. **Changed by ADR 0052 (tasks 10.4d and 10.4f):** both sites are checked from outside,
    each one's certificate on its own (point 16 there), and the bare domain gets neither app. **Changed
    by ADR 0062 (task 11.2d):** the bare domain is the store, checked as a third site, and a made-up
    name is the one that gets nothing (point 22 there). The open ports are judged by the server's own sockets (`ss`), because the first run
    found that from the developer's home every TCP connection seems to open, even to 192.0.2.1,
    which no machine has: a box on the way answers the handshake itself, so all six closed ports
    looked open. The probe from outside still runs, but only where a connection to 192.0.2.1
    does not open. The services' logs never come to the developer's machine whole, because while the log
    provider is on they hold login codes: the error lines and the lines with an address are
    picked out on the server with `grep` (found by the review), and on a failure the script says
    where to read the rest. **The check that `yalfan_app` cannot drop `audit_entries` runs inside a
    transaction that is rolled back** (found by the review, its one blocker): on the server it
    meets the real database, and were the guard ever broken, the check must not be what deletes
    the audit. The burst of logins left the checking
    machine refused for ten minutes, harmless while nobody else logged in there; since 3.9c it does
    not (points 57 to 60).
31. **The certificate came from Let's Encrypt on the first start**, through the `tls-alpn-01`
    challenge on 443, validated from several places abroad within seconds (1405/09/18): the server
    is reachable from outside Iran, which point 23 left to prove. Caddy renews it 30 days ahead by
    itself. The bare domain gets Caddy's own redirect to HTTPS, which names Caddy in a `Server`
    header, and then a refused handshake; left so, because a catch-all site to hide the name would
    sit beside the automatic redirects for no gain.

### Only the missing layers (3.1d)

The developer accepted the plan on 1405/09/18 («اره انجام بده») and added a reason of his own:
ParsPack caps the server's traffic at 2 GB a day, which its support says counts only the uploads
to it, not what leaves it; the plan bought by mistake is a cloud server, which differs from a VPS only in that cap
(docs/server.md). A whole file was 295 MB, about a seventh of a day's allowance.

32. **Only the blobs the server lacks travel, and the server rebuilds the whole file.** `docker
    save` writes an OCI layout: `index.json`, `manifest.json`, `oci-layout` and
    `blobs/sha256/<digest>`, each blob named by its own SHA-256. The survey lists the blobs of the
    release the server runs (the tag in its `.env`, the only line read from it), from `docker save`
    of its three images through `tar -t`: about 10 s, nothing written. From the shipped file,
    `deploy.ps1` writes a partial file with every entry but those blobs, plus `yalfan-blobs.txt`,
    the list of every blob of the whole file. On the server the blobs not sent are taken from
    `docker save` of the running release, the rebuilt folder must hold exactly the listed blobs,
    every blob is checked against its name, and the whole archive goes to `docker load`. Why the
    running release alone: the next one is built on top of it, and one release bounds the server's
    work; a blob that only an older release holds travels again, a few MB.
33. **Why the whole file is rebuilt rather than the partial one loaded.** Both ends run Docker's
    containerd image store (checked 1405/09/18: 29.7.2 here, 29.1.3 there), whose `docker load`
    would probably accept an index whose missing blobs its content store already holds; but that
    is containerd's inner behaviour, written nowhere. Rebuilt, the server loads the very file CI's
    stack check proves (point 22), for about half a minute of the server's own disk.
34. **What it saves, measured before building:** between two builds a day apart (`try1` and
    `bdc0527802e8`), 10 of 35 blobs differed, 4.6 MB of 295; the API's own layer is 4.3 MB. The
    base images' layers keep their digests from build to build, because the containerd store keeps
    a pulled layer as the registry's compressed blob, and the server's own `docker save` of the
    running release gave exactly the 35 blob names of the file shipped from here. A base image
    changed upstream (its security fixes, pulled fresh by `-Save`) sends its new layers, as it
    should.
35. **The partial file is written by .NET, not by `tar`.** Windows' `tar.exe` (bsdtar 3.8.9) can
    copy an archive leaving entries out, but it warns on every entry (docker writes no group name)
    and writes each header anew. `New-PartialFile` reads the gzipped file, copies each kept entry's
    header block and content byte for byte, adds the list under a fixed header (mode 0444, owner
    0, time 0) and gzips with .NET as `build-images.ps1` does, in about 2 s. The same input then
    gives the same bytes in the same PowerShell edition (5.1 and 7 carry different zlib builds,
    which costs a fresh upload under a new name, never a wrong file), so a deploy run again after
    a broken copy resumes it (point 24). `docker save` writes plain ustar entries, files and
    folders with names under 100 characters; any other entry is refused, pointing to `-Full`. The
    file is read to its end, only zeros after the archive's end, so .NET checks the gzip trailer's
    CRC: `index.json` and `manifest.json`, which the server cannot check by their names, are known
    to be the shipped file's own (found by the review; the whole file was checked by the server's
    `tar -xz` all along).
36. **Nothing to lend is the same path.** With no release running, or one whose images are gone,
    the whole file travels; if either end's image store ever changes, the names stop matching and
    every blob travels inside the partial file. `-Full` sends the whole file without asking the
    server for its blobs: the way out if lending ever fails there. A whole file goes through the
    same rebuild and checks, without the list. If the server cannot list the running release's
    blobs, the deploy stops and names `-Full`, rather than sending the whole file unasked: it is a
    seventh of a day's allowance.
37. **What the server checks before loading:** the file's SHA-256, as before (point 24); every
    line of the list is 64 hex characters; the lending tag is a plain name; the rebuilt folder
    holds exactly the listed blobs; every blob's SHA-256 is its name. Each failure stops with a
    message before `docker load`, and the running release is not touched: the compose is written as
    `compose.yml.new` (since ADR 0086 by the start script itself, with the server's turn held) and replaces `compose.yml` only once the images are loaded and found, just
    before the tag in `.env` changes, so the two always name the same release (found by the
    review: a failed check used to leave the new compose beside the old tag, for the next `docker
    compose up` by hand). The stage (`/opt/yalfan/load`, mode 700) is removed on every exit, and a
    copy left by a deploy that was given up on is removed after the next successful one, since
    nothing else would remove it; only names a deploy gives its copies
    (`yalfan-<tag>-<12 hex>.tar.gz`), so a file put there by hand stays, and since ADR 0086 only once
    a day old.
38. **A rollback no longer builds today's tree under an old name** (found while planning 3.1d).
    When neither the server nor this machine held a tag's images, `deploy.ps1` built the file from
    the working tree with that tag, so a rollback to a release the server had lost would have run
    today's code under the old commit's name. Now it builds only HEAD's commit with nothing
    changed, or a tag that is no commit (`try1`, from the working tree), and otherwise stops and
    says how to build the old commit. A tag shaped like a hash that git does not know (a mistyped
    rollback) is not built either (found by the review), so a trial build needs a name that is no
    hash. The shape checks on what reaches the remote shell are case-sensitive and anchored at the
    very end (`\z`), which a trailing newline cannot pass.
39. **Proven by deploys, not by CI**, which cannot reach the server; CI's stack check still proves
    the whole file the server rebuilds. On 1405/09/18 a build with one comment added to the API
    (`try-3.1d`, from the working tree) was deployed over `bdc0527802e8`: the server lent 28 of 35
    blobs, 4 MB travelled where the whole file is 281 MiB (the 295 MB written above, in millions
    of bytes), the copy took under a minute, and `stack-check.ps1 -Server yalfan` passed 25 of 25.
    Locally first: the partial file rebuilt with GNU tar into exactly the files of the whole one,
    `docker load` took it, and two runs gave the same bytes. Not run on the server: `-Full`,
    whose upload is the whole file; its server half is the same rebuild without the blobs lent.

### The server's runbook (3.2)

The developer accepted the plan on 1405/09/18 («بقیه رو هم اوکی میتونی انجام بدی»), without the
snapshot (point 44).

40. **docs/server.md is a runbook of numbered steps, each ending with a check**, from buying the
    server to the checks of the running stack, then how to run it, then why it is so. A second
    person must know at each step whether it worked, not only what to type. The steps were checked
    against the running server, read by the developer with sudo and by the check without it;
    the server was not reinstalled to follow them from nothing, because the setup had just been
    done and doing it again costs the developer about two hours. So the first full run of the
    steps from nothing is the next server's, and anything found then is fixed in the document.
41. **The server's `.env` is made by `deploy/new-env.sh`**, run on the server by
    `scripts/new-env.ps1`. 3.1c's script was not kept, so the one step that makes the server's
    keys could not be repeated from the document. It copies `deploy/.env.example` line by line,
    makes the four secrets from `/dev/urandom` (bash and coreutils only, the same lengths as
    before), takes `KEY=value` lines on its standard input for the rest (the owner accounts, the
    host, the SMS settings), refuses a key the example lacks and a secret given from outside, and
    never replaces an existing `.env` (a second one would hold passwords the database does not
    know and an IBAN key that cannot read the stored IBANs). Everything travels on ssh's standard
    input, as UTF-8: the script and the example, taken by their byte counts into a temporary
    directory, then the given lines; so the owner accounts are not in the server's process list,
    and the command stays short and without quotes, because Git's `ssh.exe` (the one that reaches
    the agent, from Git Bash) garbled a command of about 9,000 characters, where 5,000 passed, and
    takes quotes out of it (found 1405/09/18, on the first try with both files inside the
    command). Tried on the server into a temporary directory: the lengths, mode 600, the owner
    lines byte for byte equal to the developer's, the refusal to touch `/opt/yalfan/.env` (its hash
    unchanged), a missing directory named. Windows PowerShell writes a byte order mark into a
    child's input when the console is in UTF-8, which would shift every count; the console's input
    encoding is UTF-8 without a mark while ssh starts (found by the review, seen with `od`, and
    tried on the server under a UTF-8 console). **The local stack check makes its own `.env` with the
    same script** on every push, in the database image's base, and checks the lengths, the lines
    given, mode 600 and the refusal to replace: a script run once a year rots, and this way a
    setting the compose starts to need fails CI the same day instead of the next server's setup.
42. **`stack-check.ps1 -Server` reads the machine too**, as yalfan, without sudo: ssh offers only
    `publickey` (read from the check's own `ssh -v` handshake, the methods the server names after
    the client's first, empty try, so no failed login is made for fail2ban to count); fail2ban,
    ufw, `apt-daily.timer` and `apt-daily-upgrade.timer` active and enabled (the timers start the
    daily install; `unattended-upgrades.service` is only the shutdown helper, so checking it, as
    first written, proved nothing: found by the review), ufw's own switch on, the sshd jail
    configured (`fail2ban-client -d` reads the configuration; that the jail runs needs root, so
    step 16 since 3.3 checks it by hand), the daily upgrade set; the swap file and swappiness 10; `/opt/yalfan` 750 and `.env` 600, both
    yalfan's; no account but root and yalfan with a login shell, and yalfan alone in `docker` and
    `sudo`, each of them root by another name; a note when a reboot is waiting. A change made by
    hand or by an update then shows at the next check. What only root can read (ufw's rules,
    root's key and password, `sshd -T`) stays a check by hand in the runbook's last step. All six
    passed on the server on 1405/09/18. **The control for faked connections is now a closed port
    on the server itself** (47811), not 192.0.2.1 (point 30): that day the developer's home
    network opened connections to the server's six closed ports but not to the unrouted address,
    so the probe from outside failed although the server's sockets showed only 22, 80 and 443.
    **The scripts that reach the server run from Git Bash** (`powershell -NoProfile -File`), where
    `ssh` is Git's and reaches the agent; Windows' own `ssh`, in a PowerShell window, cannot.
43. **Root has neither a key nor a password** (found while planning: `passwd -S root` showed `P`,
    the password ParsPack set on 2026-12-07, and the setup key was still in
    `/root/.ssh/authorized_keys`). Root over ssh was already refused, but the panel's console
    takes root's password past every ssh setting, and the key would have given root without the
    sudo password had root login ever been turned back on. Root is now reached only through
    `yalfan` and its password, also from the console. The ParsPack account, which can open the
    console or reinstall the server, is reached through the developer's Google account, so that
    account has 2-Step Verification on (the developer, 1405/09/18). Both removals were done by the
    developer the same day: `passwd -S root` shows `L` and `/root/.ssh` is empty.
44. **No provider snapshot for now** (the developer, 1405/09/18: «اسنپ شات نمیگیرم خیلی هزینه اش
    زیاده»). The server holds test data only (point 3), the way back from a broken server is the
    runbook, and with real data the backups of 3.3. Asked again after go-live, if a real need
    appears. **Changed by ADR 0062 (task 11.2d):** what the workshop enters is kept from the release that
    brings the store on, so from then the backups are that way back (point 23 there).

### The monthly rebuild (3.9)

ADR 0058 point 7 left open how a base image's security fix reaches the server once deploys stop
coming every few days. The routine was proposed by the assistant and approved by the developer on
1405/09/23 («انجام بده»; roadmap, 3.5), and the plan with it («شروع کن دیگه»).

45. **A commit built again on fresh base images is tagged `<commit>-<yyyymmdd>`**, the commit's
    twelve characters and the build's date in UTC (the date the deploy starts; a build begun just
    before midnight carries the day before, while the label of point 47 keeps the exact time), by
    `deploy.ps1 -Rebuild`, from the commit
    checked out with nothing changed. Why not the commit's own tag: the deploy sends nothing when
    the server already holds a tag (point 24), so a fresh image would never reach it. Why the date:
    the tag still says exactly which code runs, and which build of it; rolling back still names the
    previous tag. A second rebuild on the same day finds the first and sends nothing.
46. **A dated tag is read as its commit**, found while planning: `deploy.ps1` took any tag git did
    not know for a trial build such as `try1` and, with no file for it, built the working tree under
    its name, so a rollback to a dated release the server had lost would have run today's code under
    an old commit's name (what point 38 closed for plain tags). Now the commit is its first part:
    its compose goes with it, a hash git does not know is refused, a commit other than the one
    checked out is not built, and a dated tag whose images neither end holds is built only on its
    own day, so a build never carries a date it was not made on.
47. **Each image carries the time it was built**, the label `org.opencontainers.image.created`
    (UTC) set by `build-images.ps1`, and `stack-check.ps1 -Server` reads it from the images the
    running services use, not from `.env`, which holds the keys: one tag for every service (else
    `FAIL`), the API's ASP.NET Core runtime (its base image's `ASPNET_VERSION`; 3.8's open question
    of which runtime the server runs, answered by every check), and the images' age, the oldest of
    the three. Past 40 days (`-MaxImageAge`) it says `WARN`: a month and the week after the second
    Tuesday. Why a label and not Docker's own creation time: a build whose base images did not
    change comes whole from the cache, with the creation time of the first build, so a fresh
    rebuild would still look old. The label changes only each image's small config, so the layers
    still come from the cache and are lent (point 32). An image built before 3.9 is dated by
    Docker's time, and the line says so. Both the server check and the stack check here ask Docker for
    the label by its name, never through `ConvertFrom-Json`: PowerShell 7, which CI runs, turns a time
    in JSON into a `DateTime`, and 5.1 leaves it a string (3.9d).
48. **`WARN` is a check that passed with something due**, as `check.ps1`'s `WARN` (ADR 0058 point
    8): counted as passed, the run exits 0, and its last line counts the warnings. Why not `FAIL`:
    the images age while nothing here changes, and a check must not fail what passed yesterday
    (ADR 0001). The local stack check, and CI's with it, checks that each image carries the label,
    so a build that stops setting it fails the push rather than the next month's check.
49. **The routine** (docs/server.md, part 2): once a month, in the week after the second Tuesday
    of the Gregorian month, when Microsoft ships .NET's fixes; a month with an ordinary deploy
    counts, since every build for the server pulls its base images (`build-images.ps1 -Save`); a
    critical flaw does not wait for the month. A file made earlier for the same tag is shipped as
    it is, with the base images of its day, and the deploy says how old it is (found by the review),
    so an ordinary deploy is not taken for the month's rebuild when it built nothing. A reminder in
    the developer's phone calendar starts it, because he works alone and a routine kept in memory
    is forgotten after the go-live; the check's warning is seen only when the check is run, hence
    the calendar.
50. **Old images are not removed here** (3.9b, asked on the plan and kept apart): the server keeps
    every release's images, and nothing watches its disk. A rebuild on new base images adds most
    of a release's layers (the three images are about 290 MB packed, 1405/09/23; more unpacked),
    against 58 GB, so years of room; a task of its own keeps this one small. Done in 3.9b (points
    51 to 55).

### Old releases' images and the disk (3.9b)

Proposed by the assistant and approved by the developer on 1405/09/24 («بکن»), with the mark of
point 54 at 80%.

51. **The deploy keeps a history of releases**, `/opt/yalfan/releases`: once a deploy has passed
    (`docker compose up --wait` came back healthy), its tag is added as a line, one a deploy, in
    the order run; the release it replaced is written first whenever the history does not end
    with it (no history yet, or a deploy whose line could not be added, found by the review), so
    the release a deploy leaves is never the one removed. Why a history and not the images' build
    times: a rollback runs an older build again and a monthly rebuild makes a newer build of an
    older commit, so the newest three by build time are not the three a rollback needs; it needs
    the ones last run. A failed deploy adds nothing and removes nothing.
52. **The images of every release but the history's last three tags are removed**, the running
    one first among them, so a rollback reaches the two before it, and a rollback keeps the release
    it left (from C back to B keeps B, C and A). Only `yalfan/api`, `yalfan/db` and `yalfan/proxy`
    (and `yalfan/store` since 11.2d), and never with `-f`, so Docker refuses an image a container uses; then `docker image prune`,
    which takes only images left with no name (a trial tag loaded again) that no container uses.
    A history that names fewer than three removes nothing, since an image it does not place could
    be the one a rollback needs; on this server the first removal comes with the third release
    deployed after 3.9b. Why three: the roadmap's, from the plan of 3.9; one more release costs at
    most a release's layers. A release older than the three is rolled back by building its commit
    again (docs/server.md, part 2).
53. **A failure while removing is said, and the deploy still passes**: the release it started
    runs, and a deploy that reported failure would invite a second one. The removal's lines name
    what was kept and what was removed, or a `NOTE` with Docker's error; the server check says it
    again later (point 54), because a deploy's output scrolls past.
54. **The server check reads the disk** (`stack-check.ps1 -Server`): each filesystem that holds
    `/`, Docker's data (its root and `/var/lib/containerd`) and `/opt/yalfan` (the backups), used
    against used and available as `df` counts it, with Docker's own figures for its images and
    volumes; `WARN` past 80% (`-MaxDiskUse`). Why 80%: it leaves about 11 GiB of the 57, while a
    deploy needs about a GiB at once (the stage and the load) and PostgreSQL stops writing on a
    full disk, so the warning comes months before the end at the pace a workshop's data grows. Why
    `WARN` and not `FAIL`: as the images' age (point 48), the disk fills while nothing here
    changes. A second line names the releases whose images the server holds: `WARN` when one older
    than the history's last three is still there (a removal that failed); while the history names
    fewer than three, a note.
55. **What else fills the disk has a limit of its own**, so the check is for the unexpected: the
    backups are kept fourteen days (ADR 0045), each service keeps at most five log files of 10 MB
    (point 19), and journald keeps to systemd's default, a tenth of the filesystem and at most
    4 GiB. Docker's build cache stays empty: the server never builds (point 18).
56. **A script run on the server travels on ssh's standard input**, into a file there, never in
    ssh's command (`deploy.ps1`'s `Invoke-Remote`, the `Invoke-Server` of `stack-check.ps1` and
    `restore.ps1`, and `backup-pull.ps1`'s list; the last two carried only short commands, moved
    so that none is left to grow past the limit, found by the review). Found by
    3.9b's first deploy: Git's `ssh.exe` started from Windows PowerShell cuts a command past about
    8191 characters without a word, the start script had grown past it, and the cut command
    (`echo <base64> | base64 -d | bash`, its pipe cut off) only printed its text, so the deploy said
    it had deployed while the server ran the release before, loaded nothing and kept the copy sent.
    The script now has no limit, and its exit code is the command's (a 20,000-character script
    with arguments checked on the server). A file left in `/tmp` by a connection that drops
    mid-run holds only the script, never a key.

### The login limit checked without shutting anyone out (3.9c)

57. **On the server the burst of logins is sent from inside, under a made-up client address**, not
    from the machine that runs the check. Why: ten wrong codes spend the limit of the whole
    connection (point 11), so at the panel's release (1405/10/02) the developer's own code, sent and
    delivered, was refused two minutes after the check; run from the workshop's connection after the
    go-live, it would shut the office operator out for ten minutes. The tries go from the proxy's
    container straight to the API, with the address in `X-Forwarded-For`, which the API believes only
    from the proxy's network (point 10): nobody outside can do the same. The address is drawn at
    every run from 198.18.0.0/16, kept for measuring networks (RFC 2544) and so no visitor's.
    Why not the server's own address through Caddy, as the roadmap proposed: a second run within
    ten minutes would find it spent, as a second run from here did until now.
58. **One wrong code goes from the checking machine, after the burst**, and must get the wrong-code
    answer, not a 429: that the check leaves its own connection free to log in is itself checked, at
    every run. It costs that connection one of its ten tries, and none of its five code requests:
    until the review of 3.9c each run also asked for a code for a malformed number at both doors, to
    see the headers on the API's 400, which spends one of the five though nothing is sent, so a
    check run twice from the office left three for everyone there. On the server a renewal with no
    cookie, a 401 with no limit on it, is asked instead; the stack check here asks both.
59. **That one try carries a forged `X-Forwarded-For`**, and the API's log must hold the address the
    server sees this machine's ssh connection come from, and not the forged one: with it, Caddy
    replacing the header and the API believing Caddy are checked over the real connection. The
    log's last minute is read, and the address looked for among those in it, not asked to be the
    only one: after the go-live an operator's typing mistake in the same minute is logged beside it.
    Found while building it: the check still looked for the log's words from before 10.2, and passed
    on the burst's refusals alone; one wrong code would never have been found, nor would another
    visitor's, which failed the check until those words changed. So the log is now read with the
    same words for a try made from inside, on every push, and a change of them fails there.
60. **What the server's check no longer sees, the stack check here does** (`check.ps1` and CI, on
    images built from the same source): the burst through Caddy from outside, the 429's
    `request.too_many` and its `Retry-After`, which the image's `wget` does not print for a refusal,
    and a forged address refused once the limit is spent. The burst from inside runs there too, so
    what checks the server is itself checked first. Not the same images: a monthly rebuild
    (points 45 to 50) ships newer base images than a check here may have used, so were a new Caddy
    to spoil a 429 on its way out, the server's check would not see it, and the next check here on
    fresh bases would (CI starts without any). Accepted: the limit itself still refuses, and Caddy's
    part in it, the client's address, is checked on the server by point 59.

## Consequences

- A forgotten setting stops the API instead of running it unsafely: migrations on start, the
  owner's connection, no proxy network, `AllowedHosts: *`, each with a message naming the setting.
- The deployed database needs the role before its first migration; the init script of 3.1b makes
  it. A database created without it gets no grants and the API fails on its first query, loudly.
- Development is unchanged: one user, migrations on start, no proxy, higher login limits.
- The `migrate` command's three lines in `Program.cs` are not run by a test until 3.1b's stack runs
  it; the migration they call is run by every test class. Since 3.1b the stack check runs them on
  every full local check and every push.
- A new project under `src/` must be added to the API's Dockerfile restore step; the stack check
  fails until it is.
- A full local check takes a few minutes longer, for the images and the stack (3.1b).
- A rollback reaches the two releases before the running one without a build (3.9b); one further
  back needs its commit built again, as a server that lost the images always did.
