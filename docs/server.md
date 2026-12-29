# Production server

The runbook of the production server: how to set one up from nothing (part 1), how to run it
(part 2), and why it is the way it is (part 3). Written as numbered steps in task 3.2
(1405/09/18), so that a second person can repeat the setup; the server running today was set up
on 1405/09/16 (2026-12-07) and checked against these steps.

Its address, the sudo password and the SSH key are not in the repository: they live with the
developer. Why: the repository may be shared, and an address next to a map of the server's
defences is a head start for an attacker; it costs nothing to leave out. The scripts name the
server only as the host `yalfan` in the developer's `~/.ssh/config`.

Where each command runs:
- **Here:** the developer's Windows machine, in the repository, **in Git Bash**, in the window
  where the agent of step 4 was started and `SSH_AUTH_SOCK` set. The scripts are PowerShell,
  started from there as `powershell -NoProfile -File scripts/<name>.ps1`, so that their `ssh` is
  Git's, which reaches that agent; from a PowerShell window `ssh` is Windows' own, which cannot,
  and the first ssh stops with `Permission denied (publickey)`. Git Bash rewrites an argument that
  starts with `/` into a Windows path, so a `-Directory /...` needs `MSYS_NO_PATHCONV=1` in front;
  the defaults need nothing.
- **Server:** an ssh session as `yalfan` (`ssh yalfan`). `sudo` asks for **yalfan's own password**
  (not the key's passphrase) with `[sudo: authenticate] Password:`; nothing shows while it is
  typed. Ubuntu 26.04's sudo is sudo-rs, hence the unusual prompt.
- **Panel:** ParsPack's web panel.

## Part 1 — Setting up a server from nothing

Before starting: the ParsPack account; this repository with the developer's own `.env`, whose
owner accounts' lines (`OWNER_*`, `DEVELOPER_*`) step 13 copies; Docker Desktop; Git for Windows
(Git Bash and its OpenSSH). Each step ends with a **Check**; do not go on while it fails.

### 1. Buy the server (Panel)

ParsPack, Iranian data centre, in the developer's name (O.6, docs/ARCHITECTURE.md 13.1): Ubuntu
26.04 LTS, x86_64, 2 vCPU, 4 GB RAM. Paid by the year (part 3, The machine). Note the IPv4
address and the root password ParsPack gives; the password is locked in step 6.

**Check:** the panel shows the server running, with the IPv4 address.

### 2. First login and updates (Server, as root)

Log in with the address and the root password from step 1 (`ssh root@<address>`, or the panel's
console if root over ssh is refused). Keep this session open until step 6.

```
apt-get update && apt-get upgrade -y
timedatectl set-timezone Asia/Tehran
test -e /var/run/reboot-required && reboot
```

**Check:** `timedatectl` shows `Time zone: Asia/Tehran` and `System clock synchronized: yes`.
apt uses the provider's mirror, which is what makes the updates work from inside Iran.

### 3. The user `yalfan` (Server, as root)

```
adduser yalfan
usermod -aG sudo yalfan
```

`adduser` asks for yalfan's password: long and random, kept in the developer's password manager.
After step 6 it is the only way to root, from ssh (sudo) or from the panel's console.

**Check:** `id yalfan` lists the group `sudo`.

### 4. The SSH key (Here, in Git Bash; then Server, as root)

Here, a key with a passphrase, and the host name the scripts use:

```
ssh-keygen -t ed25519 -f ~/.ssh/id_ed25519_yalfan -C yalfan-server
cat ~/.ssh/id_ed25519_yalfan.pub
```

and in `~/.ssh/config` (the address only here, never in the repository):

```
Host yalfan
    HostName <the server's IPv4 address>
    User yalfan
    IdentityFile ~/.ssh/id_ed25519_yalfan
    IdentitiesOnly yes
```

On the server, in the root session, with the line `cat` printed:

```
install -d -m 700 -o yalfan -g yalfan /home/yalfan/.ssh
echo '<the line from id_ed25519_yalfan.pub>' > /home/yalfan/.ssh/authorized_keys
chown yalfan:yalfan /home/yalfan/.ssh/authorized_keys
chmod 600 /home/yalfan/.ssh/authorized_keys
```

The deploy and the checks run ssh and sftp in batch mode, which cannot ask for a passphrase, so
the key goes into an agent, here in Git Bash, once per working session (four hours). Start it in
your own Git Bash window, not from a tool or another program's shell: on 1405/09/18 an agent
started from an assistant's shell answered that shell alone.

```
ssh-agent -a ~/.ssh/yalfan-agent.sock -t 4h
SSH_AUTH_SOCK=~/.ssh/yalfan-agent.sock ssh-add ~/.ssh/id_ed25519_yalfan
export SSH_AUTH_SOCK=~/.ssh/yalfan-agent.sock
```

If `ssh-agent` says `Address already in use`, an earlier agent left its socket behind:
`rm ~/.ssh/yalfan-agent.sock` and run the three lines again.

**Check:** here, `ssh yalfan id` answers without a password and lists `sudo`, and
`powershell -NoProfile -Command 'ssh-add -l'` lists the key too (the scripts' view of the agent).

### 5. SSH: keys only, no root (Server, as yalfan)

In a second window, as `yalfan`; the root session of step 2 stays open until the check passes, so
a mistake here cannot lock you out.

```
sudo tee /etc/ssh/sshd_config.d/00-hardening.conf > /dev/null <<'EOF'
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
PubkeyAuthentication yes
EOF
sudo sshd -t && sudo systemctl restart ssh
```

**Check:**
`sudo sshd -T | grep -Ei '^(permitrootlogin|passwordauthentication|kbdinteractiveauthentication) '`
prints the three lines with `no`, and here a new `ssh yalfan id` still works.

### 6. Root's key and password (Server, as yalfan)

```
sudo rm -f /root/.ssh/authorized_keys
sudo passwd -l root
```

**Check:** `sudo passwd -S root` starts with `root L` (locked; `P` would mean a password), and
`sudo ls -A /root/.ssh` prints nothing. Close the root session now.

### 7. The firewall (Server)

Port 22 is allowed before the firewall is turned on, so the session stays up.

```
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow 22/tcp
sudo ufw allow 80/tcp
sudo ufw allow 443
sudo ufw --force enable
```

`443` without `/tcp` opens UDP too, for HTTP/3.

**Check:** `sudo ufw status verbose` shows `Status: active`, `deny (incoming), allow (outgoing)`,
and the six lines `22/tcp`, `80/tcp`, `443`, each also `(v6)`, `ALLOW IN Anywhere`. The routed
policy reads `deny (routed)` once Docker is installed (step 11), which turns forwarding on.

### 8. fail2ban (Server)

```
sudo apt-get install -y fail2ban
sudo tee /etc/fail2ban/jail.local > /dev/null <<'EOF'
[DEFAULT]
backend  = systemd
bantime  = 1h
findtime = 10m
maxretry = 5
bantime.increment = true

[sshd]
enabled = true
EOF
sudo systemctl enable fail2ban
sudo systemctl restart fail2ban
```

**Check:** `sudo fail2ban-client status sshd` shows the jail, with `Currently banned` and the
journal as its source.

### 9. Security updates (Server)

```
sudo apt-get install -y unattended-upgrades
sudo tee /etc/apt/apt.conf.d/20auto-upgrades > /dev/null <<'EOF'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
EOF
```

Automatic reboot stays off (Ubuntu's default): part 2 says when to reboot.

**Check:** `apt-config dump APT::Periodic::Unattended-Upgrade` prints `"1"`, and
`systemctl is-active apt-daily.timer apt-daily-upgrade.timer` prints `active` twice: those two
timers start the daily install (`unattended-upgrades.service` is only the helper that lets an
install finish at shutdown).

### 10. Swap (Server)

```
sudo fallocate -l 2G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
echo 'vm.swappiness=10' | sudo tee /etc/sysctl.d/99-swappiness.conf
sudo sysctl --system > /dev/null
```

**Check:** `swapon --show` lists `/swapfile` of 2G, and `cat /proc/sys/vm/swappiness` prints `10`.

### 11. Docker and the application's directory (Server)

From Ubuntu's own packages, through the provider's mirror (part 3, Docker, for why not Docker's):

```
sudo apt-get update
sudo apt-get install -y docker.io docker-compose-v2
sudo usermod -aG docker yalfan
sudo install -d -o yalfan -g yalfan -m 750 /opt/yalfan
```

Then log out and in again, for the group, and reboot first if `/var/run/reboot-required` exists.

**Check:** as yalfan, without sudo, `docker compose version` answers, and
`stat -c '%a %U' /opt/yalfan` prints `750 yalfan`.

### 12. DNS (Panel)

The zone lives in ParsPack's **CDN service, on the free plan**, because that is where ParsPack
keeps DNS records; the domain's page has only the name servers. Part 3 (DNS) says why each choice.
1. In the CDN service, add the zone `yalfan.ir` and note the two name servers it gives (today
   `sunshine.parspack.net` and `peninsula.parspack.net`; each zone gets its own pair, and `ns1` to
   `ns4.parspack.co` know nothing of it).
2. Records, every one with the CDN switch **off** («فقط DNS»), TTL 5 minutes while the server is
   new: `panel` A to the server's IPv4, `app` A to the same address (the contractors' app, ADR
   0052; added 1405/09/19, task 10.4f), `@` A to the same address (the store, ADR 0062), and `www` A to the same address (it leads to the store,
   ADR 0097; before the release that brings 11.7, or its certificate waits for it). No AAAA, no wildcard.
3. On the domain's page (it forwards to IRNIC), set the domain's name servers to that pair.

**Check:** here, through Cloudflare over HTTPS (plain DNS from the developer's home is
intercepted):
`curl -s -H 'accept: application/dns-json' 'https://cloudflare-dns.com/dns-query?name=panel.yalfan.ir&type=A'`
answers with the server's address, and so does the same with `name=app.yalfan.ir`, `name=yalfan.ir` and
`name=www.yalfan.ir`. Its `Comment`
field names a failing name server when there is one. It took about 15 minutes the first time; a
record added to the working zone (`app`) answered within minutes.

### 13. The settings (Here)

```
powershell -NoProfile -File scripts/new-env.ps1 -SmsLogUntil <a UTC time at most 30 days ahead, such as 2027-01-07T00:00:00Z>
```

It writes `/opt/yalfan/.env` on the server from `deploy/.env.example`: the database passwords and
the keys are made there and never leave it; the owner accounts' lines and the late summary's
numbers (`LATE_SUMMARY_TO`, ADR 0057) come from this machine's `.env` without being shown; `-SmsLogUntil` writes login codes to the API's log until Kavenegar's
key comes (part 2). It never replaces an existing `.env` (ADR 0008 point 41). Once Kavenegar's key
exists, leave `-SmsLogUntil` out and put the key in as part 2 says.

**Check:** it prints `wrote /opt/yalfan/.env (mode 600)` with the names it filled, and
`ssh yalfan "stat -c '%a %U' /opt/yalfan/.env"` prints `600 yalfan`.

**A server for a restore** (part 2, Restoring) **keeps the old key, so read this first**: before
step 14, replace the `IBAN_ENCRYPTION_KEY` line in `/opt/yalfan/.env` (`nano`) with the copy from
the password manager, because the key just made reads none of the IBANs in the backups, and **do
not copy the new key into the password manager**: over the old copy, it would lose every IBAN in
every backup.

**The IBAN key, copied off the server** (ADR 0045 point 33), on a server that starts with no data:
on the server, `grep '^IBAN_ENCRYPTION_KEY=' /opt/yalfan/.env`, and the value goes into the
password manager by hand, as a new entry labelled with the server and the date, never over an
older one and never next to the backups. **This is the developer's own step, never an
assistant's:** a key printed in an assistant's session is in its transcript. Only this key reads
the stored IBANs, and a backup holds them encrypted. A restore here (part 2) proves the copy, once
at least one IBAN is stored: it reads every IBAN with the key typed.

### 14. The first deploy (Here)

```
powershell -NoProfile -File scripts/deploy.ps1
```

With nothing on the server to lend, the whole file travels: about 370 MiB, roughly 25 minutes from
a home connection, a fifth of the day's 2 GB upload cap. A copy that breaks off resumes. On its
first start Caddy gets the Let's Encrypt certificates for `panel.yalfan.ir`, `app.yalfan.ir` and
`yalfan.ir` within seconds; each name needs its DNS record (step 12) first.

**Check:** it ends with every service up, `https://panel.yalfan.ir` opens the panel's login page,
`https://app.yalfan.ir` the contractors' app's and `https://yalfan.ir` the store.

### 15. Backups (Here, then Server)

The nightly backup (ADR 0045): the stack's one-shot `backup` service, started at 03:00 by a systemd
timer. It encrypts for the key pair whose public half is `deploy/db/backup-key.asc`, baked into the
database image; the private half and its passphrase are in the developer's password manager. A
new server uses the same key pair, so there is nothing to make here (part 2 says how a new one is
made, if ever).

Here, the two units from the repository (not secret) go to the server:

```
scp deploy/systemd/yalfan-backup.service deploy/systemd/yalfan-backup.timer yalfan:/tmp/
```

On the server, the backups' directory (yalfan's, no sudo), then the units, then a first backup:

```
install -d -m 700 /opt/yalfan/backups
sudo install -m 644 -o root -g root /tmp/yalfan-backup.service /tmp/yalfan-backup.timer /etc/systemd/system/
rm /tmp/yalfan-backup.service /tmp/yalfan-backup.timer
sudo systemctl daemon-reload
sudo systemctl enable --now yalfan-backup.timer
sudo systemctl start yalfan-backup.service
```

The last line waits until the backup is made, a few seconds.

**Check:** on the server, `systemctl list-timers yalfan-backup.timer` shows the next run at 03:00,
`journalctl -q -u yalfan-backup -n 3` ends with `backup yalfan-<time>: ... kept`, and
`ls -l /opt/yalfan/backups` lists that backup's `.dump.gpg` and `.manifest`, both `-rw-------`,
and the folder `photos` (`drwx------`), where each photo has its `.tar.gpg` and `.manifest` (ADR 0074).
Here, `./scripts/backup-pull.ps1 -Verify` copies it and ends with `opens with the private key
and matches its manifest` (gpg asks for the key's passphrase).

### 16. The checks (Here, then Server)

```
powershell -NoProfile -File scripts/stack-check.ps1 -Server yalfan
```

**Check:** every line `ok`. It checks both sites alike, `panel.yalfan.ir` and `app.yalfan.ir`
(`-PanelHost`, `-AppHost`): each one's headers, files, door, manifest and icons, its certificate
trusted with at least 20 days left, and Chrome's own verdict on installing it (ADR 0052 points 14
and 15); and the store's, `yalfan.ir` (`-StoreHost`; ADR 0062 point 22): its three languages, its own policy, its
certificate, that search engines are told not to keep it, and its server's memory. Besides the stack's own checks, it reads the machine as yalfan:
ssh offers keys only, fail2ban, ufw and apt's daily timers run and start on boot, the ssh jail
and the daily updates are configured, swap is on, `/opt/yalfan` is 750 and `.env` 600, no account
but `root` and `yalfan` has a login shell, and only `yalfan` sits in the `docker` and `sudo`
groups; and the backups: the timer runs and its last run since boot succeeded, the installed units
are the repository's, the newest backup is under 26 hours old, matches its manifest and was made for
the expected key, and the modes are 700 and 600; and the photos: that backup took them too, every
photo made before it has its own, for the same key, and no photo in use has lost its folder (ADR
0074; its `photos/status` names the lost ones). A download of the panel's 667 kB script can time
out (15 s) on a slow connection: run the check again rather than reading it as a fault.

The check shuts nobody out of the panel (3.9c, ADR 0008 points 57 to 60): its burst of wrong codes
is sent on the server itself under a made-up address, new at every run, so a second run needs no
wait. From this machine goes one wrong code, one of the ten its connection may try in ten minutes,
and no code request, of which it has five; the check fails if that one try is refused: then ten codes were tried from this connection just
before, by whoever logs in there, and ten minutes later it passes.

What needs root is checked by hand on the server; the expected answers are in steps 5 to 8:

```
sudo passwd -S root
sudo ls -A /root/.ssh
sudo sshd -T | grep -Ei '^(permitrootlogin|passwordauthentication|kbdinteractiveauthentication) '
sudo ufw status verbose
sudo fail2ban-client status sshd
```

The server is set up. No provider snapshot is taken (part 3, Snapshots).

## Part 2 — Running it

Everything here runs from the developer's machine, in Git Bash with the key in the agent (step
4); a script written `./scripts/<name>.ps1` below runs as
`powershell -NoProfile -File scripts/<name>.ps1`. Nothing needs sudo except a reboot, an unban
and installing the backup's units.

- **Deploy:** `./scripts/deploy.ps1` (the commit's images; `-Tag` another). When the server lacks
  that tag's images, it sends only the layers the release running there does not hold (3.1d, ADR
  0008 points 32 to 39); the server rebuilds the whole file from its own images, checks every
  layer against its SHA-256 and loads it. The copy resumes where it breaks off, and the tag is
  written into `.env`. `-Full` sends the whole file, the way out if lending fails on the server.
  The stage `/opt/yalfan/load` exists only during a deploy; the compose is written as
  `compose.yml.new` and replaces `compose.yml` only once the images are loaded, so after a failed
  deploy `compose.yml` and `.env` still name the running release. A deploy that passed adds its
  tag to `/opt/yalfan/releases`, the history of releases in the order run, and removes the images
  of every release but that history's last three (ADR 0008 points 51 to 53): its last lines say
  which it kept and which it removed, or a `NOTE` with Docker's error, and the deploy still passes.
  Until the history names three, nothing is removed.
- **Refused, "Another deploy has this server's turn"** (ADR 0086): somebody else is deploying, the personal site
  or another session of Yalfan's; the message names it and since when. Nothing was changed. Wait for its end and run
  the same command again: a file already sent stays there, and another is sent only if the release running there, which
  lends the layers not sent, has changed by then. Who deployed what and when, both projects:
  `ssh yalfan 'tail ~/server-turn/log'`. A `NOTE` that the deploy before was cut off names it: look at that
  project's containers before going on.
- **Roll back:** `./scripts/deploy.ps1 -Tag <the previous tag>`; the server keeps the images of
  the last three releases run (the history above), so the two before the running one roll back
  without a build, and a rollback keeps the release it left. The script sends the compose file of
  that commit. For a release further back, or if the server has lost them and this
  machine has no file for that tag, the script stops: check out that commit, run
  `./scripts/build-images.ps1 -Save` there (the file stays in `artifacts/images`), come back, and
  deploy `-Tag` it again. The old images run with today's `.env`, so a setting they refuse stops
  them (a release older than 3.1c refuses `SMS_PROVIDER=Log`). A migration is not rolled back by
  this: a release whose migration changed the schema needs a restore instead (3.3b), so take a
  backup by hand (below) before deploying one. A release older than 3.3 has no backup in its
  images or its compose, so the nightly backup fails, and the check says so, until a newer one
  is deployed again: roll back past 3.3 only for as long as it takes. **A release older than 11.4h does not know
  the photos of the store's first page** (ADR 0087): within a day of starting, its API deletes them as photos nobody uses,
  and its nightly backup begins to let their copies on the server go. So pull the backups first
  (`./scripts/backup-pull.ps1`), and after the newer release is back,
  `./scripts/restore.ps1 -Server yalfan -Photos` puts back what is missing. A dated tag
  (`<commit>-<yyyymmdd>`, below) rolls back the same way. **A release older than 11.2d has no store** (ADR 0062 point
  17): the deploy stops the store's server, saying so, since the older proxy would show it to search engines, and
  `yalfan.ir` answers 502 until a newer release is back, which starts it again. If it says `NOTE` instead, stop it by
  hand: `ssh yalfan 'cd /opt/yalfan && docker compose --profile store rm --stop --force store'`.
  **A release older than 7.1c does not know the workshop's account a payment leaves** (ADR 0093 point 25): on the newer schema
  every advance and payment it is asked to record, and the taking back of one recorded since, fails with "unexpected error" and
  saves nothing; the rest works. Record them after a newer release is back.
- **How much a deploy sends:** a few MB when only our code changed, but up to the whole file, about 370 MiB, when
  the base images were refreshed since the release running there, which every build for the server does if there is
  something newer: the layers of an older base are not the new one's (seen in 11.2d's rehearsal, 5 of 51 shared).
