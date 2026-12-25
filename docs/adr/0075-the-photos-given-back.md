# ADR 0075 — The photos given back: by the restore, from the copies here, through the API's own image, each checked twice, never over a photo in place, never one taken off

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.4l
- Builds on: ADR 0045 (the restore, points 24 to 37: decrypted here, streamed, never into a file), ADR 0074
  (the photos' backup: each photo's folder, a tar encrypted for the backups' key, beside a manifest with the
  tar's own SHA-256), ADR 0067 (the photos: a folder per photo, made beside its place and moved there whole,
  one taken off loses its files), ADR 0008 (the stack, its volumes, users and the server's upload cap)

## Context

Since 11.4e the nightly backup holds every photo (ADR 0074), but `restore.ps1` gives back the database alone:
a restore onto an empty stack showed a gap for every photo, and a photo whose folder was lost while the
database is whole could be given back only by hand. The roadmap (11.4l) asked for the photos the restored
database names, from the copies on the developer's machine, each decrypted here, gpg asking for the
passphrase, and streamed to the stack, never written as plaintext to a file; put in place whole, as the API's
own user, never over a photo already there; on the server within the 2 GB of uploads a day, sent again alone
until all are there, the database first. It left three things to settle: the service that writes them, the
photos a restore lacks, and the photos lost while the database is whole.

The plan was accepted on 1405/10/03 («اره شروع کن») with its four proposals: the API's own image, at most
1500 MB a run on the server, a run that leaves a photo missing fails, and a release too old said plainly.

## Decision

### Which photos

1. **The database decides: a photo it uses (its row not taken off; a bag's or, since 11.4h, the first page's, ADR
   0087) whose folder is missing.** Only those
   are sent and only those are written. Why: a photo taken off was deleted on purpose, perhaps because a
   person asked (ADR 0067 point 20); its backup stays while a database backup may name it (ADR 0074 point
   12), and a restore must not bring it back. A photo in place is never touched, so a run can be repeated
   at no cost. A folder with no row, a photo made after the backup restored or one left by a server stopped
   while making it, is left for 11.4m. One case looks the same and is not: taking a photo off deletes its files
   and then saves its row (ADR 0067 point 20), so a save that failed leaves a row in use with no folder, a photo
   the office meant to take off. Found by the review; answered in the runbook: before a photo lost alone is
   given back (point 11), the office is asked, and one it was taking off is taken off again in the panel, which
   a row with no files allows.
2. **From the copies here** (`~/yalfan-backups/photos`, put there by `backup-pull.ps1`), not from the
   server's second copy: only this machine holds the private key (ADR 0045), and the copies here are already
   checked against their manifests. The cost: on the server the photos travel up, within the daily cap.

### How they travel

3. **Each decrypted here into memory, one at a time, and sent in one stream**: its file checked against its
   manifest (size and SHA-256), decrypted by gpg into this process's memory, its tar checked against the
   manifest's `tar.sha256`, then sent; never written to a file. One stream, one container and on the server
   one ssh connection for every photo, because a container a photo costs seconds each (a `compose run`, an
   ssh login): an hour for a thousand photos. The stream is lines and bytes: `yalfan-photos 1`, then for each
   photo `photo <id> <files> <bytes> <tar's SHA-256>` and that many bytes of its tar, then `end`. Why each
   framed by its length: the other end knows where a photo ends without trusting tar's own end, and checks
   the whole of it before it writes any of it.
4. **The service starts only once the first photo is decrypted**, so gpg may ask for the passphrase first,
   however long that takes, as for the dump (ADR 0045: a connection held open while gpg waited was closed by
   the server). In a restore of the database the passphrase was typed for the dump a moment before, and gpg's
   agent remembers it.
5. **gpg that fails three times in a row is stopped**, the rest not tried and named, the stream ended with
   the photos sent kept: a wrong passphrase, or a prompt nobody answers, rather than a prompt for every photo.
   gpg's agent keeps the passphrase two hours at most, so a run longer than that asks for it again in the
   middle (found by the review); the runbook says so. A photo it cannot decrypt alone (one for an older key
   whose private half is not here) is named and the rest go on.

### Who writes them

6. **The API's own image, its command `restore-photos`**, run as the compose service `restore-photos`
   (profile `restore`): the API's user, the photos' volume, the data network alone, `yalfan_app`, which reads
   the photos' rows, a read-only root, no capability. `--missing` only names the photos missing. Why the API's
   image and not the database's, which has bash and tar: the files are then the API's own, which must delete
   them when a photo is taken off; a volume new to the stack takes its owner from the image's `/photos`, which
   the database's image lacks, so a restore into an empty stack would have left a volume of root's where the
   API could write no photo; it reads the rows itself; and its checks are C# with their own tests. Weighed:
   the database's image as the API's user, by a number written into the compose file, with that trap.
7. **Each photo checked again there**: the SHA-256 its line gave; a tar holding the folder named by its id
   and in it only regular files named as the API names them, `original.jpg|png|webp` once and
   `<width>.avif|jpg`, as many as its manifest counted; no link, no folder, no path leading out, at most 256
   MB a photo. A photo refused is named with its reason and the next one read; a stream that is not one, or
   stops, ends the run, the photos given back before it staying. Not checked against the widths its row
   implies: a later change of the copies' widths (the original is kept so other sizes can be made, ADR 0067
   point 14) would otherwise refuse every older backup.
