# ADR 0089 — The store's speed kept: a limit on what each busy page sends and on how soon its photo shows, checked with the screenshots; the faces' Latin letters cut to what a Persian page has

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 11.6b; points 16 to 20 added by 11.6d, the same day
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

### Measured again on a line really slowed (11.6d)

16. **The photo already shows within the brief's 1.5 s on a slow line, and nothing was changed.** 11.6d was to bring it
    sooner, by the check's times. Measured first on a line that is really slow (1.6 Mbps down, 750 kbps up, 150 ms), the
    built store behind the real Caddy and Caddyfile, a new browser at each visit, the middle one of five, from the tap,
    so with the 0.34 s of connecting:

    | Page | Today | No script at all | The styles inside the page | A short send queue at Caddy |
    |---|---|---|---|---|
    | First page | 1.27 s | 1.27 s | 1.98 s | 1.56 s |
    | List | 1.22 s | 1.22 s | 2.10 s | 1.54 s |
    | A bag's | 1.38 s | 1.37 s | 2.10 s | 1.57 s |

17. **The scripts are not made to wait for the photo**, since they do not delay it: a page that downloads none of them
    shows it no sooner.
18. **The styles stay in a file of their own**, not inside the page (`experimental.inlineCss`): the words show about
    0.25 s sooner and the photo 0.7 to 0.9 s later. And Next.js 16.4 writes no nonce on that `<style>`, so the store's
    policy (ADR 0062) would have to allow every inline style.
19. **Caddy's connections keep the system's own send queue**: a short one (`net.ipv4.tcp_notsent_lowat` at 16 KB) made
    the photo later.
20. **The check's times are worse than a visitor's, and its limits stay as they are.** The slow line of point 9 is
    Chrome's own imitation of one. The same build measured both ways on the same machine gave 1.98, 1.25 and 2.76 s by
    the imitation, this ADR's numbers again, and the times above by the real line; why Chrome's differs so was not looked
    into. So the check is for one change against the next, and its seconds are not to be read as a visitor's. It was not
    moved to a real line: it would need Caddy and the right to slow a network inside the screenshots' container, which
    GitHub's machines may not give, and no visitor would gain by it. **To measure so again**: slow the browser's
    container alone, on Docker's side of its network link (`tc … netem rate 1600kbit delay 75ms`, its uplink the same
    way at 750kbit, the network card's `gso`, `tso` and `gro` off), and name Caddy's own key to Chrome
    (`--ignore-certificate-errors-spki-list`), since a certificate refused and then accepted connects twice and adds
    about 0.35 s. The first visit in a new container is slower, with no script too, so the middle one is read.

### The words (task 11.7, 1405/10/08)

21. **The two error pages' words are in a file of their own**, `src/i18n/errors.ts`. Those pages run in the browser, and took their
    three words from the messages, so every message in three languages was sent with every page of the store; the terms and
    the privacy page would have added to it. Without them the three pages of the check send 230 to 234 KB, from 242 to 244.
    A component that runs in the browser is handed its words by the page, or takes them from there.

## Consequences

- Measured, before and after, on the slow 4G:

  | Page | Besides photos | Photos | Its photo shows |
  |---|---|---|---|
  | First page | 304 → 242 KB | 230 KB | 2.0 s |
  | List | 305 → 243 KB | 226 KB | 1.34 → 1.25 s |
  | A bag's | 307 → 244 KB | 302 KB | 3.08 → 2.75 s |

  On an ordinary 4G (9 Mbps) every one shows its photo in about 0.65 s, well under the brief's 1.5.
- On a line really slowed, by Linux's own network and with the real Caddy, the three pages showed theirs in about 2.2 to
  2.3 s, the connection's own start counted, which the check's way does not. *Put right by 11.6d:* 1.2 to 1.4 s (point
  16). About 0.35 s of the difference is a second connection, for a certificate the browser did not know; the rest was
  not looked into. A real phone's time in Iran, with its slower processor, is read on the public site (11.7).
- What is left before the photo is mostly the faces: without them it shows 0.3 to 0.4 s sooner (11.6d). They stay, since
  the words would first show in another face.
- A bag's photo of a heavier cloth than the mean comes later than the check says.

## Not decided here

- The English and Arabic pages have no limit: Arabic ones are the Persian ones, and the English send 70 KB more, their
  own letters.
- How soon a page answers a tap (INP) and whether it moves (CLS) are not checked; CLS measured 0 to 0.003.
