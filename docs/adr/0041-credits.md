# ADR 0041 — Credits: an underpaid work order made right in the account, by an entry of its own naming the work order

- Status: accepted
- Date: 2026-12-02 (1405/09/11)
- Written in: roadmap task 2.7b; the work order's page (points 11 to 16) in 2.9c
- Amended: 2026-12-11 (1405/09/20), in task 10.1c: the panel and the app say «کم‌پرداخت», not
  «جبران» (point 1), and «برگهٔ کار» for a work order, as the SMS does (`docs/design/sms.md`): the
  developer did not know the word «جبران», so the operator may not either. The code keeps `Credit`.
- Builds on: ADR 0003 (the rate copied onto a work order never changes), ADR 0036 (a work order is
  cancelled only while no check stands), ADR 0037 (the ledger: kinds signed by their direction, a
  mistake reversed once), ADR 0038 (work is never typed; point 2 left any other credit to an entry
  of a kind of its own), ADR 0039 (typed entries, the account's revision, who takes an entry
  back), ADR 0040 (a settled work order takes no change; its point 9 left the credit to this task)

## Context

A settled work order takes no change at all (ADR 0040), so when it turns out to have paid the
contractor too little, no correction of its checks can fix it. Two mistakes lead there: good
pieces typed as rejected, found after the settlement, and the wrong rate copied onto the work order
(another rate given by mistake when it was issued). The second has no fix even while the work order
is open: the rate is never changed (ADR 0003), and once a check stands the work order is not
cancelled (ADR 0036). Too much is fixed by a deduction (ADR 0039). The roadmap wrote the rest when
it split this task from 2.7: an entry of a kind of its own in the account, with its reason,
recorded by the owner or the manager only, because it adds to what he is owed.

The roadmap's check for 2.7b: an underpaid settled work order is made right in the account, and the
entry is taken back like any typed entry.

The plan of 2.7b was accepted on 1405/09/11 with its three proposals as written (the developer's
word, «درسته شروع کن»):

1. **The kind is `Credit` in the code and «جبران» in the panel** («جبران برگه‌ی ۱۲»): the mirror of
   «کسر», a word of the workshop; «بستانکاری» is the accountant's. A bonus, if ever wanted, takes a
   kind of its own (ADR 0038 point 2), because a credit always names a work order.
2. **It serves a work order not settled too**, when its rate is wrong: no other fix exists while it
   is open, and a deduction is not limited to settled work orders either. The price: on an open work
   order the API cannot tell a wrong rate from wrong counts, and wrong counts are the correction's
   (so the reject rate of 2.11 stays right); the screens steer to the right one (2.9, 2.10).
3. **It names the work order, always**: the statement reads «جبران برگه‌ی ۱۲» and the contractor
   checks it against his slip, the reports (2.11) know which work order the money belongs to, and
   the database can hold that the work order is the contractor's own, so a credit never reaches
   another account.

## Decision

### An entry of its own

```
ledger_entries  kind + Credit (positive), + work_order_id (null, RESTRICT, indexed where set)
```

1. **A credit adds to what he is owed** (the kind's sign is +1, like work): typed as a positive
   amount of at most 15 digits, with its reason (at most 200 characters, required), as the account's
   next typed entry, so it carries and moves the account's revision like an advance, a payment or a
   deduction (ADR 0039 point 12). A page that did not see the last typed entry is refused
   (`ledger.account_changed`), and a unique index refuses the second of two saves at the same moment.
2. **It names his work order** (`work_order_id`); only a credit names one, and its reversal names
   none, as a payment's reversal names no transfer: the entry it takes back does (a check
   constraint). Not unique: a credit taken back is made again, and one work order may have two
   mistakes.
3. **It moves no money.** What he is owed is the balance, paid by a payment as ever (ADR 0039).

### Which work order

4. **His own, not cancelled, with a piece back** (`WorkOrder.CheckCredit`), settled or not. Another
   contractor's work order is not found (`production.work_order_not_found`, 404), as one that does
   not exist. A cancelled one paid nothing and never will (`production.work_order_cancelled`). One
   with no piece back, good or rejected, has paid nothing to be short of
   (`production.nothing_came_back`): pieces out for rework are not back, and every piece moved
   before any came back holds nothing; while no check stands, a wrong rate is fixed by cancelling
   the work order and issuing it again (ADR 0036). Good pieces typed as rejected count as back, as
   that is one of the two mistakes.
5. **Nothing on the work order changes**: not its counts, its rate, its rows or its revision. So a
   settled work order stays as settled (ADR 0040 point 8), and an open one takes its next check from
   the page that showed it. The amount is the owner's or the manager's figure; nothing measures it
   against the work order's pay, because the right rate or the right count is known only to them.

