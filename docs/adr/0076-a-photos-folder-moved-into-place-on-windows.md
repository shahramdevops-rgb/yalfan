# ADR 0076 — A photo's folder moved into place on Windows: a file another program holds for a moment waited out, for about a second, each wait logged

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.4k
- Builds on: ADR 0067 (point 11: a folder per photo, made beside its place as `<id>.making` and moved there
  whole), ADR 0075 (point 8: the restore of the photos does the same), ADR 0017 (`check.ps1`)

## Context

Since 11.4f, `dotnet test` on the developer's machine now and then failed one test that stores a photo: the
move of its `.making` folder into place was refused, «Access to the path … is denied», and the photo got a
500; run again, it passed. In 11.4l the same came on folders .NET alone had written, so libvips was not the
cause. The roadmap asked for what holds the file, then the fix for that cause, "not a retry that only hides it".

Windows refuses to rename a folder while any file under it is open, whichever program holds it
(ERROR_ACCESS_DENIED); Linux, which the server and CI run, never does.

Measured on 1405/10/03 with a program of thirty lines apart from Yalfan, which writes seven files the size of
the tests' photo into a new folder with .NET and moves it at once:
- **In `%TEMP%` on drive C**, where the tests keep their photos: 2 refused in 2,000, 3 in 5,000, then 33 in
  20,000; later the same day 0 in 20,000, the same program and the fix's own loop alike. What holds the files
  comes and goes.
- **On drive D**, where Development keeps its photos (`artifacts/dev-photos`): 0 in 5,000.
- **Each refusal lasted under a millisecond**: the move tried again a millisecond later passed, every time.
- **No program of the user's was seen holding them.** Defender's real-time protection is off and no other
  antivirus is registered (Security Center lists Defender alone). Restart Manager, asked at each refusal, named
  no process, and asking Windows every few tenths of a millisecond which processes had the new files open named
  none in 2,000 folders. So it is likely a part of Windows working in the kernel, which a user cannot see.
  Naming it takes Process Monitor run as an administrator: not done, since the fix is the same whoever it is
  (point 3); the plan said so and the developer agreed («بکن», 1405/10/03).

## Decision

1. **One move for both**: `PhotoFolder.MoveIntoPlace` (Infrastructure), used by the API as a photo comes
   (`PhotoFiles`) and by the restore of the photos (`PhotoRestore`). Why: the same refusal comes to both.
2. **On Windows, a move refused with ERROR_ACCESS_DENIED is tried again after a wait: 1, 2, 5, 10, 20, 50,
   100, 200, 300 and 300 ms, about a second in all; past it the refusal is thrown as before**: a 500 to the
   panel, and the restore stops as for any unexpected failure. Any other refusal, such as a folder already in
   place, is thrown at once. A file still held past the second may also stop the caller's removal of the
   `.making` folder, whose error then replaces the refusal; the warning (point 4) still names the photo, and
   the folder left is one 11.4m removes in the API's case, or the restore's next run makes again. That was so
   before this task and is so on Windows alone. Why these waits: every hold measured lasted under a millisecond, so the first wait is enough
   and the rest are for a slower one. Why a second at most: a photo sent waits no longer than that for a folder
   that will not move, and a real refusal, such as a folder the API may not write, is still thrown.
3. **This is the fix for the cause, and hides nothing.** The cause is another program on the machine opening a
   new file for a moment, which no program can prevent on Windows, and no code of Yalfan's holds the file (the
   program above holds nothing of Yalfan's and is refused the same). Waiting a moment is the answer to exactly
   that; Git for Windows and npm wait out the same refusal the same way. A fault of our own that kept a file
   open would hold it past the second and still fail.
4. **Every move that had to wait is logged, as a warning**: «Photo {PhotoId}'s folder was moved into place
   after {Refusals} refusals in {Milliseconds} ms: another program had a file in it open (ADR 0076)», and one
   still refused at the end «… was still refused after {Tries} tries in {Milliseconds} ms (ADR 0076)» before
   it is thrown. Why: if the holds ever come more often or last longer, Seq shows them; none is passed by.
5. **Windows only.** On Linux the refusal of a move is a real one, permissions, and waiting would only delay
   its error; there nothing changes.
6. **The tests' photos stay in `%TEMP%` on drive C**, where the refusal came. Why: moved elsewhere they would
   only meet it less, and the fix would be tried less.

## Checked

7. **`PhotoFolderTests`**: on Windows, a file the test holds open for 100 ms is waited out, the folder moved
   whole with its file, and one warning logged; held past the waits, the same «is denied» is thrown after at
   least their sum, the `.making` folder left for its caller and no folder in place, one warning logged. On
   both, a folder already in place is refused at once, the one there untouched and nothing logged, so only
   Windows' refusal for an open file is waited out. On Linux (CI), a file held open does not stop the move and
   nothing is logged: what the server does, shown rather than proven, since no helper could fail it there.
   Each test holds the file itself, longer than Windows does, so its refusal comes every time.
8. **The photos' own tests** (`PhotoTests`, `PhotoRestoreTests`) and the whole `check.ps1`, green.

## Consequences

- `check.ps1` no longer goes red now and then for this, and a photo put in a local copy no longer gets a 500
  for it.
- The server, CI and the restore are unchanged: the restore runs in the API's Linux image, here as there.
- On Windows a photo may wait up to about a second more, only while another program holds a file in its
  folder.
- What holds the file is not named. If it ever matters, Process Monitor run as an administrator, filtered on
  `.making`, names it.
