# ADR 0045 — Backups: an encrypted nightly dump on the server, pulled off it

- Status: accepted
- Date: 2026-12-09 (1405/09/18)
- Written in: roadmap task 3.3 (the nightly backup on the server and its copy off it); the
  restore is task 3.3b, the unattended copy off the server task 3.3c
- Builds on: ADR 0008 (the production stack, its two database roles, the server and its checks),
  ADR 0019 (IBANs encrypted with a key kept apart from the backups), docs/ARCHITECTURE.md 12
  (backups) and 13 (around the server)

## Context

The data is financial: sixty people's pay and accounts. docs/ARCHITECTURE.md asks for a nightly
dump, copied off the server, with a restore tested before go-live, and for the IBAN key to be kept
off the server but never next to the dumps. The server is a ParsPack cloud server whose uploads are
capped at 2 GB a day, while what leaves it is not counted (docs/server.md); no provider snapshot is
taken (ADR 0008 point 44), so the backups are the only way back once real data is on it. Until the
developer says otherwise it holds test data only (ADR 0008 point 3), and all of 3.3 must be done
before real data goes on.

Seen on the server on 1405/09/18, before planning: gpg 2.4.8 and systemd 259 on the host, gpg
2.4.7 in the `postgres:18` image, Git for Windows' gpg 2.4.9 (with a Windows pinentry) on the
developer's machine; 51 GB free; a 9 MB database with no contractor yet.

The plan was accepted on 1405/09/18 («اره بریم برای انجامش»), with the split and the encryption
below.

## Decision

### The task

1. **Split before building into three tasks:** 3.3 takes the backup (on the server, nightly,
   checked, and copied off it by hand); 3.3b gives it back (the restore script, the IBANs read
   back, the restore timed); 3.3c copies it off the server unattended. Why: three parts that each
   need their own proof, and one diff for all three would make a review as large as 1.6.5's.
   3.3c waits for its machine to be chosen: the office laptop (O.4) is not bought yet.

### Encrypted, with a key only the developer holds

2. **Every backup is encrypted with gpg, with the public half of a key pair whose private half
   only the developer holds** (his choice, 1405/09/18). Why: the copies go to his machine, later to
   the office laptop and a flash drive (docs/ARCHITECTURE.md 13), and a lost flash drive would
   otherwise give away every worker's name, number and pay; the IBANs inside are encrypted already
   (ADR 0019), the rest is not. The server holds only the public half, so it can write a backup and
   never read one, and a break-in there finds nothing in the backups it could not read in the
   database itself.
3. **gpg rather than another tool**, because it is already on all three machines that touch a
   backup: the database image, the developer's Git Bash, and the server. Nothing is installed.
4. **The private half and its passphrase live in the developer's password manager, never next to
   the backups**, like the copy of the IBAN key that 3.3b adds. Losing the private half loses every
   backup encrypted for it, as losing the IBAN key loses every stored IBAN. The key pair was made
   by the developer in his own terminal on 1405/09/18, so its passphrase never passed through an
   assistant: ed25519 with a cv25519 encryption subkey, no expiry, user id `Yalfan backups`,
   fingerprint `5370 E728 9FAF 3738 FF92 5DAC 6017 4C80 1B0E 66B7`. No expiry, because a key that
   expires stops the nightly backup on a date nobody remembers; it is replaced only if its private
   half is lost or seen. If it ever is, the old private half is kept as long as any backup made for
   it is: each manifest names the key that opens it (`key=`).
   **The private half also stays in the gpg keyring of the developer's own machine**, which also
   holds the pulled copies (found by the review): `-Verify` and 3.3b's restore need it there. So a
   stolen laptop holds both, the key locked only by its passphrase, which is long, random and kept
   in the password manager alone; and the copies there hold nothing the developer's own panel login
   does not already reach. The office laptop and the flash drive (3.3c) never hold the private half.
