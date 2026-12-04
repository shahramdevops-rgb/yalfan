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
  and 9), naming the work order and leaving the settlement's work and balance as they were; task
  2.10b: the screens (points 21 to 30); task 2.10c: the receipt and the printed statement (points 31
  to 38)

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
      → … + unsettledWorkOrders: [{ id, number, product, part, revision, accepted, rejected, rate,
                                    work, outstanding, reworkOutstanding, isSettleable }],
            settlements: [{ id, number, recordedAt, work, balance,
                            workOrders: [{ id, number, product, part, pieces, rate, work }] }]
            (product { id, number, name } and part { id, name } since 2.10b, point 21)
GET  /panel/production/work-orders/{id}
      → … + settlement: { id, number } | null
```

New codes: `production.work_order_settled`, `production.work_order_outstanding`,
`production.nothing_came_back` (422), and on the `workOrders` field `ledger.work_order_duplicate`
(400); a settlement also answers `ledger.account_changed` (409), `ledger.contractor_not_found` and
`production.work_order_not_found` (404), and `production.work_order_cancelled` (422).

### The screens (task 2.10b, 1405/09/13)

Decided on its plan, all eight proposals as written («انجام بده همش درسته»); 2.10b was split on that
plan, the receipt and the printed statement going to 2.10c. Drawn in 2.0 (`docs/design/flows.md`,
variant b). Panel only, but for the names of point 21.

21. **The account's read names what each work order sews**: `product { id, number, name }` and
    `part { id, name }` on each unsettled work order and on each settled one, as they read now,
    because the operator knows a slip by its job, not by its number, and the receipt (2.10c) needs
    the same. The Ledger module reads them through the shared database (ARCHITECTURE.md 5) into
    records of its own, so it depends on no other module's answers.
22. **«برگه‌های تسویه‌نشده», a card between the summary and the ledger**: each work order with a tick
    of its own (the browser's checkbox), named «برگهٔ ۳۳ · تنه، ۱۰۲ · کیف مدرسه‌ای دو زیپ», its good and
    rejected pieces and its work; the settleable ones ticked, as the owner chose; one with pieces out
    greyed, saying how many and how many of them are out to be fixed, with the way to its page. A
    plain list, not a `DataTable`, whose rows are drawn twice: each work order would have two ticks.
23. **The page keeps what was unticked, not what was ticked**, so a work order finished while the page
    is open comes ticked, as on a page opened afresh, and what the person unticked stays unticked
    through a refusal and a fresh read. Changed from the plan, which put the ticks back to the start
    after a refusal: that would tick again a work order the person chose to leave, and a settlement
    is never taken back; the question still lists what is settled.
24. **The sum of the ticked and the button only while something can be settled**: with every work
    order still out there is no sum of nothing and no button that waits. When everything is unticked,
    the button waits and says «برگه‌ای تیک نخورده است».
25. **A question before the settlement** (`ConfirmDialog`, primary): which work orders, what they earned,
    the balance, which it does not change, and that it is never taken back and moves no money, the
    payment being recorded apart; «انصراف» has the focus. Why: nobody takes a settlement back (point 9),
    which is ADR 0030's condition. Not in the drawing, which settled on the button; added on the plan.
26. **Settling is the page's one form** (`useOneForm`, ADR 0039 point 30): opening it closes the
    payment's form, and while it is saved the ticks, the payment's button and taking back wait, so it
    is sent once.
27. **After it, a short message names it** («تسویهٔ ۸ ثبت شد: ۲ برگه»), found by the work orders sent,
    not as the last number, which another person's settlement may have taken. **When he is owed and
    has an IBAN, the payment's form opens**, empty (as drawn; ADR 0039 point 24); otherwise the focus
    goes to the settlements' card. A settlement moves no account revision (point 1), so an answer on
    another one means an entry typed by someone else meanwhile: the page says so and opens the ledger
    (ADR 0039 point 30), and offers no payment, since that entry may be the very payment. **Nor when
    the page already says an entry came meanwhile** (read again when the line came back, before the
    settlement): that entry may be this page's own payment, its answer lost, and an empty payment
    offered after the settlement would have it typed twice. Found by the review of 2.10b; the
    operator still opens the payment himself once the ledger is looked at.
28. **A refusal that means the page no longer shows the work orders as they are reads the account
    again**: `ledger.account_changed` (409) and the codes of a work order settled, with pieces out,
    cancelled, holding nothing or not found. The 409 says it may be this very settlement, its answer
    lost on the line, which then stands in the settlements' card. A lost answer says so; once a
    settlement has come into the account since (the line came back and the account was read by
    itself), the page says the same as a 409. The focus goes back to the button; when the account
    read again leaves nothing to settle, the button is not drawn (point 24), so it goes to the card's
    title, over the refusal and the list, and not to the top of the page (found by the review).
29. **«تسویه‌ها», the last first**: each with its number, day, work orders (each opening its page), work,
    and the balance at its moment named by whose it is. Not drawn before the first settlement, and
    not folded: a contractor has a few a month.
30. **The Persian messages** of `production.work_order_outstanding` and `ledger.work_order_duplicate`
    (the other two codes had theirs from 2.9b and 2.9c).

### The papers (task 2.10c, 1405/09/13)

Planned with the four answers given on the plan of 2.10b (the roadmap) and accepted as proposed
(«بریم»); point 37 was asked again once it was measured. Panel only: no route, no migration.

31. **«چاپ صورت‌حساب» at the top of the account's page, beside its title, for every staff role**: a quiet
    button that never opens by itself nor takes the focus (as the slip's, ADR 0003 point 24), drawn only
    when the account has an entry, since an empty paper says nothing. Why at the top: the statement is the
    whole account's, not one card's.
32. **«چاپ رسید» under each settlement of the settlements' card**, a link-like button whose name for a
    screen reader says which («چاپ رسید تسویهٔ ۷»), since the card lists several. Both buttons wait while
    a save of the page is on its way, as the slip's waits on the work order's page: the paper would say
    what the save may change. Ctrl+P is not stopped by it and prints the page's paper as it stands then
    (found by the review).
33. **One paper at a time.** Every `PrintSheet` in the page is printed, so the page holds the statement
    and the receipt asked for takes its place: drawn before the print dialog opens (`flushSync`), and the
    statement given back on `afterprint`. So Ctrl+P on the page prints the statement, not the screen. A
    browser that never fires `afterprint` leaves the receipt in place until the next print from a button,
    and «چاپ صورت‌حساب» puts the statement back before it prints, so each button prints what it names
    (found by the review). Nothing records a print (ADR 0003 point 23).
34. **The statement, on A4 upright**: the workshop's name and «صورت‌حساب»; his name, and «از تسویهٔ ۷،
    ۲۸ آبان ۱۴۰۵، تا» today (or «از آغاز حساب» and the first entry's day before his first settlement); the
    ledger's five columns with the oldest entry first, as the notebook reads; first «مانده از تسویهٔ ۷»
    in the balance column; each entry as the screen's ledger says it, from the same code (`ledgerRows`,
    `entryTitle`, `EntryDetail`), so the paper and the screen never say two things: a work entry its
    delivery and good pieces, a transfer its day, masked IBAN and bank's number, a credit its work order
    and reason, a deduction its reason, an entry taken back struck through with «برگشت خورد», in the ink's
    own colour so it still reads, beside its reversal and the reason; the two columns added up since the
    settlement; and, under the table, the balance named by whose it is. No mobile, and no IBAN but the
    masked one each transfer was sent to.
35. **Where it starts, to the microsecond.** His last settlement is the latest by its moment (then by its
    number); every entry recorded at or before that moment is brought forward, the rule the API adds up a
    settlement's balance by (point 4). Moments are compared from the API's text to the tenth of a
    microsecond (`instantKey`), not as JavaScript dates, which keep milliseconds: two saves in the same
    millisecond may fall on either side of a settlement. So what is brought forward is the figure the
    settlements' card shows, and brought forward + earned − taken is the account's balance.
36. **The receipt, on A5 upright like the slip**: «رسید تسویهٔ ۷», his name and the settlement's day, never
    today's, so it says the same each time it is printed; each work order with what it sews, its good
    pieces, rate and work; «جمع کارکرد»; the balance at its moment named by whose it is; and «تسویه پولی
    جابه‌جا نمی‌کند؛ پرداخت جدا ثبت می‌شود و در صورت‌حساب می‌آید», so nobody reads it as a receipt of a
    payment. Every amount on both papers has its Toman words (ADR 0024), and neither has a place to sign,
    as answered on the plan of 2.10b.
37. **What a page holds**, measured in Chrome's own PDF: with five columns and the Toman words under every
    amount, each row takes two lines (the entry's name and its detail, the Rial and its words), so one A4
    holds about ten entries since the settlement (ten, the longest reason among them, in the test). The
    plan had expected eighteen. Asked again: kept as decided («همه‌چیز مثل تصمیم»); the two other ways,
    measured, were the Toman words only under the totals (about thirteen) and type smaller than the
    guide's (about fourteen, harder to read). A longer statement goes on to a second page: no row is cut
    in two, the column heads come again at its top, and the sheet's padding is repeated
    (`box-decoration-break: clone`), because the page margin is zero to keep the browser's address and
    day off the paper (ADR 0003 point 27). A receipt holds eight work orders on one A5; more, or very
    long names, go on to a second.
38. **No route, migration or record**: the account's answer already holds all of it (each entry's
    transfer and reason, ADR 0039; what each work order sews, point 21), and printing changes nothing.

## Not decided here

- ~~**The screens** (2.10b)~~: points 21 to 30. On the work order's page (2.9), a settled work order
  without its correction, move and cancellation (2.9b, 2.9c). ~~**The receipt and the printed
  statement**~~ (2.10c): points 31 to 38.
- **The logo on the papers** waits for its files (O.12b), as on the slip.
- **The credit for an underpaid work order** (task 2.7b): decided in ADR 0041.
- **Phase 15**: a settlement holds no amount of its own to pay; what is owed is the account's
  balance, which a payout batch (15.2) reads.
- **A notice to the contractor** when he is settled (SMS, Phase 10).
- ~~**Paging the account**~~: none (ADR 0039 point 22).

## Consequences

- The statement reads the entries and the settlements, the receipt one settlement with what each work
  order sews (2.10c, points 31 to 38); the work order's page (2.9) reads `settlement`.
- The reports (2.11) read a settled work order's counts as they were typed; a fix made in the
  account says so in its reason.
- Opening balances (3.4) are entries like any other; a settlement adds up whatever is there.
- A test of a settled work order settles it through the route; the settlement's work and balance
  are read from the account, never from a stored figure.
