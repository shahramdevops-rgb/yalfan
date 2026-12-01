# ADR 0038 — Pay lines: each check's good pieces posted to the account in the same save

- Status: accepted
- Date: 2026-11-30 (1405/09/09)
- Written in: roadmap task 2.5
- Builds on: ADR 0003 (the rate copied onto the work order), ADR 0035 (deliveries and their
  check; its consequences for 2.5), ADR 0036 (pieces taken back are unpaid), ADR 0037 (the
  ledger; its point 7 on two corrections at once), ARCHITECTURE.md 5 (a module changes another
  module's data only through that module's own code), the developer's answers of 1405/09/06 (only
  pieces done right are paid; a rework piece is paid once, when it comes back right; a piece that
  cannot be fixed is not paid)
- Completed by: ADR 0040 (task 2.7): a settled work order takes no row, so no pay line is posted
  or taken back on it; a mistake found after its settlement is fixed in the account; ADR 0041
  (task 2.7b): the credit of point 2 for a work order that paid too little, typed and naming it;
  work itself is still never typed

## Context

A contractor is paid for the good pieces he brings back, at the rate copied onto the work order
when it was issued (ADR 0003). The checks are recorded as they arrive, and a wrong check is
corrected by a reversal and the right counts (ADR 0035). The account is append-only entries whose
sum is the balance (ADR 0037). What was missing is the link between the two: until now no route
wrote an entry.

The roadmap's check for 2.5: the sample (100 issued, 92 accepted) gives the expected payable.

The plan of 2.5 was accepted on 1405/09/09 with its three proposals as written (the developer's
word, «شروع کن»):

1. **The checks saved before pay lines existed get theirs from the migration**, so every check of
   good pieces has its entry and the code needs no exception for one without (point 10).
2. **Work is never typed in the account**: a work entry always pays one checked delivery row. Any
   other credit (a bonus, work with no work order) would be an entry of a kind of its own, with its
   reason, if the workshop ever needs one; nothing like it is built now.
3. **The account says what each work entry pays**: the work order, the delivery, the pieces and the
   rate (point 12).

Said by the developer on the same plan, for later: a worker may buy from the workshop (bags, and
thread, needles, hardware and tools such as scissors), charged to his account, once stock and sales
exist. Recorded as Q.14 in the roadmap (Phase 8), not built here.

## Decision

### One entry per delivery row

1. **A work entry names the delivery row it pays** (`ledger_entries.work_order_delivery_id`,
   `RESTRICT`), and only a work entry names one (a check constraint): every Rial earned leads to a
   checked delivery. **Unique**, so a check is paid once and its reversal takes it back once, even
   through a bug. Two saves at the same moment never meet on this index, because each writes rows
   of its own (unlike ADR 0035 point 11).
2. **A check posts its good pieces × the work order's copied rate**, at the check's own moment, in
   the same save as the row, so the account never lacks a check's pay nor holds pay for a check
   that was not saved. A check of no good piece posts nothing. The amount is the work order's rule
   (`WorkOrder.PayFor`), so a rate card changed since never reaches it. The posting is the Ledger
   module's code (`PayLines`), called by Production's two use cases, because a module changes
   another's data only through that module's own code (ARCHITECTURE.md 5).
3. **A correction takes the wrong check's pay back with the correction's reason** (the same text),
   by a reversal entry that names the reversal row, and posts the right counts' check, in the same
   save. A wrong check of no good piece had no entry, so nothing is taken back. The reversal row
   repeats its check's counts (ADR 0035 point 8), so each row alone makes its own entry.
4. **Pieces taken back post nothing** (a move or a cancellation, ADR 0036): they are unpaid, and
   their rows have no good piece.
5. **What the rule means for rework and rejects**: a rework piece earns nothing until it comes back
   good, and then it is among that later check's good pieces, so it is paid once; a rejected piece
   earns nothing; a deduction for it, if the manager wants one, is an entry of its own (task 2.6).
