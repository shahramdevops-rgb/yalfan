# ADR 0056 — A contractor's notices on his work and his money: one message per event, queued in the event's own save, to the mobile on his profile

- Status: accepted
- Date: 2026-12-12 (1405/09/21)
- Written in: roadmap task 10.5 (the notices of work and money; split on its plan into 10.5 and
  10.5b, the late messages)
- Builds on: ADR 0054 (the SMS queue: `IOutgoingSms`, a notice saved with its event, the words in
  `SmsTexts`), ADR 0055 (one switch per group, checked when a message is queued), ADR 0003 (issuing
  work), ADR 0035 (deliveries and their corrections), ADR 0036 (moving and cancelling), ADR 0038
  (pay lines), ADR 0039 (advances, payments and deductions), ADR 0041 (credits),
  `docs/design/sms.md` (the contractors' messages and their words, approved 1405/09/20)

## Context

Task 10.1 built the queue and worded every message of `docs/design/sms.md`; 10.1b gave the owner
one switch per group and the list of messages sent. No event queued anything yet. This task makes
each event of a contractor's work and money queue its message, so he has in writing, the same day,
the count he took, what was checked and what moved in his account.

The plan was approved by the developer on 1405/09/21 with every answer as proposed («شروع کن»):
the split (point 1), the new contractor of a move told (point 6), the words of a check corrected to
nothing (point 7) and a deactivated contractor still told (point 5).

## Decision

### The task

1. **Split before building into two**: 10.5, the notices of the groups «کار پیمانکار» and «پول
   پیمانکار», one line in each use case of an event; 10.5b, the late messages (group «دیرکرد»), a
   background job with a table, a migration and a timing of its own. Why: two diffs, each reviewed on
   its own; the first touches use cases that move money and production, the second adds a job.

### Where a message is queued

2. **`ContractorNotices` (Application, Notifications) is the module's own way in** for Production's
   and the Ledger's use cases, as pay lines are the Ledger's for Production (ARCHITECTURE.md 5). One
   method per event, given the work order, the delivery row or the ledger entry the use case already
   holds; it writes the values in the queue's shape (Latin digits, a Rial amount as a whole number,
   a day as `yyyy-MM-dd`, ADR 0054 point 3) in one place, so a use case gains one line.
3. **Called after the change is made and before the save**, so the message is stored by the same
   save as its event (ADR 0054 point 3): a refused event (a stale page, a rule broken, a save that
   fails) queues nothing, and a saved one always has its message. A group the owner turned off
   queues nothing (`IOutgoingSms.AddAsync`, ADR 0055 point 5); the use case does not ask. Each call
   reads the switch and the mobile on the caller's DbContext, so it is awaited before the next query.

### The events

4. **Nine use cases, one message each**:

   | Event | Use case | Message | Values |
   |---|---|---|---|
   | A work order issued | `IssueWorkOrder` | `work_order_issued` | its number, its pieces, its return day |
   | Pieces moved to him | `MoveWork` | `work_order_issued` | the new work order's number, the pieces moved, its return day |
   | A delivery checked | `RecordDelivery` | `delivery_checked` | the check's counts and its pay line |
   | A check corrected | `CorrectDelivery` | `check_corrected` | the right counts and their pay line |
   | A work order cancelled | `CancelWorkOrder` | `work_order_cancelled` | its number |
   | A payment or an advance | `RecordTransfer` | `payment` or `advance` | the amount |
   | A deduction | `RecordDeduction` | `deduction` | the amount |
   | A credit | `RecordCredit` | `credit` | the amount and the work order's number |
   | An entry taken back | `ReverseEntry` | `entry_reversed` | the entry's kind and its amount |

   - **The pay is the check's pay line**, its good pieces × the work order's copied rate
     (`WorkOrder.PayFor`, ADR 0038), the figure posted to his account in the same save, so the
     message and the account never disagree. A correction's pay is its new check's; none when it
     only took the check back.
   - **An amount is what the person typed**, never signed: entries are signed in the account (ADR
     0037), a message never is. An entry taken back names the entry's own kind and amount.
   - **A work entry taken back by a correction is told by the correction**, not as an entry taken
     back: only typed entries are taken back on the account's page (ADR 0039).
   - **No message for a settlement** (it moves no money; its payment has its own) and none for the
     contractor who hands pieces back on a move (`docs/design/sms.md`, "No message").

5. **To the mobile on his profile now, whether he is active or not** (decided on the plan): a
   payment or a deduction is true for him either way, and the last payment for his work is what a
   contractor who stopped working waits for. The deduction's link to the app then opens a door he
   can no longer pass; the office tells him the reason. The number is copied onto the queued row, so
   a mobile changed later does not move a message already queued.
6. **Pieces moved send the contractor they go to «برگهٔ کار … برای شما نوشته شد»** (decided on the
   plan): to him it is a new work order with its own count and return day, the reason a new work
   order is told; the one who hands them back is in the workshop at that moment.
7. **A check corrected to nothing says «تحویل قبلی اشتباه بود و پس گرفته شد.»** (decided on the
   plan): a check typed on the wrong work order is taken back with no right counts
   (`DeliveryCounts.None`, ADR 0035), and the counts line would be empty; without it the message he
   kept would still say pieces the work order no longer has. It echoes the words of an entry taken
   back. One SMS up to work order 999 (70 characters); from 1000 on, two parts, as five other
   messages already take (ADR 0054 point 14).

### Tested

Each event against the real API: a work order issued tells its number, its pieces and its return
day; a delivery checked tells its counts and its pay, and its correction the right ones; a check of
no good piece tells no pay, and a check taken back alone tells zeros; a cancellation tells the
number; pieces moved are told to the new contractor as a new work order and not to the first; a
payment, an advance, a deduction and a credit each by its kind and amount, each taken back by its
kind and amount, and a settlement tells nothing; the three messages of three events sent through the
provider exactly once each; a move, a cancellation, a delivery, a correction, a payment, a
deduction, a credit and an entry taken back, each from a stale page, queue nothing (an issue sends
no revision: its conflict needs two issues at the same moment, and goes through the same save);
each group turned off queues nothing from its events while the other still goes; a deactivated
contractor still gets a payment's message. The words: a check corrected to nothing, as approved,
one SMS with a three-digit number and two parts at most with the largest.

## Consequences

- The owner's page (10.1d) lists these messages as they come, with their groups; nothing changed
  there.
- 10.5b adds the late messages, to the contractor and the manager's summary, at 09:00 on a timer
  of its own beside the queue's worker (ADR 0054, Consequences).
- A later event of a contractor's (a new kind of entry) adds a kind to `SmsKinds`, its words to
  `SmsTexts`, its group in `SmsGroups`, and a method here.
- 3.0b, on the real line: a contractor who replies `11` may be blocked from the line (status 14),
  and then none of these reaches him; the owner's page shows it.
