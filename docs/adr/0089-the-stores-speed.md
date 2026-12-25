# ADR 0089 — The store's speed kept: a limit on what each busy page sends and on how soon its photo shows, checked with the screenshots; the faces' Latin letters cut to what a Persian page has

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 11.6b
- Builds on: ADR 0061 point 10 (the faces), ADR 0062 (the proxy compresses), ADR 0063 (the store's screenshots), ADR
  0068 (each photo in the width it is shown), ADR 0072 and ADR 0087 (a bag's page and the first page)

## Context

Buyers in Iran open the store on a phone, often on a slow line. Each page task had measured its own page once by hand
(ADR 0072), and nothing noticed when a later one made it heavier. The task was split from 11.6 to come after the first
page was drawn (11.4h). *Done when:* the first page, a list and a bag's page each have a limit on what they send and on
how soon their photo shows, and a check that goes red past it.

Measured first, on a phone (390 pixels wide, three times as sharp) at its first visit: each page sent about 305 KB
besides its photos: 160 of Next.js's, React's and the store's scripts, 116 of faces, 14 to 24 of the page itself, 10 of
styles and 6 of its icon. 70 of the faces' 116 were Latin letters, on pages with almost none.

## Decision

### The faces

1. **A Persian or Arabic page gets the Latin letters it has, not the Latin files.** Cormorant's 37 KB came for the six
   letters of «Yalfan»; Vazirmatn's Latin 34 KB came for the spaces, the punctuation and the «EN» of the languages,
   since its Arabic file is declared for none of them (ADR 0061 had expected such a page to load no Latin file). Both
   are now pieces cut from the same files, `web/store/src/app/faces/`, 3 and 5 KB.
2. **The whole Latin file still comes for a Latin word or digit** the workshop types on such a page, declared for the
   letters the piece has not. A word drawn from both loses the fitting of an E or an N to its neighbours: accepted.
3. **An English page keeps both files whole**, since its text and headlines are in them. Cormorant is no longer asked for
   ahead: the preload is written for every page of the store, so the Persian ones would fetch it too. The two pieces are
   asked for ahead, so an English page fetches the marks' 5 KB and does not use them: accepted, for the Persian pages.
4. **Nothing looks different**: with the pieces every one of the store's pictures passed as it was.
5. **The pieces are cut by hand and a test holds them** (`faces/pieces.test.ts`): it fails when either package has another
   version than they were cut from, the marks are declared for other letters than they were cut for, or a letter is in both
   files or in neither. Why not a step of the build: it needs a
   tool from outside (fonttools, Python) for two files that change once in years. To cut them again, from `web`, with
   `pip install fonttools brotli` (4.60.1 was used) in a folder of its own:

   ```
   pyftsubset node_modules/@fontsource-variable/cormorant-garamond/files/cormorant-garamond-latin-wght-normal.woff2 \
     --text=Yalfan '--layout-features=*' '--name-IDs=*' --flavor=woff2 \
     --output-file=store/src/app/faces/cormorant-yalfan.woff2
   pyftsubset node_modules/@fontsource-variable/vazirmatn/files/vazirmatn-latin-wght-normal.woff2 \
     --unicodes=<the letters of vazirmatnMarks in fonts.ts> '--layout-features=*' '--name-IDs=*' --flavor=woff2 \
     --output-file=store/src/app/faces/vazirmatn-marks.woff2
   ```

   Both faces are under the Open Font License, which allows it; `--name-IDs=*` keeps its notice in the files.

### The check

6. **With the store's screenshots** (`screens/speed.spec.ts`), so `check.ps1` and CI both run it. Why not in the stack's
   check: its store has no bags to show.
7. **Three pages, in Persian, on a phone's first visit**: the first page, the list of every bag, a bag of three photos.
8. **Two numbers on what is sent**: 260 KB besides the photos, for every page; and the photos in view and just under it,
   250 KB, 320 for the bag, whose second photo comes by itself (ADR 0072 point 3). As they travel, compressed.
9. **One number on how soon the large photo shows** (LCP), at Lighthouse's slow 4G (1.6 Mbps, 150 ms): 2.4 s on the first
   page, 1.5 on the list, 3.2 on the bag's. A little over today's, so a change that makes it worse is noticed; not the
   brief's 1.5 s for all, which the first page and the bag's do not meet there (below).
10. **A change that must send more raises its number**, in `speed.spec.ts`, and says why here.
11. **Like a visitor's, not like the screenshots'**: through a door of its own (`screens/door.ts`) that does what Caddy
    does, HTTPS, HTTP/2 and zstd (measured beside the real Caddy: the same to a few hundredths of a second); and each
    drawing as heavy as a photo of the workshop's of that width, the mean of the fourteen at hand (`drawings.ts`).
12. **Each visit in a browser just opened.** Chrome's second and later visits on the slow line showed the photo in about
    half the time (most likely since it knows the line by then and holds the scripts back); a first visitor's browser
    does not. The task's plan had measured the second kind, and proposed 1.5 s by it.
    A file that does not arrive fails the visit by its name, since a broken page would else pass as a light one.
13. **The middle one of three visits, one at a time, after every other test** (a Playwright project of its own with one
    worker): a busy machine is a slow store. The processor is not slowed as Lighthouse does, since the time would then
    be the machine's. So measured, visits differ by a few hundredths of a second. The cost is half a minute.
    When a picture fails, the speed is not measured and Playwright says «3 did not run»: it runs once the pictures pass.
14. **Shown to work**: with the old faces and the first page's photo asked for as any other, it failed, by the weight
    on all three pages (304 to 307 KB) and by the time on the first (2.95 s).

### Found on the way

15. **The prints' squares on the first page are enlarged by their size, not by `scale`** (`cloth` in `globals.css`; ADR
    0087). Their pictures came out in two ways, about 11,000 pixels apart, in 7 of 36 runs on a busy machine and once in
    an ordinary check, before this task's change as after it: the photo stands on a fraction of a pixel, which Chrome
    keeps or drops by when it draws, and `scale` made that 2.6 times larger. Now the same at every moment it was taken,
    and 120 of 120 of the first page's pictures on a busy machine. The photo moved by less than a pixel, so the first
    page's six pictures are new. Done here and not in a task of its own, since the speed is measured only once the
    pictures pass.

## Consequences

- Measured, before and after, on the slow 4G:

  | Page | Besides photos | Photos | Its photo shows |
  |---|---|---|---|
  | First page | 304 → 242 KB | 230 KB | 2.0 s |
  | List | 305 → 243 KB | 226 KB | 1.34 → 1.25 s |
  | A bag's | 307 → 244 KB | 302 KB | 3.08 → 2.75 s |

  On an ordinary 4G (9 Mbps) every one shows its photo in about 0.65 s, well under the brief's 1.5.
- On a line really slowed, by Linux's own network and with the real Caddy, the three pages showed theirs in about 2.2 to
  2.3 s, the connection's own start counted, which the check's way does not. So the check is for one change against the
  next; a real phone's time in Iran is read on the public site (11.7).
- What is left on a slow line is mostly scripts that come beside the photo: a task of its own if it is wanted (11.6d).
- A bag's photo of a heavier cloth than the mean comes later than the check says.

## Not decided here

- The English and Arabic pages have no limit: Arabic ones are the Persian ones, and the English send 70 KB more, their
  own letters.
- How soon a page answers a tap (INP) and whether it moves (CLS) are not checked; CLS measured 0 to 0.003.
