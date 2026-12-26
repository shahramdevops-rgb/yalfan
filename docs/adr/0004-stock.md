# ADR 0004 — Stock: one list of materials, each counted in one unit; what was bought and counted, never what was used

- Status: accepted; the materials are points 1 to 12, their stock points 13 to 28 (task 6.2), its screens points 29 to 37
  (task 6.2b)
- Date: 2026-12-26 (1405/10/05); points 29 to 37 and the question of point 17 on 1405/10/06
- Written in: roadmap tasks 6.1, 6.2 and 6.2b
- Builds on: ADR 0006 (which text is translated), ADR 0022 (switched off, never deleted), ADR 0025 (a record's page
  saves each change at once), ADR 0031 (typing from the keyboard)
- Changes: ADR 0082 point 3 (materials were to use the store's fabric list; they have their own, point 2)

## Context

Phase 6 follows what the bags are made from. Its questions were answered by the developer on 1405/10/05
(docs/ROADMAP.md, Phase 6): nothing hurts in particular; knowing what runs out and what a bag takes would be very
good; a contractor is handed the cut cloth and nothing else, and what he holds is known; the manager says which cloths
are cut, and the colour matters little. The materials he named: cloth, lining, zip, zip slider, hardware of many kinds,
the label, thread, needles, «و خیلی چیزهای دیگر».

He then doubted that stock can be taken down by itself for all of them («نمیشه برای بعضی از وسایل و یراق ها اینکار رو
بکنیم که خودش خود ب خود کم کنه از موجودی: نخ، سوزن، استر، پارچه و …»), and that the whole of it is right. So it is built
in small steps, each useful without the next: the list (6.1), what there is of each and what is running out (6.2), and
only then, asked again, whether anything is taken off by itself (6.4).

## Decision

1. **A material is a name, a unit and a low level, and a switch.** No category, which the roadmap had: some dozens of
   rows are found by part of the name, and one more field is asked of every one of them. It can be added when the list
   is too long to search.
2. **One list of its own, apart from the store's fabrics.** «برزنت» in «فهرست‌ها» is a word a buyer reads on a bag; the
   one here is cloth that is bought and counted. Tied together, a word for the store would have to be counted, and
   lining, which no buyer reads of, would stand among the store's fabrics.
3. **One Persian name, no translation rows**, as for a stage: only the panel shows it (ADR 0006). Unique, whichever
   keyboard typed it, so one thing is not counted in two rows; a switched-off one keeps its name. Its digits are kept in
   Persian, unlike other names', because materials are told apart by them: «زیپ نمرهٔ 5» and «زیپ نمرهٔ ۵» are one zip.
4. **No colour field.** The workshop does not follow colours; one that matters is typed in the name.
5. **The unit is one of six, fixed in the code**: a piece, a metre, a roll (طاقه), a kilogram, a pack, a spool (دوک).
   Not a list the operator types, because each unit decides how finely it is divided: a piece, a pack and a spool not at
   all, a roll by halves (one decimal place), a metre by centimetres, a kilogram by grams. The six are the assistant's
   reading of what he named, to be put right by the invoices he sends; one more is a line in `MaterialUnits` and its word.
6. **A material is counted in one unit alone, the one it is easiest to count on the shelf in.** Bought by the roll and
   used by the metre is not converted: the rolls of one cloth differ in length, so a fixed number would be wrong, and
   nobody asked for it.
7. **The low level is optional**, in the material's own unit, above zero. Empty means nobody is to be told. It is checked
   with the unit, so the three are saved together: 2.5 is a level in metres and not in pieces.
8. **The last save stands** (Q.13): a level and a name are neither a count nor money. Every change is in the audit, the
   unit by its code. No history page of its own: nobody asked who renamed a zip.
9. **Every staff role enters and changes them**, as the other lists.

**No contractor is a warehouse**, as this ADR's title once planned (docs/ARCHITECTURE.md 7.3): he holds the cut cloth of
his work order's pieces and nothing else, and a shortfall is a deduction in his account (ADR 0039).

### The API

```
GET  /panel/inventory/materials?search=&isActive=&page=&pageSize=   by name, in Persian alphabetical order
POST /panel/inventory/materials                                     { name, unit, lowLevel }
GET  /panel/inventory/materials/{id}
PUT  /panel/inventory/materials/{id}                                { name, unit, lowLevel }
POST /panel/inventory/materials/{id}/deactivate | activate

materials   id, name (unique), unit, low_level numeric(12,3) null (> 0), is_active
```

Codes: `inventory.name_taken`, `inventory.material_not_found`, and beside their fields `inventory.unit_unknown`,
`inventory.low_level_out_of_range`, `quantity.too_precise`.

### The screens

10. **«انبار» in the menu**, after the store: the list, a material's own page, and a form for new ones. The page is
    named for what it becomes with 6.2, since the amounts are to stand in the same list.
11. **The form for new ones stays open after each save**, emptied, with the focus on the next name: the workshop types
    dozens in one sitting. The unit stays as it was, since a run of hardware is all in pieces; the first one is asked for
    and never given, because a wrong unit is seen late.
12. **A decimal is typed with any of its keys** («.», «/», «٫») and shown as «٫»; one the unit does not take is refused
    with the unit's name before it is sent. A comma is thousands alone («۱,۵۰۰»), never a decimal. **What is no number is
    refused, never cleaned into one**: «۵۰ تا ۶۰» is not ۵۰۶۰, and «بیست» is not an empty box, which takes the warning off.

## The stock (task 6.2)

The plan was accepted on 1405/10/05 («انجام بده») with the two proposals it asked him about: one storehouse, and every staff
role takes a mistake back. With it he said he would rather have had the whole of stock left to the project's last phase («کاش کلا انبار
رو میذاشتی برای فاز اخر پروژه ولی حالا که نقشه اش رو کشیدی انجام بده»); what that does to the rest of Phase 6 is in the
roadmap.

