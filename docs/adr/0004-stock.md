# ADR 0004 — Stock: one list of materials, each counted in one unit; no colour, no contractor's stock

- Status: accepted for the materials (points 1 to 9); the stock's ledger is written here with task 6.2
- Date: 2026-12-26 (1405/10/05)
- Written in: roadmap task 6.1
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

## Consequences

- Once a material has movements (6.2), its unit can no longer change freely: that task says how.
- A recipe (6.4), if it is built, is per material and optional, so only what is counted per bag is taken off by itself.
