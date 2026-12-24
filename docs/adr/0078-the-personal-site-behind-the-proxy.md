# ADR 0078 — The developer's personal site on Yalfan's server: behind Yalfan's proxy, through one gateway of its own on a network the two share, nothing else in common

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 3.10 (3.10b, the server, and 3.10c, one deploy at a time, split from it)
- Builds on: ADR 0008 (the proxy, the images shipped as files, only the proxy publishing ports), ADR 0062
  (a site with networks of its own, a fallback name while `.env` gives none)

## Context

The developer has a second project, his personal site (Next.js, an ASP.NET Core API and PostgreSQL; the compose
project `personalsite`, a repository of its own). It was to share another server; on 1405/10/03 he decided it goes
on Yalfan's instead, since Yalfan's is the one he means to enlarge if needed, and asked for the infrastructure now
(«زیر ساخت رو انجام بدیم»), the site alone («فقط میخام که الان سایت شخصی رو بفرستم بالا»): Yalfan's own
unreleased work does not go out with it.

Read on the server that day: about 3.0 of 3.8 GiB of memory available, 51 of 58 GB of disk free, the load near
zero; the site's containers are limited to 384 MB each.

Yalfan's Caddy holds ports 80 and 443, with its configuration in its image and its admin off. The site's own plan
for sharing a server, one more Caddy in front of both projects on the host's network, was written for a server
where nothing was live behind this proxy.

## Decision

1. **Yalfan's proxy serves the site's names; no second proxy in front of both.** Why: a proxy in front would
   become the one Yalfan's API learns every visitor's address from, on which the login limit rests (ADR 0008
   points 11 and 23), move its certificates, and be one more process whose fault stops the office. The cost is
   one release of Yalfan, this one, and that the site stops when Yalfan's proxy does.
2. **Everything goes to one gateway of the site's own**, a container of its project under the name `personalsite`,
   port 8080, plain HTTP. It routes between that project's services, redirects its other names and sets its
   headers. Why: the site's routes change with the site, and a change there must need no release of Yalfan. So
   the proxy adds none of Yalfan's headers to its answers; a 502 of Caddy's own, while the site is down, carries `nosniff`
   alone, because Yalfan's `Strict-Transport-Security` promises a year of HTTPS, subdomains included, about a
   domain that is not Yalfan's.
3. **`PERSONAL_HOSTS` in `.env` names every host of the site**, separated by commas, redirecting names included,
   each with its certificate. Empty, it falls back to `personal.localhost`, as the store's does (ADR 0062 point
   13). The names are not in the repository. A name goes in only once its DNS record points to the server,
   because Let's Encrypt limits failed tries.
4. **They meet on one network, `personal-front`**, internal, defined by Yalfan's compose and joined by the site as
   external (`yalfan_personal-front`). Defined here so that Yalfan starts whether the site is there or not. Of
   Yalfan's services only the proxy is on it: the database, the API and the store are neither reached nor found
   by name from there. Nor is the server itself, which has no address on it (`gateway_mode_ipv4: isolated`,
   Docker 28 and later): an internal network alone still reaches what the machine listens on, found by the other
   project's session. Its subnet is fixed, `10.201.89.0/24`, because the gateway must believe `X-Forwarded-For`
   from the proxy and from nobody else.
5. **The proxy calls Yalfan's services by names of Yalfan's alone**, `yalfan-api` and `yalfan-store`, aliases on
   the networks it reaches them by, where it said `api` and `store`. Why: Docker gives every service its compose
   name on each network it joins, and both projects have an `api`. Seen here on 1405/10/03 with a container named
   `api` on the shared network: while Yalfan's API ran, the proxy found Yalfan's; with it stopped, as for some
   seconds in every deploy, **a login sent to the panel went to the other project's container**. The site also
   keeps its own services off this network, the gateway alone joining it, but a rule kept in another repository
   is not what the panel's logins rest on. The check gives its stand-in the names `api` and `store`, and wants
   each name the proxy uses to be Yalfan's and to lead to one address off the shared network, on the server too.
   Inside the stack the store's server still calls the API `api` (ADR 0062 point 11), on a network no other
   project joins.