- **The monthly rebuild** (ADR 0008 points 45 to 50): the base images (.NET, PostgreSQL, Caddy, Node.js)
  get security fixes the server takes only from images built after them. Once a month, in the
  week after the second Tuesday of the Gregorian month, when Microsoft ships .NET's fixes; the
  developer's phone calendar reminds him. A critical flaw in any of them does not wait for the
  month.
  1. `./scripts/stack-check.ps1 -Server yalfan`. Its check of the release names the tag it runs,
     its ASP.NET Core runtime and how long ago its images were built; `WARN` past 40 days.
  2. If `main` has commits the server does not run, deploy them as usual (`./scripts/deploy.ps1`):
     every build for the server pulls its base images fresh, so that is the month's rebuild. A file
     made earlier for the same tag and left in `artifacts/images` is shipped as it is, with the base
     images of its day; the deploy says how old it is, and deleting it first makes a fresh one.
  3. Otherwise, with that commit checked out and nothing changed: `./scripts/deploy.ps1 -Rebuild`.
     It builds the same commit on fresh base images under `<commit>-<yyyymmdd>` (today, UTC) and
     ships it like any release, only the changed layers. Under the commit's own tag nothing would
     travel, since the server already holds it.
  4. The check again: the age is now 0 days, and the runtime the newest.
  A deploy whose tag the server already holds says so and suggests `-Rebuild`. A dated tag that
  neither end holds is built only on its own day; another day's is refused, so a build never
  carries a date it was not made on.
