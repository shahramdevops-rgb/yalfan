# ADR 0096 — What the workshop's money goes on: money that went out names one category of a list the workshop keeps, picked with one press; the row of the account is the expense, written nowhere else; what the owner took is kept apart; each month's cost is those rows added up, by the day the money went; what comes every month is reminded of, never recorded by itself

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 7.3 (points 1 to 11); points 12 to 20 in 7.3b, the same day (each month's spending); points 21 to 29 in
  7.3c, the same day (the expenses that come again)
- Builds on: ADR 0093 (the workshop's own accounts), ADR 0022 (switched off, never deleted), ADR 0016 (the panel sorts names in the
  Persian alphabet), ADR 0002 (money in Rial)

## Context

Since 7.1 money that goes out of an account says what for in words. Words cannot be added up: «اجاره», «اجارهٔ آذر» and «کرایهٔ مغازه» are
three things to a sum, and what a month cost is what Phase 7 is for.

**Taken before the cheques (7.2)**, which need the customers and the suppliers that later phases bring, and while 7.1d waits for the owner's
bank: the bank's own list never says what a payment was for either, so a row read from it one day will need the same category. The accounts
are not on the server yet, so no money will have gone out there without one.

The developer's answers, 1405/10/08, to the plan («اره همه چی درسته»):

- **The list to begin with**, proposed to him and taken as it was: اجاره، قبض‌ها، خرید پارچه و وسایل، دستمزد کارگران، تعمیر چرخ، کرایه و حمل،
  کارمزد بانک، متفرقه. The workshop changes it from then on.
- **What the owner takes for himself is kept apart**, «برداشت شخصی», and is no expense. He was asked whether he does take money so and gave
  the one yes to everything, so this is **the assistant's reading of it**; never used, the category costs nothing and is switched off.

The rest below is the assistant's own, in the plan he accepted.

**The plan of 7.3b** (the same day), its two questions asked with a proposal each and both taken as proposed («درسته انجام بده»): an expense
is of the month its money went in (point 12), and money that came back from a purchase does not lower what its category cost (point 14).

**The plan of 7.3c** (the same day), its two questions taken as proposed («اره شروع کن با همین پیشنهاداتت»): each expense has a day of its own
(point 21), and one paid in the month after is that month's (point 25).

## Decision

1. **The row of the account is the expense.** Money that went out of an account is typed once, there, and names its category; there is no
   expense beside it. A document of its own, with a row made from it, was the other way: the same money in two places, one to be forgotten,
   and a third thing to take back. So what was spent on a category is its rows added up, stored nowhere.
2. **One press in place of words.** After «پول رفت» the form asks «برای چه رفت؟» with the categories as buttons, none chosen beforehand, and
   shows nothing more until one is pressed (ADR 0093 point 19): a category left as it was found would be saved by habit. Each row is named by
   its category, «اجاره», in place of «خروج پول».
3. **Words are asked only where the category says nothing**, which is «متفرقه» alone; the others may say more («آذر», «برق»). So the usual
   expense is one press and an amount. Money that came in still says what it was in words, until the sales (Phase 8), and takes no category.
   What is typed is of the question it answers: «فروش ده کیف», typed before it was seen that the money went out, is not left in the rent's
   optional box, where it would be saved unread in a row that is never changed. The amount stays, being the same money.
4. **A category has a kind that never changes**: an expense; «متفرقه», which needs its words; or «برداشت شخصی», which is no expense of the
   workshop's. There is one of each of the last two, made with the table, and what a person adds is always an expense. By the kind and not by
   the name, because a name can be changed, and with a changed kind months already read would come out otherwise.
5. **The list is the owner's and the manager's to keep**, as they alone see the accounts: a category is added, renamed where it stands and
   switched off, never deleted. **A new name is the same category's**, on its past rows too, because it is the same rent under a better word;
   the page and the how-to say so, or a name would be reused for something else. Two never have one name, or one kind of spending would be
   in two sums; a name's digits are kept in Persian, as an account's.
6. **The row that takes one back is of the same category**, so a mistake leaves nothing spent on it. A category switched off after the page
   was opened is still taken, since what was pressed is what the money went on (as ADR 0093 point 15).
7. **What was typed before the categories keeps its words alone** and is named «خروج پول». No one can say now which category it was, and
   guessing by its words would put wrong numbers in a sum. The database asks a category of new rows only, by a trigger.
8. **The database holds it as well**: new money out names a category, «متفرقه» says why, nothing else has one, a row that takes another back is
   of the same one, and a kind never changes. The migration is not rolled back once a row names a category.

### The screen

9. **«دسته‌های خرج» is a tab of «بانک و صندوق»**, not an item of the menu: it is opened a few times a year. The other tab is «حساب‌ها», which
   ADR 0093 point 16 kept out of the menu for the contractors' sake: under this page's title it says whose. The form has a way to the list
   while no category is pressed and nothing is typed, since leaving the page would lose it; with none in use it is always there.
10. **In the order of the alphabet, «متفرقه» and then «برداشت شخصی» last**: the first is for what is not among the others, so it is read
    after them, and the second is not one of them.
11. **«پرداخت به کنتراتی را اینجا ننویسید» stands before the categories of a bank account**: with «دستمزد کارگران» among them, that is where a
    contractor's payment would be typed a second time (ADR 0093 point 26). Of the cash it is not said, since no contractor is paid from it.

### What each month cost (task 7.3b)

12. **An expense is of the month its money went in**, not of the one it was for: the rent of Azar paid in Dey is Dey's. It is then the same
    as the bank's own list, and nothing more is asked as money is recorded. The page says so, since the other reading is as natural.
13. **It is the rows added up, stored nowhere** (point 1). A row that takes one back has its day (ADR 0093 point 4), so a mistake leaves
    nothing in the month it was written for, whenever it is taken back. Money moved between two accounts is no spending. **One case is
    counted all the same**: money moved to an account before that one was added is typed as money that went out (ADR 0093 point 21), with a
    category, and no row tells it from an expense. It can happen only around the day an account is added, so the how-to says to add them all
    on one day, and a new one before money is moved to it; no kind of its own was made for it.
14. **Money that came back lowers nothing**: cloth returned and paid back is money that came in, in words. To lower it, all money that
    comes in would be asked whether it is that, for something that seldom happens. A transfer the bank itself returned is taken back as
    any mistake, and is then no spending.
15. **The contractors' payments are a line of their own, read from their accounts** and not from the workshop's: one sent before its account
    was added is there alone (ADR 0093 point 28), and it was paid all the same. The workshop's row of a payment is left out of the sum.
16. **What the owner took stands under the table with why, and is in no sum** (point 4).
17. **The API is asked by days** (`from` and `to`, both counted, a leap year at most) and the panel says which days a Jalali month has, since
    the calendar is its choice (ADR 0005). It adds everything up, the sum too; the page only lays two months side by side.
18. **A month beside the one before it, and neither a percent nor an arrow**: a month that goes on, beside a whole one, would always have
    cost less. Its name says «تا امروز», and that of the month the accounts were added in says from which day.
19. **No month before the first account is shown**, and the first has no column beside it: nothing was written then but the contractors'
    payments, and 0 would be read as nothing spent. In the month it was added the page says what of it is not there. An account added later
    than the first has what left it before unwritten too, and of that the page says nothing.
20. **A tab of «بانک و صندوق», «خرج هر ماه»**, for the owner and the manager alone, and not one of «گزارش‌ها», which every staff role reads
    (ADR 0043 point 7). The month is in the address, so the back button returns to the last one. The most spent stands first. What the last
    visit read is never shown as today's (ADR 0094), nor one month's figures under another's name while that one is read.

### The expenses that come again (task 7.3c)

21. **A category has a day of the month from which it is reminded of**, or none. One number is the whole of it: typed, it is a reminder, and
    emptied, there is none, so there is no switch beside it. A day for each, and not the first of the month for all: wages paid at the end
    of the month would stand in the list for all of it, and a list that is never empty is not read.
22. **The program says so and records nothing**, since the money may not have gone.
23. **None is on beforehand**: nobody but the workshop knows on which day its rent is paid. «متفرقه» and «برداشت شخصی» take no day: the first
    is no one thing, and the second no expense.
24. **It is said in two places.** On the dashboard, for the owner and the manager alone, as the last card: there once one category has a day,
    and staying when all is recorded, as the other cards do (ADR 0043 point 8). And under the sum of the month in «خرج هر ماه», since a sum
    without the rent is read as a cheap month. When the read fails the card says so, though none had a day when it was last read, since one
    may have been given since (ADR 0094 point 3).
25. **Recorded means that something of the category went out in that month** (point 12). So the rent of Azar paid in Dey is Dey's, and Dey's own
    rent is then not reminded of; the how-to says so. To tell them apart, each expense would be asked which month it is for, for something
    that seldom happens. The other way round, Dey's rent paid at the end of Azar is Azar's, and Dey's is reminded of all the same until its day
    comes again. So neither the card nor the how-to says that it was not recorded at all, or that the sum is short: the card says «not in
    that month», and the how-to that it is not to be written a second time. By the same rule one bill quiets the whole of «قبض‌ها»: who wants each apart makes a category for each. What comes
    every two months has no reminder; it would be asked for in vain every other month.
26. **The dashboard asks of each expense the last month whose day came.** One of the 28th is so still there after its month has ended, until
    the 28th of the next, and is gone when recorded in between. A month that has no such day has its last one instead.
27. **It begins with the month its day was written in** (`reminded_since`, kept by the server), and never before the first account. A category
    made on the 2nd of Dey with the 10th for its day would otherwise be missed in Azar at once, when it was not there, with nothing to
    press to be rid of it. Another day does not begin it again; switching the category off and on does. As some are so not asked for, the
    empty card says there is nothing to remind of now, and not that all is recorded.
28. **The page looks and the server only keeps the day**, since a month is a Jalali one and the calendar the panel's (point 17, ADR 0005): the
    page has the two months' sums already. When 7.4's daily job is to send it by SMS, the server will need the same rule.
29. **No SMS yet**: that is asked with 7.4, with the cheques'.

```
GET  /panel/expense-categories                     every category, those switched off too: { id, name, kind: expense | other | personal, isActive }
POST /panel/expense-categories                     { name }, always an expense
PUT  /panel/expense-categories/{id}                { name }
PUT  /panel/expense-categories/{id}/reminder       { day }: 1 to 31, or null for none; each answer has reminderDay and remindedSince (7.3c)
POST /panel/expense-categories/{id}/deactivate | activate
POST /panel/money-accounts/{id}/movements          ADR 0093's, with expenseCategoryId: required of money out, refused of money in
GET  /panel/reports/spending?from=&to=             { recordedSince, contractors, categories: [{ id, name, kind, amount }], uncategorised, total }

expense_categories   id, name (unique), kind (Expense | Other | Personal; one of each of the last two), is_active, reminder_day and
                     reminded_since (both or neither, of an Expense alone)
money_movements      ADR 0093's, with expense_category_id null (of an Out row alone; null only on what was typed before 7.3)
```

Codes: `expense_category.name_required`, `expense_category.name_too_long`, `expense_category.name_taken`, `expense_category.not_found`,
`expense_category.reminder_day_out_of_range`, `expense_category.not_reminded`. Two triggers: `guard_money_out` asks a new Out row its category, its words where they are needed and a reversal the category of its row;
`guard_expense_category_kind` keeps a kind.

## Not decided here

- **A wrong category found after 30 days** cannot be put right: the row can be taken back, but not written again on its own day (ADR 0093
  point 9), and on a later one it would be of another month. The how-to says to leave it, since the sum and the balance are right and only
  its line is not. Changing the category of a row that stands is to be asked when the workshop meets it.
- **The rows behind one figure of a month**: they are in the accounts, each in its own. To be asked when someone looks for them.
- **The purchase of the stock and its money are two things typed apart** (ADR 0004 asks no price), and nothing ties one to the other.

## Consequences

- `POST /panel/money-accounts/{id}/movements` asks `expenseCategoryId` of money that went out, and no `reason`, except of «متفرقه».
- `MoneyMovement.ForTyped` is now `ForIn` and `ForOut`, so money out without a category cannot be made.
- The bank's fee, which ADR 0093 left open, is a category like the others.

## Tested

- Domain and API: the list as it begins; each rule above and its refusal beside its field; the roles; the audit; the database's own refusals
  one by one; the migration over a row typed before it, and its refusal to be rolled back.
- `screens/money.spec.ts`: from the keyboard alone, the order, the words asked of «متفرقه» alone, a category that is gone, none in use, the
  list's own page and what it changes in the form, and that the operator is asked nothing of it.
- 7.3b: a workshop worked out by hand, over three stretches of days, whose sum is also what its two accounts say went out, with a third
  account added later; the roles and the days refused. In `money.spec.ts` two whole months with what the owner took, the month the accounts were added in, going back and forth from
  the keyboard and by the back button, a slow line, and no account yet; in `line.spec.ts` the lost line.
- 7.3c: the rule by itself (`reminders.test.ts`), day by day over the turn of a month and of a year, a month too short, one recorded late, a
  day written late and accounts added late; the API's refusals, roles and audit, and the database's own. In `money.spec.ts` a day written,
  refused and taken off, the card before and after the rent is recorded, none to show, and nothing of it for the operator; in
  `line.spec.ts` the lost line, with a day on the last visit and with none.
