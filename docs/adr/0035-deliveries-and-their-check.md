# ADR 0035 — Deliveries checked as they arrive; a wrong check reversed, never edited

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.3
- Builds on: ADR 0003 (work orders, their own revision), ADR 0034 (a save from a stale page refused
  by the record's revision), ADR 0013 (the audit), the developer's answers of 1405/09/06 and
  1405/09/08 (ROADMAP Phase 2; `docs/design/flows.md`, "Receiving")
- Completed by: ADR 0036 (task 2.3b): pieces taken back are rows of this table, walked with the
  checks in point 5, and the trigger of point 10 keeps their rules too; ADR 0038 (task 2.5): each
  check and each reversal posts its pay line to the account in its own save, and a failed save of
  two corrections at once is answered by the revision, as point 12 meant; ADR 0040
  (task 2.7): a settled work order takes no delivery or correction, as point 9 meant, and its
  fix is an entry in the account. The screens: points 13 to 22 (task 2.9b)

## Context

A contractor brings back the pieces of a work order, all at once or in several deliveries. The
work is checked the moment it arrives, by the manager or the operator, and counted for the whole
work order, not per colour: good, sent back to be fixed, and rejected (cannot be fixed). Only good
pieces are paid, at the work order's copied rate (task 2.5); a rework piece stays with him and is
paid once, when it comes back right; a rejected piece is not paid, and a deduction for it is a
separate entry (task 2.6). The owner chose the receiving flow with three counters, because each
count is said and nothing is assumed good (2.0).

The roadmap's check for 2.3: what has come back can never exceed what was issued. Asked by the
developer on 1405/09/08: a wrongly typed check is corrected, never edited; the wrong one is
reversed, taking its credit back out of the account, and the right counts are entered; both stay
visible.

The plan of 2.3 was accepted on 1405/09/08 with its four questions answered as proposed (the
developer's word, «اوکیه»):

1. **Only the manager and the owner correct a check**, because a correction moves money in or out
   of a contractor's account. The operator records deliveries; a mistake of hers is put right by
   the manager.
2. **A correction says why** (at most 200 characters), because a correction with no reason means
   nothing later.
3. **The pieces brought back are counted against the rework first**, as on the prototype the owner
   chose from: given 100, back 80 (70 good, 10 rework), then 15 good: those are the 10 fixed and 5
   new, so no rework is left with him. The operator types no fourth count. The number of rework
   pieces still out only makes the warning on a payment («۵ تکه‌ی ناقص دارد که هنوز تحویل
   نداده»), which never refuses; the pieces still with him are right either way.
4. **A closed production order or a switched-off contractor does not refuse a delivery or a
   correction**, because the pieces are sewn and he is owed for them; closing stops new work, not
   work under way (as a deactivated model does not stop an issue, ADR 0003 question 4).

## Decision

### One row per delivery, with its check

```
work_order_deliveries  id, work_order_id (RESTRICT), number (> 0, from 1 per work order),
                       accepted, rework, rejected (each >= 0, their sum > 0),
                       recorded_at, reverses_id (null, RESTRICT, to a row of this table),
                       reason (varchar 200; set exactly when reverses_id is)
```

1. **A delivery and its check are one row**, because the work is checked the moment it arrives;
   no separate QC record (ARCHITECTURE.md listed `WorkOrderDelivery` and `QcResult`; only the first
   is kept).
2. **Recorded at the moment it is saved**, from `IClock`; no day is typed, as a work order is issued
   today (ADR 0003 point 6).
3. **Every count is sent, zero included**: a missing count is refused by name, never taken as zero,
   because nothing is assumed good. At least one piece (`production.delivery_empty`).
4. **Numbered from 1 within the work order**, in the order the rows were written: the rework still
   out is counted by walking the checks in this order (times can be equal), and the panel reads
   «تحویل ۲».

### What has come back, counted, never stored

5. **The checks that stand** are every check no reversal takes back. Over them: `accepted`,
   `rejected`, and `outstanding` = the work order's quantity less accepted less rejected (pieces
   taken back to move to someone else, 2.3b, will come off it too). Rework pieces are among the
   outstanding. `reworkOutstanding` walks the standing checks in order: each check's pieces are
   counted against the rework first, then its own rework is added (question 3). Nothing is a stored
   number, so nothing can disagree with the rows.
6. **A delivery counts no more pieces than are outstanding**
   (`production.delivery_over_outstanding`), so accepted plus rejected never exceeds the quantity
   issued.

### A wrong check corrected

7. **A correction is one step**: a reversal takes the wrong check back with its reason, and the
   right counts, when any is above zero, are entered as a new check in the same save. All three
   zero only takes the check back (typed on the wrong work order). Why one step: a correction half
   done would show the pieces he brought back as still with him, and from 2.5 his account would
   lack their credit until the second step.
8. **A reversal is a row of its own in the same table**: it names the check it takes back
   (`reverses_id`), copies that check's counts and carries the reason. A check is taken back once,
   and a reversal is never taken back; the check is entered again instead
   (`production.delivery_reversed`). Why a row with copied counts, not a mark on the check: the
   check never changes (point 10), the two rows read in order in the history, and from 2.5 each row
   alone makes one entry in the account: a check credits its good pieces, a reversal takes the same
   amount back.
9. **The right counts must fit the pieces outstanding once the wrong check is taken back.** Only
   the owner and the manager correct: the route needs the new policy `owner-or-manager`, so an
   operator is answered 403. Until settlements exist (2.7) every standing check may be corrected; a
   settled work order will refuse it then, and its fix will be an entry in the account.

### Kept by the database

10. **Append-only**: the trigger `guard_work_order_delivery` refuses an UPDATE, a DELETE and a
    TRUNCATE of the table, because the checks are what a contractor is paid for (ARCHITECTURE.md
    7.2: money is a ledger). It also refuses a reversal that does not take back one check of its
    own work order that is not taken back yet, with that check's counts, so a bug or a hand-written
    query cannot take a check back twice. Check constraints repeat the rules on one row.
11. **No unique index on the number or on `reverses_id`, on purpose.** Nothing makes EF raise the
    work order's revision before it writes the new rows (the order of the commands is EF's, and
    the work order's row is not their principal in this save), so two saves at the same moment,
    both numbering from the same rows, could make the second wait on the unique index and then
    fail with a server error instead of the revision's 409. The revision
    keeps the numbers apart and a check reversed once through the API; the trigger keeps it against
    a hand-written insert. No trigger adds up the counts: through the API the revision already
    keeps two saves apart, as for issuing (ADR 0003 point 10).

### A stale page and two saves at once

12. **Every delivery and correction sends the work order's revision its page was showing** and
    raises it (ADR 0003 point 5). A different one is refused with `production.work_order_changed`
    (409); EF's concurrency token on the revision refuses the second of two saves at the same
    moment the same way. So five deliveries sent at once from one page keep one. The audit writes
    nothing for the revision alone (ADR 0013).

### The API

```
POST /panel/production/work-orders/{id}/deliveries                          { revision, accepted, rework, rejected }
POST /panel/production/work-orders/{id}/deliveries/{deliveryId}/correction  { revision, reason, accepted, rework, rejected }   (owner, manager)
GET  /panel/production/work-orders/{id}
       → … + accepted, rejected, outstanding, reworkOutstanding,
         deliveries [{ id, number, accepted, rework, rejected, recordedAt, reverses, reversedBy, reason }]
```

Both changes answer the whole work order with its new revision. In `deliveries` a check taken back
names the reversal's number (`reversedBy`); a reversal names the check's number (`reverses`) and the
reason. New codes: `production.work_order_changed` (409), `production.delivery_empty`,
`production.delivery_over_outstanding`, `production.delivery_not_found`,
`production.delivery_reversed`, `production.reason_required`, `production.reason_too_long`; and
`production.work_order_not_found`.

### The screens (task 2.9b, 1405/09/12)

The plan of 2.9b was accepted with its nine proposals as written («انجام بده»).

13. **Receiving is three steps at `/work-orders/receive`, «تحویل و بررسی» in the sidebar under «صدور
    کار»**: «چه کسی کار آورده؟», «کدام برگه را آورده؟», «چند تا آورده؟» (as drawn in 2.0). The choices so
    far are in the address, as issuing keeps them (ADR 0003 point 14); the counts typed are not, so
    nothing is recorded from an address alone, and after a save the back button goes to his work
    orders, never to the counts. The counters have a page of their own, not a card on the work
    order's page, because a page for entry opens with the focus in its first field and the work
    order's page is mostly read.
14. **Step 1 lists who has work, a switched-off contractor too** (question 4), from a new read, found
    in the page by name, or by the number on the slip, which goes straight to its counts: with the
    slip in hand that is the quickest way.
15. **A work order all back and not settled stays listed, greyed, and opens its page**, because a
    wrong check of it may still be corrected (point 9) and until 2.10 nothing else leads to it.
16. **The three counts start empty and each is typed, zero included**, with no stepper and no «همه
    سالم» (point 3; the owner rejected "all good unless said" in 2.0; the numpad needs no stepper).
    More than is with him is said as it is typed.
17. **What goes to his account and what stays with him are said before the save**, and the button says
    what it records («ثبت: ۵۵ سالم، ۳ برای تعمیر، ۲ خراب»). No question is asked, because one asked
    every time is pressed through unread (ADR 0030). The amount is multiplied as whole numbers.
18. **After the save a page says what was recorded**, read from the work order itself, with «برگهٔ
    دیگر …» where the focus goes (only when he has another open one), «نفر دیگر», and the work
    order's page, because a mistake is most often noticed at that moment.
19. **A stale page says so, reads the work order again, empties the counts and shows the last delivery
    recorded.** It never says that nothing was recorded: the save may have been this very page's,
    its answer lost on the line, and the same pieces would then be counted twice. The pages read
    the work order afresh when they open and draw nothing from an earlier page's copy of it.
20. **The work order's page, `/work-orders/{id}`, is read only but for the correction**: what it was
    issued with, what came back added up with the pay so far, and every row in order, a check taken
    back struck out with its badge, a reversal with its reason, moves and the cancellation. A
    settled or cancelled one is marked and offers nothing. It has one save (the correction), one
    form open at a time, so it needs no line of saves (ADR 0042 points 12 and 13). **2.9c (1405/09/12)
    added the move, the cancellation and the credit and kept to that** (`useOneForm`): opening one
    form closes the other, the others' buttons wait while one is saved, and a form opened on a
    revision the work order no longer has closes, the page saying why; so no two saves of the page
    can meet, and a line of saves would guard nothing. No totals row: rows taken back do not add up,
    and the counts are above (the totals row came with 2.10, ADR 0032 point 7).
21. **«اصلاح» is on each standing check, for the owner and the manager only** (question 1); the API's
    policy is what refuses an operator, the page only does not show it. The form is filled in with
    the counts as typed, since usually one is wrong; an unchanged one is refused, because it would
    write a reversal for nothing; the reason is required; what it adds to his account or takes from
    it is said before the save; three zeros only take the check back, and the button says that.
22. **Of the wrong check's rework, only the pieces still out for it are filled in.** The right counts
    are entered now, after every later check (point 7), so rework that has come back since is
    already counted in those: written again it would be over the pieces with him and refused, or
    mark as faulty what he has already fixed. The form says so when it leaves any out. Found by the
    walk on the real API, where the form opened on a refusal.

```
GET /panel/production/open-work
       → [ { contractor { id, fullName, isActive }, outstanding, reworkOutstanding,
             workOrders [ { id, number, outstanding, isLate } ] } ]
GET /panel/production/contractors/{id}/open-work-orders
       → … + finished [ the same rows: all back, not settled, the newest first ]
GET /panel/production/work-orders/{id}   (and every answer of a work order)
       → … + isLate
```

`open-work` is for every staff role, with the contractors in Persian alphabetical order, and names no
amount, IBAN or account. `isLate` is `WorkOrder.IsLateOn` (ADR 0042), so every page says late by one
rule. No new code, no migration.

## Consequences

- Pay lines (2.5) post one entry per row: a check, its good pieces × the work order's `rate`; a
  reversal, the same amount taken back. They read nothing but these rows and the copied rate.
- The payment warning (2.6) adds up `reworkOutstanding` over the contractor's work orders.
- Settlement (2.7) refuses a correction on a settled work order, and settles a work order only when
  nothing is outstanding, rework included (`docs/design/flows.md`, "Found while building").
- Moving work and cancelling (2.3b) add pieces taken back to what comes off `outstanding`; rework
  pieces taken back lose their mark (ADR 0003 question 1), which the walk in point 5 must then
  follow. The trigger and these rows are where it starts.
- The screens of receiving and correcting (2.9b, points 13 to 22) build on these routes, with the
  Persian messages of the new codes.
- Quality numbers (2.11) add up the rework and rejected counts of the standing checks.
