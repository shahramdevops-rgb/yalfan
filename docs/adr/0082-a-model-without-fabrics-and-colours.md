# ADR 0082 — A model is its name, its sizes and its parts: no fabrics, no colours, the colour list deleted

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 2.12c
- Builds on: ADR 0080 (an order is a model and a count), ADR 0070 (the store's bags made by their photos),
  ADR 0069 and ADR 0071 (the store's colours guessed from a photo, put right by the operator)
- Changes: ADR 0016 (variants, SKUs and the colour list), ADR 0023 (a model's bags), ADR 0022 (the colour
  list's switch), ADR 0006 (its translations' table), ADR 0027 (the bag lines of a model's history), ADR 0070
  point 1 (production's bags left as they were), ADR 0080 point 6 (the note's words, on the slip and in the
  contractors' app, ADR 0050 point 4), each marked there

## Context

A model held a list of bags, one for each fabric, colour and size it was made in, each with a code («۱۰۱-۳»)
and a switch, and the colours came from a list of their own (ADR 0016, ADR 0023). Both readers of that list
have left it:

- **Production** asks for a model and a count, per size when it has sizes (ADR 0080): «اصلا ما رنگ نداریم».
- **The store** shows the bags its photos made, with a fabric or none and the colours guessed from the photo
  (ADR 0070): «چیزی که توی عکس هستش فروخته میشه».

What was left was typing for nothing: the largest part of the new model's form, a section on the model's
page, and a list to keep. It also misled: «کیف ۲» of the store (its telephone code «۱۰۱-۲») and the bag
«۱۰۱-۲» of production were two different things on one page.

The plan was accepted as written («شروع کن»), its four proposals with it (points 4 to 7).

## Decision

1. **A new model asks its name, its category if it has one, and its sizes if it has any.** Its parts, rates,
   description, price, measures and photos are on its page, as before.
2. **The bags of a model, their codes and their switches, and the colour list are deleted, code and rows**, not
   hidden. Why: a list nobody reads is one more thing the operator asks about and one more thing every change
   must keep working. The rows are test data (the workshop has not started), so nothing real is lost.
3. **The fabric list stays**, with its switch: the store's bags name a fabric from it (ADR 0070 point 4), and
   materials (Phase 6) will need it (they have a list of their own instead, ADR 0004 point 2). «فهرست‌ها» has two tabs, fabrics and categories. The thirteen colours a
   buyer finds a bag by (ADR 0069) are a fixed list in the code and were never this one.
4. **The note about the count names the sizes too**: «رنگ‌ها و سایزها جدا شمرده نمی‌شوند؛ همین تعداد باید
   برگردد.», on the slip, on giving work out and receiving it, and in the contractors' app. Why: a work order
   says one number for every size (ADR 0080 point 6), so for a model with sizes the old words left a question
   open. Colours stay in it, because the pieces a contractor is handed still have them. For the same reason the
   words above a model's outside parts stay: its rate is one for every fabric, colour and size (ADR 0021).
5. **A model's history no longer tells of its old bags** («کیف ۱۰۱-۳ اضافه شد»), and **the audit keeps every
   entry**. Why not told: the rows that gave a line its fabric, colour and size names are gone, and what is
   left would be ids. The same was done with the rates per stage (ADR 0033). The store's bags are told as before.
6. **The models' list has no «کیف‌ها» column**, and nothing in its place: number, name and category are what a
   model is looked for by.
7. **The first size of a model** says what changes for whoever types it: «از این پس، سفارش این مدل تعداد هر سایز
   را جدا می‌پرسد.» It used to turn the model's bags into that size. The model's measures still move to it
   (ADR 0081 point 4).

### The migration

8. **`ModelsWithoutFabricsAndColours` drops `product_variants`, `colours` and `colour_translations`.** No table
   pointed at them any more. Everything else a model has stays as it was, held by a test that migrates a filled
   database: its order, sizes, measures, price, store bag, fabric, and the audit.
9. **Rolling it back gives the tables back empty**, and does not refuse, unlike `OrderPiecesPerSize`. Why the
   difference: there a rolled-back number would have been wrong, and here nothing counts by the rows. A release
   that must be undone with its rows is restored from its backup (ADR 0045), as since 2.12.

### The API

10. `/panel/catalog/colours` and `/panel/catalog/products/{id}/variants` are gone, and `variants` from a model
    and from the request that makes one, with the codes `catalog.variant_exists`, `size_required`,
    `size_not_allowed`, `colour_not_found`, `colour_inactive` and `variant_not_found`. The panel is their only
    reader and is released with it. The store's API does not change.

## Consequences

- Finished goods (6.6) have no SKU to be counted by; the proposal of ADR 0080 stands: the store's bag and its
  size.
- Materials (6.4) find neither fabric nor colour on a model or an order; where a recipe takes them from is asked
  there.
- If the workshop one day wants to order by colour, it is built from what it then does, not brought back: the
  old shape asked for every fabric, colour and size at the model's entry, which is what made it unusable.
- The Arabic and English names of 11.5c are those of groups, fabrics and sizes; there is no colour list to
  translate.