- **Check:** `./scripts/stack-check.ps1 -Server yalfan`, after every deploy and after any change
  made on the server by hand. From the developer's home every TCP connection seems to open, even
  to an address no machine has, so the open ports are judged by the server's own listening
  sockets there. A `WARN` line is a check that passed with something due soon (the monthly
  rebuild, a disk filling up); the run still passes, and its last line counts the warnings.
- **The disk** (ADR 0008 points 54 and 55): the two lines after the release's say how full the disk is,
  with Docker's images and volumes, and which releases' images the server holds. Past 80% it says
  `WARN`: on the server, `docker system df`, `du -sh /opt/yalfan/backups` and
  `journalctl --disk-usage` show what grew. A release older than the last three still held (a
  removal that failed; the deploy printed Docker's reason) goes with
  `docker image rm yalfan/api:<tag> yalfan/db:<tag> yalfan/proxy:<tag> yalfan/store:<tag>` once nothing uses it.
- **The memory** (ADR 0062 point 21): the check's last line says how much is available, how much swap is in use and
  what each container holds, the personal site's among them; below 1 GB available it says `WARN`. The store's server is held
  to 512 MB and no swap (`mem_limit` and `memswap_limit` in the compose): past it it is stopped and started again alone, which `docker compose ps` shows
  as a short uptime. If it is the machine that is short, ParsPack's panel raises the plan without a
  reinstall (docs/ARCHITECTURE.md 13.1 planned 8 GB with the store): the developer's decision, with its price.
- **The store before it is public** (ADR 0062 point 20): `https://yalfan.ir` opens for whoever types it, and search
  engines are told not to keep it. A model is in it once its switch in the panel is on. **What is entered on the server is
  kept from here on** (point 23): after a day of putting in photos, names or prices, `./scripts/backup-pull.ps1`.
- **Change a setting:** on the server, `nano /opt/yalfan/.env`, then `docker compose up -d` in
  `/opt/yalfan`. **A setting a release adds** to `deploy/.env.example` (as 10.4d added `APP_HOST`)
  goes into the server's `.env` before that release is deployed: the deploy checks the release's
  compose against `.env` first and stops, naming the setting, before anything is sent (ADR 0052
  point 12, ADR 0062 point 18). If it says compose cannot read `.env`, a line of it is broken: read the reason on the
  server yourself (`docker compose config --quiet`), never through a session, since it prints that line. A line that holds no secret can be appended from here without reading the file, as
  10.4f did:
  `ssh yalfan 'cd /opt/yalfan && grep -q "^APP_HOST=" .env || printf "APP_HOST=app.yalfan.ir\n" >> .env'`.
  **11.2d adds `STORE_HOST=yalfan.ir`** (ADR 0062 point 17); a server whose `.env` has the line empty gets it filled:
  `ssh yalfan 'cd /opt/yalfan && sed -i "/^STORE_HOST=/d" .env && { [ -z "$(tail -c 1 .env)" ] || echo >> .env; } && printf "STORE_HOST=yalfan.ir\n" >> .env'`.
  The two database passwords are also inside the database and change only with an
  `ALTER ROLE` as well (`deploy/.env.example`); `IBAN_ENCRYPTION_KEY` never changes, since only it
  reads the stored IBANs.
- **Logging in before Kavenegar's key** (ADR 0044 point 16): `.env` has `SMS_PROVIDER=Log` and
  `SMS_LOG_UNTIL` (2027-01-07 for the server running today); ask for a code on the panel or the
  app, then on the server read it with `docker compose logs --since 5m api | grep -A3 "SMS not
  sent"` in `/opt/yalfan`; the kind on its first line says which door the code opens,
  `login_code` the panel's and `app_login_code` the app's, and the code is the last line before
  «لغو11» (with `SMS_LINKS=true` it reads `@panel.yalfan.ir #<code>` or `@app.yalfan.ir #<code>`;
  ADR 0044 point 17). A code lasts two minutes, so whoever logs in reads it: from here,
  `ssh yalfan 'cd /opt/yalfan && docker compose logs --since 3m api | grep -A3 "app_login_code"'`.
- **When Kavenegar's key comes:** in the server's `.env`, set `SMS_PROVIDER=Kavenegar`, empty
  `SMS_LOG_UNTIL`, fill `KAVENEGAR_API_KEY` and `KAVENEGAR_SENDER` (the service line,
  9982000226), then `docker compose up -d`. The key is typed only there, by the developer.
  `SMS_LINKS` stays `false` (or absent) until Kavenegar allows the account links (ADR 0044 point
  17); then `SMS_LINKS=true` and `docker compose up -d`, with no release.
  **Done on the server 1405/10/02** (3.0b), links on. The key was not typed there: at the
  developer's word it went from this machine's user-secrets, where he had typed it, straight into the
  server's `.env`, on ssh's input, so it was never shown, written to a file here or put in a command
  line (the shell's `read` and `printf` on the server; the other lines rewritten into a new `.env`
  under `umask 077`, then moved over the old one). A new server, or a new key, the same way:
  `dotnet user-secrets list --project src/Yalfan.Api | sed -n 's/^Sms:Kavenegar:ApiKey = //p' | tr -d '\r' | ssh yalfan '...'`,
  the remote part reading one line and refusing an empty one; afterwards only the value's length is
  looked at. The login codes are no longer in the API's log, so the section above is history.
- **The how-to's assistant** (ADR 0092; 3.11c): optional, off until `.env` has `ASSISTANT_URL`, `ASSISTANT_API_KEY` and
  `ASSISTANT_MODEL` (and `ASSISTANT_REASONING_EFFORT` for a model that takes it), and only on a release that has 3.11, whose
  `compose.yml` hands them to the API. The key is one made for the server alone, with its monthly ceiling set on it at the
  service; the developer types it into `.env` on the server himself, and no session sees it. Then `docker compose up -d` in
  `/opt/yalfan`. The API's log says at its start whether the assistant is on, and what is
  missing when it is not. To turn it off, empty the key and `docker compose up -d`.
- **The late summary's numbers** (`LATE_SUMMARY_TO`, ADR 0057; the owner's one number for now):
  optional, so a deploy does not stop without it, but until the server's `.env` has it the day's
  summary of late work orders goes to nobody, and the API logs a warning each day one is late. It
  holds no secret; from here, in Git Bash, copied from this machine's `.env` without being shown:
  `grep '^LATE_SUMMARY_TO=' .env | ssh yalfan 'cd /opt/yalfan && grep -q "^LATE_SUMMARY_TO=" .env || cat >> .env'`,
  then `docker compose up -d` in `/opt/yalfan` (or the next deploy).
