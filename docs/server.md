# Production server

The server as it was set up on 1405/09/16 (2026-12-07), and the start of the runbook that task
3.2 completes. Its address, the sudo password and the SSH key are not in the repository: they
live with the developer. Why: the repository may be shared, and an address next to a map of the
server's defences is a head start for an attacker; it costs nothing to leave out.

## Machine

- ParsPack, Iranian data centre, in the developer's name (O.6, docs/ARCHITECTURE.md 13.1).
  Paid for one year from 1405/09/16. The renewal belongs in the developer's calendar, because an
  expired server stops the office; ask ParsPack before then how a mid-year resize is billed.
- Ubuntu 26.04 LTS, x86_64. 2 vCPU, 3.8 GiB RAM, 58 GB ext4 root disk.
  The disk is smaller than the planned 80 GB. Enough until Phase 11: business data stays at a
  few GB; product images come with the store, when the plan is raised anyway (13.1).
- **Traffic is capped at 2 GB a day** (told by ParsPack's support, 1405/09/18): the plan bought
  is a cloud server, by mistake, and the cap is its only difference from a VPS; support says it
  counts only the uploads to the server, not what leaves it (the developer had asked). So a deploy
  sends only the layers the server lacks (3.1d), a few MB, where a whole file was 295 MB; a backup
  copied off the server (3.3) costs nothing of it, while a dump uploaded for a restore does.
- apt uses the provider's mirror. Fully upgraded on the day of setup.
- Host timezone `Asia/Tehran`, NTP synchronised (provider default). It affects only the host's
  own logs and timers: the application stores UTC and never reads the server's zone (ADR 0005),
  so it is not to be "fixed".

## Access

- Login user `yalfan`, member of `sudo`; sudo asks for the user's password (the developer has it).
- SSH is key-only; the key is on the developer's Windows PC, protected by a passphrase.
- `/etc/ssh/sshd_config.d/00-hardening.conf`: `PermitRootLogin no`, `PasswordAuthentication no`,
  `KbdInteractiveAuthentication no`, `PubkeyAuthentication yes`. Named `00-` because sshd keeps
  the first value it reads, so it wins over the image's own drop-ins. Verified with `sshd -T`; a
  root login is refused.

## Security

- ufw: deny incoming, allow outgoing, routed disabled. Open: `22/tcp`, `80/tcp`, `443` (tcp and
  udp, for HTTP/3), IPv4 and IPv6. Checked from the developer's machine on the day of setup: 22
  connects; 80 and 443 are refused by the server itself (nothing listens yet), so the provider
  does not filter them from inside Iran. Reachability from abroad, which Let's Encrypt needs, is
  proven only when the first certificate is issued (3.1).
- **Docker bypasses ufw.** A port a container publishes is public whatever ufw says. Only the
  reverse proxy publishes ports (80, 443); PostgreSQL and the API get no `ports:` (or bind to
  `127.0.0.1`). The development `docker-compose.yml` publishes the database on `127.0.0.1`; the
  production compose (`deploy/compose.yml`, 3.1b) publishes only the proxy's ports, and its stack
  check fails if another service publishes one.
- fail2ban: `sshd` jail, `backend = systemd`, `maxretry 5`, `findtime 10m`, `bantime 1h` with
  `bantime.increment`; `/etc/fail2ban/jail.local`. Unban with
  `sudo fail2ban-client set sshd unbanip <ip>`.
- unattended-upgrades: daily security updates. Automatic reboot is off, so each deploy checks
  `/var/run/reboot-required` and reboots at a quiet hour if it exists.

## Memory

- 2 GB `/swapfile` (mode 600, in `/etc/fstab`), `vm.swappiness=10`
  (`/etc/sysctl.d/99-swappiness.conf`). Why: RAM is the binding limit (13.1); a spike should mean
  slowness, not the OOM killer stopping PostgreSQL.

## DNS

Set up on 1405/09/18 (task 3.1c) in ParsPack's panel. The zone lives in ParsPack's **CDN service,
on the free plan**, because that is where ParsPack keeps DNS records; the domain page itself has
only the name servers. `yalfan.ir` is delegated (in ParsPack's domain page, which forwards to
IRNIC) to the two name servers the CDN gave this zone: `sunshine.parspack.net` and
`peninsula.parspack.net`. Each zone gets its own pair (the gym's are different); `ns1` to
`ns4.parspack.co` are ParsPack's hosting DNS and know nothing of this zone.

Records, all with the CDN switch **off** («فقط DNS»), TTL 5 minutes while the server is new:
- `panel` A, the server's IPv4: the panel and the API.
- `@` A, the same address: ParsPack refuses a zone without one. Caddy answers only for `panel`,
  so the bare domain gets no certificate and no page (checked by `stack-check.ps1 -Server`).
- No AAAA: an IPv6 address is added only after the API is proven to log IPv6 visitors' own
  addresses (ADR 0008 point 23); Let's Encrypt prefers IPv6 when an AAAA exists, so an unproven
  path would also stop the certificate. No `www`, no wildcard: nothing lives there, and a
  forgotten wildcard sends every made-up name to the server.

**The CDN switch stays off on every record.** Behind the CDN, ParsPack would end TLS and see the
login codes and tokens in clear, and every visitor would reach the API with the CDN's address, so
one stranger's ten wrong tries would lock the whole office out of login. The panel is small and
its files are cached by browsers; whether the store goes behind a CDN is decided in Phase 11.

Checking DNS from the developer's home connection: **plain DNS queries there are intercepted** by
the provider, even one addressed to `a.nic.ir` came back from a cache. Ask Cloudflare over HTTPS
instead (Google's DNS over HTTPS does not answer from there):
`curl -s -H 'accept: application/dns-json' 'https://cloudflare-dns.com/dns-query?name=panel.yalfan.ir&type=A'`.
Its `Comment` field names a failing name server when there is one.

## Docker

Installed in task 3.1c, by the developer in his own ssh session, because sudo asks for his
password and no step of the deploy needs root afterwards.

**From Ubuntu's own packages, `docker.io` and `docker-compose-v2`, through the provider's apt
mirror; not from Docker's repository.** `download.docker.com` answered the server with
`403` on 1405/09/18 (Docker's servers refuse Iranian addresses), so the plan written before, Docker's
repository for its newer engine, could not be followed. Ubuntu's packages also get their security
fixes through the daily unattended upgrades, from the same mirror. Docker Hub is out of reach the
same way, which changes nothing: the server never pulls an image (ADR 0008 point 18).

```
sudo apt-get update
sudo apt-get upgrade -y
sudo apt-get install -y docker.io docker-compose-v2
docker --version && docker compose version
sudo usermod -aG docker yalfan
sudo install -d -o yalfan -g yalfan -m 750 /opt/yalfan
```

then log out and in again, for the group, and reboot first if `/var/run/reboot-required` exists.
**The `docker` group is equivalent to root**: only `yalfan` is in it. `/opt/yalfan` holds
`compose.yml` (copied by every deploy) and `.env`; mode 750, so no other account on the machine
can list it.

## The application

First deployed on 1405/09/18 (task 3.1c, ADR 0008 points 24 to 31). Everything below runs from
the developer's machine, in the repository, with the key in an ssh agent (CLAUDE.md, The server);
nothing needs sudo.

- **The settings, `/opt/yalfan/.env`, mode 600.** Written once on the server by a script sent over
  ssh: every password and key made there with `openssl rand`, never printed and never copied off.
  The owner accounts' lines were copied from the developer's own `.env`. To change a value, edit
  it there and run `docker compose up -d` in `/opt/yalfan`. Two passwords are also inside the
  database and change only with an `ALTER ROLE` as well (`deploy/.env.example`). A copy of
  `IBAN_ENCRYPTION_KEY` off the server is owed before real data goes on.
- **Deploy:** `./scripts/deploy.ps1` (the commit's images; `-Tag` another). When the server lacks
  that tag's images, it sends only the layers the release running there does not hold (3.1d, ADR
  0008 points 32 to 39); the server rebuilds the whole file from its own images, checks every
  layer against its SHA-256 and loads it. The copy resumes where it breaks off, and the tag is
  written into `.env`. `-Full` sends the whole file, the way out if lending fails on the server.
  The first copy, whole, took about 20 minutes over two tries from a home connection (295 MB at
  roughly 2 Mbit/s up, reset once halfway). The stage `/opt/yalfan/load` exists only during a
  deploy; the compose arrives as `compose.yml.new` and replaces `compose.yml` only once the images
  are loaded, so after a failed deploy `compose.yml` and `.env` still name the running release.
- **Roll back:** `./scripts/deploy.ps1 -Tag <the previous tag>`; the server keeps the old images,
  and the script sends the compose file of that commit. If the server has lost them and this
  machine has no file for that tag, the script stops: check out that commit, run
  `./scripts/build-images.ps1 -Save` there (the file stays in `artifacts/images`), come back, and
  deploy `-Tag` it again. The old images run with today's `.env`,
  so a setting they refuse stops them (a release older than 3.1c refuses `SMS_PROVIDER=Log`). A
  migration is not rolled back by this: a release whose migration changed the schema needs a
  restore instead (3.3).
- **Check:** `./scripts/stack-check.ps1 -Server yalfan`. From the developer's home every TCP
  connection seems to open, even to an address no machine has, so the open ports are judged by
  the server's own listening sockets there.
- **Logging in before Kavenegar's key** (ADR 0044 point 16): `.env` has `SMS_PROVIDER=Log` and
  `SMS_LOG_UNTIL` (2027-01-07 for the first deploy); ask for a code on the panel, then read it with
  `docker compose logs --since 5m api | grep -A3 "SMS not sent"` in `/opt/yalfan`. When the key
  comes: delete those two lines, set `KAVENEGAR_API_KEY` (and `KAVENEGAR_SENDER`), and run
  `docker compose up -d`.
- **The certificate:** Let's Encrypt, obtained by Caddy on the first start through the
  `tls-alpn-01` challenge on 443, validated from several places abroad within seconds; Caddy renews
  it 30 days ahead by itself. The bare domain `yalfan.ir` gets Caddy's redirect to HTTPS and then a
  refused TLS handshake: no certificate and no page.
- **Logs:** `docker compose logs api` (or `proxy`, `db`, `migrate`) in `/opt/yalfan`; five files
  of 10 MB per service are kept.

## Still to do

- Remove the key from `/root/.ssh/authorized_keys`. It is inert while root login is off, but if a
  later change turned root login back on, that key would give root with no sudo password.
- Take a provider snapshot of this clean state in the ParsPack panel, and again before each risky
  change.
- Backups (3.3), before real data goes on.
- Raise the DNS records' TTL from 5 minutes to an hour once the server has run a few weeks
  unchanged: a short TTL only helps while records may still be wrong.
- Rewrite this page as numbered steps a second person can repeat (3.2's "done when").

## Lessons from the developer's other server at ParsPack

- From an Iranian data centre, international access (Docker Hub, GitHub, foreign APIs) can drop
  during national internet disruptions. A deploy must not depend on it: images are built on the
  developer's machine and shipped with `docker save` / `docker load` (an input for 3.1).
- For an `.ir` domain, the nameservers recorded at IRNIC must be the ones actually serving the
  zone. Check DNS only through public resolvers (`1.1.1.1`, `8.8.8.8`); asking the nameservers
  directly from a home connection gave misleading answers.
- Keep any CDN proxy off unless the API is configured to trust it, or every visitor shows up with
  the CDN's IP (the forwarded-headers item of 3.1).
