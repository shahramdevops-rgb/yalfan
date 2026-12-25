# ADR 0069 — The colours guessed from a bag's photo: thirteen names a buyer finds bags by, read by the API from the photo as it is stored

- Status: accepted
- Date: 2026-12-22 (1405/10/01)
- Written in: roadmap task 11.4g
- Builds on: ADR 0060 (the store's API), ADR 0064 (the store's lists and their colour filter), ADR 0065
  (search), ADR 0067 (the photos, made into every size by the API), ADR 0068 (the circles cut from a
  bag's photo)

## Context

Planned as a photo of each cloth from close up, 11.4g was turned by the developer in its plan, from how the
workshop really works: colour does not matter in production at all, the workers are given only the model,
and a buyer buys the colour he wants, the one in the photo («چیزی که توی عکس هستش فروخته میشه»). So the
store's bags are to come from their photos rather than from the model's fabric × colour bags (11.4i), and
the operator types no colour. But a buyer still looks for one: «کیف زرد» on Google, «کیف رودوشی زرد» in
the store, so the filter and the search keep colours, which the backend guesses from the photo, with no
word written under a circle, which shows the colour itself (the developer, 1405/10/01). This task is the
guess alone, first, because it was the one unknown: whether the workshop's photos, with their people,
streets and prints of many colours, can be read at all.

## Decision

### The names

1. **Thirteen, fixed: black, white, grey, cream, brown, red, orange, yellow, green, blue, navy, pink,
   purple** (`ColourFamily`). Why fixed: the guess must know what each name looks like, which the operator
   could not be asked to say, and a buyer's filter stays short and the same in the three languages. The
   panel's colour list stays production's until 2.12. The API sends the code; each frontend has its words.
2. **A bag has up to three**, the largest first: a print has several colours, and a buyer looking for any
   of them should find the bag. More would put it under every colour of its print.

### The guess

3. **Read by the API when a photo is stored, from a copy 160 pixels on its longer side.** The picture is in
   memory then, and a print's flowers are still a few pixels wide there. Measured on the developer's computer
   over the 43 photos below: 6.4 milliseconds in the middle, 11.9 at most, beside the seconds the sizes take
   (ADR 0067 point 16); its work is bounded by the copy's size, whatever was sent. **A picture libvips
   cannot turn for the guess is kept with no colour** (found by the review): a guess is a hint the operator
   puts right, and a good photo is not refused for it.
4. **The ground is set aside first**: what joins the top edge or a side by small steps (a wall, a sheet),
   and the same colours wherever else they are, such as between the straps. Not from the bottom edge, where
   a bag often stands or is cut off. When that leaves under 12% of the photo, the search took the bag
   too (a white bag on a white sheet, a bag that fills the photo), and the whole photo is read.
5. **Each pixel is named by its lightness, chroma and hue in OKLab**, which follows the eye: very dark is
   black, barely coloured is black, grey or white by lightness, and the rest by hue, lightness settling the
   neighbours (pink from red, navy from blue, brown and cream from orange and yellow). Not by the nearest of
   some sample shades: tried first, and every photo came out grey, since a photo's colours are paler and
   darker than any sample.
6. **The middle counts more than the edges** (at an edge a quarter as much), where a bag rarely is.
7. **A colour is named when it has 12% of what is left**, weighted to the middle. The edges between the names were set
   on the workshop's photos, so a cream cloth in the shade of its own folds stays cream, not brown.

### How well it reads

8. **Measured on 43 of the workshop's photos** (the 16 it gave and 27 from its Instagram page, on the
   developer's computer in `artifacts/`, which is not committed), drawn on two sheets for the developer,
   each photo beside the colours named, and accepted by him (1405/10/01: «درسته»): right for a bag alone on
   a plain ground, its main colour nearly always, a print's second colour often; weak where a person, a
   street or a wall fills the photo, whose clothes and stones are read as the bag; a print's small colour
   under 12% (the yellow of sunflowers on cream) is missed. **So the operator puts a wrong guess right** in
   the panel (11.4i), and nothing more is spent on the guess now: no model that finds the bag in a photo,
   which would be a large dependency for what a glance by the operator fixes.
9. **For 11.4i:** the store's main photo of a bag is the one the guess reads best when it shows the bag
   alone; which of a bag's photos the guess reads, and how the operator's correction outlives a new guess,
   is settled there.
   *Settled by ADR 0070:* a bag's colours are its first photo's; the operator's correction is 11.4j.

### Its tests

10. **The rules on drawn pictures** (the domain's tests): each name from the shade it usually means, the
    shades between two names, a bag on a sheet, two cloths, the sheet between straps, a small label, three
    at most, a white bag on white.
11. **Two of the workshop's own photos, made 540 pixels wide, through the real store of photos** (the
    integration tests), holding only the colours a buyer would surely say: pink for the navy backpack with
    pink flowers, red and brown for the kilim with its camel strap. The third colour named may change with a
    copy's edges, so it is not held. **The workshop's photos may be in the repository** (the developer,
    1405/10/01: «سخت نگیر … این عکس ها رو خودشون به من دادن که بذارم توی سایت»; the woman in them works for
    the workshop's advertising). This changes ADR 0068 point 18's second reason; its drawings stay in the
    store's screenshots for the first, that a drawing shows a page's layout as well. These two show no one.

## Consequences

- `IPhotoFiles.SaveAsync` answers the colours with the photo's size; nothing keeps them until 11.4i, which
  stores them with each bag's photos, shows them on the model's page to be put right, and gives them to the
  store's filter and search.
- A colour's list becomes a page for search engines («کیف زرد یلفان»), which ADR 0064 said it would not
  be: with the store's half of 11.4i or in 11.6 (built there, ADR 0088). The colour's word goes where the eye cannot help: a page's
  title, a photo's words for one who cannot see it, and what search engines read; never under a circle.
- The thirteen names are the store's: a fourteenth is a change here and in both frontends' words.
- The photos already stored have no guess; they are test data only, and 11.4i guesses them again from their
  copies when it stores the colours.
