# ADR 0073 — A bag's zoom: the browser's own dialog, every gesture the script's own, the largest file only when closer

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.4c
- Builds on: ADR 0030 (overlays on the browser's own `<dialog>`), ADR 0067 (each photo in six widths,
  AVIF and JPEG), ADR 0068 (each page asks for the width it shows), ADR 0072 (a bag's page and its
  gallery), `docs/design/store.md` (the zoom, drawn in 11.0b)

## Context

The brief asks for a zoom close enough to see the stitching; 11.0b drew it: the photo on the whole screen
in the native `<dialog>`, the close button with the focus, a click or a tap 2.5 times closer, the mouse or a
finger moving over it, the arrow keys between the photos (the next to the left in Persian and Arabic), Esc
back to the photo it opened from. It was split from 11.4f, which built the gallery it opens from, as the
riskiest part: a mouse, a finger, a pinch and the keyboard each have to work. The plan kept the drawing and
added three things, approved with it (the developer, 1405/10/03: «شروع کن»): a swipe between the photos, two
fingers taking a photo closer, and a magnifier on a phone's large photo.

## Decision

1. **The browser's own modal `<dialog>`** (`web/store/src/catalog/Zoom.tsx`), as the menu and the search
   are: the keyboard stays inside it, Esc closes it, and so does Android's Back (Chrome hands a modal dialog
   its close request), so Back on a phone does not leave the bag's page. The page under it does not scroll
   (`html:has(dialog[open])`). **Mounted only while it is open**: nothing of it is in the page before, and
   nothing it shows is asked for before it opens.
2. **Opened by the large photo itself**: a button laid over each photo of the strip, not around it, so the
   photo keeps its own words for a screen reader («بزرگ‌نمایی عکس ۲ از ۳»). Only the photo in view is a stop of
   the keyboard, since a focus on another would scroll the strip to it. A `zoom-in` cursor on a computer; on a
   phone's width, and on a wide screen no pointer hovers over (a touch tablet), where no cursor shows, a small
   magnifier in the photo's corner, its only sign that the photo opens. Not by `(hover: none)` alone: Chromium
   drops that match while it takes a whole page's picture, so the phone's screenshots would not show the sign
   a phone shows (found when the review moved it from the width to the pointer).
3. **As drawn**: the store's cream, the close button at the top's end, and at the foot one bar with the photo
   before, «عکس ۲ از ۳» (said by a screen reader as it changes), the next and the zoom's button
   (`aria-pressed`, filled in the accent when closer). A bag of one photo has the zoom's button alone.
4. **The photo whole first**, with 80 px above and below it for the buttons on a computer, so the bar never
   covers the bag until it is taken closer; never more than a tenth of a short screen's height each.
5. **Closer and back**:
   - a click or a tap: 2.5 times, the drawing's; the zoom's button the same, about the middle;
   - two fingers, and a trackpad's pinch (the wheel with Ctrl, anywhere on the zoom, its buttons included, so
     the browser's own page zoom never takes it): from whole to four times, the point between the fingers kept
     under them; pinched back to nearly whole, whole, and a finger left on the screen goes on from there;
   - closer, a mouse moves the photo with it (its edge at the screen's edge shows the photo's edge, as
     drawn), a finger drags it, and the arrow keys move it by 15% of the screen; it never moves past its
     edges.
6. **Between the photos**: the arrow keys (the next to the left in Persian and Arabic) and the bar's buttons;
   a finger swipes, far or fast enough. **No wrap** from the last to the first, as the drawing had: the bar's
   button at an end is `aria-disabled` and faded, and a swipe past an end gives a little and comes back,
   since a strip that jumps across all the photos does not read as one more step.
7. **Every gesture is the script's own** (`touch-action: none` on the photos, pointer events), with no
   package. Why not the browser's: its pinch takes the whole page closer, the close button and the bar with
   it; and its scrolling cannot hand a swipe begun with one finger over to a pinch when a second comes.
   Why no package (ADR 0059, the brief): the geometry is a few functions, apart in `zoomView.ts` with tests
   of their own, and a package is code from outside and weight on a mobile connection. Photos move by
   `transform` alone, on the store's curve after a tap or a key and under the finger while it moves; nothing
   moves under «reduce motion».
8. **What it downloads**: each photo first with the file the page already has, asked for by the gallery's
   own `sizes`, so the zoom opens at once; its **largest file** (2160 pixels, or the photo's own width) only
   once it is taken closer (by two fingers once they have really spread, not when they only touch), laid over it and faded in when it has come. The photos beside the one in view
   are drawn too, for a swipe to show, with the page's file. Why not the largest at once: a visitor who only
   turns the photos would download several hundred kilobytes each for nothing.
9. **Its script stays in the page's**, not loaded on its own when it opens: under 4 KB compressed (measured
   minified, with the round button, the signs and the photos' addresses the page already has), where a file of its own would cost a round trip on a slow connection at the moment of
   the click. The brief's "load heavy modules on demand" is for engines of another size.
10. **A screen turned** (its width changed): the photo whole again, and the strip on it at once, not gliding
    from where the photo stood on the old width.
11. **Closed on another photo**, the gallery is on that one at once and the focus on it, not on the photo
    that opened the zoom: the browser's own return of the focus would scroll the strip back to that one.

## Consequences

- The zoom is as sharp as the workshop's photos are large: a photo sent through a messenger is about 1280
  pixels wide (docs/design/store.md, O.12), soft at 2.5 times on a computer. Photos at the camera's size, sent
  as files, are what shows the stitching.
- Tested in `web/store/screens/zoom.spec.ts`: by the mouse, the keyboard and the bar on a computer; the arrow
  toward the next photo in fa, ar and en; a bag of one photo; a phone's swipe, tap, drag and two fingers,
  through Chrome's own touch input; no largest file before a photo is taken closer; and the zoom open in the
  three languages at both widths; a swipe in English and past the first photo; «reduce motion». The geometry
  in `zoomView.test.ts`.
- Not tested by a machine: Android's Back closing it and an iPhone's Safari, which only a phone shows; the
  developer's own phone is the check.