- **The developer's personal site** (ADR 0078), another project on this server: `/opt/personalsite`, the
  compose project `personalsite`, its own repository, deploy script, secrets and backups. Yalfan gives it one
  door: the proxy ends HTTPS for the names in `PERSONAL_HOSTS` and hands them to that project's gateway,
  `personalsite:8080`, on the network `yalfan_personal-front`.
  - **Two Claudes work on this server.** Before a deploy or any change here, look whether a session of the
    other project is open (`ListAgents`) and tell it what goes out and when (`SendMessage`); a problem on the
    server the same way. Nothing named `personalsite` is touched from here, nothing named `yalfan` from there.
    Yalfan's deploys also take the server's turn (ADR 0086, above), and the site's will once a release with its half
    runs here; telling each other stays, until then for deploys and always for the rest: `.env`, a restart, a
    restore, a reboot.
  - **Its names:** in `/opt/yalfan/.env`, `PERSONAL_HOSTS=<name>, <name>`, a comma and a space between two. Only
    names whose A record already points here (step 12), since Let's Encrypt limits failed tries. It holds no
    secret, so it can be appended from here as `APP_HOST` was, above. **Then try it before starting it**, in
    `/opt/yalfan`:
    `docker compose run --rm --no-deps -T proxy caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile`
    must end with `Valid configuration`: with a comma too many, or a name Yalfan has already, Caddy does not
    start, and the panel and the app are down with it while `up` reports success. Then `docker compose up -d`,
    which starts the proxy again, a few seconds without the panel, and the check. The way back: empty the value,
    `docker compose up -d`.
  - **Its names are set since 1405/10/03** (3.10b), four of them. Its nightly backup runs at 03:45, in the
    crontab of `yalfan`; Yalfan's own is the systemd timer at 03:00.
  - **It answers 502:** Yalfan's side works and the site's gateway does not answer; look there
    (`docker ps`, its project's runbook).
  - **A rollback of Yalfan to a release before 3.10** takes the site offline until a newer one is deployed; it
    harms nothing of the site's.
  - **A release that changes `personal-front` in `deploy/compose.yml`** needs the site stopped first
    (`docker compose down` in `/opt/personalsite`, told to its session): Docker cannot make the network again
    while the gateway is on it, so `up` would fail with the proxy stopped and the panel down (tried here).
  - **`docker compose down` in `/opt/yalfan`** (Restoring, below) says that `yalfan_personal-front` is still in
    use and leaves that network, which `up` then takes again; the site answers 502 or nothing meanwhile.
- **Reboot after security updates:** the deploy and the checks say when
  `/var/run/reboot-required` exists; on the server, at a quiet hour, `sudo reboot`. The stack
  starts by itself (`restart: unless-stopped`); run the check afterwards.
- **Banned by fail2ban** (five failed ssh logins in ten minutes, banned for an hour and longer
  each time): from another connection, or the panel's console, `sudo fail2ban-client set sshd
  unbanip <ip>`.
- **Locked out of ssh:** the panel's console, logged in as `yalfan` with its password (root's is
  locked, step 6). Fix what broke from there, never by turning password login back on, and run
  the check once ssh works again.
- **The certificates:** one per site, `panel`, `app` and the store's `yalfan.ir`, and one per name of the personal site;
  Caddy renews each 30 days ahead by itself, and the check fails for any with fewer than 20 days left. Another name led
  to the server gets a refused TLS handshake: no certificate and no page.
- **Logs:** `docker compose logs api` (or `proxy`, `db`, `migrate`) in `/opt/yalfan`; five files
  of 10 MB per service are kept. While the log provider is on they hold login codes, so they stay
  on the server.
- **Backups** (ADR 0045): made each night at 03:00 by the timer, into `/opt/yalfan/backups`,
  where the newest fourteen stay. Whether last night's ran: the check says, or on the server
  `journalctl -q -u yalfan-backup -n 3`. As yalfan it shows the backup's own lines, its errors
  included (the service runs as yalfan); systemd's own lines about the unit need `sudo`.
  - **The photos** (ADR 0074): the same run, after the dump, backs up each photo made since the last,
    once, into `/opt/yalfan/backups/photos`; its line in the journal begins `photos:`, and
    `photos/status` says the same. A photo taken off (its row too, in the night's dump) keeps its
    backup there until no database backup kept was made before it went (a `.gone` file marks it),
    within the fourteen. A photo whose folder is gone while its row is in use is lost, never let go
    of: the check fails naming it, and `restore.ps1 -Photos` gives it back (Restoring, below). The photos take twice their room on the disk: the check's disk warning
    (`du -sh /opt/yalfan/backups`) counts them. After the first release from 11.4e on, take a backup by
    hand (below), or the check fails until 03:00: the folder comes with the first backup.
  - **Copy them here:** `./scripts/backup-pull.ps1` copies every backup this machine lacks into
    `yalfan-backups` in the home folder, and every photo's into its `photos` folder, and checks each
    against its manifest; `-Verify` also decrypts the newest backup and the newest photo with the
    private key (gpg asks for its passphrase). By hand until 3.3c.
  - **A photo someone asked to be gone from the backups too** (ADR 0074 point 15): once it is taken
    off in the panel, its id is the name of its folder (the photo's address, `/photos/<id>/...`).
    First on the server, in `/opt/yalfan/backups/photos`: `rm -f <id>.manifest <id>.tar.gpg <id>.gone`,
    the manifest first; then here, `<id>.tar.gpg` and `<id>.manifest` from `~/yalfan-backups/photos`,
    and from any other copy. That order, because the next pull copies again a photo the server still
    has.
  - **A backup by hand**, before anything risky (a release whose migration would need a restore
    to undo, a change to the database): on the server, in `/opt/yalfan`,
    `docker compose --profile backup run --rm -T --user "$(id -u):$(id -g)" backup`. No sudo.
  - **A change to the units in `deploy/systemd`:** copy and install them again as step 15 says
    (`scp`, `sudo install`, `sudo systemctl daemon-reload`); the check fails until then.
  - **A new key pair**, only if the private half is lost or seen by someone else: in Git Bash,
    `gpg --quick-generate-key "Yalfan backups" default default never` (gpg asks for a new
    passphrase), then `gpg --armor --export "Yalfan backups" > deploy/db/backup-key.asc`, write
    its fingerprint (`gpg --fingerprint "Yalfan backups"`, without spaces) into
    `deploy/db/backup-key.fingerprint`, which the checks and the pull compare with, commit and
    deploy; the private half (`gpg --armor --export-secret-keys "Yalfan backups"`) and the
    passphrase go into the password manager, never next to the backups. Keep the old private half
    while any backup made for it is kept: each manifest names its key (`key=`). The next night
    makes every photo again for the new key (ADR 0074 point 4), but a photo here is never replaced:
    the pull then says how many are for another key; move `~/yalfan-backups/photos` aside (to
    `photos-<old fingerprint's first 8>`) and pull again. The pair in use was made on 1405/09/18 (its
    fingerprint is in ADR 0045).