8. **Written beside its place and moved there whole**, as the API makes a photo (ADR 0067 point 11):
   `<id>.making`, then a move, never over a folder that is there; its row asked again just before the move,
   so a photo taken off in the panel while the stream ran is left out. The files keep the times the tar kept,
   to the second, and get the modes the API's own files get. A photo taken off in the very second its move
   is made may keep its files, unseen (no page names it): accepted, since nobody takes photos off during a
   restore.

### The order and the limits

9. **The database first, whatever the photos' size; on the server the stack started; then the photos**, so
   the office works while they go, each gap filled as its photo comes.
10. **At most `-PhotoLimitMB` a run: 1500 on the server, none here.** The server's uploads are capped at 2
    GB a day (docs/server.md), and a run leaves room for a deploy. The run stops before the first photo that
    would pass it, and says how many wait.
11. **`-Photos` gives back the photos alone**, into the database as it is: a photo whose folder was lost
    while its row is in use (the night's backup and the server check name it, ADR 0074 point 13), or the rest
    of a restore past the limit. Each run sends only the photos still missing.
12. **A run that leaves a photo missing fails, the database staying restored**, and names the photos still
    missing by their reason, the first twenty of each: no backup here (pull first), not sent (its copy here
    damaged, or gpg), refused by the stack, left past the limit, not tried after gpg stopped, or not sent whole
    when the stream broke off. Why fail: a gap in the
    store must not pass unseen; why keep the database: it is the larger part, and a photo can follow alone.
13. **A release older than 11.4l is said plainly.** On the server its compose file has no such service. Here,
    where the compose file is the repository's and the images may be older, an old API given the command
    starts the whole API, which refuses to start without its keys, and the service has none: the run says to
    use a newer release, rather than waiting on an API that would never read the stream.

### Checked

14. **The stack check, on every push**, after the restore of 3.3b: the two photos the restored database uses
    given back, one the API itself made, byte for byte with their times, the API's owner and modes, and no
    other; then in that stack, its database whole, a photo taken off and one lost, with a row for
    one no backup holds: `-Photos` past `-PhotoLimitMB` sends nothing and says it waits; a tar that is not its
    manifest's is refused here before it is sent; the lost one is given back and not the one taken off,
    though its backup is here, and the one with no backup named, the run failing; another run sends nothing;
    once no photo is missing, it passes.
15. **The API's tests** (`PhotoRestoreTests`): a lost photo back as it was and shown again; one taken off
    never back; one in place never written over; a tar refused for its SHA-256, a file the API does not make,
    a path out of its folder or into another photo's, a link, a folder, a file twice, a count not its
    manifest's, no original, a file longer than the whole tar, or no tar at all, nothing written and the next
    photo given back; a stream cut
    off, or without its last line, keeping the photos before it; a stream that is not one giving nothing
    back; a folder left half made by a restore that stopped, made again.

## Consequences

- A restore gives back the photos with the database, and `-Photos` a photo lost alone; the runbook says both
  (docs/server.md, part 2). The photos' volume is still never removed with the database's: what it holds
  need not travel up again.
- On the server a restore costs the photos' size from the day's uploads: a messenger's photo about 1 MB with
  its copies, a camera's 5 to 8 MB (ADR 0074); past 1500 MB, the rest the next day.
- gpg runs once a photo here, so a restore of many photos takes a moment a photo beyond their upload.
- A photo taken off in the second its move is made may keep its files (point 8); one whose taking off
  failed half way is given back unless the office is asked first (point 1).
- A run longer than two hours may ask for gpg's passphrase again (point 5).
- Found while building: the "access denied" of a new photo's folder moved into place on Windows (11.4k) came
  in these tests too, on a folder written by .NET alone: libvips is not what holds the file. Settled in 11.4k:
  the move waits out another program's moment on Windows (ADR 0076).