5. **The public half is in the repository, `deploy/db/backup-key.asc`, and baked into the
   database image** (`/etc/yalfan/backup-key.asc`). Why in the image: the server then holds only
   the images, `compose.yml` and `.env` (ADR 0008 point 17), plus the backups; a key change is a
   new image, visible in git, and reaches the server with the next deploy. **Its fingerprint is
   written beside it, in `deploy/db/backup-key.fingerprint`**, and changed in the same commit as a
   new key: the stack check compares the key baked into the image with it, the server check
   compares the newest backup's `key=` with it, and the pull reports a new backup made for another
   key. Why: the stack check's backups use a key made for the run, so a wrong export or a test key
   in `backup-key.asc` would otherwise reach the server unseen, and every night's backup would be
   made for a key nobody holds (found by the review).

### Taking the backup

6. **A one-shot `backup` service in `deploy/compose.yml`, from the database image**, behind a
   profile so `up` never starts it. Why the database image: its `pg_dump` is always the server's own
   version, and nothing new has to be shipped. It runs on the `data` network only, which has no way
   out, read-only, without capabilities, with `/tmp` in memory.
7. **It connects as the table owner, as the migrate step does**, because only the owner reads every
   table, the migrations' history included (`yalfan_app` has no rights on it, ADR 0008 point 4). A
   third, read-only role was weighed and left out: another password to make and keep, while whoever
   starts a backup is in the `docker` group, which is root by another name (docs/server.md).
8. **What `deploy/db/backup.sh` does:** `pg_dump` in its custom format (compressed, and listed and
   restored table by table by `pg_restore`) into `/tmp`, in memory, so the plaintext is never
   written to a file on disk (its pages can still be swapped out, as the database's own can, and
   those are plaintext on the same disk anyway);
   then gpg encrypts it for the public key; the encrypted file and a manifest go into the backups'
   directory, each under a hidden part name and then renamed, the dump first and the manifest last.
   A dump without a manifest is unfinished: it is never pulled, and the next run deletes it, with
   any part left by a run that stopped half way. One run at a time (`flock`), and a name already
   taken is refused rather than overwritten.
9. **Named by the dump's time in UTC, to the second** (`yalfan-20261209T233000Z`), so the names sort
   by time and say the zone they are in.
10. **The manifest says what is inside, in plain text and without personal data:** the backup's
    name and time, the release that made it (`YALFAN_TAG`), the database's version, the newest
    migration, the key's fingerprint, the encrypted file's size and SHA-256, the plaintext dump's
    SHA-256, and the rows of each table. **The rows are counted from the dump itself**, from
    `pg_restore --data-only`, rather than asked of the database, so a row written while the dump
    ran cannot make the two disagree. In COPY's text format each row is one line (a newline inside a
    value is written `\n`) and a table's rows end with a line holding only `\.`, which no row can
    be (a backslash inside a value is written `\\`); tried on rows holding a newline, a tab, `\.`
    and a trailing backslash. 3.3b compares a restored database with these counts.
11. **Fourteen are kept on the server** (`BACKUP_KEEP`), the oldest deleted manifest first, so a
    half-deleted backup is never taken for a finished one. Why fourteen: they are a few MB on a
    58 GB disk, and two weeks is long enough to notice a mistake; the copies off the server are the
    long memory.
12. **The backups' directory is `/opt/yalfan/backups`, mode 700, made by hand** (docs/server.md,
    step 15), and the compose refuses to start a backup without it (`create_host_path: false`),
    because Docker would otherwise make it owned by root, where yalfan cannot write. **The
    container writes as the directory's owner** (`--user` with yalfan's ids), so the files are
    yalfan's, mode 600, and the pull reads them as yalfan.
13. **Found while building:** `COPY --chmod=644` gave the folder it created, `/etc/yalfan`, mode 644
    as well, so nobody but root could enter it, and the backup, which runs as yalfan, found no key.
    The Dockerfile makes the folder first. The local stack check found it, because it runs the
    backup as a user that is not root, as the server does.

### The schedule

14. **A systemd timer, `yalfan-backup.timer`, at 03:00 Tehran time, with `Persistent=true`**, which
    starts `yalfan-backup.service`, a one-shot unit running the compose line as yalfan in
    `/opt/yalfan`. Why systemd and not cron: a night missed while the server was off is caught up as
    soon as it is back on; the last run's result is readable without root, so the server check can
    see it; the output goes to the journal (`journalctl -u yalfan-backup`). Why 03:00: nobody works.