### Who

6. **Only the owner and the manager record a credit** (policy `owner-or-manager`), because it adds
   to what he is owed, as only they take a payment back (ADR 0039 point 16). **Only they take it
   back**, by the reversal route that takes back every typed entry. The audit records who, with the
   work order the credit names.

### A settlement after it

7. **A settlement's work and balance do not move** (ADR 0040 point 4): its work is still its work
   orders' pay lines, and its balance every entry recorded up to its moment; a credit recorded later
   is in the account after it. What the settlement closed is what it was; the fix is what came after.

### Kept by the database

8. **The check constraints** give a credit its sign (`ck_ledger_entries_sign`), its reason
   (`ck_ledger_entries_reason`), its number and its 15 digits (as every typed entry), and its work
   order (`ck_ledger_entries_credit_names_work_order`).
9. **The trigger `guard_ledger_entry`** also refuses a credit whose work order is not of its
   contractor, is cancelled, or had no piece back, counted from the rows that stand (every check no
   reversal takes back), as `reject_issued_work_order_change` counts them for a settlement. So a
   credit written by a bug or by hand cannot reach another contractor's account.
10. **Rolling the migration back refuses** while a credit exists, so money is never dropped in silence.

### The API

```
POST /panel/ledger/contractors/{id}/credits                         (owner-or-manager)
      { revision, workOrderId, amount, reason }
      → the account
GET  /panel/ledger/contractors/{id}
      → … entries: [{ …, kind: … | credit, workOrder: { id, number } | null }]
```

No new code: a credit answers `ledger.contractor_not_found`, `production.work_order_not_found`
(404), `production.work_order_cancelled`, `production.nothing_came_back` (422),
`ledger.account_changed` (409), and on its fields `ledger.amount_not_positive`,
`ledger.amount_too_large`, `validation.required`, `validation.too_long` (400). An id of zeros names
no work order and is not found, as everywhere in the API. Taking a credit back answers what taking
back any typed entry answers (ADR 0039).

The price of point 9, as ADR 0037 point 7 and ADR 0039 point 13 paid theirs: a credit saved at the
very moment a correction turns every piece of an open work order into rework meets the trigger and
answers a server error instead of the work order's refusal; nothing is saved, and the money stays
right.

### On the work order's page (task 2.9c, 1405/09/12)

11. **The credits of a work order are listed under its pay, for every staff role**, read from its
    contractor's account, because without them its pay reads short and the same underpayment would be
    made right twice. One taken back stays, struck out. Under them «مزد با جبران‌ها», added up from
    those that stand, as whole numbers. The account is read only when a check was ever written on
    the work order, since a credit needs a piece back (point 4). An account that did not load says so
    and offers no credit, never an empty list.
12. **«جبران» is for the owner and the manager** (point 6), settled work order or not; the API's policy
    is what refuses an operator, the page only does not show it.
13. **On a work order still open the form says that it is for the rate only**: wrong counts are
    corrected instead («اصلاح»), so the reject rate of 2.11 stays right (proposal 2). Said, not
    enforced, since the API cannot tell one from the other.
14. **An amount over what all the pieces that came back would pay, good and rejected, is warned of,
    never refused**: it is most often a zero too many, but a rate copied a tenth of the right one
    takes such a credit (point 5).
15. **The form is the summary of a money action** (promised by 1.7d, ADR 0031), with no dialog: before
    the save it says the amount in Rial and in words, to whose account and for which work order, and
    its button names the amount. Why no dialog: the same facts asked again are pressed through
    unread (ADR 0030), and the credit can be taken back.
16. **The form belongs to the account's revision it was opened on.** Any typed entry since closes it,
    loads the account again and says to look at the credits first, because that entry may be this
    very credit, its answer lost on the line; so a lost answer is never recorded twice.

Taking a credit back is on the account's page (2.10, ADR 0039 point 29), with every other typed entry. A
credit is recorded only on its work order's page, where its counts and its pay are read.

## Not decided here

- ~~**The statement** (2.10)~~: a credit is «جبران برگهٔ ۱۲» with its reason in the account's ledger, and
  opens its work order (ADR 0039 points 23 and 29).
- ~~**Whether a deduction names a work order too**~~: no, only its reason (decided 1405/09/13, ADR 0039
  point 25).
- **A bonus or work with no work order**: a kind of its own, if the workshop ever wants one.

## Consequences

- `balance = earned + credits − advances − payments − deductions` in every test case.
- The statement (2.10) reads a credit's `workOrder` and `reason`; the reports (2.11) can add a work
  order's credits to what it paid, since each names its work order, and read its counts as typed.
- A test of a credit settles or checks its work order through the routes first; it needs a piece
  back.
