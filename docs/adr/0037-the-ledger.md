# ADR 0037 — The ledger: append-only entries signed by their kind, a balance always added up, a mistake reversed

- Status: accepted
- Date: 2026-11-30 (1405/09/09)
- Written in: roadmap task 2.4
- Builds on: ADR 0002 (money: Rial, whole numbers, a negative amount is valid; its "Not decided
  here" left the ledger rules to this task), ADR 0035 (a wrong check reversed by a row of its own;
  its point 11 on unique indexes), ADR 0013 (the audit), ARCHITECTURE.md 7.2, the developer's
  answers of 1405/09/06 (ROADMAP Phase 2: advances at the owner's discretion; an advance larger
  than the checked work leaves the rest as the contractor's debt)
- Completed by: ADR 0038 (task 2.5): a work entry names the delivery row it pays, one per row, and
  is never typed; point 7's race is answered as the work order's «changed meanwhile»; ADR 0039 (task
  2.6): advances, payments and deductions typed in the account, a bank transfer behind each
  payment, the owner or the manager taking a typed entry back, the account's revision from its
  typed entries, the masked IBAN in an account (which changes "No IBAN … is in an account"
  below), and the day of a transfer on the transfer (point 4); ADR 0041 (task 2.7b): a fifth kind,
  the credit, positive, typed in the account and naming the work order it makes right (point 2)

## Context

A contractor earns for the good pieces he brings back (task 2.5) and is paid advances and
payments, and may have amounts deducted (task 2.6). Today the workshop keeps this in a paper
notebook. ARCHITECTURE.md 7.2 already says what the system's account must be: one append-only
ledger, every money event an entry against a party, nothing edited or deleted, a mistake fixed by a
reversing entry, and balances always calculated from the entries, never typed.

The roadmap's check for 2.4: a reversed entry leaves the balance as before, and both entries stay
visible.

The plan of 2.4 was accepted on 1405/09/09 with its four proposals as written (the developer's word,
«اره درسته»):

1. **Every staff role reads a contractor's account** (owner, manager, operator), because the
   operator records payments with the bank's reference (1405/09/06) and cannot do it without
   seeing the account.
2. **The kinds named by the roadmap are defined now, with their direction**: work, advance,
   payment, deduction (balance = earned − advances − payments, task 2.6), so the sign is decided
   once, here. An opening balance comes with task 3.4 (dropped 1405/09/19: the system starts
   gradually, with no opening balances; docs/ARCHITECTURE.md 7.2).
3. **A unique index on the entry a reversal takes back**, so an entry is taken back once even by
   two saves at the same moment (point 7).
4. **The route is `/panel/ledger/...`**, not under the parties, because all money is in the
   Ledger module, where workers and customers will have their accounts too.

## Decision

### One row per entry

```
ledger_entries  id, contractor_id (RESTRICT), kind (Work | Advance | Payment | Deduction),
                amount (bigint, signed), currency (char 3, 'IRR'),
                recorded_at, reverses_id (null, RESTRICT, unique where set),
                reason (varchar 200; set exactly when reverses_id is)
```

1. **The party is a contractor, by a real foreign key.** Workers (Phase 5), customers and
   suppliers will each add their own nullable foreign key column, with a check that exactly one
   is set. Why not a pair of "party kind" and "party id": a real foreign key keeps "the party
   exists and is never deleted" in the database, which such a pair cannot.
2. **The amount carries its sign; the kind gives it.** Positive adds to what the workshop owes him,
   negative takes from it: work is positive; an advance, a payment and a deduction are negative.
   An amount is always typed (and passed to the Domain) as a positive number, and the Domain signs
   it by the kind. Why: a sign typed by hand is the usual mistake, and one signed column adds up
   to the balance with no rule about which column to subtract. A check constraint repeats it.
3. **A contractor's account is in Rial** (ADR 0002). Another currency is a bug, not a user mistake
   (the amount is built from Rial by the use case), so the Domain throws; a check constraint repeats
   it. One currency keeps the balance one sum. A party with another currency changes the constraint
   with its phase.
4. **Recorded at the moment it is saved**, from `IClock`; no day is typed. Whether a payment also
   carries the day of the bank transfer is asked in task 2.6.

### Nothing is changed; a mistake is reversed

5. **Append-only.** The trigger `guard_ledger_entry` refuses an UPDATE, a DELETE and a TRUNCATE.
   Why: these rows are money (ARCHITECTURE.md 7.2); a balance anyone could change by editing a row
   would mean nothing.
6. **A reversal is an entry of its own**: of the same contractor and kind, the amount negated, with
   its reason (at most 200 characters, required). The two add up to nothing, so the balance is as
   it was before the entry, and both stay visible. An entry is taken back once, and a reversal is
   never taken back; the entry is made again instead (`ledger.entry_reversed`), as for a check
   (ADR 0035 point 8). Why the same kind: the sum of one kind is then its net amount (the payments
   less the payments taken back) with no rule about reversals. The trigger refuses a reversal that
   does not take back an entry of the same contractor and kind, that is not itself a reversal,
   with its amount negated, or that is recorded before that entry (the Domain throws on it too),
   so the account always reads an entry before its reversal. A check constraint refuses a blank
   reason (added after the review: the Domain trims it, a hand-written insert would not).
7. **Taken back once, kept by a unique index** on `reverses_id`. The use case asks first and
   answers `ledger.entry_reversed`; the index refuses the second of two saves at the same moment.
   Why unlike ADR 0035 point 11, which left the deliveries without one: a reversal typed in the
   account itself (task 2.6) has no other record's revision to keep two saves apart, and a second
   reversal takes the money back twice, the worst failure a ledger can have. The price: when a
   reversal is posted together with a delivery's correction (task 2.5), the loser of two
   corrections at the same moment may get a server error instead of the work order's «changed
   meanwhile», depending on the order in which EF writes; the money stays right either way.
   Task 2.5 may answer that unique violation as the work order's 409.
8. **Rolling the migration back refuses** while the table holds entries, so money is never dropped
   in silence.

### The balance, always added up

9. **The balance is the sum of the contractor's entries**, never stored. Positive is what the
   workshop owes him; negative is what he owes, such as an advance larger than the work checked so
   far, which is taken from his next work (1405/09/06). A deactivated contractor keeps his account
   and his entries, because he is owed for work done (as ADR 0035 question 4).
10. **The account reads every entry** in the order they were saved (`recorded_at`, then the id for
    entries of one save). Entries of one save have no order among themselves; the balance after
    them is the same either way. No period and no paging
    (decided by the account's screen, 2.10: ADR 0039 point 22).

### The API

```
GET /panel/ledger/contractors/{contractorId}                                       (staff)
      → { contractor: { id, fullName, isActive }, balance,
          entries: [{ id, kind, amount, recordedAt, reverses, reversedBy, reason }] }
```

Amounts are Rial, signed as stored. An entry taken back names its reversal (`reversedBy`); a
reversal names the entry it takes back (`reverses`) and the reason. No IBAN or other profile
detail is in an account. New codes: `ledger.contractor_not_found` (404); for the use cases of 2.5
and 2.6: `ledger.amount_not_positive`, `ledger.entry_not_found`, `ledger.entry_reversed` (409),
`ledger.reason_required`, `ledger.reason_too_long`.

Nothing in the API writes an entry yet. `LedgerRecords.ReverseAsync` (Application) takes an entry
back for the use cases that will: it adds the reversal to be saved in the caller's own save.

## Not decided here

- **Who reverses an entry typed in the account, and from which page** (task 2.6), and whether that
  page sends a revision of the account so a payment typed twice from two open pages is refused
  (Q.13). A record holding money refuses a save from a stale page, so 2.6 decides it with its first
  page that writes money.
- **A payment's own record** (method, bank reference; Phase 15 creates the same record) and the
  warning while rework is out: task 2.6.
- **Opening balances** (task 3.4, dropped 1405/09/19), **settlements** (task 2.7) and **rounding a settlement** to a
  coarser step (ADR 0002, "Not decided here").

## Consequences

- Pay lines (2.5) post one `Work` entry per check, its good pieces × the work order's copied rate,
  and a check's reversal takes it back with the correction's reason, in the same save as the
  delivery's rows; the work order's revision keeps two corrections apart.
- Advances, payments and deductions (2.6) are entries of their kinds; balance = earned − advances
  − payments − deductions in every test case.
- The statement (2.10) and the reports (2.11) read only these rows.
- `MoneyMapping` maps an amount to its two columns for every entity that holds money (the rate card,
  work orders, the ledger).
