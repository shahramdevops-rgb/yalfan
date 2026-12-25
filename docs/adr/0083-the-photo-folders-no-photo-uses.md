# ADR 0083 — The photos' folders no photo in use has: removed by the API as it starts and once a day, only when a day old, and none of them when the database may not be theirs

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.4m
- Builds on: ADR 0067 (the photos: a folder per photo, made as `<id>.making` and moved into place whole),
  ADR 0074 (their backup), ADR 0075 (their restore), ADR 0057 (a daily run by a worker in the API)

## Context

A photo is made in two steps: its folder, then its row (ADR 0067). A server that stops dead between them
leaves a folder with no row, and one that stops while the folder is being made leaves `<id>.making`. No page
names either, so nobody can take it off, it fills the disk, and the nightly backup keeps a second copy of a
finished one for good (ADR 0074). An error is not such a case: `AddPhoto` removes the files itself.

The other way round, a row in use whose folder is gone is a photo lost: a gap in the panel and the store. The
nightly backup says it already (ADR 0074 point 13).

The plan was accepted on 1405/10/03 («اره انجام بده»), with its brake (points 5 to 7) and what it does after a
restore of an older backup (point 8).

## Decision

### When and where

1. **In the API, by a worker of its own** (`PhotoSweeper`, which runs `PhotoSweep`): as the API starts, then
   every 24 hours. Why the API: it owns the files, may delete them and reads the rows; the backup's service
   sees the photos read only, on purpose (ADR 0074 point 3). Why as it starts too: a server released often
   would never reach a day's wait, and a stopped server is the cause, so its next start is the moment to
   look. Nothing is stored of the last run: one too many finds nothing to do. A run that fails is logged and
   the next day tries again, since nothing waits for it.
2. **Only a folder more than 24 hours old goes**, finished or half made. A photo takes seconds and its row is
   saved right after, so past a day no request can still be at it; and a person repairing by hand has a day
   before what was just written is looked at.
3. **Its age is the folder's own time, when a file was last put in it, not the time in its id.** Why: a photo
   given back from a backup (ADR 0075) has the id it always had and a folder made a moment ago; by its id it
   would be deleted while the restore was writing it.
4. **What the database does not use goes: a folder with no row, and one whose row was taken off.** The second
   should not exist, since taking a photo off deletes its files first; a volume copied back by hand could bring
   it, and it may show a person who asked for it to be gone (ADR 0067 point 20). «In use» is so the same
   everywhere: here, in the backup and in the restore (a photo of the store's first page too, since 11.4h: ADR 0087). Only a directory named as the API names them is
   looked at (an id in small letters with its dashes, or that and `.making`); anything else is left.

### The brake

5. **No finished photo is removed when the database may not be the one of these photos**, in either case:
   - **more of the photos there are not in use than are.** An API started on an empty database (a volume lost, a
     new server, a restore not run yet) would otherwise delete every photo the workshop has; and with only «none
     is known» as the rule, one photo put in before the restore would have lifted it (found by the review);
   - **more than ten there are not in use.** A photo is made one at a time (ADR 0067 point 16), so a stopped
     server leaves one or two; more than ten are another database's, as a throwaway one started over the
     development's photos has been (11.5b). All that are not in use count, the ones too new to go as well,
     so photos put in over two days, some a day old and some not, are counted together.
   Why so careful: a folder left by mistake costs a few megabytes, and photos deleted by mistake come back only
   from the backups, and those made since the last night's not at all.
6. **Then it is said, as a warning, each day**, with how many are not in use, how many are, and the first twenty
   ids of those old enough to go, and a person decides (docs/server.md, part 2). A folder half made is removed
   all the same: it is nobody's photo in any database.
7. **In a catalogue of one or two photos a folder left by a stopped server waits until as many are in use**, by
   the first case above: accepted, since it costs a megabyte and is said each day.
8. **After a restore of an older backup, the photos put in since it have no row**, and are removed by this if
   they are ten or fewer and no more than those in use: those already a day old at once, since the API starts
   right after the restore. No page can show them. Was it the wrong backup, restoring the right one brings them
   back from the copies on the developer's machine (ADR 0075), so the runbook has the backups pulled first.
9. **Asked again just before each is deleted**, so a row that came back meanwhile keeps its photo.

### The photos lost

10. **A photo in use with no folder is said, never repaired here:** a warning with the count and the first
    twenty ids. Its copy is encrypted for a key the server does not hold (ADR 0045), so only
    `restore.ps1 -Photos` gives it back. The row stays as it is: a gap that is seen is mended, one that is hidden
    is not.

### Said

11. **One line each run** (how many folders, how many in use, how many removed) and one for each removed, with
    its time, so what the API deleted can be read back. One it could not delete is a warning, and the others
    still go.

## Checked

12. **`PhotoSweepTests`**, each over a directory of its own: a day old goes and a minute less stays, finished and
    half made; a photo given back a moment ago with last year's id stays; one taken off goes; nothing goes beside
    no photo in use, nor with three not in use beside two, nor with eleven beside twelve, and with one fewer the
    old ones do; one whose row is in use again just before it is deleted stays; what is not a photo's folder is never touched; a
    lost photo is said; one held open is said and the next still goes; the worker removes one from the API's own
    directory. Each protection taken out in turn turned its tests red: the brake's two
    cases, the age, the row taken off, the question asked again, the names, the refusal.
13. **The API itself**, started over a throwaway database and folder: with the database empty it removed the
    folder half made and none of the photos, and warned; with one photo known it removed the old one with no row,
    kept the new one and the one in use, and named the photo whose folder was missing.

## Consequences

- The backup of a photo removed follows by ADR 0074 point 12: its folder gone and no row in the night's dump,
  it is taken for one taken off.
- **In Development a throwaway database needs a photos' folder of its own** (`Photos__Directory`): the brake
  stops the worst, but a throwaway database that knows as many photos of the folder as it lacks, and lacks fewer
  than eleven, would remove those.
- The API's log says at each start how many photos there are and how many are lost.
- A new kind of file in the photos' directory is safe under any name but an id's.
