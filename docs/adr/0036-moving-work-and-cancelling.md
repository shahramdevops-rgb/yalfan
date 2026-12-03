# ADR 0036 — Moving work and cancelling a work order: pieces taken back, never edited

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.3b; the screens (points 17 to 24) in 2.9c
- Builds on: ADR 0003 (work orders, what they were issued with never changes; its questions 1 and
  2), ADR 0035 (the deliveries' rows, their order and their guard), ADR 0034 (the revision, a
  started order), the developer's answers of 1405/09/06 (ROADMAP Phase 2, second round) and the
  prototype the owner chose (`docs/design/flows.md`, `moveWork`)

## Context

Two things happen to a work order after it is issued that are neither a delivery nor a check:

- **The work moves to another contractor**, all of it or part, when the first cannot sew it
  (1405/09/06). The work order itself is not moved: the unfinished pieces are taken back from the
  first contractor, unpaid, and a new work order goes to the second, so it stays clear where each
  piece was and at which rate, and the second one's work never reaches the first one's account.
  The prototype draws it as one step that asks the rate question for the new contractor
  (`docs/design/flows.md`, "not answered, so as drawn").
- **A mistaken work order** (a wrong count, contractor or rate) is never edited. While none of
  its pieces has come back it is cancelled («باطل»): every piece is taken back, unpaid, and it
  stays visible as cancelled; the right one is then issued (ADR 0003 question 2).

Rework pieces taken back lose their rework mark, the first contractor is paid nothing for them,
and the second sews or fixes them at his own work order's rate (ADR 0003 question 1).

The roadmap's check for 2.3b: the pieces taken back are given out again on the order, and neither
the first work order's rate nor its count changes.

