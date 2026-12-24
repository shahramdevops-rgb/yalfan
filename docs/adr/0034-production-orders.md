# ADR 0034 — Production orders, and a save from a stale page refused

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.1 (the API); "The screens" added by task 2.1b the same day
- Builds on: Q.13 (answered 1405/09/06), ADR 0016 (model numbers), ADR 0022 and ADR 0023 (what
  may be used for new work), ADR 0033 (the parts a work order will give out)

## Context

Phase 2 replaces the contractors' paper notebook. Its first record is the production order: the
workshop decides to make a model in some of its bags, so many of each, and work orders (2.2) then
give its outside parts to contractors. The roadmap asked for "model, colours and quantities, due
date, status", an order that "can be opened, changed while unstarted, and closed".

Q.13 was answered on 1405/09/06: a record that holds counts or money refuses a save from a stale
page («کس دیگری این را عوض کرده، دوباره باز کنید»), while the Phase 1 lists keep "the last save
wins". The production order is the first such record.

The plan of 2.1 was split before building into 2.1 (the API) and 2.1b (the panel's screens and
the shared searchable picker), because together they were the size of 1.6.5. The developer
answered the plan on 1405/09/08 (the third round's day):

- **The due date is optional.** The operator types **a number of days**, as for a work order; the
  system counts from the workshop's today and writes the date under the field («موعد تحویل: …»),
  so the operator sees the day it falls on.
- The proposals he left unanswered are taken as written (marked "proposal" in the roadmap): any
  staff role closes and reopens an order, and there is no separate «لغو»; the cut count is
  recorded with the production progress (2.8); after an order is started, only its due date may
  still change (to be built in 2.2).

## Decision

### What is stored

```
production_orders       id, number (unique, from the sequence production_order_numbers),
                        product_id, due_on (date, null), status ('Open' | 'Closed'),
                        revision, opened_at, closed_at (set exactly while closed)
production_order_lines  id, production_order_id, variant_id, quantity (> 0),
                        unique (production_order_id, variant_id)
```

1. **One line per bag** (variant: fabric × colour × size), with its number of pieces. A bag is
   what the catalog makes and stocks (ADR 0016), and the prototype the owner chose showed the
   order this way («برزنت · مشکی: ۱۵۰»). A model without sizes has a bag per fabric and colour, so
   "colours and quantities" is the same thing there. Pieces are a plain integer, not a
   `Quantity`, which is for materials in a unit.
   *Changed by ADR 0080 (2.12):* a line per size of the model, or one with no size; no fabric or colour.
2. **The model never changes** on an order: every line is one of its bags. An order opened for the
   wrong model is closed and another one opened.
3. **Numbers from 1**, from their own PostgreSQL sequence, taken after every check that reads the
   database (as for models). Not from 101 like the models: the order number is always written
   after the word «سفارش», so it does not read as a quantity, and the prototype numbered 1 to 3.
4. **The due date is a day, or none**, stored as a date (ADR 0005). The panel types it as days and
   sends the day it falls on; the API stores days nowhere. A new due date may not be before the
   workshop's today (`production.due_date_past`), because typed as days from today, an earlier day
   is a mistake. A due date kept by a change may have passed: a late order's numbers can still be
   corrected.
   *Changed by ADR 0080:* an order has no due date; a work order has its own.
5. **A new bag must be usable**: one of the model's bags, switched on, with its fabric, its colour
   and its model switched on (ADR 0023). A bag already on the order stays when it is switched off
   later, so saving the due date never fails on it (as a model's category, ADR 0022).
   *Changed by ADR 0080:* the same rule for a size: one of the model's, the model switched on.
6. **Changing an order sends its whole list of bags**: a bag left out is taken off, a bag kept keeps
   its line row (so the audit shows only its number changed), a new bag gets a new line. Taking a
   line off an open order deletes the row; the order is a plan, not a ledger, and the audit keeps
   the deletion.
   *Changed by ADR 0080:* its whole list of sizes, the same way.
7. **Two states, open and closed.** Closing ends changes (and, from 2.2, new work orders);
   reopening undoes it. Any staff role may do both, so a mistake is put right by the person who
   made it, and closing needs no question first (ADR 0030). No «لغو»: an order closed without any
   work is visible as such, because reports count work, not orders. No delete.
8. **"Started" is not a state.** It is read from the order's work orders when they exist (2.2), so
   it can never disagree with them; 2.2 refuses a change to the bags of a started order (to its pieces
   since ADR 0080).

### A save from a stale page (Q.13)

9. **The order carries its own `revision`**, from 1, raised by the Domain on every save that
   changes it. Every change sends the revision its page was showing; a different one is refused
   with `production.order_changed` (409), and nothing is saved. The panel then says
   «کس دیگری این را عوض کرده…» and loads the order again.
10. **The database checks it a second time**: `revision` is EF's concurrency token, so the UPDATE
    names the revision the order was loaded with. Two saves from one revision at the same moment
    both pass the Domain's check, but only the first changes the row; the second raises a
    concurrency failure, answered with the same code.
11. **Why a revision of our own, not PostgreSQL's `xmin`** (which the login codes use, ADR 0012):
    changing only an order's lines writes only line rows, so the order's own `xmin` would not move
    and two saves of different lines would both pass. A revision on the order, raised by every
    change, puts the order's row in every save. It is also tested in the Domain, with no database.
12. **A save that changes nothing leaves the revision**, so another open page is not made stale by
    a press of «ذخیره» with nothing changed.
13. **The audit leaves the revision out**, as it does every concurrency token (ADR 0013): it means
    nothing to a reader.
14. **The rule for what comes next**: every record that holds counts or money (work orders,
    deliveries, payments) carries a revision the same way, sent back by its page.

### The API

```
GET  /panel/production/orders?search=&page=&pageSize=   open first, then closed, each newest first
POST /panel/production/orders                           { productId, lines: [{ variantId, quantity }], dueOn }
GET  /panel/production/orders/{id}
PUT  /panel/production/orders/{id}                      { revision, lines, dueOn }
POST /panel/production/orders/{id}/close                { revision }
POST /panel/production/orders/{id}/reopen               { revision }
```

*Changed by ADR 0080:* a line is `{ sizeId, quantity }`, the size null when the model has none, and no `dueOn`
is sent or answered.

Every change answers the whole order with its new revision. The search finds an order by its
number, or by its model's number or name, Persian digits included. Every staff role may use them,
like the rest of Production, because the operator enters the orders from the paper.

### The screens (task 2.1b)

Built 1405/09/08 on the plan of 2.1b, whose five proposals the developer accepted as written:

15. **«سفارش‌ها» comes first in the sidebar**, after the dashboard: the orders are the day's work.
16. **The list** shows the number, the model («۱۰۱ · کوله شهری»), the pieces and bags, the due date;
    a closed order is greyed and marked «بسته» (the data table took an `inactiveLabel` for it,
    since «غیرفعال» is not the word for an order); **an open order past its due date is marked
    «دیرکرد»**, so the manager sees it without a report. Display only; no rule changes.
    *Changed by ADR 0080:* the number, the model and the pieces; no due date, so no «دیرکرد» on an order.
17. **The shared searchable picker** (`SearchPicker`, `docs/design/UI.md`): a box with its list
    open under it, the arrows move, Enter picks, Escape empties the box; once picked, the item in
    a box with «عوض کردن». A combobox with its listbox, the focus staying in the box. **After a
    pick the focus goes to the picked box and the page moves it to its next field** (the model's
    first bag), never to «عوض کردن», where the prototype put it: the next Enter, pressed to move
    on (ADR 0031), would have undone the pick. **While the list is still for older letters**
    (typing has paused less than 300 ms ago, or the answer is on its way), **Enter picks nothing**,
    or it would pick from the old list (found by the review of 2.1b). The models are searched on
    the server, because the workshop has many, **with `isActive=true` filtered before the paging**
    (as for contractors, ADR 0025), so no model in use hides behind a switched-off one on the first
    page; the first twenty are shown, and more letters narrow them. The picker shows what it is
    given, so 2.2 can filter the five to fifteen contractors of a stage in the page.
18. **A row per bag, under its fabric**, each with a number box, not a grid of colours × sizes: the
    same on a desk and a phone, Enter goes down the boxes in reading order, and it works with any
    number of sizes. A box left empty (or 0) leaves the bag off. Each box is named by its fabric
    as well (`aria-labelledby`), since two fabrics may both have «مشکی · کوچک»: found by the
    browser walk of 2.1b.
    *Changed by ADR 0080:* a row per size, or one number box alone for a model without sizes.
19. **The due date is typed as 1 to 365 days**, with «موعد تحویل: <weekday and date>» under it
    (decided 1405/09/08); more than a year is a slip of the finger. On the order's page the box
    starts with the days left (empty once the date has passed), and **a due date not touched is
    sent as it was saved**, not counted again from today, so a page left open overnight does not
    move it by a day.
    *Changed by ADR 0080:* gone with the due date. A work order's return day is typed the same way.
20. **A switch «سفارش باز است» closes and reopens**, not a button: undone by switching back, so
    nothing is asked first (ADR 0030), as the model's own switch. A closed order shows its bags
    read only, in a data table. Numbers typed and not saved are dropped when the order is closed,
    with no question: closing says no more change is made to it, and they are seen gone at once
    (asked by the review of 2.1b; answered so, because a question here would be pressed through
    unread, ADR 0030).
21. **A stale save** (409) shows «کس دیگری این سفارش را … عوض کرده بود…» above the form and loads
    the order again; the form is drawn anew from the new revision, so what was typed is replaced
    by what is saved. A save that changes nothing keeps the revision, and the form stays.

## Consequences

- Each page that changes an order keeps the revision it loaded and sends it back; after a 409 it
  loads the order again (built on the order's page in 2.1b, point 21).
- The open orders are the day's work and lead the list with no filter control.
- A refused open may use up an order number (a past due date, gone since ADR 0080, was checked after the number is
  taken); harmless for a label, as for models.
- Not yet: the change history of an order for the owner (the audit already records it, ADR 0027
  reads it when a screen asks); the link from a sales order (8.6). The cut count was added by
  task 2.8 (ADR 0042), with the ready count, by a route of its own and with the order's revision.
