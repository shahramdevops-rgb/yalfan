# ADR 0034 — Production orders, and a save from a stale page refused

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.1 (the API); the screens follow in 2.1b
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
5. **A new bag must be usable**: one of the model's bags, switched on, with its fabric, its colour
   and its model switched on (ADR 0023). A bag already on the order stays when it is switched off
   later, so saving the due date never fails on it (as a model's category, ADR 0022).
6. **Changing an order sends its whole list of bags**: a bag left out is taken off, a bag kept keeps
   its line row (so the audit shows only its number changed), a new bag gets a new line. Taking a
   line off an open order deletes the row; the order is a plan, not a ledger, and the audit keeps
   the deletion.
7. **Two states, open and closed.** Closing ends changes (and, from 2.2, new work orders);
   reopening undoes it. Any staff role may do both, so a mistake is put right by the person who
   made it, and closing needs no question first (ADR 0030). No «لغو»: an order closed without any
   work is visible as such, because reports count work, not orders. No delete.
8. **"Started" is not a state.** It is read from the order's work orders when they exist (2.2), so
   it can never disagree with them; 2.2 refuses a change to the bags of a started order.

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

Every change answers the whole order with its new revision. The search finds an order by its
number, or by its model's number or name, Persian digits included. Every staff role may use them,
like the rest of Production, because the operator enters the orders from the paper.

## Consequences

- Each page that changes an order keeps the revision it loaded and sends it back; after a 409 it
  loads the order again. 2.1b builds this on the order's page.
- The open orders are the day's work and lead the list with no filter control.
- A refused open may use up an order number (a past due date is checked after the number is
  taken); harmless for a label, as for models.
- Not yet: the change history of an order for the owner (the audit already records it, ADR 0027
  reads it when a screen asks); the link from a sales order (8.6); the cut count (2.8).