The plan of 2.3b was accepted on 1405/09/08 with its five questions answered as proposed (the
developer's word, «ادامه بده»):

1. **In a partial move the untouched pieces are taken back first**; the rework stays with him as
   long as any piece does, as the prototype draws it (`moveWork`): his own faulty pieces are his
   to fix, and he is paid for them once, when they come back right. With thirty with him, ten of
   them rework, a move of fifteen leaves fifteen with him and all ten rework among them.
2. **A cancellation says why** (at most 200 characters), because a cancelled work order read later
   says nothing on its own about why, as a correction says why (ADR 0035 question 2). A move asks
   no reason: the new work order it names says where the pieces went.
3. **Every staff role moves and cancels**, as every staff role issues: neither moves money (nothing
   of a cancelled work order came back, and the pieces moved were never paid), and whoever issued
   a mistaken work order puts it right at once. The audit records who.
4. **A closed order refuses a move** (`production.order_closed`; it is reopened with one switch),
   because closing means nothing more is given out from it and a move issues a new work order. **A
   cancellation is not refused**, because it gives nothing out.
5. **An order whose every work order is cancelled is not started**, so its bags may be fixed again:
   a cancellation is mostly a mistake seen right after issuing, sometimes in the order's own count,
   and a cancelled work order holds none of the order's pieces.

## Decision

### Pieces taken back are rows of the deliveries' table

```
work_order_deliveries  … + taken_back (>= 0),
                           moved_to_work_order_id (null, RESTRICT, to work_orders)
```

1. **A take-back is one row of `work_order_deliveries`**, numbered with the checks: `taken_back`
   pieces, its three counts zero, never a reversal. A **move** names the work order the pieces
   went to (`moved_to_work_order_id`); a **cancellation** names none and carries the reason. Why
   the same table: the rework still with him is counted by walking the rows in one order (ADR 0035
   point 5), and a take-back changes that count (question 1); a table of its own would need two
   numberings joined by the time of the save, which can be equal. Why not a stored status on the
   work order: the work order never changes but for its revision and due date (ADR 0003 point 3),
   and every count of it is read from the rows.
2. **The kind of a row is read from its columns, never stored**: a check, a reversal (it names the
   check it takes back), a move (pieces taken back to another work order), a cancellation (pieces
   taken back to no one). The API names it (`kind`).
3. **A take-back is never reversed** and is no check to correct (`production.delivery_not_found`):
   its pieces are on another work order, or the work order is cancelled. A move made by mistake is
   undone by moving the pieces on, or by cancelling the new work order while nothing of it has
   come back. Pay lines (2.5) post nothing for a take-back: nothing of it was checked good.

### What a work order holds, counted

4. **`takenBack`** is the sum of its take-backs; **`given`** is its quantity less them, what it
   holds of the order; **`outstanding`** is the quantity less accepted, rejected and taken back.
   The quantity itself never changes (ADR 0003 point 3).
5. **The order's pieces left of a part** are its pieces less what its work orders for that part
   hold (`given`), so the pieces taken back are given out again (ADR 0003 point 9 completed).
6. **The rework walk** (ADR 0035 point 5) also walks the take-backs, in the rows' order: a
   take-back leaves with him at most the rework he still has room for, `min(rework, pieces still
   with him after it)`, so the untouched pieces go first (question 1) and rework taken back loses
   its mark.
7. **Cancelled** is any cancellation row. A cancelled work order takes nothing more: no delivery,
   correction, move or second cancellation (`production.work_order_cancelled`), and the database
   refuses any row after it (point 16).
8. **A cancelled work order is no rate given before** (ADR 0003 point 12): the issuing step leaves
   it out of the last rate to each contractor, because it was a mistake, most often of the rate
   itself, and no piece was sewn at it, so it would offer the mistake again. Found by the review
   of 2.3b. A work order whose pieces were all moved stays among them: its rate was given.

### Moving work

9. **One step, one save**: the pieces are taken back from the first work order and the new work
   order issued, because a move half done would leave pieces with nobody. The new work order is an
   issue in every way (ADR 0003 points 6 to 8): issued today, at the model's rate or another one
   asked again for the new contractor, an open order, an outside part switched on with a rate
   today, a contractor active who does its kind of work, a due date not past. Its quantity is the
   pieces taken back, which always fit the pieces left, since they are added back first.
10. **At least one piece and no more than are still with him**, rework included
   (`production.take_back_over_outstanding`).
11. **Not to the contractor who has them** (`production.move_same_contractor`): that would change
    the rate of pieces he already holds, while a wrong rate is fixed by cancelling the work order,
    and only while nothing of it has come back.
12. **Both revisions are raised**: the first work order's, sent by its page (ADR 0035 point 12),
    and the order's, as an issue does (ADR 0003 point 10). A delivery on the one or an issue from
    the other at the same moment cannot both pass; the loser is answered
    `production.work_order_changed` or `production.order_changed`, by which row moved.
13. **The pieces moved are the new work order's**: they may be delivered, moved on or, while none
    has come back, cancelled there. The new work order names where they came from (`movedFrom`).

### Cancelling

14. **Only while no check stands** (`production.work_order_delivered`): once one does, he is owed
    for it, and the rest is moved instead, or the wrong check corrected first. A check taken back
    stands no more. Every piece still with him is taken back in one row; pieces moved before stay
    on the work orders they went to; nothing left to take back is refused
    (`production.nothing_outstanding`). The work order raises its revision.

### Kept by the database

15. **Check constraints** keep a row's shape: a take-back carries no count of a check and reverses
    nothing; only a take-back names a work order it moved to; a reason exactly on a reversal and a
    cancellation.
16. **The trigger `guard_work_order_delivery`** (ADR 0035 point 10) also refuses: a reversal of a
    take-back; a move to a work order that is not of the same order and part, is the same
    contractor's, was not issued with exactly the pieces taken back, or already received another
    move's pieces; and any row on a cancelled work order. So no piece is given out twice, even by a
    bug or a hand-written query. As before it adds up no counts: the revision keeps two saves
    through the API apart (ADR 0035 point 11).

### The API (every staff role)

```
POST /panel/production/work-orders/{id}/moves         { revision, quantity, contractorId, dueOn, rateKind, rate }
POST /panel/production/work-orders/{id}/cancellation  { revision, reason }
GET  /panel/production/work-orders/{id}
       → … + takenBack, isCancelled, movedFrom { id, number, contractor } | null,
         deliveries [{ …, kind (check | reversal | move | cancellation), takenBack,
                       movedTo { id, number, contractor } | null }]
```

Both changes answer the first work order with its new revision; a move's row names the new work
order and its contractor, for the page's message. The rate step of a move reads the same route as
issuing (`GET …/orders/{id}/issuing?partId=&contractorId=`, ADR 0003 point 12), so no new read.
New codes: `production.work_order_cancelled`, `production.work_order_delivered`,
`production.nothing_outstanding`, `production.take_back_over_outstanding`,
`production.move_same_contractor`; and the codes of issuing (ADR 0003) and of a delivery (ADR 0035)
that apply.

### The screens (task 2.9c, 1405/09/12)

The plan of 2.9c was accepted with its nine proposals as written («اوکی شروع کن»); the credit's are in
ADR 0041.

17. **«انتقال به دیگری» and «باطل کردن» stand beside «تحویل گرفتن» on the work order's page**, for every
    staff role (question 3), and only when they can be done: the move while a piece is out, the
    cancellation while no check stands (point 14), neither on a cancelled or settled work order. What
    cannot be done is not shown, because a button that only refuses is read as a fault.
18. **The move is one inset, as drawn** (how many, to whom, the rate, the days), not steps with an
    address, because it is one change of one work order and its page shows what it is about.
19. **The count starts empty, with «همهٔ … تکه» under it**, as issuing's does; the drawing filled it in.
    A count filled in would be sent by an Enter pressed from habit, and a move is never reversed
    (point 3).
20. **Only active contractors who do the part's kind of work are offered, without the one who has the
    pieces**, because any other choice would be refused after the whole form is filled in. They are
    searched on the server (`stageId`), not filtered from a page of twenty, which would hide the
    rest. The API still refuses them by its own rules.
21. **The rate is asked whenever a contractor is picked, with nothing chosen**, and read afresh, by
    the same component as issuing's step (`RateQuestion`); picking someone else asks it again. A rate
    changed meanwhile is refused, read again and asked again.
22. **What stays with the first, which of the rework goes with the move, and what the new work order
    pays are said before the save**, counted as the Domain will (point 6); rework that goes is a
    warning, because its mark is lost. The button names the count and the person. After the save the
    focus goes to the new row, on the link of the new work order, because its slip is what is wanted
    next (2.9d).
23. **A closed order, or a part switched off, is said when the form is opened, with a link to where it
    is put right**, instead of after the form is filled in. The answer of a work order names whether
    its order is closed for this.
24. **A cancellation asks for its reason and no dialog**: the typed reason is already the pause, the
    button names the work order, and what was cancelled by mistake is issued again. It says how many
    pieces go back and, when some were moved before, that those stay where they went.

```
GET /panel/contractors?search=&isActive=&stageId=&page=&pageSize=
       → only those who do that kind of work, counted and paged so
GET /panel/production/work-orders/{id}, …/contractors/{id}/open-work-orders
       → … productionOrder { id, number, isClosed }
```

No new code, no migration. The page has one form open at a time (ADR 0035 point 20). A save of it
also makes the new contractor's lists, the issuing reads and the orders read again
(`keepWorkOrder`).

## Consequences

- The screens (2.9c, points 17 to 24) build on these routes, with the Persian messages of the codes.
- Pay lines (2.5) post one entry per check and reversal; a take-back posts none. The payment's
  rework warning (2.6) reads `reworkOutstanding`, which a move may lower.
- Settlement (2.7) settles a work order when nothing is outstanding; a cancelled one has nothing to
  settle, and one whose pieces were all moved holds only its checks.
- Progress (2.8, ADR 0042) counts what each work order holds (`given`), not its quantity, or moved pieces
  would be counted twice.
- Quality numbers (2.11) do not count pieces taken back as rework or rejected: moving work is not
  a fault of the work.
