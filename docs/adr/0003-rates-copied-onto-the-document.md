# ADR 0003 — Rates copied onto the document; work orders issued

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.2 (the number was kept for this decision in ARCHITECTURE.md 14)
- Builds on: ADR 0021 and ADR 0033 (the rate card per outside part), ADR 0034 (production orders,
  the revision, "started" read from the work orders), the developer's answers of 1405/09/08
  (`docs/design/flows.md`, ROADMAP Phase 2, third round)
- Completed by: ADR 0036 (task 2.3b), which builds questions 1 and 2 and point 9's pieces taken
  back: moving work and cancelling a mistaken work order

## Context

A contractor is paid *accepted pieces × rate* (ARCHITECTURE.md 7.1). The rate card changes: a
raise from a later day, or a mistyped rate corrected by an entry with the same start date (ADR
0021). The roadmap's check for 2.2: changing the rate card afterwards does not change an issued
work order. The same rule will hold for material cost (Phase 6) and selling prices (Phase 8).

Decided before the plan (1405/09/08): one part of the model per work order and one count for all
its colours; an inside part or an outside part with no rate is refused; the return is typed as a
number of days; the rate is the model's for the part or another one for this work order only,
asked when the contractor is chosen, with the rates given before for that part shown.

The plan of 2.2 was accepted on 1405/09/08 with its five questions answered as proposed (the
developer's word: what he leaves unanswered takes the proposal):

1. **Rework pieces taken back to move to someone else** lose their rework mark on the old work
   order, the first contractor is paid nothing for them, and the second sews or fixes them at his
   own work order's rate, because the first did not bring them back right and each work order's
   money is counted at its own rate. Built with moving work (2.3b).
2. **A mistaken work order** (wrong count, contractor or rate) is never edited. While none of its
   pieces has come back, it is cancelled («باطل»): every piece is taken back, unpaid, and it stays
   visible as cancelled; the right one is then issued. Built with moving work (2.3b), because it is
   the same "take pieces back" step.
3. **A contractor who has not ticked the part's kind of work is refused**, because the stages on
   his profile then say what he does and the page offers only those; the fix is one tick there.
4. **A deactivated model or kind of work does not refuse** a work order from an open order: its
   pieces are already cut, and switching either off stops new work, not work under way.
5. **Every staff role may give another rate**, because every staff role may already change the
   rate card itself (ADR 0021); the audit records who issued it.

## Decision

### The rule

1. **A document copies the rate or price it is issued at, as an amount on its own row.** Nothing
   reads the rate card or a price list again to work out what an issued document pays or costs.
   The card stays the place where a rate is written; the document is the place where it was used.

### What a work order stores

```
work_orders  id, number (unique, sequence work_order_numbers, from 1),
             production_order_id, part_id, contractor_id     (RESTRICT)
             quantity (> 0), rate + rate_currency (> 0),
             model_rate + model_rate_currency (> 0),
             issued_at, due_on (date), revision (> 0)
```

2. **Two amounts are copied**: `rate`, what each accepted piece is paid, and `model_rate`, the
   model's rate for the part on the day of issue. Another rate is then read as such (the two
   differ) without reading the card again, which could not answer reliably: an entry entered
   later with the same start date changes what the card says for that day. A model's rate chosen
   on purpose as "another rate" with the same amount reads as the model's rate, which is what it is.
3. **What a work order was issued with never changes.** In the Domain every such property is
   init-only and no method changes one. In the database a trigger
   (`reject_issued_work_order_change`) refuses an UPDATE of the number, order, part, contractor,
   quantity, both rates and the time of issue, and any DELETE or TRUNCATE: the copied rate is the
   point of the copy, so it is kept even from a bug or a hand-written query, as the rate card is
   (ADR 0021). The revision (2.3) and the due date may still be updated. A mistaken work order is
   cancelled, not edited (question 2).
4. **Numbers from 1**, from their own sequence, taken after every check that reads the database,
   as for production orders: the number is always written after «برگه‌ی», so it does not read as
   a quantity. A refused issue may use up a number; harmless for a label.