6. **A work entry is taken back only by its delivery's correction.** The Domain throws when a work
   entry is reversed without the reversal row, or another kind with one, because the account and
   the deliveries would then disagree; that is a bug, not a user mistake.

### Kept by the database

7. **The trigger `guard_ledger_entry`** keeps ADR 0037's rules and refuses a work entry that is not
   its row's good pieces × its work order's rate (negated on a reversal row), for that work order's
   contractor, at the row's moment; a row of pieces taken back; and a reversal that does not take
   back exactly the pay line of the check its row takes back, with the correction's own reason
   (added after the review). So a pay line computed wrong by a bug or written by hand is refused
   where the code cannot reach. The signed amount is worked out
   before the `IF`, because PL/pgSQL ends an `IF` condition at its first `THEN`, so a `CASE` in it
   is cut short (found while building).
8. **A plain `TRUNCATE work_order_deliveries` is now refused by the ledger's foreign key** before
   any trigger; `CASCADE` meets the trigger, as for work orders.

### Two corrections at the same moment

9. **The loser is told the work order changed, never a server error.** Watched while building: EF
   writes the new entries before it raises the work order's revision, so the loser of two
   corrections of one check meets the ledger's unique index on `reverses_id` (ADR 0037 point 7),
   or, when the winner committed between the loser's load and its save, the deliveries' trigger
   (ADR 0035 point 10), rather than the revision. So a failed save of a work order that is not a
   concurrency failure reads the work order's revision again: moved means another save won, and
   the answer is `production.work_order_changed` (409); not moved means a bug, and the failure is
   thrown. Why not catch PostgreSQL's code 23505: the Application layer may not reference the
   provider (ARCHITECTURE.md 5), and the moved revision is the real cause. It covers every save of
   a work order (a delivery, a correction, a move, a cancellation), so it also closes the server
   error two corrections at once could already meet on the deliveries' trigger in 2.3. A ledger
   read that finds the entry taken back already (the winner committed between the two reads) is
   answered the same way.

### The checks saved before

10. **The migration posts the pay lines of the checks already saved**, at each row's own moment and
    at its work order's rate: first the checks of good pieces, then the reversals of those, naming
    the entries they take back with the correction's reason. Nothing is live yet (Phase 3 is the
    first release); these are the developer's test data. Written by SQL, not EF, so the audit has
    no row for them. A test runs it on a database stopped before the migration.
11. **Rolling the migration back refuses** while any entry names a delivery row, as ADR 0037 point
    8, so money is never dropped in silence.

### The API

```
GET /panel/ledger/contractors/{contractorId}
      → … entries: [{ …, payLine: { workOrderId, workOrderNumber, deliveryNumber, pieces, rate } }]
```

12. **A work entry says what it pays**: «برگه‌ی ۱۲، تحویل ۲، ۹۲ تکه × ۱۲۰٬۰۰۰ ریال». Pieces × rate is
    the entry's amount, negated on a reversal. `payLine` is null on an entry typed in the account.
    No new route and no new error code: the delivery and correction routes post in their own save,
    with the roles they already have (any staff role records, the owner and the manager correct).

## Not decided here

- **The route that takes back an entry typed in the account** (task 2.6) must refuse a work entry
  with a code of its own: a work entry is taken back only by its delivery's correction (point 6).
- **A settled work order** refuses a correction (task 2.7); its fix is then an entry in the account.
- **An upper bound on a rate.** The API takes any rate above zero (the panel's field holds 15
  digits, ADR 0024); good pieces × a rate beyond `long` throws (ADR 0002 point 6), so the save fails
  and nothing is written. Out of reach of real rates; a bound, if any, comes with the issuing
  screens (2.9).
- **Purchases by workers charged to their account** (Q.14, Phase 8), and any other credit than work.

## Consequences

- The statement (2.10) reads each work entry's `payLine`; the reports (2.11) add up the entries.
- The payment warning (2.6) still reads `reworkOutstanding` from the work orders, not the account.
- A test of the account needs a real delivery to hold work; entries of the other kinds are still
  saved through the Domain until 2.6 gives them their routes.