13. **Two kinds of row, a purchase and a count, and none for what was used.** «خریدیم» adds, «شمردیم» makes the stock what is on
    the shelf, and the first count is the opening stock. What was used is the difference between two counts, because he said it
    cannot be known for thread, needles, lining and cloth; asked for, it would be guessed.
14. **The stock is the last count and what was bought since**, worked out from the rows and stored nowhere. **A count keeps the
    number that was counted, not its difference from the stock before it.** With differences the stock would be one plain sum, but
    a purchase put right afterwards would then change a stock that had been counted with one's own hands.
15. **The stock is never below zero**, the roadmap's check, by what the rows are: a count is zero or more, a purchase more than
    zero, and nothing takes from it, so there is no override to audit. A kind of row that takes from it (6.4, or the finished
    bags of 6.6) must keep the rule itself.
16. **Until the first count the stock is not known**, and is answered as nothing rather than as the sum of the purchases: what was
    on the shelf before was never said, and a number that leaves it out would be believed. What was bought is answered beside it.
17. **A purchase has the day it came**, today or before. One of a day before the last count was on the shelf then and is in its
    number, so it does not raise the stock, only what was used until that count. **Of the last count's own day, written after that
    count, it is asked whether it was on the shelf when it was counted** («وقتی می‌شمردید، این خرید روی قفسه بود؟»), and the row
    keeps the answer (`on_shelf_at_count`; task 6.2b, agreed with its plan on 1405/10/06). Neither the day nor the order the two were
    written in tells, and guessed it is counted twice or not at all: «۵۰۰» typed for 50 and the shelf counted the same day at 120,
    the 500 taken back leaves 120, and the 50 written again would make it 170. Never answered for the person: a purchase without the
    answer is refused (`inventory.on_shelf_unanswered`), and of any other day it is not asked, nor kept if sent.
    - The answer is about the last count of that day written before the purchase. When that count is taken back, the purchase is where
      its day and its number put it: in a count made again after it, or bought since the one before, an earlier count of the same
      day too, which it was never asked about. The row then no longer says the answer (`onShelfAtCount` comes null).
    - A purchase of the day of an **earlier** count is not asked: it is in the last count either way, so the stock is right, and only
      what was used is told of the next stretch instead of the one before it.
18. **At most 180 days back**, against a mistyped year. A bound of the assistant's and no rule of the workshop's.
19. **More counted than there should be is told, not refused**: what was used is then below zero, which says that a purchase was
    not written or one of the counts was wrong. The count stands, since the shelf is right and the paper is not.
20. **A mistake is taken back by a row of its own, with why**; both stay. The stock is then what it would have been had the row
    never been written: a purchase since the last count comes off it, one before that count changes only what was used, and a
    count taken back gives the stock back to the count before it, with all that was bought since. Taken back once; the row that
    does it never is.
21. **That row repeats what it takes back and does not negate it**, unlike money's (ADR 0037): the stock is no plain sum, so a
    negated amount would only invite one.
22. **Every staff role takes a row back**, unlike a payment (ADR 0039): no money moves by it, and who and why stay.
23. **The unit is kept while a row stands in it** (`inventory.unit_in_use`), so «۵۰ متر» never becomes «۵۰ طاقه». A unit chosen wrongly
    is changed once every row is taken back. Each row keeps its own unit, so the old ones still say what they said.