15. **The units are in the repository (`deploy/systemd`) and installed by hand with sudo**, because
    steps that need root are the developer's (docs/server.md, part 3). The server check compares the
    installed copies with the repository's, so a change made here and not copied there shows. The
    folder was first `deploy/backup`, which git ignored: the `.gitignore` template's `Backup*/`
    matches it on Windows, where git ignores case, and no check reads the files from a fresh clone
    (found by the review). `deploy/backups/`, where a backup run from the repository would land, is
    ignored by a line of its own.
16. **A backup by hand is the same compose line, without sudo**, run in `/opt/yalfan`. It is the
    step before anything risky on the server, such as a release whose migration would need a restore
    to undo (docs/server.md, part 2).

### The copy off the server

17. **Pulled, not pushed: `scripts/backup-pull.ps1`**, run on the machine that keeps the copies,
    with the key in the agent. Why pulled: the server then holds nothing that reaches the copies, so
    a break-in there cannot delete them. A download costs nothing of the server's 2 GB daily cap.
18. **What it does:** it lists the server's finished backups (those with a manifest), copies each
    one this machine lacks with sftp under hidden part names, checks the dump against its
    manifest's SHA-256, and only then gives both their names, the manifest last; a copy that broke
    off is copied again next time instead of being taken for a backup. Nothing is deleted, here or
    there. **With `-Verify` it decrypts the newest one** with the private key, gpg asking for its
    passphrase, and compares the plaintext's SHA-256 with the manifest; the plaintext only passes
    through memory.
19. **By hand until 3.3c.** The copies go to `yalfan-backups` in the developer's home folder by
    default, outside the repository, so no clean of the working tree takes them.

### Checked

20. **The local stack check takes backups on every full check and every push** (CI's stack job),
    the way the server's timer does, with a key pair made for the run in place of the one baked into
    the image: a backup writes its dump and manifest, both mode 600 (read on Linux); a second one,
    keeping one, leaves only itself; the newest opens with the run's private half, and its hashes,
    its tables and its release match the manifest; the rows the manifest counted are the rows the
    database holds, table by table, a table seeded first with rows that read like the dump's own
    format included (a newline, a tab, a lone `\.`, a trailing backslash, a NULL, and a row that
    looks like a table's `COPY` header, which the count first took for one: found by the review).
    Before them, the key baked into the image is checked: one public key, able to encrypt, with the
    expected fingerprint (point 5). Docker Desktop lets only uid 1000 write to a Windows folder
    (root without its capabilities and any other uid were refused), so on Windows the backup runs as
    1000; on Linux as the runner's own user, as on the server.
21. **The server check (`stack-check.ps1 -Server`) reads the backups too:** the timer runs and
    starts on boot, and its last run since boot succeeded; the installed units are the
    repository's; the newest backup is less than 26 hours old and its dump matches its manifest; it
    was made for the expected key (point 5); the directory is 700 and the newest backup's files 600,
    all yalfan's. Until 14.3's alerts, this is how a stopped backup shows. systemd reports
    `success` for a unit that has not run since boot, so a run that failed before a reboot would
    read as one; a unit that has not run since boot is said so, and the age of the newest backup
    speaks for it (found by the review).
22. **The journal as yalfan shows the backup's own lines**, its errors included, because the service
    runs as yalfan; systemd's own lines about the unit need sudo (seen on the server, 1405/09/18).
    So the runbook reads it with `journalctl -q -u yalfan-backup`, and the check reads the unit's
    result from `systemctl show`, which needs no root.
23. **Rolling back past 3.3** runs a release with no backup in its images or its compose, so the
    nightly backup fails until a newer release is deployed again; the check says so (found by the
    review).

## Consequences

- Every server check fails until the units are installed and a first backup exists; that is part
  of this task (docs/server.md, step 15).
- A change to the units in `deploy/systemd` needs the developer's sudo to reach the server; the
  check fails until it does.
- A new key pair means a new database image; backups made before it still need the old private
  half, so it is kept.
- Losing the private half loses every backup made for it; losing the IBAN key loses the IBANs inside
  them (3.3b keeps a copy of that key).
- Product images (Phase 11) are not in the database; their backup is decided with them.
- A full local check takes about half a minute longer.
