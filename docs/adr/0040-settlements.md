# ADR 0040 — Settlements: a contractor's finished work orders closed under one number, nothing written to the account

- Status: accepted
- Date: 2026-11-30 (1405/09/09)
- Written in: roadmap task 2.7
- Builds on: ADR 0003 (work orders: what was issued never changes; their own revision), ADR 0035
  (deliveries; its point 9 and its consequences left the settled work order to this task), ADR
  0036 (pieces taken back; a cancelled work order), ADR 0037 (the ledger), ADR 0038 (pay lines,
  posted check by check), ADR 0039 (the account's revision; its point 14 on why work is not
  numbered, its point 17 on narrowing `reworkOutstanding`), `docs/design/flows.md` (the owner's
  choice of the account, variant b; "Found while building"), the developer's answers of 1405/09/06
  (the settlement comes after the work is brought back and checked, Q.12)
- Completed by: ADR 0041 (task 2.7b): the credit for a work order that paid too little (points 3
  and 9), naming the work order and leaving the settlement's work and balance as they were

## Context

A contractor brings his work back over days or weeks, and each check posts its pay to his account
the moment it is saved (ADR 0038). On paper the workshop then settles with him: the slips that are
finished are closed, and what he is owed is paid. The owner chose the account page that shows the
summary first and the unsettled slips ticked, so any set of finished slips is settled, all at once
or slip by slip (2.0, variant b).

The roadmap's check for 2.7: a settled work order cannot be changed, only reversed.

The plan of 2.7 was accepted on 1405/09/09 with its six proposals as written (the developer's word,
«تاییده»):

1. **A settlement writes nothing to the account.** It is a numbered document of one contractor's
   work orders; the work they earned and the account's balance at its moment are added up from the
   entries, never stored. The payment stays an entry of 2.6.
2. **What may be settled**: his own work orders, not cancelled, not settled, with no piece still
   with him (rework included) and at least one piece back; any set of them, at least one.
3. **A mistake found after a settlement is fixed in the account with its reason**, as ADR 0035 and
   ADR 0038 wrote: a deduction when he got too much (2.6), a credit of a kind of its own when he got
   too little (task 2.7b, split from this one). A settlement is never taken back.
4. **Every staff role settles.**
5. **The page sends each ticked work order's revision**; one that moved refuses the whole settlement
   (`ledger.account_changed`).
6. **The account gives the unsettled work orders and the settlements**, and `reworkOutstanding`
   reads only the unsettled ones.

## Decision

### A document, not an entry

```
settlements  id, number (unique, from 1 by the sequence settlement_numbers), contractor_id (RESTRICT),
             recorded_at
work_orders  + settlement_id (null, RESTRICT, set once)
```

