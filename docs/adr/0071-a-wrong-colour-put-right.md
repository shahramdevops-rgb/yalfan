# ADR 0071 — A wrong colour put right: the operator's colours kept apart from the guess, and the photos said to be saved

- Status: accepted
- Date: 2026-12-23 (1405/10/02)
- Written in: roadmap task 11.4j
- Builds on: ADR 0067 (the photos), ADR 0069 (the colours guessed from a photo), ADR 0070 (the store's bags
  from their photos)

## Context

A store bag's colours are guessed from its first photo (ADR 0069, ADR 0070): right for a bag alone on a plain
ground, wrong where a person or a street fills the photo, or where a print's small colour is under the guess's
share. A buyer filters and searches by them, so a wrong one hides the bag from the buyer who wants it. The
operator puts it right in the panel; the guess must never undo him.

With it, the developer's request after looking at 11.4i: a «ذخیره» button for the photos («باید یه دکمه ذخیره
تغییرات بذاریم که کاربر عکسی رو اگه اپلود کرد نره و بعدش ریلود رو بزنه»). In the code and the tests, a photo is
saved the moment its tile turns from «در حال فرستادن…» into the photo, and shows with no reload. What could
look unsaved: the photos go one after another, a few seconds each, so a reload while some are still on their
way loses those; and the store shows a change up to a minute later (ADR 0060 point 19), the first reload after
that minute still answered from the old copy (ADR 0061).

## Decision

### The colours

1. **The operator's colours are a column of the bag, `chosen_colours`, kept apart from each photo's guess**:
   null when he has put nothing right, the bag then showing its first photo's guess; a list, most first as he
   left them, when he has. Why apart: a new guess comes whenever another photo is dragged first, and it must
   not undo him; and the guess stays on each photo, so nothing is guessed again.
2. **An empty list is a correction too**: none of the thirteen, the store then naming the bag by its fabric
   alone. Why: the guess may name a colour the bag has not, where nothing of the thirteen fits.
3. **The guess's own colours chosen again, in any order, are no correction**: the column goes back to null and
   the bag follows its first photo again. Why: they mean the guess was right, and a bag that keeps the
   operator's copy of a guess would not follow a better photo dragged first later.
4. **At most three, each once**, as the guess names (ADR 0069 point 2): more would put a bag under every
   colour of its print. A fourth is refused, `catalog.too_many_colours`, and the panel never offers one; one
   named twice is `catalog.colours_repeated`.
5. **One route, the whole list**: `PUT /panel/catalog/products/{id}/patterns/{patternId}/colours`
   `{ "colours": ["navy", "pink"] }`, by every staff role as for the rest of the catalog, answering every bag
   of the model. Compared with the guess of the photo first at that moment, which another user may have
   dragged there meanwhile. The panel's bag carries `colours`, those the store shows, and `coloursChosen`.
6. **The store's API sends the operator's colours where he has put them right**, else the guess, in the same
   field as before, so its contract and the store's pages do not change: the filter, the search, the titles
   and a photo's words follow (ADR 0070 points 15 to 20).
7. **The history tells it on the bag**: «کیف ۲ فروشگاه، رنگ‌ها: حدس از عکس ← سرمه‌ای، صورتی», the column's
   codes joined by commas in the audit, null said «حدس از عکس», an empty list «—». A photo's own guess stays
   out of the history (ADR 0070).

### The panel

8. **A row «رنگ» on each bag's strip, under its fabric: the thirteen as circles in their own colour, with no
   word beside them** (the developer, 1405/10/02: «رنگ ها رو نمیخاد اسم هاشون رو کنارشون بیاری»), the bag's
   ticked, in the store filter's order. Each circle's word is its accessible name and its tooltip, so a screen
   reader says it and a pointer held over it shows it, telling navy from blue. A tap is saved at once, as a
   fabric is, and shown before the answer, so a second tap reads the first (*and is put on what the first's save
   left, since 11.5d: on a slow line the page alone lost one of three, ADR 0085 point 6*). At three, the others
   are faded and cannot be pressed, a line saying why.
9. **A quiet line under them says whose colours they are**: guessed from the main photo, to be tapped where
   wrong; or the operator's, which a new main photo does not change.
10. **The circles' shades are the panel's own theme colours, `swatch-*`**, in `web/panel/src/index.css`, not
    the shared theme: no other app shows them (ADR 0029, ADR 0048).

### The photos said to be saved, with no «ذخیره» button

11. **No button: each photo is saved as it comes, as before (ADR 0067 point 8), and the strip says so** (the
    plan's proposal, «الف», accepted by the developer on 1405/10/02: «پیش فرض ها اوکیه»): while photos are on
    their way, «۲ عکس در راه است؛ تا همه برسند، صفحه را نبندید»; the browser asks before the page is closed or
    reloaded meanwhile; once they are all in, «ذخیره شد» for four seconds, said to a screen reader too. Why
    not the button: photos held until it is pressed are lost when it is forgotten, and it is one more step
    for every photo, against the panel's rule of fewer controls.
12. **The store's card says a change shows in the store up to a minute later**, in its hint beside the
    switch, so a store not yet changed is not taken for a photo not saved.

## Consequences

- A guess made better later (ADR 0069) changes every bag the operator has not put right, and none he has.
- Nothing in the store's frontend changed; its sample and screenshots stay as they were.
- A bag put right before its first photo is replaced keeps his colours, though the new photo may show
  another bag: the strip's line says so, and he taps again.
