# ADR 0081 — How large a bag is, in the store: width, height, depth and strap in whole centimetres, of each size, each one optional and named; no field for the body's colour

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.5b
- Builds on: ADR 0016 and ADR 0023 (a model's sizes), ADR 0027 (the history the owner reads), ADR 0034 (a save
  from a stale page), ADR 0060 (the store's API), ADR 0066 (a bag's page, point 7), ADR 0070 (the store's bags
  from their photos), ADR 0079 (the price beside it), `docs/design/store.md`

## Context

A buyer cannot try a bag on a page: whether it holds his laptop is the question he telephones about. The
drawings (11.0b, 11.0c) gave a bag's page its measurements and its body's colour, and nothing in the panel held
either. The developer accepted the plan with both of its proposals (1405/10/03: «درسته انجام بده»): the four
measures below, and no field for the body.

## Decision

### What is kept

1. **Four measures: width (پهنا), height (بلندی), depth (عمق) and the strap's length (بند)**, in whole
   centimetres. Why these: the first three say what fits, the fourth whether it goes over a shoulder. Why whole:
   a sewn bag differs from its neighbour by more than a millimetre, and «۳۲٫۵» promises what no one measured.
2. **Each may be missing**, and one missing is not said in the store. Why: a flat bag has no depth and a hand
   bag no strap, and three measures typed today are worth more than four some day.
3. **From 1 to 300**, held by the domain, the validator and the tables' checks: above any bag or strap, below 40
   typed with a zero too many.
4. **Of each size; of the model itself while it has none.** A model with sizes has no measures of its own, or
   the store would have two answers to one question, so they are refused as `catalog.measures_of_each_size`
   (409). **When a model gets its first size, its measures become that size's**, as its bags did (ADR 0023; gone since ADR 0082): they
   were read off the bag that size now names.
5. **Eight empty columns** (`width_cm`, `height_cm`, `depth_cm`, `strap_cm` on `products` and `product_sizes`),
   not a table: they are always read with their row and never alone. Nothing existing changes.
6. **The body's material and colour are dropped, not put off.** The drawings had one body for a model in many
   prints; since 11.4i each bag comes from its own photo with its own fabric and colours, the body's colour
   differs from bag to bag, and a second colour field would be one more thing to type that the photo already
   shows. What a model is always made of goes in its «توضیح», which the store prints.

### Typing them

7. **In the store's part of the model's page, under the price**: a line for each size, opened by a tap into
   four boxes saved together. Why there and not beside the sizes' names: production reads none of them, and the
   operator adding a size for an order should not meet four boxes.
8. **Every staff role may** (as ADR 0079 point 6), and each change is in the model's history, the old measure
   beside the new, a size's under its name.
9. **The last save wins**, with no check of what the page was showing, unlike the price (ADR 0079 point 7).
   Why: nothing is owed, paid or sold by a measure, two people measuring one bag in the same minute is not a
   case the workshop has, and the history keeps both. The one stale page answered is point 4's: the model got
   its sizes meanwhile, so the page says so and shows them. Within the same few milliseconds even that is not
   told apart: a save that read the model just before its first size came leaves the model measures beside its
   sizes. Nobody is shown them: the panel and the store say the sizes' alone (`GetStoreBag`), and the history has
   what was typed (found by the review).
10. **A fraction is refused, not rounded, and its mark is kept in the box as typed.** Why: the panel's number
    fields drop what is not a digit, which would turn «۱۲٫۵» into ۱۲۵ without a word.

### In the store

11. **Each measure by its name**: «پهنا ۴۰، بلندی ۳۲، عمق ۱۲، بند ۱۱۰ سانتی‌متر», never «۴۰ × ۳۲ × ۱۲», which leaves
    a buyer to guess which is which, and which a right-to-left line may turn round.
12. **Under the sizes, changing with the one chosen**, in the page's own language and digits, one quiet line
    under a heading in the weight of the choices' above it. A bag nobody has measured says nothing: no heading,
    no «نامشخص».
13. **Persian, Arabic and English pages all have them**, unlike the price: a number of centimetres needs no
    translator, and a foreign buyer, who cannot visit, needs it most. Centimetres everywhere; inches when a buyer
    asks.
14. **On the bag's page alone**, not on a card or in the list's answer: measures are read once a bag is liked,
    and the cards were made calm on purpose (`docs/design/store.md`).

## Consequences

- The store's contract has `measures` on a bag and on each of its sizes, null when nothing was typed, and the
  test of the names it may send (ADR 0060 point 7) has them.
- A measure typed shows in the store within about a minute, as every change does (ADR 0066).
- 11.6's structured data can give a bag's size to search engines from here. *It does not (ADR 0088):* nothing Google
  shows of a product uses it.

## Not decided here

- Finding a bag by its size in the list («جا برای لپ‌تاپ ۱۵ اینچ»): not asked for.
- The weight, for posting: asked in Phase 12 if the way to send needs it.