5. **The work order carries its own revision** from 1 (ADR 0034 point 14), raised by its later
   changes (deliveries, 2.3); nothing in 2.2 raises it.

### Issuing

6. **Issued today, at the rate in force today** (the workshop's day, from `IClock`). The work order
   is issued the moment the contractor takes the work; work orders still out on paper on the day
   the system starts are issued that day, with "another rate" for an amount that differs.
7. **The page sends the rate it agreed**: `rateKind` (`model` or `other`) and `rate` in Rial. For
   `model` the amount must still be the model's rate today, or the issue is refused with
   `production.rate_changed` (409) and the page shows the rate again, so a rate corrected while the
   page was open is never paid unseen (Q.13). For `other` any amount above zero is taken.
8. **What is checked**: the order exists and is open; the part is one of the order's model's,
   outside, switched on and has a rate today (`production.part_rate_missing` otherwise, whose
   message points to the model's page); the contractor exists, is active and does the part's kind
   of work; at least one piece and no more than are left; a due date not before today. The
   contractor is checked by the use case (another module's row); the rest by
   `ProductionOrder.IssueWork`.
9. **The pieces left of a part** are the order's pieces less those on its work orders for that
   part. Every part is sewn on every piece, so each part has the order's whole count to give out
   (as on the prototype). Pieces taken back (2.3b) will be added back.
10. **Issuing raises the production order's revision.** The rules that span the order and its
    work orders, no more pieces given out than ordered and a started order's bags unchanged, are
    kept by the order's row: two issues, or an issue and a change of the bags, at the same moment
    both name the same revision in their UPDATE, so only the first is saved and the other answers
    `production.order_changed`. Why not a row lock: it would need SQL the Application layer cannot
    write, while the revision is already the order's guard (ADR 0034 point 11). A page of the order
    left open is then stale after an issue, which is right: the order became started. The audit
    writes nothing for a change of the revision alone.
11. **A started order keeps its bags** (`production.order_started`); only its due date may change,
    because a moved deadline changes no count. "Started" is any work order issued from it, read
    each time (`isStarted` in the order's details), never stored.

### The rates given before

12. **Read from the work orders, not from a second rate card**: for one part, the last work order
    to the chosen contractor and the last one to each other contractor, on any order of the model,
    newest first. A part is given to a few contractors over the years, so its work orders are read
    whole and the last of each picked in memory.

### The API (every staff role, like the rest of Production)

```
POST /panel/production/work-orders            { productionOrderId, partId, contractorId,
                                                quantity, dueOn, rateKind, rate }
GET  /panel/production/work-orders/{id}
GET  /panel/production/orders/{id}/issuing?partId=&contractorId=
       → { piecesLeft, modelRate { amount, startsOn } | null,
           lastToContractor | null, lastToOthers [] }
```

A work order is answered with its number, revision, order, model, part, contractor, quantity,
`rate`, `modelRate`, `issuedAt` and `dueOn`. New codes: `production.work_order_not_found`,
`production.contractor_not_found`, `production.contractor_inactive`,
`production.contractor_stage_missing`, `production.part_rate_missing`, `production.rate_changed`
(409), `production.work_quantity_invalid`, `production.quantity_over_remaining`,
`production.order_started`; and the module's `order_not_found`, `order_closed`, `order_changed`,
`part_not_found`, `part_inside`, `part_inactive`, `rate_not_positive`, `due_date_past`.

## Consequences

- The screens of issuing (2.9) build on these three routes; the list of a contractor's jobs and
  of work orders comes with them, shaped by their screens. Until 2.9 no panel page issues work, so
  no order is started from the panel; the order's page shows a started order's bags read only
  from 2.9 on (the panel already has the message of `production.order_started`).
- Pay lines (2.5) multiply the accepted pieces by the work order's `rate`, never by the card.
- Moving work and cancelling a mistaken work order (2.3b) record pieces taken back on their own
  rows; the pieces left (point 9) then add them back.
- Material cost (Phase 6) and selling prices on sales orders (Phase 8) follow point 1.