- **Restoring** (ADR 0045 points 24 to 37): `./scripts/restore.ps1` restores a backup this machine
  holds (copied by `backup-pull.ps1`) into an empty database, compares every table's rows with its
  manifest, runs the migrations and reads every stored IBAN back with the key; it prints how long
  each step took. The backup is decrypted here, gpg asking for the private key's passphrase, and
  travels to the database without ever being written to a file. It never empties a database: a
  database holding any table is refused.
  - **Here, to check a backup:** in a PowerShell window rather than Git Bash, because it asks for
    the IBAN key unseen: `./scripts/restore.ps1` (the newest backup; `-Backup <name>` another). It
    asks for `IBAN_ENCRYPTION_KEY`: the copy in the password manager (step 13). It runs the
    backup's release in a throwaway stack, `yalfan-restore`, and removes it at the end; `-Keep`
    leaves it running for a look with psql, and the next run refuses it until it is removed. It
    proves the key only if at least one IBAN is stored; with none it says `NOT proven`. It gives
    back the photos too (below), so pull first: a photo with no copy here fails the run, by its id.
    A backup made by a release older than 11.4l needs `-Tag` with a newer release whose images are
    here (`docker images yalfan/api`), since the older API cannot give back photos; the run says so.
  - **On the server, to replace its data with a backup:** first choose the backup to restore, the
    last one from before the problem (`ls ~/yalfan-backups`; the names are times in UTC). If the
    server still runs, take a backup by hand (above) and `backup-pull.ps1` as a way back; that one
    is the newest now, and it is not the one to restore. Then on the server, in `/opt/yalfan`,
    `docker compose down` and `docker volume rm yalfan_db-data`, which **deletes the database
    for good**. (The bags' photos are files in a volume of their own, `yalfan_photos`, which stays:
    never remove it with the database, since the restore sends up only the photos it lacks.) First
    pull the backups (`backup-pull.ps1`), so the photos' copies here are the newest. Then here, in
    Git Bash, `./scripts/restore.ps1 -Server yalfan -Backup <name>` (the name is required): it starts
    the database, restores into it, compares the rows, runs the migrations, reads the IBANs with the
    server's own key and only then starts the stack, so a wrong key never goes live; then it gives
    back the photos (below). Then the check (above).
  - **The photos** (ADR 0075): after the database, and on the server once the stack runs, so the office
    works while they go, the restore gives back each photo the database uses whose folder is missing,
    never one taken off and never over one there: each copy here checked against its manifest,
    decrypted here (gpg asks once), and sent with the others in one stream, checked again there and put
    in place whole. On the server at most 1500 MB a run (`-PhotoLimitMB`), since uploads are capped at
    2 GB a day. The photos still missing are named under `Photos still missing`, with why, and the run
    then fails, the database staying restored: for `no backup here`, pull the backups again; for those
    left past the limit, the next day; then `./scripts/restore.ps1 -Server yalfan -Photos`, which gives
    back the photos alone and sends only those still missing.
    gpg's agent keeps the passphrase two hours at most: a longer run asks for it again in the middle,
    and after three failures in a row it stops, the photos sent staying.
  - **A photo lost while the database is whole** (the check names it, from `photos/status`): first
    ask the office whether that photo was being taken off (its id is in its address,
    `/photos/<id>/...`): taking one off deletes its files before its row is saved, so one whose
    taking off failed half way looks lost; if so, take it off again in the panel instead. Otherwise
    here, `./scripts/backup-pull.ps1`, then `./scripts/restore.ps1 -Server yalfan -Photos`. No
    database is touched. The API says such a photo too, as it starts and once a day
    (`docker compose logs api | grep "folder is missing"`; ADR 0083).
  - **Photos no page shows** (ADR 0083): as it starts and once a day the API removes the photos'
    folders the database does not use, once they are a day old. **So a backup older than some photos,
    once restored, loses their folders**, those a day old as soon as the API starts: pull the backups
    before (above), and was it the wrong backup, restoring the right one gives them back from the
    copies here. When more there are not in use than are, or more than ten, it removes none but those left half made, and warns,
    `none removed, since this database may not be the one of these photos`. First find out why: after a
    restore not finished, or of the wrong backup, finish it or restore the right one, and the warning
    stops by itself. After an older backup restored on purpose they are the photos put in since it,
    which the office puts in again; then remove them by hand, at an hour nobody is putting photos in,
    on the server in `/opt/yalfan`:
    ```
    docker compose exec -T db psql -qAt -v ON_ERROR_STOP=1 -U yalfan -d yalfan -c "SELECT id FROM product_photos WHERE removed_at IS NULL UNION ALL SELECT id FROM store_page_photos WHERE removed_at IS NULL" | LC_ALL=C sort > /tmp/photos-used
    docker compose exec -T api ls /photos | grep -E '^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$' | LC_ALL=C sort > /tmp/photos-there
    wc -l /tmp/photos-used /tmp/photos-there
    LC_ALL=C comm -13 /tmp/photos-used /tmp/photos-there
    ```
    The last lists the ones not in use, photos' folders alone; were `photos-used` empty, it would list
    every photo, so stop there. Each of them: `docker compose exec -T api rm -r /photos/<id>`.
  - **On a new server:** part 1 from step 1, keeping the old IBAN key as step 13 says before the
    first deploy; then empty its database and restore as above, naming the backup.
  - **After a break-in on the server**, restore only a backup this machine pulled before it: the
    server can write a backup of its own making (the public key is public), and `backup-pull.ps1`
    never replaces a copy it already holds, so the copies from before are as they were.
  - The dump is uploaded to the server, so a restore there costs its size from the day's 2 GB, and
    the photos theirs: about 1 MB a photo sent through a messenger, 5 to 8 MB one at a camera's size.
  - Restore with the release that made the backup or a newer one (its migrations then run): a
    backup restored into an older release than made it is not caught, and that API would meet
    tables it does not know.
  - The server must run 3.3b or newer, and 11.4l or newer for the photos: an older release has no
    restore service, or no `restore-photos`, and the script says so.