6. **Nothing else is shared.** The site lives in `/opt/personalsite`, under the same user (`yalfan`: a second
   account in `docker` would be a second root, and fails the server check), with its own database, secrets,
   images, backups and deploy script; no port published. Each project's scripts touch only what is named after
   it, with one exception: Yalfan's deploy ends with `docker image prune`, which removes every image on the machine
   without a name that nothing runs, so the site keeps its releases tagged (told to its session). The API's `AllowedHosts` does not change: nothing at the site's names reaches it.
7. **Accepted: one machine, one kernel, one daily upload cap.** A break out of a container of the site would
   reach Yalfan, as one out of the store's would; the site's containers run without root, capabilities or a
   writable filesystem, with limits on memory and processes, and are the first the kernel stops when memory runs
   out. If the site grows past that, it moves to a machine of its own: `PERSONAL_HOSTS` emptied and its DNS
   changed, with nothing to undo in Yalfan.

## Consequences

- **3.10b, the server**: this change alone on the release the server runs, `679bf371741f`, not `main`, since
  Yalfan's unreleased tasks wait for their own release; then the site, `PERSONAL_HOSTS` last.
- **A rollback of Yalfan to a release before this one takes the site offline** until the next deploy (docs/server.md).
- **3.10c, one deploy at a time**: a turn both projects' deploys take on the server and a log both write, asked
  for the same day and put after the site itself.
- **A mistake in `PERSONAL_HOSTS` stops the proxy**, the panel and the app with it: one Caddyfile serves them all.
  So the runbook tries the value with `caddy validate` before starting it (docs/server.md).
- **A later release that changes `personal-front` needs the site stopped first**: with a container of another
  project on it Docker cannot make the network again, and `up` failed with the proxy already stopped (tried here
  on a throwaway network).
- `docker compose down` of Yalfan with the site running leaves `personal-front`, which the site still uses, and
  passes; `up` takes the same network again, and the site answers without a restart of its own (seen here).

## Tested

`check.ps1` green, 12 checks, the stack's 102 of 102, seven of them new (`Invoke-PersonalSiteChecks`): the site's
two names a bare 502 with nothing behind them; with a stand-in for its gateway, the visitor's own address in
place of the one he claimed, https, his host and the whole path, `/panel/auth/me` included; the site's headers
untouched; plain HTTP redirected; from the stand-in no way out and none of Yalfan's services found; the proxy's
names leading to Yalfan's containers alone, and nobody but the proxy and the stand-in on the network.

By hand, on this change put on the release the server runs (`679bf371741f`), its own stack check 80 of 80: with
a container named `api` on the shared network, a login at the panel got the API's 401, and with Yalfan's API
stopped Caddy's 502, where before point 5 it had reached that container. `down` and `up` of Yalfan with the
stand-in attached: the network the same, the site answering again. The other project's session tested its real
gateway against the same contract on its own: two visitors counted apart by its login limit.

On the server (3.10b, 1405/10/03, Docker 29.1.3): that release deployed, the proxy alone on the shared network and
the server with no address on it, Yalfan's sites as before. Then the site behind it: four certificates at the first try, its pages open from outside,
and its login limit counting two visitors apart by their own addresses.

## Review

`reviewer` on opus found no way for the other project to reach Yalfan's API, database, store or photos, or to choose
the address logins are counted by. Its findings, all taken:
1. The check read the proxy's names from this checkout's Caddyfile, and passed on a server running an older one.
   It reads the running proxy's, and who is on the shared network.
2. The server check passed for a name still served by another host. It compares the name's address with the panel's.
3. A mistyped `PERSONAL_HOSTS` stops the panel (tried: a trailing comma, two names with no space, a name of
   Yalfan's). The runbook tries it first.
4. Yalfan's deploy prunes every unnamed image, the site's too: said in point 6.
5. The index in docs/ARCHITECTURE.md, ADR 0062 and two lines of docs/server.md brought up to date.
6. Its question of a later change to the network: tried, true, and written down in Consequences.
7. The inside logins still say `api`: on purpose, for a release before 3.10, and the comment says so.
