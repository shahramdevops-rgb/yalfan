# ADR 0060 — The store's API: a door of its own with no login, a switch per model, Persian when a language has no row, kept for a minute

- Status: accepted
- Date: 2026-12-15 (1405/09/24)
- Written in: roadmap task 11.1 (the store's API)
- Builds on: ADR 0006 (catalog text in translation rows, one table per kind), ADR 0016 and
  ADR 0023 (models, variants of fabric × colour × size, never deleted; SKUs), ADR 0022 (inactive
  master data), ADR 0014 and ADR 0049 (one API document per frontend, committed and kept equal by a
  test), ADR 0025 and ADR 0047 (`no-store` on `/panel` and `/app`), ADR 0013 (the audit),
  `docs/design/store.md` (the drawings of 11.0 and 11.0b: a card per pattern, a pattern as a row of
  circles, sizes per pattern)

## Context

The store (Phase 11) shows the catalog to the public in Persian, Arabic and English. Its pages
are drawn (11.0, 11.0b) and built from 11.2 on; they need the catalog from the API, with no login,
in the visitor's language. Until now every route was behind a login: the panel's for staff, the
app's for contractors (ADR 0046). The catalog holds every model the workshop makes, some only
for one buyer, and has no price, photo or Arabic and English text yet: prices and the store's
switch come in 11.5, photos in 11.4 and 11.4b.

The plan was approved by the developer on 1405/09/24 («بریم»), with the four questions of the
phase's open list asked in it (points 15 to 18).

## Decision

### Which models the store shows

1. **A switch per model, `Product.IsInStore`, off for a new one** (column `is_in_store`, false for
   every existing model). Why: every model is entered for production, and none should go public by
   being entered; a model made for one buyer, or not ready to be shown, stays out until someone in
   the workshop turns it on. Independent of the model's own switch, as a bag's switch is (ADR 0023):
   the store shows a model only while both are on, so a model switched off and on again comes back
   to the store as it was.
2. **Turned from the panel by every staff role**, `POST /panel/catalog/products/{id}/show-in-store`
   and `…/hide-from-store`, each answering the model as the panel shows it, now with `isInStore`.
   Why every role: the workshop puts the store's models in itself, the office operator included
   (roadmap Phase 11, 1405/09/24). The change is audited like any other (ADR 0013), and the owner's
   history of the model says it in a line of its own, «مدل در فروشگاه گذاشته شد» or «مدل از فروشگاه
   برداشته شد» (`HistoryFieldName.InStore`, ADR 0027), because putting a model before the public is
   a change he should be able to trace; a new model's creation does not say it, since every new
   model is out. Its place on the model's page comes with the store's screens in 11.5; until then
   the route has no screen.
3. **What is shown, decided in one place (`StoreShelf`)**: of a shown model, the bags (variants)
   that are active and whose fabric and colour are active, because an inactive one is no longer
   made (ADR 0022). A model none of whose bags is shown is left out, because a bag's page with no
   pattern to choose would look broken. A model's group is given only while it is active, so a bag
   never points at a group the store does not list; the bag itself still shows.
4. **A model the store does not show answers as one that does not exist**: the same 404 and
   `store.bag_not_found` for a hidden model and for a number no model has. Why: the store must not
   tell which models the workshop has.

### The door

5. **`/store/{locale}/…`, read only, with no login**: `GET /store/{locale}/catalog` and
   `GET /store/{locale}/bags/{number}`. The language is part of the address, as on the store's
   pages (ARCHITECTURE.md 10), so a cached answer is one address with no `Vary`. A language the
   store does not have (only `fa`, `ar` and `en`, lower case) is a page that does not exist: 404,
   `store.locale_unknown`. **The third door of `RouteAccessTests`** (ADR 0046): every `/store` route
   must let anyone in, only read (`GET`), and name no policy of the panel's or the app's, so a write
   route put under `/store` by mistake fails the build's tests.
6. **Its own API document, `store`**, committed as `web/store/openapi/store.json` and kept equal
   to the API by `ApiDocumentTests`, as the panel's and the app's are (ADR 0014, ADR 0049); it holds
   only `/store` routes. The file comes before the store's code (11.2), which generates its types
   from it. Why: every field that leaves the workshop for the public shows in a diff.
7. **What is sent**: the model's number, its name and description, its group, its sizes, and each
   pattern's fabric and colour, by name and id. **Never as a field** the SKU, the model's or a bag's
   internal id, any switch, a date, or anything of production (rates, parts, orders). A test lists
   every property name the two answers use, so a new one is a deliberate change.
   **What can still be read from it, accepted** (found by the review, 1405/09/24):
   - **A bag's SKU** is the model's number and the bag's key (`101-3`, ADR 0016). Not a secret: it is
     the label on the bag and on the workshop's papers, and a buyer who calls with it is understood.
   - **Gaps**: pattern keys 1 and 3 say bag 2 exists and is not shown, and the gaps between shown
     model numbers say how many models are not in the store. They say how many, never which or
     what, and the 404 of point 4 keeps which. Hiding the count would take a second, random key
     per model in the store's address in place of the number the workshop says on the phone
     («مدل ۱۰۳»), so the number stays.
   - **When a group, fabric, colour or size was entered**: every id is time-ordered (version 7),
     its first 48 bits the moment the row was made. That moment says nothing of production or
     money, and the store needs an id to filter by, so the ids stay; 11.6c may give groups an
     address of their own for search engines, which would then be sent in their place. *(Built, ADR
     0090: a group and a print are sent by a number and a word, their ids no more. A colour has no row
     since ADR 0082; a fabric's and a size's id stay.)*
8. **Who reaches it from outside is not decided here.** The proxy forwards only `/panel` and `/app`
   (ADR 0052), so the door is reachable only inside the stack until 11.2b decides where the store is
   served from (ADR 0008 point 15), and with it whether `/store` is forwarded and whether it needs a
   request limit. *(Decided by ADR 0062 point 8: not forwarded at any host, only the store's server
   reads it from inside the stack, so no request limit.)*

### The two answers

9. **The catalog is one answer, not pages**: every shown model, newest first (by number), each with
   its name, its group's id and its patterns; and the groups, fabrics and colours those use, for the
   filters, each in the order its items were added (ids are time-ordered), for the store to sort in
   its own language. Why: the workshop has tens of models, and the store's server keeps one copy
   and searches, filters, sorts and pages it itself (11.2, 11.3), so a visit costs no trip to the
   API, which matters if the store is served from abroad (11.2b).
10. **A bag's page by the model's number**: name, description, group, the sizes some shown bag is
    made in (in the model's order), and each pattern with its fabric, colour and the sizes it is
    shown in, in the model's order. A model without sizes has none, and its patterns none.
11. **A pattern is a fabric and colour of a model** (11.0b: a card per pattern in the list, a circle
    per pattern on the bag's page), keyed by **the lowest number among all its bags, shown or not**.
    Why: short in the store's address (`?p=3`), and it never changes, because bags are never deleted
    and a bag switched off or a size added later does not move it; a Guid would be 36 characters. A
    pattern's size is one bag, keyed by that bag's own number, so an address can name the pattern
    and the size in one number.
    *Changed by ADR 0070 (11.4i):* a store bag is now made by its photos, keyed by its own number in the
    model, never reused; every bag is in every size, the size chosen apart (`?p=2&s=2`).
12. **The model's bags and sizes are read in queries of their own**, not joined to the model's,
    because one query over the names, sizes, size names and bags returns every combination of them,
    and the Application cannot ask EF to split a query (that is the relational package, which only
    Infrastructure references; ARCHITECTURE.md 5).

### Languages

13. **Every text comes with the language it is really in**: `{ "text": "…", "lang": "fa" }`. The
    asked language's row, or the Persian one when it has none (every catalog item has its Persian
    row, ADR 0006). Why: the store puts `lang`, and so the direction, on the element that shows it
    (a Persian name on an English page reads right to left), and 11.6 can tell a translated page
    from one that is not (not used there: asked before 11.7, ADR 0088).
14. **Each text falls back on its own**: the model's name and its description apart, so a model
    whose Arabic row has a name and no description shows the Persian description, not none; each
    group, fabric, colour and size by its own row.

### The developer's answers (1405/09/24)

15. **Arabic and English visitors see no price, for now** («فعلا قیمت رو نذاری برای اون ها تا بعد
    شاید عوضش کردیم»), as the drawings show («Price on request»). Why: no payment can come from
    abroad, a Rial price means little to a foreign buyer, and a proforma comes through the contact
    page (12.5). It may change later. There is no price in this task (11.5 brings it), so the rule is
    built with the price: the API sends no price in `ar` and `en`, rather than the store hiding one
    it was sent, so it cannot show by mistake (built in 11.5, ADR 0079). With it, **the currency is dropped from this task**:
    there is one, Rial, and only on Persian pages.
16. **The retail price is shown to everyone; a wholesale price only to an approved wholesale buyer
    who has logged in** (13.1). Accepted as proposed.
17. **Arabic and English text is typed in the panel, in optional fields on the model's store page
    (11.5), by whoever knows the language**; until a field is filled, the Persian text shows (points
    13 and 14). Accepted as proposed. Why: the workshop puts everything the store shows in itself,
    with nothing only the developer can change (1405/09/24). This changes ADR 0006's «no translation
    is done in the panel» for the store's page only: the production screens stay Persian. *(Built in 11.5c, ADR
    0084: a group's and a fabric's name in the panel's lists, not on each model's page.)*
18. **A new model is not in the store until someone turns it on** (point 1). Accepted as proposed.
    The third language stays English, as in the drawings.

### Caching

19. **A found answer may be kept for a minute: `Cache-Control: public, max-age=60`**, so the store's
    server, or a cache on the way, need not ask again; a change in the panel shows in the store within
    about a minute. **Every other answer under `/store` is `no-store`**, a refusal, an address no
    route answers (`/store/fa/bags/abc`, a POST) or an error, so a model just turned on is not hidden
    behind a kept "not found". Set by the path (`UseStoreCaching`), as `/panel` and `/app` get their
    `no-store` (ADR 0025, ADR 0047), so an address no route matches carries it too; a filter on the
    store's routes, as first built, left those without the header (found by the review).
20. **No cache inside the API.** Why: its only reader is the store's server, which keeps its own copy
    (11.2), and a cache inside the API would have to be emptied on every change to the catalog, from
    many use cases; a catalog of tens of models is read in a few queries. If 11.2b opens the door to
    the public, a request limit or a cache here is decided there.

## Consequences

- 11.2 generates the store's types from `web/store/openapi/store.json` and keeps one copy of the
  catalog per language on its server, refreshed about every minute.
- 11.3 and 11.3b build the list and a bag's page from these answers; a card is a model's pattern,
  its address the model's number and the pattern's key.
- 11.4 and 11.4b add photos per pattern (11.0b); 11.5 adds the price (Rial, Persian pages only,
  point 15), the store's page of a model with its switch and the optional Arabic and English fields
  (point 17), and whatever else the drawings ask of a model (its measurements, ADR 0081; its body's
  colour, dropped there).
- Every later field added to these answers changes the committed contract and the test of point 7.

## Not decided here

- Where the store is served from, whether `/store` is forwarded by the proxy, and a request limit on
  it: 11.2b (ADR 0008 point 15).
- Slugs or a group's own address for search engines: 11.6c (split from 11.6 in its plan, ADR 0088).
  *Built, ADR 0090.*
- A switch per pattern rather than per model, if the workshop wants to show only some of a model's
  prints: asked in 11.5, if it comes up.
