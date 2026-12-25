# ADR 0045 — Backups: an encrypted nightly dump on the server, pulled off it

- Status: accepted
- Date: 2026-12-09 (1405/09/18)
- Written in: roadmap task 3.3 (the nightly backup on the server and its copy off it); points 24
  to 37 in task 3.3b (the restore, 1405/09/18); the unattended copy off the server is task 3.3c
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
before real data goes on. *(Ended for the store's content by ADR 0062 point 23, 1405/10/04: kept from the
release that brings the store on.)*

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

### The restore (task 3.3b)

The plan was accepted on 1405/09/18 («ادامه بده»); the developer let the assistant run the steps,
except typing the private key's passphrase and keeping the IBAN key's copy, which stay his.

24. **Only into an empty database.** The restore refuses a database holding any table, sequence or
    view, in any schema, and one without `yalfan_app`, to which the dump grants its rights (ADR
    0008 point 5); there is no switch to replace data. Emptying a database is a person's own step
    (`docker compose down`, `docker volume rm yalfan_db-data`; docs/server.md, part 2). Why: a
    restore over a live database would silently erase every entry made since the backup, and a
    second command typed on purpose is the only guard a tired person cannot skip by habit.
25. **Decrypted where the private half is, and streamed.** `scripts/restore.ps1` runs on the
    developer's machine: gpg decrypts there (asking for the passphrase), and the plaintext goes
    through the script's memory, a buffer at a time, into the restore service's standard input,
    through ssh for the server; the service holds it in its `/tmp`, in memory. It is never
    written to a file on either machine. Why: the server must never hold a key that opens a
    backup (point 2), not even for the length of a restore. The upload counts against the server's
    2 GB daily cap: a few MB now.
26. **A one-shot `restore` service in the compose, from the database image**, behind a profile,
    like the backup (point 6): `pg_restore` is the server's own version, and nothing else is
    shipped. The data network only, read-only, no capabilities, `/tmp` in memory, as the image's
    `postgres` user (nothing is written outside `/tmp`), connecting as the table owner, because
    the restore creates the tables and owns them as the migrations would. `--check` only says
    whether the database can take a restore; the script asks it first, so a full database is
    refused before the passphrase is asked for or anything is uploaded.
27. **Checked against the manifest twice:** the encrypted file before it is decrypted
    (`file.sha256`), and the plaintext in the service before `pg_restore` (`dump.sha256`), so a
    copy damaged or changed anywhere on the way is refused.
28. **In one transaction** (`--single-transaction`, which stops at the first error), so a restore
    that fails half way leaves the database as empty as it was, and can simply be run again.
29. **Every table's rows are compared with the manifest**, before the migrations, which may add
    rows of their own: the counts the backup took from the dump itself (point 10).
30. **The migrations run after it**, so a backup from an older release is brought up to the
    release's schema: the migrate step alone, here and on the server, where the stack starts only
    after the IBANs read (point 34). A backup restored into a release older than the one that made it
    is not caught: releases are commits, which have no order, and telling would need a command of
    its own. The runbook says to restore with the backup's release or a newer one.
31. **The API's `check-ibans` command** reads every stored IBAN with the configured key and prints
    only how many opened, column by column; one that does not open, or opens to something whose
    check digits are wrong, fails it. The columns come from the model by type, as the encryption
    finds them (ADR 0019), so a table that gets an IBAN later is read too. Each value is read as
    text and opened on its own, outside EF's value converter: one bad value is then counted rather
    than stopping the read, and the cipher is the one the command was given, never one held by an
    EF model built once for the process. It runs in a one-shot `check-ibans` service of its own,
    from the API's image, as `yalfan_app`, which reads enough, on the data network alone
    (`docker compose --profile restore run --rm -T check-ibans`). Why its own service and not
    `run api`: it needs neither the proxy nor the internet, and the `api` service's proxy network
    has a fixed subnet, which a second stack on the same machine cannot take (the stack check's
    restore found it). Why a command and not a query in the script: only the API holds the cipher.
    **With no IBAN stored it proves nothing**, since any well-formed key reads none of nothing: it
    then warns, and the script says `the key is NOT proven` instead of failing the restore, which
    did succeed (found by the review).
32. **On this machine: a throwaway stack**, the project `yalfan-restore` from `deploy/compose.yml`
    and the images of the release that made the backup, with a `.env` of fresh passwords made by
    `deploy/new-env.sh`. The IBAN key is typed unseen (the copy in the password manager) and held
    only in the script's environment, which compose reads before the `.env`; the script never
    writes it to a file, so it never sits next to the backups (docs/ARCHITECTURE.md 12). Docker
    itself keeps it in the settings of the `check-ibans` container for the seconds that container
    lives (`--rm`), as it keeps the server's in the API's container (found by the review). Removed at the end
    unless `-Keep`; a kept one is used by the next run, which refuses it as not empty. Why not the
    development database: it has one user and no `yalfan_app`, so the dump's grants would fail,
    and the point is to prove the server's setup.
