# ADR 0087 — The store's first page in the second look: each photo chosen from the bags until the workshop puts its own in, by a screen «فروشگاه» of the panel, in five kinds of place, one photo in each

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 11.4h
- Builds on: ADR 0027 (the history), ADR 0061 (the store's shell), ADR 0064 (the first page and the lists), ADR 0066
  (what the store keeps for a minute), ADR 0067 (the photos' files), ADR 0068 (the photos in the store), ADR 0070 (a
  store bag of its own), ADR 0072 (a card's photo growing into its page), ADR 0074, 0075 and 0083 (the photos' backup,
  restore and unused folders), ADR 0077 (the story's page), ADR 0085 (the prints)

## Context

The first page was still the first look's. The developer kept the second look's drawing as it is (1405/10/04;
docs/design/store.md, "Its pages"): a headline beside one tall photo, the groups, the eight newest bags, the
workshop's steps, the prints as squares.

The drawing was made with photos chosen by hand. The workshop has a photo of each bag and none of its own workshop
yet, and it puts in its own content (the panel, never the developer). The plan proposed the page first and the
panel's screen after it, in two tasks; he wanted them in one (1405/10/04: «همه رو توی یه تسک انجام بده و به دوقسمت
تبدیلش نکن»).

## Decision

### Where each photo comes from

1. **The page is whole with no photo of its own.** Each place takes the bags' photos until the workshop puts one in,
   and takes them again when it is taken off. Why: a page that waits for somebody opens with holes, and a photo chosen
   once goes stale while the bags change under it.
2. **The top: the newest bag's first photo.** Its sewn label then says «تازه‌ترین کیف» and the bag's name, and is the
   way to the bag. Over a photo of the workshop's own it says «کیف پارچه‌ای، همدان» and «یلفان» and opens nothing:
   nobody has said which bag is in it. The bag at the top is not among the eight under it, nor in its group's frame,
   while there are others enough.
3. **A group: its two newest bags, of two models where it has them, side by side.** One bag's tall photo in a wide
   frame loses its strap and its foot; two halves are nearly as tall as the photos. The workshop's own fills the frame.
4. **A step: words alone** until the first of the three has a photo; from then on the ones with none show the woven
   ground of a bag with no photo (docs/design/store.md), so the three stay level. No bag's photo stands in for the
   workshop at work: it would say something the photo does not show. The story's page has the same three.
5. **A print: a close look at the cloth of a bag that has it**, the one with the fewest other prints, then the newest,
   two prints sharing a photo only where they have no other. The crop is one place for every photo (50% across and
   88% down, 2.6 times closer), chosen by eye on fifteen of the workshop's photos: higher up it showed straps. The
   prints on the most bags first, six at most, and the part is not there with fewer than two, one alone being no
   choice. A photo of each cloth is still not asked for (11.4g).

### The workshop's own

6. **Five kinds of place, not a free page:** the top, each group, and each of the three steps
   (`StorePagePlace`). Why not a page builder, or a row of slides: the drawing has these places, three people keep the
   shop, and what can be laid out freely can be laid out badly.
7. **A table of its own, `store_page_photos`**, not a column on the category or a row among a model's photos: the
   rules of a bag's photo (its order, its colours, its bag) are none of theirs. A unique index over the place and the
   group, for the rows not taken off, keeps it at one for each.
8. **The files are kept as a bag's are**, by the same code and in the same volume: every size made on arrival, the
   original kept and never served, `/photos/<id>/…` (ADR 0067). So the store, the proxy and the policy needed nothing.
9. **Another photo in a place: the new one saved first, then the old one's files deleted.** The other way round from
   taking one off, whose files go first (ADR 0067 point 20): here a failed save would leave a hole on the first page.
   Files that cannot be deleted then go with the daily look at the folders, their row being taken off (ADR 0083).
   The panel says which photo the new one takes the place of (`replaces`), so one put in by somebody else since the
   page was read, an hour ago or in the same instant, is not deleted unseen: the late one is refused
   (`catalog.page_photo_put_meanwhile`), its files are removed, and the page shows what is there (found by the review).
10. **Every staff role may**, as with the bags' photos, and each is in the audit log: who put which photo where and
    who took it off. It is shown on no page: a model's history is about a model, and this is about none.
11. **A group shows its photo only while the store has a bag of it**, and the groups' part is there only while
    there are two or more: one alone is every bag, and no choice. Under a group the panel says which of these keeps
    it off the page.

### In the panel

12. **A page «فروشگاه» in the menu, after the models**, with the frames in the first page's own order, each in
    its shape there, and under an empty one a line that says what the store shows instead. No «ذخیره»: a photo
    chosen or dropped on a frame is put in at once, as on a bag's strip. Its cross takes it off, asked first, since
    the file is gone for good. For the same reason one dropped on a photo asks before it takes its place, since a
    drop can miss its frame; one chosen with «عوض کردن» does not, since the button says what it does. The parts of
    the bags' strip (a photo on its way, one refused, the drop) are shared with it (`PhotoParts.tsx`,
    `sendPhotos.ts`), so both behave alike.
13. **The place is in the address, `PUT /panel/store-page/photos/{place}`**, in small letters and held to the five by
    the route itself: ASP.NET reads an enum in a path by its exact capitals, and answered 400 to `top`.

### In the store

14. **The photos come with the catalog** (`page` and each group's `photo`), not by a question of their own: every page
    of the store has the catalog already, and it is kept for a minute (ADR 0066). So a photo put in is seen within
    about a minute.
15. **Each frame says how wide its photo is cut**, not how wide the frame is: a photo on its side in the tall frame
    is drawn at more than twice the frame's width, and asked for by the frame's width it was soft.
16. **The photo at the top is asked for at once**, the rest as they come near.

### Kept out

17. **The drawing's small labels over the headings, «جدید» on a card and the button at the grid's end**: the first
    are a tell of a generated page (docs/design/store.md, 11.0b), «جدید» waits for the workshop to say how long a
    bag is new, and the third says again what stands beside the heading.
18. **The collections, for now.** The question was put in the plan and got no answer, so this is the assistant's
    proposal and not his decision: the look he chose has none, no list of them exists, and the prints and the
    groups already divide the bags. To be asked again if he or the workshop misses them.

## Consequences

- One migration, `StorePagePhotos`: one new table, nothing changed in the others.
- **«A photo in use» is now the rows of two tables**, written once for the API (`PhotosInUse`) and again in the
  backup's script, which reads the dump: `backup.sh` stops if either table is not in it, since a table it does not find
  would read as every photo there taken off. The unused folders (ADR 0083), the backup (ADR 0074) and the
  restore (ADR 0075) all count both, and the stack's check holds each to a photo of the first page.
- **A release rolled back past this one does not know the second table.** Its API would delete the first page's
  photos as unused within a day (ADR 0083: a folder more than a day old, ten at most), and its backup would begin
  to let their copies go. The runbook says so (docs/server.md, "Roll back"):
  `restore.ps1 -Server yalfan -Photos` after going forward again.
- **A photo just changed leaves its place empty in the store for up to a minute**, ten on a quiet store (ADR 0066
  point 10): the catalog kept there still names the old one, whose files are gone, as with a bag's photo taken off (ADR
  0068). Accepted: keeping the old files a while would leave a photo somebody asked to be gone open at its address
  (ADR 0067 point 20), and would count among the unused ones the brake of ADR 0083 counts.
- The first look's band is gone, and with it the 20 cards of ADR 0064 point 8 and the circles of its point 12.
- The screens show both states: Persian and Arabic with no photo of the workshop's own, English with some of each kind.
