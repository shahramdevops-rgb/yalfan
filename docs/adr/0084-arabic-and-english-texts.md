# ADR 0084 — Arabic and English texts of the catalog: each optional, typed one language at a time on a model's store card and under a fabric's or category's name; no two alike in a language; English refused with a Persian letter in it, Arabic given its own yeh and kaf

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.5c
- Builds on: ADR 0006 (catalog text in translation rows), ADR 0027 (the history the owner reads), ADR 0060 (the
  store's API, points 13, 14 and 17), ADR 0065 (the store's search), ADR 0081 (the measures beside them), ADR 0082
  (no colour list)

## Context

The store has had its three languages since 11.2, and its API has sent each text in the asked language or in
Persian since 11.1; but nothing in the panel wrote an Arabic or English row, so every bag's name stood in Persian
on the English pages. The developer had settled where they are typed (ADR 0060 point 17) and accepted this plan
with its one question, whether a size's name should be offered on the next model («اوکی هستش اینی که میگی بسازش»,
1405/10/03), saying that the bags have no sizes for now.

## Decision

### Where they are typed

1. **A model's, on the store's card of its page, a line for each language**, opened by a tap into its name, its
   description and its sizes' names, saved together. Why by language and not by text: whoever knows English
   writes all of the English in one sitting, and each box has its Persian over it.
2. **A fabric's and a category's under its name in «فهرست‌ها»**, each edited where it stands. Why there: every
   model shares them, so on a model's page they would be typed again and again. Both lists serve the store alone
   since ADR 0082, so production's screens still show no other language.
3. **Every staff role may**, as for the price (ADR 0079) and the measures. The last save wins, as on the lists:
   nothing is owed by a name, and the history keeps both.
4. **A model whose English page still has something in Persian says so** on its line («بخشی از آن هنوز فارسی
   است»), or a name alone would look finished. It reads the model's own texts, not its fabric's or category's.

### What may be typed

5. **Each is optional and an empty one is taken off**, its row deleted, the store then showing the Persian. **A
   description alone is not optional**: it needs a name in its language (`catalog.name_required`), since an
   English text under a Persian name looks half made, and the row's name is never empty.
6. **No two models, fabrics or categories share a name in a language** (`catalog.name_taken`), nor two sizes of
   one model, capitals aside («Tote», «tote»): a buyer could not tell them apart, and two groups named "Backpack"
   would be two equal chips in the filters. For models, fabrics and categories the tables' unique indexes
   (ADR 0006) hold it too, for the same letters and capitals; other capitals are compared by the use case alone,
   and a model's sizes by the model alone, as their Persian names are. So of two saves in one instant the second
   may be refused by the index with a general error and not `catalog.name_taken`, as a Persian name is, or, for
   two sizes of one model, leave both the same word; three people write here, and either is put right by typing.
7. **An English text with a letter, digit or mark of the Arabic script in it is refused**
   (`catalog.text_not_english`), at its box. Why: the keyboard left on Persian is the likely slip, and the store
   would mark the text as English and read it left to right. So a Persian word cannot be quoted in an English
   description; it is written in Latin letters ("gelim").
8. **An Arabic text gets the Arabic yeh and kaf** («ي», «ك») in place of the Persian ones, the opposite of
   `PersianText`, since it is typed on Persian keyboards. An alef maksura («ى») is kept: only an Arabic keyboard
   types it. A word that should end in one and was typed with a Persian yeh is therefore wrong, which the native
   reader before 11.7 sees. Latin letters are not refused: a size may be «XL», a name a brand.
9. **A change of the Persian leaves the others as they are**, with no warning: the system cannot tell a
   correction of a letter from another name.

### A size's name offered

10. **A size with no name in the language is offered what a size of the same Persian name is called**, on any
    model (`GET /panel/catalog/size-translations/{locale}`): sizes belong to each model (ADR 0016), and «بزرگ»
    is "Large" on every one. Where two are called differently, the newest size's word is offered, not the word
    typed last: a translation row has no date, and this is only an offer. It stands in the box and says where it came from; nothing is saved until the
    form is. Never over a name the size has.

### The routes and the history

11. **The language is in the path**, `…/products/{id}/translations/{locale}`, and the same under `fabrics` and
    `categories`; only `ar` and `en`, anything else the store's 404 (`store.locale_unknown`), `fa` too, which has
    its own routes. The panel's answers carry both languages beside the Persian `name`, as `translations`. This
    ends ADR 0006's «no locale in panel requests or responses» for the catalog's own routes; orders, work orders
    and the contractors' app still send Persian alone.
12. **A size left out of a save keeps its name**, since it may have been added while the page was open.
13. **In a model's history a text typed or taken off is a change of the model or its size**, named by its
    language («نام انگلیسی: — ← City Backpack»). Its row comes and goes in the table that holds the Persian one,
    so the audit records it as created or deleted; read as the others are, the history would have said the model
    was made or deleted again. Fabrics and categories have no history page; the audit has their changes.

## Consequences

- No migration and no change in the store or its contract: the tables, the fallback, the search in three
  languages and the page's direction for a text in another language were there.
- A text typed shows in the store within about a minute (ADR 0066).

## Not decided here

- The prints' and the collections' names in the three languages: with them. The prints' are built the same way
  (11.5d, ADR 0085); the collections are 11.4h's.
- A list of what is still in Persian over all the models: not asked for.
- Translating by a machine: not asked for, and the workshop writes its own words (roadmap Phase 11).
