# ADR 0072 — A bag's page in the second look: a strip of photos drawn one ahead, the model's bags as squares, and the card's photo growing into the page

- Status: accepted
- Date: 2026-12-23 (1405/10/02)
- Written in: roadmap task 11.4f
- Builds on: ADR 0066 (a bag's page), ADR 0068 (the photos in the store), ADR 0070 (the store's bags from
  their photos)

## Context

A bag's page showed only its main photo, in the first look's layout (ADR 0068). The second look
(docs/design/store.md, "The second look") draws the photo with its small photos under it, swiped on a phone;
the model's bags as squares, choosing one bringing that bag's photos; the way to order as a box with one main
button. The brief asks for a card's photo growing into its page (View Transitions), a gallery swiped by the
thumb, packages taken only where CSS and the browser cannot do it, and an LCP under 1.5 s. A bag has up to
twelve photos (ADR 0067 point 3, ADR 0070). The zoom was split off to 11.4c in the plan, since it is the
riskiest part and only opens from the large photo.

## Decision

### The photos

1. **One strip, CSS's own scroll snap, and no package.** Each photo is the strip's whole width; a finger
   swipes it and it stops at each photo (`snap-always`). A small client component (`Gallery.tsx`) only keeps
   the small photos on the one in view and moves the strip when one is chosen. Why not Embla or another
   carousel: the browser does the swipe already, on the compositor, and a package is code from outside (ADR
   0059) and weight on a mobile connection.
2. **On a computer the small photos under the large one, six to a row; on a phone a dot for each.**
   Approved with the plan (the developer: «برو بریم»): the dots keep the name and the choices in a phone's first screen. They are
   the same buttons, a small photo from the `wide` step and a dot below it, so there is one group to name and
   to test. A dot is a 24 px target: a way besides the swipe, for a hand that cannot swipe and for the
   keyboard. The dot of the photo in view is olive and stretched to a short bar, the others muted: a change
   of shape, not of colour alone, since olive and muted are only about 1.5 to 1 apart (found by `reviewer`).
   The small photos are lazy inside a box a phone does not show, so a phone downloads none.
3. **Drawn one ahead.** The first photo is asked for at once (`fetchpriority="high"`, ADR 0068); the second
   once the page has loaded and the first photo has come (after a card is clicked the page has long loaded,
   and the second photo would share the connection with the first one, the page's LCP; found by `reviewer`);
   then always the one after the photo in view, and up to a small photo under the
   pointer or the keyboard's focus. Those not yet drawn are in the HTML, hidden. Why not the browser's lazy
   loading alone: measured in Chrome, it counts a strip's next photos as near the screen and asked for all of
   them at once, three of 1440 pixels on a phone; with twelve photos that is a few megabytes. Why hidden and
   not left out: a search engine still finds every photo; with no script the first one alone shows.
4. **A photo's words** are the bag's name, and with several «الوند کتان کرم، عکس ۲ از ۳», so a screen reader
   tells them apart; a small photo's name is «عکس ۲ از ۳» and the one in the frame is `aria-current`. When
   one is chosen, the strip scrolls past the photos between, and `aria-current` stays on the chosen one,
   not stepping through them (a second at most, then the scroll decides again; found by `reviewer`).

### The model's bags

5. **A square of each bag's own first photo, whole**, not a piece of its middle, approved with the plan. Why: the bags of a model differ by their cloth, which the whole small bag shows; a piece of the middle
   of a photo with a person in it may be their coat. The chosen bag's words stand at the other end of «طرح»,
   as drawn; a square's words are for a screen reader (the eye has the photo). Still a link, as every choice of
   the store (ADR 0064): it works with no script and can be sent.
6. **The chosen square is edged in olive, not the drawing's gold, and twice as thick.** Why: gold on the
   cream is 2.5 to 1 (docs/design/store.md, "Its rules"), under the 3 to 1 a state needs to be seen (WCAG
   1.4.11); and an edge of 2 px against the others' 1 px hairline tells it apart by more than its colour
   (found by `reviewer`).

### The way to order

7. **A box with a hairline edge and one main button, «تماس با ما»**, as drawn (`.soon`, `.btn--primary`),
   the code and the size as before (ADR 0066). The main button's deeper shadow under the pointer is a layer
   that fades in, since a changing shadow is drawn again on every frame.

### The card's photo growing into the page

8. **React's `<ViewTransition>`**, in React 19.3 and Next.js 16 with no setting: a card's photo frame and the
   page's strip carry the same name, and the browser moves one into the other in 0.5 s on the store's curve.
   Nothing for a browser without View Transitions or a visitor who asked for less motion; a tap meanwhile
   reaches the page.
9. **Two names, one for the first page's cards and one for the list's, and the strip answers to both**, one
   transition around the other on the same box. Why: the two pages show the same bags; under one name all their
   photos flew from one page to the other when the visitor went between them. Why not the navigation's type
   instead (`transitionTypes` on the card's link, the photo growing only for it): measured with the bag's
   answer 1.5 s late, React no longer had the type when the page came, so the photo did not grow on exactly the
   slow connections where it says most that the page is on its way.
10. **The four cards beside a bag are not named**: they are on the page a card opens, and named there too, the
    list's cards of the same bags flew down to them.
11. A pair whose old photo was out of view does not move (React's own rule), so a card opened after a scroll
    grows from where it was seen.

## Consequences

- Measured on the production build with the stand-in API serving one of the workshop's photos at its real
  weights, a phone at Lighthouse's slow 4G (150 ms, 1.6 Mbps) with its processor four times slower: LCP about
  1.9 s from an empty cache, CLS 0. The store's server sends nothing compressed (`compress: false`, Caddy
  compresses in the stack), so this is above what the stack serves; the brief's 1.5 s is for an ordinary
  connection. Measured since by a check, on a first visitor's browser: ADR 0089.
- The cards beside a bag, and the model's squares, are still asked for when a phone is near them (the
  browser's lazy loading, as before this task).
- The zoom (11.4c) opens from the large photo; nothing of it is built here.
- Out of the screenshots, which cannot catch a transition in flight: a behaviour test reads the names of the
  photos that moved (`screens/gallery.spec.ts`).
