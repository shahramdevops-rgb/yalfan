# ADR 0068 — The bags' photos in the store: at its own address, in the width each page shows them; the second look's card and list

- Status: accepted
- Date: 2026-12-22 (1405/10/01)
- Written in: roadmap task 11.4d
- Builds on: ADR 0060 (the store's API), ADR 0061 (the store's shell and theme), ADR 0062 (the store in
  the stack and its policy), ADR 0063 (its screenshots), ADR 0064 (the first page and lists), ADR 0066 (a
  bag's page), ADR 0067 (the photos, put in by the workshop)

## Context

The workshop puts its photos in on the model's page since 11.4 (ADR 0067), and the store showed none: each
card's frame carried the label sewn on the bags (ADR 0064 point 11). The second look (11.0c,
`docs/design/store.md`, "The second look") is made of those photos. Its building was split in 11.4d's plan
(1405/10/01, the developer: «شروع کن»), because as written it held three pages, a change to the API, two
places in the panel and some fifty of the store's pictures made again: this task brings the photos to the
store and builds what all three pages show, the card, with the list around it; a bag's page is 11.4f, the
cloth from close up 11.4g (if the workshop can take them), the first page 11.4h, last.

## Decision

### What the API sends

1. **Each shown pattern's photos, in the operator's order**: a bag's page all of them, the catalog only the
   first two, the card's and the one under the pointer. Why the catalog no more: it is one answer with every
   bag, kept a minute by the API and the store's server (ADR 0060, ADR 0061), and a card shows two.
2. **Only of a pattern the store shows, of a model it shows.** A photo of a cloth no longer made, or of a
   model taken out of the store, is never named to the public, so its address stays unguessable (ADR 0067
   point 18). The one place that decides what the store shows, `StoreShelf`, decides this too; a test holds
   both cases.
3. **Each photo with its own size and the widths it is made in**, so the store never repeats the API's rule
   of which widths a photo has (ADR 0067 point 12).

### Where the browser gets them

4. **At the store's own address, `/photos/*`, handed by Caddy straight to the API**, as at the panel's.
   Why: one origin for the pages and their photos, so the store's policy needs nothing beyond `'self'`, a
   phone opens no second connection, and no other domain is asked (the brief). Why not through the store's
   server: a photo is a file kept for a year, which that server has nothing to add to. So the API answers the
   store's host too: `STORE_HOST` joins its `AllowedHosts` (ADR 0008 point 13), where Caddy sends it nothing
   else. The stack's check reads the API's own refusal of a missing photo at the store's host, never the
   store's "not found" (found by it: without the host, the API refused every photo there).
5. **Where nothing stands in front, the store's server forwards them itself**: `next dev` and the
   screenshots (ADR 0063). Its proxy (`src/proxy.ts`) forwards only the API's own pattern, an id, a width and
   AVIF or JPEG, so no other address of the API can be reached through it. Not a rewrite in
   `next.config.ts`, whose address is fixed when the store is built, while the screenshots read another API
   than the image's.
6. **A plain `<img>` in a `<picture>`, AVIF first and JPEG for a browser that cannot read it**, not
   Next.js's image: the API made every size when the photo came (ADR 0067), and Next.js's image server would
   make them again, on the store's server, keeping its own copies.
7. **Each page says how wide it shows a photo** (`sizes`, in `src/catalog/photos.ts`, following the grid in
   `globals.css`), so the browser asks for the smallest file that fills it on that screen: a card's photo is
   the 360 one at a computer's width and on a phone of ordinary sharpness, a bag's own photo 720 and 540.
   The screenshots' tests hold those numbers.
8. **What a page shows as it opens is asked for at once and first** (the list's first row, a bag's own
   photo); the rest when the visitor comes near it.
9. **Words for one who cannot see a photo**: none on a card, whose link already names the bag and would
   otherwise be read twice; a bag's own photo is named by the model, the fabric and the colour, made from the
   names (ADR 0067 point 5).

### The card, as drawn