- **Renewal:** the server is paid until about 1406/09/16; the renewal belongs in the developer's
  calendar, because an expired server stops the office. Ask ParsPack before then how a mid-year
  resize is billed.

## Part 3 — Why it is so

### The machine

- 2 vCPU, 3.8 GiB RAM usable, 58 GB ext4 root disk. The disk is smaller than the planned 80 GB.
  Enough until Phase 11: business data stays at a few GB; product images come with the store. The store went on
  this machine as it is (11.2d), its need to be read there before a larger plan is paid for (ADR 0062 point 21).
- Paid for one year from 1405/09/16: a fixed plan, not pay-per-use, so an empty wallet cannot stop
  it.
- **Traffic is capped at 2 GB a day** (told by ParsPack's support, 1405/09/18): the plan bought
  is a cloud server, by mistake, and the cap is its only difference from a VPS; support says it
  counts only the uploads to the server, not what leaves it (the developer had asked). So a deploy
  sends only the layers the server lacks (3.1d), a few MB, where a whole file was 295 MB; a backup
  copied off the server (3.3) costs nothing of it, while a dump uploaded for a restore does.
- Host timezone `Asia/Tehran`. It affects only the host's own logs and timers: the application
  stores UTC and never reads the server's zone (ADR 0005), so it is not to be "fixed".

### Access

- **The ParsPack account is the master key.** Whoever is logged into the panel can open the
  server's console, reinstall it or copy its disk. The developer reaches the panel through his
  Google account, which has 2-Step Verification on (confirmed by the developer on 1405/09/18).
- **`00-hardening.conf` is named `00-`** because sshd keeps the first value it reads for each
  setting, so it wins over the image's own drop-ins (such as `50-cloud-init.conf`).
- **Root has neither a key nor a password** (step 6, done 1405/09/18 in task 3.2; until then
  root still had ParsPack's password and the setup key). Root over ssh was already refused; the
  key would have given root without the sudo password had a later change turned root login back
  on, and the password opened the panel's console as root, past every ssh setting. Root is
  reached only through `yalfan` and its password, so that password is kept safe.
- **The `docker` group is equivalent to root**, like `sudo`: only `yalfan` is in either, and the
  check fails if anyone else is.
- No passwordless sudo, even for a while: a forgotten one gives root to whoever reaches the
  account. So the steps that need root are the developer's, typed in his own session.

### The firewall and Docker

- **Docker bypasses ufw.** A port a container publishes is public whatever ufw says. Only the
  reverse proxy publishes ports (80, 443); PostgreSQL and the API get no `ports:`. The production
  compose publishes only the proxy's ports, the local stack check fails if another service
  publishes one, and the server check fails if anything but 22, 80 and 443 listens beyond the
  loopback addresses.
- 80 and 443 were proven reachable from abroad when Let's Encrypt validated the first certificate
  (1405/09/18).

### fail2ban, updates, swap

- fail2ban reads sshd's log from the journal (`backend = systemd`); five failures in ten minutes
  ban for an hour, longer for a repeat (`bantime.increment`). Keys only already stops guessing; it
  keeps the noise and the log small.
- Security updates install daily, from the provider's mirror; automatic reboot is off, because a
  reboot in working hours stops the office. The deploy and the check say when one is waiting.
- 2 GB swap with `swappiness=10`: RAM is the binding limit (13.1); a spike should mean slowness,
  not the OOM killer stopping PostgreSQL.

### DNS

- The personal site's domains (ADR 0078) are zones of their own, their records pointing to the same address by
  the same rules: no AAAA, the CDN switch off.
- `@` is the store's (ADR 0062), since 11.2d; before that it stood empty, there only because ParsPack
  refuses a zone without one. Caddy answers only for `@`, `www`, `panel`, `app` and the personal site's names; any other
  name led here gets no certificate and no page (checked by `stack-check.ps1`, with a made-up one).
- `app` is a name of its own rather than a path under `panel`, because the contractors' app is a
  second site with its own door to the API, cookies and manifest (ADR 0046, ADR 0052); it is a
  second A record to the same address, no new machine and no new port.
- No AAAA: the server has no public IPv6 address (1405/09/18). If it gets one, the AAAA waits
  until the API is proven to log IPv6 visitors' own addresses (ADR 0008 points 23 and 29), and until the
  store counts one by its /64 as the API does (`web/store/src/security/visitor.ts`), or its limits would hold nobody; Let's
  Encrypt prefers IPv6 when an AAAA exists, so an unproven path would also stop the certificate.
  No wildcard: a forgotten one sends every made-up name to the server.
- `www` leads to `@` (ADR 0097), since some people type it: a browser that found nothing there would say the store
  does not exist.
- **The CDN switch stays off on every record.** Behind the CDN, ParsPack would end TLS and see
  the login codes and tokens in clear, and every visitor would reach the API with the CDN's
  address, so one stranger's ten wrong tries would lock the whole office out of login. The panel
  is small and its files are cached by browsers; whether the store goes behind a CDN is decided in
  Phase 11.
- TTL 5 minutes only while records may still be wrong; raised to an hour once the server has run
  a few weeks unchanged.

### Docker from Ubuntu's packages

`docker.io` and `docker-compose-v2` from Ubuntu, through the provider's mirror; not Docker's own
repository: `download.docker.com` answered the server with `403` on 1405/09/18 (Docker refuses
Iranian addresses). Ubuntu's packages also get their security fixes through the daily updates.
Docker Hub is out of reach the same way, which changes nothing: the server never pulls an image
(ADR 0008 point 18).

### The settings

`deploy/new-env.sh` makes every password and key on the server from `/dev/urandom`; nothing is
printed or copied off, and the development keys are never reused, because they sit on the
developer's machine and in its logs. The script fills `deploy/.env.example` line by line, so a
setting added there reaches a new server, and the local stack check makes its own `.env` with the
same script on every push, so CI proves it still fills what the compose needs (ADR 0008 point 41).
The server running today got its `.env` from an earlier script of 3.1c, with the same keys and
formats. A copy of `IBAN_ENCRYPTION_KEY` lives in the developer's password manager, not next to the
backups (step 13, task 3.3b): losing it loses every stored IBAN, and a restore here proves the copy.

### Snapshots

**No provider snapshot is taken for now** (decided by the developer on 1405/09/18, task 3.2):
ParsPack charges too much for them, and the way back from a broken server is this runbook and the
backups of 3.3, which hold what the workshop enters since 11.2d (ADR 0062 point 23). Whether a snapshot is worth its price is asked again after go-live, if a real
need appears.

### Backups

The whole reasoning is ADR 0045; in short:
- **Encrypted for a key only the developer holds**, because the copies go to his machine, later
  the office laptop and a flash drive. The server holds only the public half: it writes backups
  and can never read one.
- **The dump is never written to the server's disk unencrypted**: it waits in the container's
  `/tmp`, which is in memory, until gpg has encrypted it (memory can be swapped out, as the
  database's own pages can).
- **Pulled off the server, never pushed from it**, so the server holds nothing that reaches the
  copies, and a break-in there cannot delete them. A download costs nothing of the daily cap.
- **A systemd timer, not cron**, because a night missed while the server was off is caught up when
  it is back, and the last run's result is readable without root, so the check sees it.
- **The units are installed with sudo**, so they are the developer's step; the check compares them
  with the repository's.
- **A restore goes only into an empty database** (3.3b), and emptying one is a person's own step,
  so no mistyped command can write an old backup over the day's work.
- **A backup is decrypted only here**, where the private half is, and streamed to the database
  through memory; the server never holds a key that opens a backup, not even during a restore.
- **Proven by reading the IBANs back**, because a restored database whose key is lost looks whole
  and pays nobody.
- **The photos in the same run, each once** (ADR 0074), because a photo never changes; encrypted
  like the dumps, since an original says where it was taken. **A second copy on the server**,
  because a mistake such as `docker compose down --volumes` takes the volume and not the backups'
  folder; a lost disk takes both, which the copies here answer.
- **The photos given back by the restore** (ADR 0075), from the copies here, since only this machine
  can decrypt them: only the ones the database uses whose folder is missing, so a photo taken off at
  someone's request never comes back and a run can be repeated at no cost; written by the API's own
  image, so the files are the API's to delete later; the database first, so the office never waits
  on the photos' upload.

### Lessons from the developer's other server at ParsPack

- From an Iranian data centre, international access (Docker Hub, GitHub, foreign APIs) can drop
  during national internet disruptions. A deploy must not depend on it: images are built on the
  developer's machine and shipped with `docker save` / `docker load`.
- For an `.ir` domain, the name servers recorded at IRNIC must be the ones actually serving the
  zone. Check DNS only through a public resolver over HTTPS; asking the name servers directly
  from a home connection gave misleading answers.
- Keep any CDN proxy off unless the API is configured to trust it, or every visitor shows up with
  the CDN's IP.

## Still to do

- The unattended copy off the server (3.3c), before real data goes on.
- A restore drill here every month or so, once real data is on the server, so the passphrase, the
  key copy and the steps stay known.
- Raise the DNS records' TTL from 5 minutes to an hour once the server has run a few weeks
  unchanged.