1. **Nothing is written to the account**, because each check posted its good pieces × the copied
   rate when it was saved (ADR 0038): posting the settled work again would count it twice. So a
   settlement takes no account revision and moves none (ADR 0039 point 12 numbers what is typed in
   the account), and nothing about it needs rounding (ADR 0002, "Not decided here": the amount
   paid is the payment's own, typed).
2. **Numbered from 1 by a sequence**, as work orders are (ADR 0003), read «تسویه‌ی ۳»; recorded at
   the moment it is saved, from `IClock`. The number is taken after every check of the request, so
   a refused settlement rarely uses one up; one taken by a save that fails is skipped.
3. **The work orders name their settlement**, set once and never changed or cleared. Why not a list
   of lines of its own: a settlement is never taken back (point 9), so a work order is in at most
   one, for good, and naming it on the work order lets the Domain refuse every change without
   reading another module's rows. Settling raises the work order's revision, the same token that
   keeps every other change apart (point 12).
4. **What it says in money is added up, never stored** (ARCHITECTURE.md 7.2: balances are
   calculated): its **work** is the pay lines of its work orders, net of corrections; its
   **balance** is every entry of the account recorded up to its moment, so positive is what the
   workshop owed him then, and it holds the checked work of slips not settled yet too, less every
   advance, payment and deduction, as drawn («مانده‌ی حساب در آن روز»). Neither moves later: its
   work orders take no change, and the entries are append-only. The price: an entry saved in the
   same few milliseconds as the settlement, whose moment comes just before the settlement's but
   whose save commits just after it, is not in the answer of the settlement and is in every later
   read of its balance. That figure is information and moves no money; a stored copy would trade
   it for a balance someone could type over.

### What is settled

5. **A work order is settled when it is not cancelled, not settled, no piece is still with him and
   at least one came back** (`WorkOrder.CheckSettle`). Rework counts as still with him
   (`production.work_order_outstanding`), because a settled work order cannot change and the fixed
   piece is paid on it when it comes back good (`docs/design/flows.md`). A work order whose every
   piece was moved before any came back holds nothing (`production.nothing_came_back`), as a
   cancelled one (`production.work_order_cancelled`). One whose pieces all came back rejected is
   settled with no work: it is finished.
6. **Any set of his work orders, each once, at least one and at most 200**
   (`Settlement.MaxWorkOrders`, far beyond the few dozen a month a contractor brings back; it only
   stops a runaway request). Another contractor's work order is not found, as one that does not
   exist (`production.work_order_not_found`).
7. **One refused refuses all**: the settlement and its work orders are one save, so the page never
   shows half a settlement.

### After the settlement

8. **A settled work order takes no change at all**: no delivery, correction, move, cancellation or
   second settlement (`production.work_order_settled`, 422), in the Domain and by the database
   (point 15). So no pay line is posted or taken back on it either.
9. **A mistake found later is fixed in the account with its reason**: a deduction (2.6) when he got
   too much, the credit of 2.7b when he got too little. Why not taking the settlement back to
   correct the check and settle again: the settlement stays closed and simple, and the same entry
   also fixes a wrong rate, which no correction can (the rate is never changed, ADR 0003). The
   price: the work order's counts stay as typed, so the reject rate of 2.11 counts those pieces as
   typed, and only the entry's reason says otherwise.

### Who

10. **Every staff role settles**, as every staff role records a payment (ADR 0039 point 16): a
    settlement moves no money and closes only work orders with nothing out; the audit records who,
    for the settlement and for each work order it closed.

### A stale page and two saves at once

11. **The page sends, with each work order it ticks, the revision it showed**; one that moved since
    refuses the whole settlement as `ledger.account_changed` (409), and the page loads the account
    again. Why the work order's revision and not the account's: a check's correction is what
    changes a ticked work order's pay, and it does not move the account's revision (ADR 0039 point
    14). A payment typed meanwhile does not refuse it: nothing ticked changed, and the settlement
    adds up the account at its save. The same request sent twice is refused the same way, since
    the first raised the revisions.
12. **Settling raises each work order's revision**, EF's concurrency token, so of two settlements of
    one work order, or a settlement and a correction, sent at the same moment, one is saved: the
    other settlement is told the account changed, the other correction that the work order changed
    (ADR 0035 point 12). A failed save that is not EF's concurrency failure reads the revisions
    again: moved means another save won, and the answer is the same 409; not moved means a bug,
    and it is thrown (as ADR 0038 point 9). EF writes the updates of one table in the order of
    their keys, so two settlements never lock their work orders in opposite orders.

### Kept by the database

13. **A settlement is never changed or deleted**: the trigger `guard_settlement` refuses an UPDATE,
    a DELETE and a TRUNCATE; a plain `TRUNCATE` is refused first by the work orders' foreign key.
14. **`settlement_id` is set once** (`reject_issued_work_order_change`, which already kept what a
    work order was issued with): never changed or cleared, and set only into a settlement of the
    work order's own contractor, for one not cancelled, with nothing out and something back,
    counted from the rows that stand (every check no reversal takes back, and every take-back).
15. **A settled work order takes no row** (`guard_work_order_delivery`): no check, reversal,
    move or cancellation, so no pay line can follow (the ledger's trigger reads the row).
16. **Not kept by the database: a settlement with at least one work order.** Its work orders are
    set after it is written, so only a deferred check could ask, which is not worth it for a rule
    the use case keeps; one written by hand closes nothing and adds up to no work.
17. **Rolling the migration back refuses** while a settlement exists, so closed work orders are
    never opened again in silence.

### The account and the work order

18. **`reworkOutstanding` reads only the work orders not settled** (ADR 0039 point 17 left this to
    2.7): a settled one has none out, and the read stops growing with the contractor's history.
19. **The account gives `unsettledWorkOrders`**, the list a settlement is ticked from: his work
    orders not settled, not cancelled, holding something, in the order of their numbers, each with
    its revision, good and rejected pieces, rate, work, pieces still out and rework, and whether it
    is settleable; and **`settlements`**, each with its number, moment, work, balance and its work
    orders (number, good pieces, rate, work). The model's and the part's names come with the
    settling screen (2.10b, split from 2.10).
20. **A work order's answer names its settlement** (`settlement: { id, number }`, null while open),
    so the work order's page (2.9) shows it closed.

### The API

```
POST /panel/ledger/contractors/{id}/settlements      (staff)
      { workOrders: [{ id, revision }] }
      → the account
GET  /panel/ledger/contractors/{id}
      → … + unsettledWorkOrders: [{ id, number, revision, accepted, rejected, rate, work,
                                    outstanding, reworkOutstanding, isSettleable }],
            settlements: [{ id, number, recordedAt, work, balance,
                            workOrders: [{ id, number, pieces, rate, work }] }]
GET  /panel/production/work-orders/{id}
      → … + settlement: { id, number } | null
```

New codes: `production.work_order_settled`, `production.work_order_outstanding`,
`production.nothing_came_back` (422), and on the `workOrders` field `ledger.work_order_duplicate`
(400); a settlement also answers `ledger.account_changed` (409), `ledger.contractor_not_found` and
`production.work_order_not_found` (404), and `production.work_order_cancelled` (422).

## Not decided here

- **The screens** (2.10b): the unsettled work orders ticked as drawn, with the model's and the part's
  names; the settlements card; the receipt printed; the payment form offered after a settlement
  whose balance is positive (as drawn); the Persian messages of the four new codes. On the work
  order's page (2.9), a settled work order without its correction, move and cancellation.
- **The credit for an underpaid work order** (task 2.7b): decided in ADR 0041.
- **Phase 15**: a settlement holds no amount of its own to pay; what is owed is the account's
  balance, which a payout batch (15.2) reads.
- **A notice to the contractor** when he is settled (SMS, Phase 10).
- ~~**Paging the account**~~: none (ADR 0039 point 22).

## Consequences

- The statement and the receipt (2.10b) read `settlements` and `unsettledWorkOrders`; the work
  order's page (2.9) reads `settlement`.
- The reports (2.11) read a settled work order's counts as they were typed; a fix made in the
  account says so in its reason.
- Opening balances (3.4) are entries like any other; a settlement adds up whatever is there.
- A test of a settled work order settles it through the route; the settlement's work and balance
  are read from the account, never from a stored figure.
