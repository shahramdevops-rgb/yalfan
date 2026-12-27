# ADR 0093 — The workshop's own accounts: a bank account or the cash is its rows added up; a transfer is two rows, written and taken back together; seen by the owner and the manager alone

- Status: accepted
- Date: 2026-12-27 (1405/10/06)
- Written in: roadmap task 7.1
- Builds on: ADR 0002 (money in Rial, a whole number), ADR 0037 (a ledger of entries never changed, a mistake reversed), ADR
  0039 (an account's revision against a stale page; whether a row is reversed asked before it), ADR 0004 (the same shape for the
  stock), ADR 0022 (switched off, never deleted)

## Context

Phase 7 puts every Rial in or out in a named account. Cheques, expenses, sales and the contractors' payments all have to say
which account the money left or reached, so the accounts come first.

The developer's answers, 1405/10/06:

- **Which account the contractors are paid from he does not know**, and said to take the workshop's account as apart from his
  brother's own («تو فرض کن جداست»). **That is an assumption and not the workshop's word.** Were it one account with the
  household's spending in it, its number here would never be the bank's. Asked again before the accounts are filled.
- **There is cash in the workshop too.**
- The plan's two proposals, taken as they were («بقیه پیشنهادت باشه»): only the owner and the manager see what is in an account,
  and what was in it on its first day is written once, as it is added.

**The assistant's own, told to him and not his word**: no account number is asked (point 1), an account below zero is told and not
refused (point 5), and the 30 days (point 9). That a wrong opening balance can be taken back and written again (point 8) was the
assistant's too; asked whether to take it out, he kept it the same day («بمونه»).

## Decision

### An account and its rows

1. **An account is a name, a kind (a bank account or the cash) and a switch.** No account, card or IBAN number is asked: nothing
   here pays, the person who picks one knows it by its name, and what is not kept cannot leak. The name is unique, its digits kept
   in Persian, so «ملت 4521» and «ملت ۴۵۲۱» are one.
2. **What is in it is its rows added up**, and is stored nowhere. The database adds them, because a bank account gathers
   thousands a year and their sum is one number.
3. **Four kinds of row**: the opening balance, money that came in, money that went out, and one side of a transfer. The kind gives the sign,
   and the amount is typed positive (ADR 0037). Money that came in or went out says what it was, because until sales (Phase 8) and
   expenses (7.3) are built, that sentence is all there is to tell it by.
4. **A row is never changed or deleted.** A mistake is taken back by a row of the same account, kind and day with the amount
   negated, and with why. It keeps the day so that what was in the account on any day comes out right.
5. **An account below zero is told and not refused.** It says that something was not written, and refusing the row would leave out
   one more.

### The first day

6. **What is in an account is always asked as it is added**, 0 for an empty one, which then has no row. Left to be forgotten, the
   number would never be the bank's and nothing would say why. ARCHITECTURE.md 7.2's "no opening balances" is of the contractors'
   accounts and stands: there the old paper account goes on beside the system, and here there is none.
7. **No row is of a day before the account was added**, since what moved then is in the opening balance and would be counted twice.
   A transfer asks it of both accounts. **Of that first day itself** a row is taken to have moved after the balance was read; the
   page is to say so (7.1b).
8. **One opening balance stands at a time.** A wrong one is taken back and written again, and is of the first day whenever that is
   done; an account first said to be empty can be given one later. This goes further than his first «once», and he kept it
   (Context): with no way to write it again, a zero too few would have to be hidden in a row «ورود پول».
9. **At most 30 days back**, as a payment (ADR 0039): a bound against a mistyped year and no rule of the workshop's.

### A transfer between two accounts

10. **It is two rows, one in each account, saved together**, and taken back together from the page of either. So each account is its
    own rows and nothing else, and what the workshop has in all never changes by it. One row naming both accounts was the other way: a
    transfer could not then be half written, but each account's numbering and sum would run over two columns.
