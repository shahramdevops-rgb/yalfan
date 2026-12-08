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

## Still to do

- Remove the key from `/root/.ssh/authorized_keys`. It is inert while root login is off, but if a
  later change turned root login back on, that key would give root with no sudo password.
- Take a provider snapshot of this clean state in the ParsPack panel, and again before each risky
  change.
- Docker, from Docker's own apt repository (`download.docker.com`, `resolute` channel), not
  Ubuntu's `docker.io`, so the `docker compose` v2 plugin comes with it; then
  `usermod -aG docker yalfan`. The `docker` group is equivalent to root.
- Domain and DNS, reverse proxy and TLS, the application's directory, secrets, backups (3.1, 3.3).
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
