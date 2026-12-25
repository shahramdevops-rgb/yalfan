# ADR 0067 — The bags' photos: put in by the workshop on the model's page, of each fabric and colour, in files beside the database, made into every size by the API

- Status: accepted
- Date: 2026-12-21 (1405/09/30)
- Written in: roadmap tasks 11.4 and 11.4b, built as one
- Builds on: ADR 0008 (the stack, its volumes and users), ADR 0013 and ADR 0027 (the audit and the
  history), ADR 0023 (a model's fabrics, each with its colours), ADR 0024 (the model's page), ADR 0025
  (one save after another), ADR 0030 (the question before a removal), ADR 0045 (the backup), ADR 0060
  (the store's switch)

## Context

The store's second look (`docs/design/store.md`) is made of photos, and the catalog has none. The
developer was clear about whose work they are: the workshop puts in its own photos and names, and what is
built here is the place to do it («ما یه محیط درست میکنیم که خودشون بتونن عکس ها رو اپلود کنن و اسم هاشون رو
هم بذارن», 1405/09/30). So the upload and its screen are one task, not a backend first and a screen later.
The store itself shows the photos in 11.4d.

## Decision

### Whose photo it is

1. **A photo belongs to a model in one fabric and one colour**, not to a bag and not to the model alone.
   Why: choosing a colour in the store must bring that colour's photos (the developer, 1405/09/24), and
   the sizes of one colour look the same. Only a fabric and colour the model is made in takes one.
   *Changed by ADR 0070 (11.4i):* a photo belongs to one bag of the store, `ProductPattern`, made by its
   first photo.
2. **The order is dragged and the first is the main photo**, the one on the bag's card. Why no «main»
   switch: the order says it already, and two controls could disagree.
3. **Twelve at most for one fabric and colour.** More than a page shows well, and it stops a phone's
   whole folder dropped by mistake. Two people adding the twelfth at the same moment may leave thirteen:
   accepted, since it harms nothing (they show and are dragged like any others), and a lock for it would
   hold the model while a photo is made.
   *Changed by ADR 0070:* twelve at most for one bag.
4. **A switched-off model takes photos too.** A photo is not production: a new model may be photographed
   before it is turned on.
5. **The text for those who cannot see the photo is made from the names** (model, fabric, colour), in each
   language, never typed. Why: the operator gets no field for something nobody in the workshop would
   know what to write in.
   *Changed by ADR 0070:* the store names a bag by its fabric and the colours guessed from its photo.

### On the model's page

6. **The last card of the model's page, «فروشگاه»**, not a screen of its own: the name and the description
   the store shows are on that page already. The store's switch (ADR 0060) stands at its top, which 11.5
   was to give a place, and beside it the sentence that the name, the description and the photos of a model
   in the store are seen by everyone (asked by ADR 0066).
7. **A strip per fabric and colour still made**, plus those no longer made that have photos, marked
   «غیرفعال», which take no new one (the API refuses it too): otherwise a photo nobody wants public could
   not be reached.
   *Changed by ADR 0070:* a strip per bag, «کیف ۲» with its telephone code, and «کیف تازه» to make one.
8. **Several files at once, chosen or dropped from the computer; each is a request of its own**, one after
   another. Why: one refused does not take the others with it and is named by its file, and each photo
   shows as soon as it is ready. A file dropped beside its place does nothing, where the browser would
   have opened it over the panel.
   *Kept by ADR 0071 (point 11), with no «ذخیره» button:* the strip says how many are on their way, the
   browser asks before the page is left meanwhile, and «ذخیره شد» says when they are all in.
9. **A mouse drags the photo itself, a finger its handle**, since a finger on the photo scrolls the page;
   the arrow keys move it from the handle. A new shared part, `SortableGrid`: `SortableList` moves rows up
   and down, and photos stand beside each other.
10. **The panel asks for JPEG, PNG and WebP alone**, so an iPhone hands over a JPEG in place of its own
    HEIC, which most browsers cannot show.

### The files

11. **Outside the database, a folder per photo** under `Photos:Directory`: a Docker volume in the stack,
    `artifacts/dev-photos` in development. Why: the nightly backup makes the whole dump in memory (ADR
    0045) and photos would soon not fit; a database also grows slow to copy and restore with them. Each is
    made beside its place as `<id>.making` and moved there whole, so a photo is never found half made; on
    Windows that move waits out a file another program holds open for a moment (ADR 0076).
12. **Every size is made when the photo comes, by the API, with libvips** (NetVips): 360, 540, 720, 1080,
    1440 and 2160 pixels wide, never wider than the photo itself. Why not a service that resizes on
    demand: one more thing to run, to secure and to fill the disk, for some hundred photos. Why
    libvips: its licence costs nothing, and it reads a photo in strips, so a large one does not fill the
    server's memory. It is in the image for Linux and, on the developer's Windows, beside the tests.
13. **Each size as AVIF and as JPEG.** Why: measured on fifteen of the workshop's photos at 540 pixels, an
    AVIF weighed 27 KB, a WebP 51 and a JPEG 53, looking the same. AVIF halves what a phone downloads;
    JPEG opens everywhere; WebP would have been a third file for nothing.
14. **The file as it was sent is kept and never served.** Kept, so another size can be made later without
    asking for the photo again. Never served, because a phone writes where the photo was taken in it. The
    copies carry none of the camera's data and are turned the right way up; a picture with no ground gets
    a white one.
15. **What is taken in is checked by its content**: its first bytes say JPEG, PNG or WebP; 25 MB at most;
    120 megapixels at most, since a file of a few kilobytes can claim to be far larger and fill the
    memory; and a file cut off on the way is refused, not shown with a grey half (found by a test:
    libvips' own thumbnail of a file does not notice).
16. **One photo is worked on at a time, with one core left free.** Ten sent together take turns, and the
    office's other requests are not kept waiting. Measured on the developer's computer: 0.7 to 1.9 seconds a
    photo; held to two cores, as the server has, 3 to 5 seconds, a small request beside it answered in 23
    milliseconds (16 with no photo), and the whole API at its highest in 267 MB. Not measured on the server.
17. **The request's body is the file itself**, not a form around it: nothing is written to a temporary
    file, and a form's own protection against foreign pages is not needed where the login is a header.

### Serving them

18. **`/photos/{id}/{width}.avif` and `.jpg`, open to anyone.** Why: an `<img>` cannot send the panel's
    login, and the photos are made to be public. A photo whose model is not in the store has an address
    nobody can guess, given by the panel alone. Kept by a browser for a year, since what is at an address
    never changes: another photo is another address. "Not found" is not kept.
19. **Caddy forwards `/photos/*` at the panel's host**, not at the contractors', which shows none. The
    store's host comes with its pages (11.4d).

### Taking one off

20. **Its files are deleted, original included, and its row stays with the time it was taken off.** Why
    deleted: photos may show people, and one who asks to be taken off must be. Why the row stays: the
    model's history says who added it and who took it off (the audit has both). The files go first: a row
    with no files shows a gap and can be removed again, files with no row would stay for good, unseen.
    **A browser that already has the photo may keep it for its year** (point 18; asked by the review): no page
    names it any more, and a shorter time would not take it from someone who has seen it. A CDN in front of
    the store (11.7) would hold it for everyone, so there it must be cleared when a photo is taken off.
21. **A question before it**, with the photo in it, since it cannot be taken back (ADR 0030).

## Consequences

- **The photos are not in the nightly backup.** Before the workshop's own photos go on the server they
  must be: 11.4e. Until then the server holds test data only.
  *Changed by ADR 0074 (task 11.4e):* the nightly run backs up each photo once, encrypted, and the pull
  copies them off the server; the restore gives them back from 11.4l.
- A server that stops dead while a photo is being made may leave files with no row, which no page names.
  11.4e, which reads the rows and the files side by side, removes them. *Moved to 11.4m by ADR 0074; done there, ADR 0083:
  the API removes them itself, a day old, once a day.*
- The restore of a backup onto an empty server brings the rows without the files, until 11.4e.
  *Until 11.4l, by ADR 0074.*
- `check-photos` in the API's image makes a picture into a photo and removes it (with `--keep` it stays, for
  the stack's check of the backup, ADR 0074): the stack's check and the
  server's run it, so an image without libvips, or a folder the API may not write, is found there and not
  by the operator.
- NetVips' native part is under the LGPL, used unchanged as its own library, which asks nothing more of
  the project.
- Left for their own tasks: the photos in the store (11.4d) and their gallery and zoom (11.4c); the photo
  of a cloth from close up, of a group and of the first page (11.4d's plan; the last two built, ADR 0087); videos, after 11.7.
