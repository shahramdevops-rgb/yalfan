# ADR 0039 — Advances, payments and deductions: typed in the account, a transfer behind each payment, a revision for the page

- Status: accepted
- Date: 2026-11-30 (1405/09/09)
- Written in: roadmap task 2.6
- Builds on: ADR 0037 (the ledger; its "Not decided here" left to this task who reverses an entry
  typed in the account, a revision against a stale page, and a payment's own record), ADR 0038
  (a work entry is taken back only by its delivery's correction), ADR 0019 (the IBAN: encrypted,
  masked, the whole number for the owner only), ADR 0003 (what a document is issued with is
  copied onto it), ADR 0035 (`reworkOutstanding`; who corrects a check), ADR 0005 (a day is a
  `DateOnly` in the workshop's time zone), the developer's answers of 1405/09/06 (no cash: every
  advance and payment goes to the contractor's IBAN; no payment for a contractor with no IBAN; a
  payment warns while pieces are out for rework and lets the owner pay anyway; an advance beyond
  the work is his debt; Q.13: a record holding money refuses a save from a stale page) and of
  1405/09/08 (a piece that cannot be fixed is not paid, and the manager may deduct for it)
- Completed by: ADR 0040 (task 2.7): `reworkOutstanding` reads only the work orders not settled
  (point 17); a settlement takes no account revision, since it writes no entry; ADR 0041 (task
  2.7b): a credit is a typed entry too, numbered and taken back like the others (points 11, 12, 16),
  with its reason, recorded by the owner or the manager only
- Extended: 2026-12-04 (1405/09/13), task 2.10: the account's page, points 19 to 30
- Extended: 2026-12-28 (1405/10/07), task 7.1c: an advance or a payment names the workshop's bank account it left and is a row of
  it, taken back with it (ADR 0093 points 25 to 31)

## Context

A contractor's account holds the work he earned (ADR 0038); what was missing is the other side:
the advances paid ahead of the work, the payments for it and the deductions. The owner transfers
from his own bank to the IBAN on file and the operator records it (until Phase 15, when a payout
item creates the same record). The roadmap's check for 2.6: balance = earned − advances − payments
in every test case.

The plan of 2.6 was accepted on 1405/09/09 with its eight proposals as written (the developer's
word, «درسته»):

1. **Only the owner and the manager take back an entry typed in the account**, as a delivery's
   correction (ADR 0035): taking back a payment raises what he is owed and could pay him twice. A
   work entry is refused with a code of its own (`ledger.work_entry_not_reversible`).
2. **The account has a revision (Q.13)**: the number of entries typed in it. A stale page is
   refused (`ledger.account_changed`), and a unique index refuses the second of two saves at the
   same moment. A check does not move it.
3. **A payment carries the day of the transfer**, today on the page, not in the future, at most
   30 days back.
4. **No method box**: every advance and payment is a bank transfer to the IBAN on file. The IBAN is
   copied onto the transfer when it is recorded. A cheque, if contractors are ever paid by one,
   comes with Phase 7 beside the transfer.
5. **No IBAN refuses an advance and a payment** (`ledger.iban_not_set`), not a deduction.
6. **A deduction says what it is for**, in the entry's reason.
7. **Every staff role records all three**; only taking back is limited (point 1).
8. **The account gives `reworkOutstanding` and the masked IBAN**, for the page's warning and its
   payment form; a payment beyond what he is owed is not refused.

The developer chose on the same plan to review this task with `sonnet`, not the `opus` proposed.

## Decision

### Three routes, each answering the account

```
POST /panel/ledger/contractors/{id}/transfers                     (staff)
      { revision, kind: advance | payment, amount, paidOn, bankReference? }
POST /panel/ledger/contractors/{id}/deductions                    (staff)
      { revision, amount, reason }
POST /panel/ledger/contractors/{id}/entries/{entryId}/reversal    (owner-or-manager)
      { revision, reason }
GET  /panel/ledger/contractors/{id}
      → { contractor: { id, fullName, isActive, maskedIban }, balance, revision, reworkOutstanding,
          entries: [{ …, transfer: { paidOn, maskedIban, bankReference } | null }] }
```

1. **Each answers the whole account with its new revision**, as a delivery answers its work order,
   so the page needs no second read. Amounts are Rial, typed positive; the kind signs them (ADR
   0037).
2. **Nothing is measured against the balance or the rework.** An advance or a payment beyond what
   he is owed leaves the rest as his debt (1405/09/06), and pieces out for rework only warn,
   because holding money back is the owner's call. The page warns (2.10); the API records.
3. **A switched-off contractor is still paid**, because he is owed for work done (ADR 0037 point 9).
4. **A typed amount has at most 15 digits** (`ledger.amount_too_large` on the field), the panel's
   Rial field (ADR 0024), and a check constraint repeats it for every entry that is not work.
   Found by the review: with no ceiling, an amount near the end of a `long` typed straight to the
   API is saved, and then the account's sum (checked, ADR 0002) overflows on every read, so that
   account answers a server error for ever and, being append-only, cannot be mended. A technical
   bound, not a business rule: 15 digits is about 10¹⁵ Rial, far beyond any real payment, and some
   9,000 such entries would still not reach the end of a `long`. Work is pieces × a copied rate;
   its bound comes with the issuing screens (ADR 0038, "Not decided here").

### A transfer behind every advance and payment

```
bank_transfers   id, iban (encrypted), bank_reference (varchar 40, null), paid_on (date)
ledger_entries   + bank_transfer_id (RESTRICT, unique where set)
```

5. **The entry names its transfer**, as a work entry names its delivery row (ADR 0038), so a check
   constraint holds it: an advance or a payment that is not a reversal names exactly one, and no
   other entry names any. A unique index makes a transfer one entry's. The reversal of a payment
   names none: it sends no money, and the transfer stays as what was recorded.
6. **The IBAN is copied** from the profile when the transfer is recorded (ADR 0003), so a later
   change of his IBAN never changes where an old payment says the money went. It is encrypted and
   audited without its value like every IBAN (`IbanMapping`, ADR 0019), and an account shows it
   masked only.
7. **The bank's tracking number is optional** (2.0), trimmed, at most 40 characters, its digits
   kept as Latin digits whatever keyboard typed them, so Phase 15 can match a statement to it.
8. **The day of the transfer** (`paid_on`, a `date` in the workshop's day, ADR 0005) is today or
   one of the last 30 days: the operator records a transfer the same day or a few days later, and
   the contractor compares it with his bank's message; a month catches a mistyped year. The
   entry's `recorded_at` stays the moment it was saved, and the account is read in that order.
9. **Nothing on a transfer changes**: the trigger `guard_bank_transfer` refuses an UPDATE, a DELETE
   and a TRUNCATE. A plain `TRUNCATE` is refused first by the ledger's foreign key.
10. **Why a record of its own, not columns on the entry**: the ledger is shared by every party to
   come (workers, customers, suppliers), and a payout item of Phase 15 creates a transfer, with
   its own status around it, without touching the ledger's shape.

### A deduction says what it is for

11. **The entry's reason is "why"**: on a reversal why it was taken back, on a deduction what it is
    for. The check constraint becomes: a reason exactly on a reversal or a deduction. A deduction
    moves no money, so it needs neither a transfer nor an IBAN.

### The account's revision

12. **Every entry that is not work is numbered in its account** (`typed_number`, 1, 2, 3… with no
    gap), the reversals of such entries included; the last number is the account's revision, 0
    before the first. Every write sends the revision its page was showing; another one is
    `ledger.account_changed` (409), and the page loads the account again («کس دیگری همین حالا در
    این حساب چیزی ثبت کرده»).
13. **Two saves at the same moment**: both may pass the code's question; the unique index on
    (contractor, number) makes the second wait for the first and then refuses it. A failed save
    reads the revision again: moved means another save won, and the answer is the same 409; not
    moved means a bug, and the failure is thrown (as ADR 0038 point 9, without the provider's error
    codes in Application). The price, as there: a real bug met at the same moment as another save
    reads once as a stale page; EF logs the failed command, and the reload meets the bug itself.
    The trigger also refuses a number that is not the last one + 1.
    **Taking an entry back asks whether it is reversed first, and the revision after it** (added
    1405/10/03, task 3.9e): a reversal and its number are one row, so a reversal seen by the first
    question has moved the revision the second reads, and a stale page is always answered
    `ledger.account_changed`. In the other order one saved between the two questions was answered
    `ledger.entry_reversed`, on which the page does not load the account again, and a test was red
    now and then. `ledger.entry_reversed` is left for a page that showed the entry reversed already.
14. **Why work is not numbered**: a check arriving while the payment page is open does not make
    the payment typed on it wrong, and numbering work would make every delivery and correction
    depend on the account too, so a payment could make a check fail. The balance the page shows may
    then be a check behind; the payment is recorded as typed.
15. **Why a number, not a stored revision on an account row**: there is no account row (the
    account is its entries, ADR 0037), and a unique index on the entries keeps the race where the
    money is, with nothing a bug could type over.

### Who

16. **Any staff role records** an advance, a payment or a deduction: the operator records what the
    owner sent or the manager decided, and the audit records who. **Only the owner and the
    manager take an entry back** (policy `owner-or-manager`). An entry of another contractor is
    not found, and a work entry is refused (`ledger.work_entry_not_reversible`, 422), because only
    its delivery's correction takes it back (ADR 0038 point 6).

### The rework warning

17. **`reworkOutstanding` adds up the pieces he still has out to be fixed** over his work orders
    (ADR 0035), read with their rows because the walk cannot be written in SQL. Until settlements
    (2.7) narrow it to the open work orders, that is every work order he has; a few dozen per
    contractor today.

### The migration

18. **It refuses to run over typed entries written before it**, which no route wrote (ADR 0037),
    with its reason, rather than failing at a constraint. **Rolling it back refuses** while a
    typed entry or a transfer exists, so money is never dropped in silence.

New codes: `ledger.account_changed` (409), `ledger.iban_not_set` (422),
`ledger.work_entry_not_reversible` (422), `ledger.paid_on_future`, `ledger.paid_on_too_old` (400),
and on the `amount` field `ledger.amount_not_positive` and `ledger.amount_too_large` (400). A
reference or a reason too long is answered `validation.too_long` on its field before the Domain is
asked; the Domain's own `ledger.bank_reference_too_long` and `ledger.reason_too_long` stay as its
guard and are not reached through the API. Their Persian messages came with the account's screen
(2.10).

### The page (task 2.10)

Decided on its plan, 1405/09/13, all as proposed. Drawn in 2.0 (`docs/design/flows.md`, variant b). Settling
and the printed statement and receipt are 2.10b and 2.10c, tasks of their own.

19. **`/contractors/{id}/account`, opened by a «حساب» card on the contractor's page** which shows the
    balance; no item in the sidebar, because "owed per contractor" is a report (2.11) and will list
    the accounts there. Every staff role reads it and records in it (point 16).
20. **Three figures at the top**: «کارکرد و جبران», «پرداخت، پیش‌پرداخت و کسر» and the balance, named by
    whose it is («طلب …», «بدهی … به کارگاه», «حساب صاف است»), so nobody reads a minus. All three are
    net of what was taken back, and the first less the second is the third. The first is work **and
    credits**, because a credit is earned (ADR 0041) and the two columns must give the balance.
21. **The warnings stand under the figures**: his debt, the pieces out for rework, no IBAN with a link
    to his page, a switched-off contractor (his account stays open and is paid as always).
22. **The ledger is folded** («دفتر کامل (۱۰ ردیف)», as drawn), **its last entry first on the screen**,
    each with the balance after it, because what was just recorded is what is looked for; the printed
    statement reads from the oldest, as the notebook does (2.10c). Sums and balances are added up
    as whole numbers (BigInt), since a sum may be larger than a JavaScript number holds exactly.
    No period and no paging: the API answers the whole account, a few hundred rows a year for
    the busiest, and a page of it would show sums that are not the balance.
23. **An entry taken back stays, struck out with its badge, and its reversal is a row of its own above
    it**, with a minus in the same column and the reason, so a column adds up to what stands. A work
    entry and a credit open their work order's page.
24. **One form records a payment, an advance or a deduction, chosen by chips.** It starts as a payment for
    one who is owed and as an advance for one who is not (as drawn). **The amount starts empty, with
    «همهٔ طلب» under it** (the developer's choice): what is recorded is what was really sent, and an
    amount already filled in would be recorded by an Enter pressed from habit.
25. **A deduction names no work order** (decided on the plan; ADR 0041 had left it to be asked here),
    only its reason: no report of 2.11 needs it, and one more field would be filled in on every
    deduction for the few that are about one work order.
26. **More than he is owed is said as it is typed, never refused** (point 2), of a payment and a
    deduction; an advance is paid ahead, so it is measured against nothing. The day out of range is
    said before anything is asked, by the API's own rule and code.
27. **The summary before the save is a dialog** (promised by 1.7d; ADR 0030's condition is met, because
    the operator cannot take the entry back himself): to whom, the amount in figures and words, for what,
    the masked IBAN, the day, the bank's number, the warnings and the balance after it. «انصراف»
    has the focus, so an Enter from habit records nothing, and nothing typed is lost by it. With pieces
    out for rework the button says «ثبت پرداخت در هر حال» (decided 1405/09/06).
28. **With no IBAN the form says so in place of the fields** of a payment and an advance, with the way to
    his page; a deduction, which moves no money, is recorded all the same. An IBAN removed while the
    form was open (`ledger.iban_not_set`) reads the account again and comes to the same. One **replaced**
    meanwhile is not caught: the summary shows the IBAN the page was opened with and the transfer copies
    the one on file at the save, as "Not decided here" accepts (found by the review of 2.10); the page
    reads afresh each time it opens, and the ledger shows the IBAN that was recorded.
29. **«برگشت زدن» on a standing typed entry, for the owner and the manager** (point 16; the API's policy
    is what refuses an operator, the page only does not show it), in a dialog, because the data table
    draws each row twice (ADR 0032) and a form in it would be there twice. It says which entry, asks
    the reason, and shows the balance after it; of a transfer it says that no money moves: one really
    sent is not taken back. While it is saved the dialog stays open, so its refusal is seen. A work
    entry has none (ADR 0038): it is corrected on its work order's page.
30. **The page belongs to the account's revision it was opened on** (point 12). One form at a time
    (`useOneForm`), the others' buttons waiting while one is saved. A save refused for it reads
    the account again. Any typed entry since, however the page came to know of it (a refused save, or
    the account read again by itself when the line is back), closes the form, opens the ledger and
    says to look at it first, because that entry may be this very one, its answer lost on the line;
    so a lost answer is never paid twice.

## Not decided here

- ~~**The screens** (2.10)~~: points 19 to 30. **Settling**: 2.10b (ADR 0040 points 21 to 30); **the printed receipt and the statement**: 2.10c (ADR 0040 points 31 to 38).
- **An IBAN changed between the owner's transfer and its record** is copied as it is at the save;
  the IBAN's holding period and verification come with Phase 15.1.
- **Settlements** (2.7) and **opening balances** (3.4, dropped 1405/09/19); **a cheque** paid to a contractor (Phase
  7), if ever.

## Consequences

- The account's page (2.10) and the printed statement (2.10c) read each entry's `transfer` and `reason`, and the reports (2.11) add up the
  entries by kind.
- A test of an account types its entries through these routes; a contractor needs an IBAN for an
  advance or a payment.
- Phase 15 creates a `BankTransfer` and its entry when a payout item is confirmed settled, with
  the account's next number; nothing underneath changes.
