# ADR 0079 — A model's price in the store: one Rial amount on the model, none until the workshop types it, a change from a stale page refused, never sent to Arabic and English pages

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.5
- Builds on: ADR 0002 (money is Rial), ADR 0013 (the audit), ADR 0027 (the history the owner reads), ADR 0031
  (a mistyped amount warned of), ADR 0034 (a save from a stale page, Q.13), ADR 0060 (the store's API, points
  15 and 16), ADR 0064 (the list, point 13), ADR 0067 (the store's part of a model's page),
  `docs/design/store.md` (the price as drawn in the second look)

## Context

The store shows the bags with no price, because there was no place to type one. 11.5 held five things (the
price; measurements; Arabic and English texts; the prints; the collections), so its plan split it, the price
first. The developer accepted the split and the plan (1405/10/03: «باشه درسته») and answered the one question
of the workshop's practice: «همه رنگ های یک مدل یه قیمت دارن».

## Decision

### The price

1. **One price per model** (`Product.Price`, columns `price` and `price_currency`), for all its bags whatever
   their colour, as the workshop sells them. It stands for every size too, for now (the developer, asked it with
   the page before him, 1405/10/03: «فعلا اره خوبه»). If a large bag is to cost more, the price moves to the
   size.
2. **Not a price list yet.** Phase 8 brings lists (retail, wholesale tiers, validity dates), and its retail
   list will start from this column. Why not now: a list needs a screen of its own and rules nobody has been
   asked about, and the store needs one number.
3. **None until it is typed, and it can be taken off.** A model with none stays in the store and its page says
   «قیمت را از کارگاه بپرسید» (accepted in the plan). Why: the workshop puts its bags up as it photographs
   them, and one waiting for its price would otherwise be hidden or shown as zero.
4. **Changed in place, not append-only as a piece rate is** (ADR 0021). A rate is asked for a day in the past;
   a price is only what the store says now, an order copies it when it is placed (Phase 12), and the audit
   keeps every change.
5. **From 1 to 999,999,999,999,999 Rial**, held by the domain and the validator; the table's check holds that
   a price is whole, above zero and in Rial. The top is what the panel's amount field can type, below what a
   JavaScript number holds exactly.

### Who changes it, and how

6. **Every staff role**, as for the store's switch (ADR 0060 point 2): the workshop puts everything the store
   shows in itself. The owner sees each change in the model's history, the old price beside the new.
7. **A change carries the price the page was showing** (`shown`), and is refused as `catalog.price_changed`
   (409) when the model has another now (Q.13). The form then shows the price as it is and keeps what was
   typed, to be saved again or not. Why the price itself and not a revision of the model: the photos, the
   parts and the names are changed from the same page, and none of them makes a price stale.
8. **The price has no revision of its own**, an exception to ADR 0034's rule (points 9 and 10) for a record
   that holds money, so two saves in the same few milliseconds are not told apart: both may read the old
   price, the later one stands, its sender is answered as saved, and the history has both, each naming the
   same old price. Why: a revision kept by EF as the concurrency token stands in every update of the model's
   row, so its category, its two switches and every later change of it would each have to answer a race that
   is not theirs, for two people typing one price in the same instant; and nothing is owed or paid by this
   number, which the next look at the page puts right. **To be asked again in Phase 12**, when an order
   copies it. A price may not become the token itself: the audit skips tokens, and it would leave the history.
   One pair is told apart by the table: a price removed at that moment took its currency with it, and the
   other save writes the amount alone, so the check refuses half a price and the save is answered
   `catalog.price_changed` (found by the review; a test removes the price before each command of the save).
9. **On the model's page, in the part of the store**, a tap on the price opens its field, the amount in words
   in Toman under it as everywhere in the panel. A price five times the old one or more, or a fifth of it or less, is
   warned of, as a rate is. Emptied, the button becomes «برداشتن قیمت», so there is no second button for it.

### In the store

10. **The API sends the price on Persian pages alone** (ADR 0060 point 15), decided in one place
    (`StoreShelf.Price`): in `ar` and `en` the field is null, never a number the store would have to hide.
11. **The card and the bag's page show the Rial figure alone**, labelled «ریال», in the page's digits (ADR
    0002 point 9), as drawn.
12. **A card says «قیمت را از کارگاه بپرسید» only beside others that have a price.** While no bag has one, and
    always in Arabic and English, the cards say nothing: the same line forty times over tells a visitor
    nothing. The bag's page, which is about one bag, always says it.
13. **An order by price in the list**, a third row in the filters' box: the newest, the cheapest, the dearest;
    in the address as `sort=cheap` or `sort=dear`. A row of links and not a menu, so it works with no script
    and is seen. Bags with no price come last either way. The row is offered only when two prices differ, so
    never in Arabic and English, whose addresses with `sort` read as the newest first.
14. **An ordered list is not a page of its own to a search engine**: its canonical address is its group's list
    and links to it are `nofollow`, as with colours (ADR 0064).

### Found on the way

15. **The audit wrote a missing price as 0.** EF Core gives the parts of an absent optional complex property
    their type's default, so «no price» was recorded as an old value of 0. The interceptor now reads every
    part of an absent one as null. No entry written before is affected: this is the first optional one.

## Consequences

- A new price shows in the store within about a minute, and on a quiet store its first visitor may be
  answered a copy up to ten minutes old (ADR 0066). Until the store sells online (Phase 12), the workshop says
  the price on the telephone, so an old copy commits nobody.
- The history has two lines more and the word «قیمت فروش»; the old price stands under the new.
- The rest of 11.5 is 11.5b (measurements, built, ADR 0081; the body's material and colour, dropped there), 11.5c (Arabic and English names
  and descriptions, built, ADR 0084) and 11.5d (the prints, built, ADR 0085; the
  collections went to 11.4h, the care and delivery texts to 11.5e).

## Not decided here

- A price for foreign buyers, or in another currency (ADR 0060 point 15).
- A sale price beside the old one: not asked for.