33. **The copy of `IBAN_ENCRYPTION_KEY` is in the developer's password manager**, read off the
    server's `.env` by the developer himself (docs/server.md, step 13), never by an assistant (a
    key printed in its session is in the transcript; CLAUDE.md says so too) and never next to the
    backups; a new entry labelled with the server and the date, never written over an older one. A
    restore here proves the copy, once at least one IBAN is stored: they read only with the
    server's key. A new server for a restore gets the old key in its `.env` before its first
    deploy, because the one `new-env.sh` makes reads none of the IBANs in the backups, and its new
    key is never copied: over the old copy it would lose every IBAN in every backup. The runbook
    puts that warning before the copy step, which on such a server would otherwise be followed
    first (found by the review).
34. **On the server: its own stack**, `.env` and key, and **the backup always named**
    (`-Backup`): the newest copy is often the backup taken just before, of the very data being
    undone, or of a new server's empty database (found by the review). The script starts the
    database, which on a fresh volume creates `yalfan_app` first (ADR 0008 point 17), restores,
    compares, runs the migrate step, reads the IBANs, and only then starts the stack, so a wrong key
    never goes live, where it could read no IBAN and would seal new ones under itself (found by the
    review). A release older than 3.3b has no restore service, and the script says so. **After a
    break-in, only a backup pulled before it is trusted:** the server can write a backup of its own
    making, since the public key is public and the manifests are not signed (a signing key on the
    server would be the intruder's too), and restoring runs it as the table owner, the database's
    superuser. `backup-pull.ps1` never replaces a copy it already holds, so the copies pulled
    before are as they were; the runbook says to restore one of them.
35. **Timed:** each step and the whole are printed. The restore's own time runs from the first
    decrypted byte, so the time spent typing the passphrase is not counted.
36. **Checked on every push** (the stack check, CI's stack job): `restore.ps1` itself restores the
    backup the backup checks left into a second stack, `yalfan-check-restore`, decrypted on the
    machine running the check with the run's private half, in a gpg home of its own. A manifest
    whose plaintext SHA-256 is wrong is refused and nothing is restored; the backup itself is
    restored, its rows match, the migrations run and a contractor's IBAN reads back with its key;
    a second restore into the full database is refused before anything is decrypted; and
    `check-ibans` in the first stack, whose key was made fresh for the run, reads none. That IBAN
    is sealed beforehand with a key used for nothing else, because Windows PowerShell has no
    AES-GCM to seal one during the run; a change to the stored format would fail this check, as it
    should. About half a minute more per full check.
37. **Found while building:** Windows PowerShell's .NET writes the console's input encoding's
    preamble into a child process's standard input when it starts it, so with a UTF-8 console the
    dump arrived with a BOM in front, and the service refused it for its SHA-256 (the stack check
    found it; that check is why nothing was restored). The script starts the process with an
    encoding without one. And Git's gpg, an MSYS program, takes `D:\x` and even `D:/x` in
    `--homedir` for relative paths: only `/d/x` names the folder. And on the server's first try
    the ssh connection, opened while gpg waited for the passphrase, was closed by the server after
    twenty idle minutes, so nothing was restored: the connection now opens only once gpg has given
    its first decrypted bytes, and ssh sends a keepalive every half minute while a long restore
    or migration prints nothing.

## Consequences

- Every server check fails until the units are installed and a first backup exists; that is part
  of this task (docs/server.md, step 15).
- A change to the units in `deploy/systemd` needs the developer's sudo to reach the server; the
  check fails until it does.
- A new key pair means a new database image; backups made before it still need the old private
  half, so it is kept.
- Losing the private half loses every backup made for it; losing the IBAN key loses the IBANs inside
  them (3.3b keeps a copy of that key, and a restore here proves it).
- A restore needs the developer's machine, or another holding the private half: the server cannot
  restore by itself, by design (point 25).
- The server cannot be restored over its own data: a person empties it first (point 24).
- Product images (Phase 11) are not in the database; their backup is decided with them.
  *Decided by ADR 0074 (task 11.4e):* the same nightly run backs up each photo once, encrypted for the
  same key, into `photos` beside the dumps, and `backup-pull.ps1` copies them with the backups.
- A full local check takes about half a minute longer.
