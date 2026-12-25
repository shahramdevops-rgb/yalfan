# ADR 0074 — The photos' backup: each photo once, encrypted, by the nightly run, kept on the server while a backup there names it, pulled with the backups

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.4e (the restore of the photos is 11.4l, the files with no row 11.4m)
- Builds on: ADR 0045 (the nightly backup, its key, its pull and its checks), ADR 0067 (the photos: a
  folder per photo, outside the database, never changed), ADR 0008 (the stack, its volumes and users)

## Context

The nightly backup holds the database alone (ADR 0045), and the bags' photos are files in a volume of their
own (ADR 0067): a folder per photo, named by its id, holding the file as it was sent and twelve copies made
from it. Nothing copies them, so a volume removed by mistake (`docker compose down --volumes` takes it with
the database's) or a lost disk loses every photo, and the workshop's own are about to go on the server, put
in by the developer and then by the workshop itself (docs/ROADMAP.md, 11.4e).

Measured on the photos in this machine's development folder, 1405/10/03: a photo sent through a messenger
(at most 1280 pixels) is about 113 KB, its folder with the copies about 1 MB; a photo at a camera's size
would be 5 to 8 MB with them. The server's disk is 58 GB, 12% used (task 3.9b).

The plan was accepted on 1405/10/03 («بساز»), with its split and the two proposals asked in it: a photo
taken off stays in the developer's encrypted copies, and the server keeps a second copy of each photo.

## Decision

### The task

1. **Split before building into three tasks:** 11.4e takes the backup (on the server, nightly, checked)
   and its copy off the server; 11.4l gives the photos back in a restore; 11.4m removes the files with no
   row. Why: as for 3.3 and 3.3b, each needs its own proof, and the three together would be a session as
   large as 1.6.5's. 11.4e and 11.4l come before the workshop's own photos go on the server; 11.4m whenever,
   since such files come only from a server stopped dead while a photo was made.

### Taken by the nightly run

2. **The same service and the same run as the database's, after it** (`deploy/db/backup.sh`): once the
   dump and its manifest are in place, each photo not backed up yet is. Why the same run: the systemd units
   do not change, so nothing needs the developer's sudo; a photo that cannot be read fails the night's run,
   which the server check already reads (ADR 0045 point 21); and the photos are taken the same night as
   the rows that name them. Why after: a photo that cannot be read never costs the night's dump.
3. **The photos' volume is mounted read only** in the backup's service. The API makes its files readable
   by any user (its umask), so the backups' owner reads them; the stack check backs up a photo the API
   itself made (`check-photos --keep`), so a change there would show on every push.
4. **Each photo once.** A photo never changes: another photo is another id (ADR 0067). So a night costs
   only the photos made since the last one, and a backup's name is its photo's id. It is made again only
   when its manifest names another key than the night's, or its file has another size than its manifest
   says: after a new key pair every photo is then made for it on the next night, rather than none ever
   again, and a file the disk cut short is replaced (both found by the review).
5. **A finished photo only:** a folder whose name is an id alone. One being made is `<id>.making` until it
   is moved into place whole (ADR 0067 point 11), so a backup never takes one half made. The folders are
   listed into a file, so a volume that cannot be read fails the run instead of looking empty.
6. **The whole folder, not only the file as it was sent.** Why: given back, it is a copy; with the
   original alone each copy would be made again by libvips, 3 to 5 seconds a photo on the server's two
   cores (ADR 0067 point 16), and a copy made again by another libvips could differ from the one browsers
   keep for a year at its address. The cost: a messenger's photo's copies weigh about eight
   times its original, so its backup is about 1 MB where the original alone would be about 113 KB.
7. **Encrypted for the same key as the dumps**, the one whose private half only the developer holds (ADR
   0045 points 2 to 5). Why encrypted, when the photos are made to be public: the original carries where a
   phone took it and is never served (ADR 0067 point 14), the photos of a model not in the store are not
   public yet, and the copies go to the developer's machine, later a laptop and a flash drive. Why the same
   key: no new secret, and one passphrase opens every backup. `--compress-algo none`, since JPEG and AVIF
   are compressed already.
8. **The plaintext is never written to a file:** tar streams the folder straight into gpg. Only the
   encrypted file is written, under a hidden part name, then renamed.
9. **Beside each, a manifest of its own, written last,** both forced to the disk before they are named: `photos/<id>.tar.gpg` and `photos/<id>.manifest`,
   which says the photo, when it was taken, the key it was made for, how many files the folder held, the
   encrypted file's size and SHA-256, and the tar's own SHA-256, taken on its way to gpg, for the restore
   to check what it decrypts (as `dump.sha256`, ADR 0045 point 27). A photo without its manifest is
   unfinished: never pulled, and deleted by the next run, as a dump is. One manifest each rather than one
   list of them all: a run that stops half way leaves at most one unfinished photo, and nothing is
   rewritten but a photo made again (point 4), its old manifest removed first. Each value written is
   checked first: a count, a size or a SHA-256 that is not one fails the run rather than a manifest
   that would mislead the pull.
10. **A photo taken off while it is read** (its folder deleted by the API, ADR 0067 point 20) is skipped:
    there is nothing left to keep. Any other failure to read one fails the run, naming it; the stack check
    makes one the backup cannot read and expects that.

### Kept on the server

11. **The server keeps a second copy of each photo**, encrypted, in `/opt/yalfan/backups/photos`. Why,
    when the photos are on the same disk: a person's mistake, such as `docker compose down --volumes`, or
    a fault in the API, takes the volume and not the backups' folder; and until the developer pulls, it is
    the only other copy there is. A lost disk takes both, which only the copy off the server answers. The
    cost: the photos twice on the server's disk. The disk has about 40 GB before the server check's
    warning at 80% (ADR 0008 point 54): about twenty thousand photos sent through a messenger, or three
    thousand at a camera's size; past that, the server's larger plan (docs/ARCHITECTURE.md 13.1).
    Weighed and left: copying the photos off the server straight from their volume, encrypted on the way,
    with no second copy there. It saves the disk, but leaves nothing between a mistake and the last pull,
    and the pull would have to read a stream of its own where the server check, the stack check and the
    pull already know files in the backups' folder.
12. **A photo taken off keeps its backup while a database backup kept on the server was made before it
    went**, then it goes, manifest first. Taken off means its folder is gone and its row, in the dump the
    same run just made, is taken off too or not there; a folder gone whose row is still in use is a photo
    lost, never let go of, and said (point 13). *Since 11.4h its row is in one of two tables, a bag's or the first
    page's, and a dump without either stops the run (ADR 0087).* Why the dump decides and not the folder alone: an empty
    volume, mounted by mistake or lost, would otherwise read as every photo taken off, and fourteen nights
    later every backup of them would be gone (the review's one blocker). The run that first finds a photo
    taken off writes its own time beside it (`<id>.gone`); once the oldest database backup kept is newer
    than that, no backup kept there can name it. Why tied to the dumps and not to a number of days: every
    database backup on the server then finds its photos there, however many backups were taken by hand; and
    a photo someone asked to be taken off (ADR 0067 point 20) leaves the server within the fourteen backups
    kept. A photo put back in place, by a restore, loses its mark.
13. **Each run writes what it found to `photos/status`:** when, how many photos made, made again, held,
    taken off and kept, removed, and the photos in use whose folder is gone, with how many of those have no
    backup here and the first twenty ids. Its last line in the log says the same. The server check reads
    the file (point 17).

### Copied off the server

14. **By `scripts/backup-pull.ps1`, with the backups:** each photo this machine lacks, its file and then
    its manifest with sftp under hidden part names, the file checked against the manifest's SHA-256 before
    both are named, as a dump is (ADR 0045 point 18); a manifest here means its photo is whole. Into
    `photos` beside the backups, a hundred at a time, each hundred checked and named before the next, so a
    connection that breaks off loses only the hundred on its way (found by the review). A photo not copied
    whole is asked about over ssh: if the server no longer has its manifest, it was taken off since the
    list and is left; if it has, the pull fails naming it, rather than taking a failed copy for one taken
    off (found by the review). The photos are counted, not listed, since there may be thousands; so are
    the ones encrypted for another key, in one line. `-Verify` also decrypts the newest photo and compares
    the tar with its manifest.
15. **A photo here is never replaced or deleted by the pull**, taken off or not, as everything else the
    backups hold (ADR 0045 point 18). Why: only the developer's key opens them, and a copy here that
    followed the server would lose a photo a fault deleted there. Two steps are the developer's, in docs/
    server.md, part 2: after a new key pair, the pull says how many here are for another key, and he moves
    the folder aside and pulls again, the server having made each again for the new key (point 4); and if
    a person asks for their photo to be gone from the backups too, he deletes its files on the server first,
    then here, by its id. Why that order: the other way round, the next pull would copy it here again
    (found by the review).

### Checked

16. **The stack check, on every full check and every push:** one photo made and kept by the API itself
    (`check-photos --keep`), three more and one being made written from the API's own container, the
    database given rows for three of them. The backup encrypts each of the four beside its manifest and
    leaves the one being made out, the folder 700 and each file 600 (read on Linux); each opens with the
    run's private half to the tar its manifest names, holding the files the volume holds. Then three
    folders are deleted, one row taken off: the next backup, keeping two, makes none again, keeps the two
    taken off, marked, and says the one whose row is still in use is lost; the one after keeps them while
    the oldest backup kept is from before they went (which a single backup kept could not tell from the
    newest, found by the review); keeping one, a run then removes them, never the lost one, and makes again
    a photo whose manifest names another key. Last, a photo the backup cannot read fails the run, naming it,
    after the night's dump is in place.
17. **The server check, two results:** the newest backup took the photos too (`status` written by its
    run), every photo made before it began has its own, made for the expected key, the folder 700 and its
    files 600, all yalfan's; and no photo the database uses has lost its folder (`status`, point 13), the
    lost ones named. The photos are read from their volume by the backup's own service, since yalfan sees
    no volume. Until the first backup of a release from 11.4e on, the folder does not exist and the check
    fails: a backup by hand after the release (docs/server.md, part 2) settles it.

## Consequences

- The photos are in the backups from the next release on; the restore gives them back since 11.4l (ADR
  0075). docs/server.md still says never to remove the photos' volume with the database's.
- The photos take twice their room on the server's disk, and their backups as much again on the developer's
  machine.
- A key changed later (ADR 0045, part 2 of docs/server.md) makes every photo again on the server the next
  night, a night as long as the first; the copies here stay for the old key until the developer moves them
  aside and pulls again, and the old private half is kept while any backup made for it is.
- The night's run reads the photos' rows from its own dump (`pg_restore` of one table), so a change to the
  table's `id` or `removed_at` fails the run by name, and must change the run with it.
- A full local check takes a backup more, a few seconds.
- The files with no row, which a server stopped while a photo was made may leave, are backed up like any
  photo until 11.4m removes them; with no row, their folder deleted reads as taken off. *Since 11.4m (ADR 0083)*
  the API removes such a folder once it is a day old, and its backup here goes by point 12.