11. **The page's own account is asked its revision, and the other one is not**: the page does not show it, and a row written there
    meanwhile makes nothing on it wrong. Landing between that account's reading and the save, within one request, it still takes the
    number the transfer was to have, and the transfer is refused with the same `money_account.changed`. So the page's own account may
    show no new row then, and 7.1b's words must not send the person to look for one.
12. **Both accounts are locked before either row is written, always in one order.** Two transfers the opposite ways at one moment
    would otherwise wait for each other until the database breaks one off, which was an error of the server's in a test with the
    order taken out.

### Who, and a stale page

13. **Every route is for the owner and the manager alone**, reading too, because every answer says how much money the workshop has.
    The operator is to pick an account's name when they record a payment and see no amount; that list of names comes with the form
    that needs it (7.1b).
14. **A page that did not see the last row is refused** (Q.13), as in ADR 0039: the rows are numbered in their account and the last
    number is its revision. Unlike there, the rows come from a route of their own, in pages, so two things keep a revision from
    covering a row nobody saw: **a write answers the number of the row it wrote**, not of one saved a moment after it, and **a page
    sends the number of the last row it shows**, which each row has, never the one of an account read apart from its rows. Found by the
    review: a transfer from the cash landing in that moment could be typed once more by hand at the bank, and be there twice.
15. **A switched-off account still takes a row**, since what is left in a closed account goes somewhere (as ADR 0004 point 28).

**In the database**: `guard_money_movement` refuses a change, a row out of turn, one before the first day, a second opening balance and a
reversal that does not undo its row; `guard_money_transfer`, asked as the save ends, refuses one side of a transfer without the
other, written or taken back; `guard_money_account_first_day` keeps the day an account was added, which the first is held to. Rolling the migration back refuses while there is a row.

```
GET  /panel/money-accounts                                     every account with what is in it
POST /panel/money-accounts                                     { name, kind: bank | cash, openingBalance }
GET  /panel/money-accounts/{id}                                { …, openedOn, openingBalance, balance, revision }
PUT  /panel/money-accounts/{id}                                { name, kind }
POST /panel/money-accounts/{id}/deactivate | activate
GET  /panel/money-accounts/{id}/movements                      its rows, the last written first, in pages
POST /panel/money-accounts/{id}/movements                      { revision, kind: in | out, amount, occurredOn, reason }
POST /panel/money-accounts/{id}/opening                        { revision, amount }
POST /panel/money-accounts/{id}/transfers                      { revision, toAccountId, amount, occurredOn }
POST /panel/money-accounts/{id}/movements/{movementId}/reversal   { revision, reason }

money_accounts    id, name (unique), kind (Bank | Cash), opened_on, is_active
money_movements   id, account_id, number, kind (Opening | In | Out | Transfer), amount (signed), currency, occurred_on, recorded_at,
                  reason null, transfer_id null, other_account_id null, reverses_id null (unique)
```

Each write answers the account with its new revision. Codes: `money_account.changed`, `money_account.name_taken`,
`money_account.not_found`, `money_account.other_account_not_found`, `money_account.same_account`, `money_account.opening_exists`,
`money_account.occurred_on_future`, `money_account.occurred_on_too_old`, `money_account.occurred_before_opening`,
`money_account.movement_not_found`, `money_account.movement_reversed`; an amount and a reason are refused with the codes of a
contractor's account.

## Not decided here

- **The screens, and a contractor's payment naming its account** (7.1b). It is to be a row of its own kind in the account, saved and taken
  back with the payment. To settle there: two payments from one account saved at one moment, by people on two contractors'
  pages, neither of whom sees the account: the second is to be written with the next number and not refused.
- **What the money was for, as a list to pick from**: the expenses' categories (7.3).
- **The day's count of the cash**, and a list from the bank read in beside these rows.

## Consequences

- Until 7.1b an account's number leaves out what the contractors are paid, unless it is typed as money that went out, and typed so it
  would be there twice once their payments reach it. So no account is filled before 7.1b.
- `Digits.ToPersian` is now one function for a material's name and an account's; it was written in `Material`.