24. **A stale page is refused** (Q.13): the rows of a material are numbered, the last number is the stock's revision, and each write
    sends it. **It sends the unit it was typed in too**, because changing the unit writes no row, so the revision alone would let
    50 metres be saved as 50 rolls. The page empties the number once the unit is another, so pressing save again does not either. Both are `inventory.stock_changed`.
25. **One storehouse, so none is named on a row.** Nobody spoke of a second place; a column for it is added when there is one.
26. **Neither the seller nor the price is asked**: they belong to the debt and the cheque (6.3).
27. **What is running out** is a material in use, counted, and with less than its low level. All of them are listed, each with the
    day it was counted, since the number is only as true as that count.

28. **A switched-off material still takes rows**: what is left of it is counted and a mistake in it taken back, as a switched-off
    contractor is still paid (ADR 0039). It is only left out of what is running out.

**In the database** the rows are never changed or deleted (`guard_stock_movement`), take the next number of their material (a unique
index for two saves at the same moment), are in its unit, and one that takes another back repeats it, the answer of point 17 too;
`guard_material_unit` keeps the unit. A row being saved locks its material until it is committed, so a change of the unit at the same moment waits and is refused, or
the row is. Rolling the migration back refuses while there is a row, because a count cannot be made again, and the one that added the
answer refuses while a purchase has one, because it would then be on the stock a second time.

**The reckoning is written once, in the Domain** (`MaterialStock`), and read from the rows for the lists too, not repeated in SQL:
two versions of point 17 would come apart. Some dozens of materials with a few purchases a month are thousands of rows after years.

```
GET  /panel/inventory/materials/{id}/stock                            { onHand, countedOn, boughtSince, unit, revision, movements }
POST /panel/inventory/materials/{id}/purchases                        { revision, unit, amount, receivedOn, onShelfAtCount }
POST /panel/inventory/materials/{id}/counts                           { revision, unit, amount }
POST /panel/inventory/materials/{id}/movements/{movementId}/reversal  { revision, reason }
GET  /panel/inventory/low                                             what is running out, by name
GET  /panel/inventory/materials                                       each with its onHand and countedOn

stock_movements   id, material_id, number, kind (Purchase | Count), amount numeric(12,3), unit, occurred_on,
                  recorded_at, reverses_id null (unique), reason null (exactly with reverses_id),
                  on_shelf_at_count null (a purchase's alone, point 17)
```

Each write answers the whole stock with its new revision. Codes: `inventory.stock_changed`, `inventory.unit_in_use`,
`inventory.movement_not_found`, `inventory.movement_reversed`, `inventory.received_on_future`,
`inventory.received_on_too_old`, `inventory.on_shelf_unanswered`, and beside the amount `inventory.amount_out_of_range`, `inventory.count_out_of_range`,
`quantity.too_precise`.

### Its screens (task 6.2b)

29. **A material's page starts with what there is of it**, beside its name, with the day it was counted and what was bought since
    under it, because the number is only as true as that count. Its unit and its low level moved to the page's end: they are set once.
30. **Two buttons, «خریدیم» and «شمردیم»**, each a small form in the page, one open at a time. Before the first count «شمردیم» is the
    one that stands out, since until then what there is is not known.
31. **Each form says what there is and what there will be, as it is typed**, so a zero too many is seen before it is saved. That is in
    the place of a question before the save: whoever made a mistake takes it back himself (point 22; ADR 0030).
32. **A count says what was used since the one before it, and warns of more than there should be** (point 19), before it is saved and
    on its row.
33. **The page works out only the two sums it shows while something is typed** (a purchase added, a count taken from the stock). What
    taking a row back would leave comes from the API with each row, `onHandWithout`, because taking a count back is the whole reckoning
    again, and that is written once.
34. **The unit is only said while a row stands in it, with why**, and is chosen again once none does: a button that is always refused
    says nothing until it is pressed.
35. **The list shows what there is of each, the day it was counted, and «رو به اتمام»**; the unit's own column went, since each amount
    says it. A new material is found in it as not counted yet.
36. **«جنس‌های رو به اتمام» on the home page**, under the late work orders. With none the card stays and says that it speaks of what was
    counted and has a low level, because a material never counted may be gone as well.
37. **Not here**: counting many materials on one sheet (6.7), so the first count of the storeroom is one page after another; the
    seller and the price (6.3).

## Consequences

- A recipe (6.4), if it is built, is per material and optional, so only what is counted per bag is taken off by itself.
