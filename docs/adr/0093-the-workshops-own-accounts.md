# ADR 0093 — The workshop's own accounts: a bank account or the cash is its rows added up; a transfer is two rows, written and taken back together; seen by the owner and the manager alone

- Status: accepted
- Date: 2026-12-27 (1405/10/06)
- Written in: roadmap task 7.1 (the API, points 1 to 15); points 16 to 24 in 7.1b (the screens)
- Builds on: ADR 0002 (money in Rial, a whole number), ADR 0037 (a ledger of entries never changed, a mistake reversed), ADR
  0039 (an account's revision against a stale page; whether a row is reversed asked before it), ADR 0004 (the same shape for the
  stock), ADR 0022 (switched off, never deleted)

## Context

Phase 7 puts every Rial in or out in a named account. Cheques, expenses, sales and the contractors' payments all have to say
which account the money left or reached, so the accounts come first.

The developer's answers, 1405/10/06:

- **Which account the contractors are paid from he does not know**, and said to take the workshop's account as apart from his
  brother's own («تو فرض کن جداست»). **That is an assumption and not the workshop's word.** Were it one account with the
  household's spending in it, its number here would never be the bank's. Asked again at the plan of 7.1b, the same day, he answered
  that they are paid from an account apart («از حساب جدا»), so it is an assumption no more.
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
   page says so (point 21).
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
    show no new row then, and the page's words do not send the person to look for one (point 23).
12. **Both accounts are locked before either row is written, always in one order.** Two transfers the opposite ways at one moment
    would otherwise wait for each other until the database breaks one off, which was an error of the server's in a test with the
    order taken out.

### Who, and a stale page

13. **Every route is for the owner and the manager alone**, reading too, because every answer says how much money the workshop has.
    The operator is to pick an account's name when they record a payment and see no amount; that list of names comes with the form
    that needs it (7.1c).
14. **A page that did not see the last row is refused** (Q.13), as in ADR 0039: the rows are numbered in their account and the last
    number is its revision. Unlike there, the rows come from a route of their own, in pages, so two things keep a revision from
    covering a row nobody saw: **a write answers the number of the row it wrote**, not of one saved a moment after it, and **a page
    sends the number of the last row it shows**, which each row has, never the one of an account read apart from its rows. Found by the
    review: a transfer from the cash landing in that moment could be typed once more by hand at the bank, and be there twice.
15. **A switched-off account still takes a row**, since what is left in a closed account goes somewhere (as ADR 0004 point 28).

### The screens (task 7.1b)

16. **«بانک و صندوق» in the menu, under the reports**, for the owner and the manager alone: the operator has no item, their address
    says "not found", and nothing is asked of the API. Not «حساب‌ها», which in this panel are the contractors'.
17. **The list says what is in each and what is in all of them**, the ones switched off too, because what is left in a closed account
    is still the workshop's. With one account there is no such sum.
18. **A new account's balance is asked with nothing filled in**, and 0 is an answer: an empty box is refused. The kind is not chosen
    beforehand either.
19. **One button, «ثبت پول», and what happened is asked first**: money came, money went, or it went to another of the workshop's accounts.
    Nothing is chosen beforehand and nothing else is shown until it is, because a direction left as it was found is wrong by twice the
    amount. What is in the account and what will be in it is said as the amount is typed. No question before the save: who comes here
    takes a mistake back themselves.
20. **Money is moved from the page of the account it left**, as the API has it (point 11). The page of the one it reached says so when
    «پول آمد» is chosen, or cash drawn from the bank would be typed as money that came in and stay in the bank too; also when the
    other one is switched off, whose last money goes somewhere (point 15). An account switched off is not offered as a place to move
    money to, and with one other account that one is chosen.
21. **Of an account's first day the form says that its balance was written that day**, of either account of a transfer (point 7), and of no
    other day. **Of a transfer dated before only one of its accounts was added, the money is in that one's opening balance and not in
    the other's**, so it is written in the older account alone, as money that went out of it or came in to it, and the page says
    which, by name. Told only that it is counted already, the person would leave the older account wrong by it for good.
22. **An account below zero says so in words beside its figure**, and on its page what that usually means (point 5).
23. **The page reads the account's rows first and the account after them**, and sends the number of the last row it shows (point 14).
    «ثبت پول» pressed on an older page of rows goes back to the last ones, so a row is always typed beside them. After a save the rows are
    read again before the form closes. **Were that to fail**, the balance is what the save answered, the page says that the rows are
    not read, and nothing more is recorded or taken back until they are: beside rows that lack the last one the same money is typed
    once more, or the next row is refused and its form closes without a word. A save refused with nothing new to show (point 11)
    leaves the form, or an older row's dialog, as it was and says to send it again; when what is there could not be read either, it
    says that and not to send it again, since the row written meanwhile may be this very one, its answer lost.
    Neither this page nor the list shows what was kept from when it was last open once its own read has failed.
24. **A row taken back stands in the same column as the other, with a minus**, as in a contractor's account (ADR 0037). A wrong opening
    balance taken back puts the focus on «نوشتن موجودی روز اول», which is there only while none stands, and brings it into sight.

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

- **A contractor's payment naming its account** (7.1c). It is to be a row of its own kind in the account, saved and taken
  back with the payment. To settle there: two payments from one account saved at one moment, by people on two contractors'
  pages, neither of whom sees the account: the second is to be written with the next number and not refused.
- **What the money was for, as a list to pick from**: the expenses' categories (7.3).
- **The day's count of the cash**, and a list from the bank read in beside these rows.

## Consequences

- Until 7.1c an account's number leaves out what the contractors are paid, unless it is typed as money that went out, and typed so it
  would be there twice once their payments reach it. So no account is filled before 7.1c.
- `Digits.ToPersian` is now one function for a material's name and an account's; it was written in `Material`.