10. **The photo in its 4:5 frame with 12-pixel corners, then the model in bold, its fabric and colour, and
    the model's cloths as small circles**, three and then how many more. The group's line under it is gone:
    the drawing has none, and the list's filters and the bag's page say it. Under the pointer the photo comes
    a little closer and the second one shows over it; the keyboard's focus sees the same.
11. **Only a screen whose pointer hovers asks for the second photo**: its sources are for
    `(hover: hover)`, and a phone gets an image of nothing, so it downloads no photo it would never see.
12. **A circle is a square cut from the middle of that pattern's main photo**, from its smallest file,
    until the workshop has a photo of each cloth (11.4g, asked in the plan, not yet answered): near enough to
    the cloth on a bag photographed on its own, though it may fall on a strap. A pattern with no photo is a
    circle of the tint; a model made in one cloth shows none, since its circle would only repeat the photo.
    Read by no one: the bag's page offers each cloth.
13. **A bag with no photo yet shows the drawing's woven ground**: the cloth's weave in the tint, a stitched
    line inside its edge and «Yalfan», drawn by the stylesheet (no `style` attribute, which the store's
    policy refuses, ADR 0062).
    *Changed by ADR 0070 (11.4i):* a bag is made by its first photo and a model with none is not in the
    store, so the ground stays only as a fallback.

### The list, as drawn

14. **The way back, the title with how many bags the choice leaves, the filters in one tinted box, the
    grid**: two across on a phone and a tablet, four from 64rem, as drawn. Each row of the box is named at
    its start; the way to take every choice off stands in it once there is a choice that leaves some bag
    (with none, the page's own button does it). The count is still the one element read out when a choice
    changes it.
15. **On a phone the box's rows are still swiped sideways** (ADR 0064 point 10), now to the box's own edge.
    The drawing wraps them; wrapped, its three rows took most of a phone's first screen, and the bags are what
    a visitor came for.
16. **Left out, each for a reason**: the price, with the place to type it (11.5); the drawing's «جدید» on a
    card, since the workshop has not said how long a bag is new, and a rule is not invented (CLAUDE.md); the
    row of prints, with the field that names them (11.5).

### The theme

17. **The second look's sizes go into `globals.css` first**, by role: corners by what they round (8 pixels a
    small picture, 12 a card's photo and the filters' box, 16 a large photo), buttons and filters pills; two
    soft shadows, for where the drawing puts them; the column at most 1320 pixels; headings in Vazirmatn's bold
    in all three languages, Cormorant left to the wordmark and the first page's English headline; the outlined
    button a pill; the phone menu's rows, links and not headings, in medium. The colours stay (O.12b).

### The screenshots

18. **The sample's photos are drawings**, answered by the stand-in API at every width and in both formats as
    SVG (`screens/drawings.ts`): the pictures check how a page lays a photo out, which a drawing shows as well;
    the workshop's photos show people and the repository is public; the files the API really makes are held
    by its own tests and the stack's check. The sample's first model has a pattern of one photo, one of three
    and one of none.
    **Changed by ADR 0069 point 11 (1405/10/01):** the workshop's photos may be in the repository, at the
    developer's word; the drawings stay for the first reason.

## Consequences

- A CDN in front of the store (11.7) would keep a photo taken off for everyone, so there it must be cleared
  when one is (ADR 0067 point 20).
- A photo just taken off is still named by the catalog the store keeps for up to a minute (ADR 0060, ADR
  0061; longer while the API cannot be read), and its address then answers "not found": a card shows its
  frame's tint there, a bag's page its words. Accepted (noted by the review): it lasts a minute, and a copy
  kept for less would ask the API on almost every visit.
- On a phone a list page asks, beside each card's photo, the smallest file of each cloth its circles show:
  some 20 KB each, only near them. A photo of each cloth (11.4g) would make that one file per cloth for every
  model sewn from it.
- A bag's page shows only its pattern's main photo, in the first look's layout, until 11.4f (its small photos,
  the zoom, the cloths as squares); the first page keeps the first look's band until 11.4h (built, ADR 0087).
- The server needs nothing new in its `.env`: Caddy's rule is in its image, and the API's `AllowedHosts`
  takes `store.localhost` until `STORE_HOST` is set there (11.2d), a name no visitor reaches.
