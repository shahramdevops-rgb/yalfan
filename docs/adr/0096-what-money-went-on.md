# ADR 0096 — What the workshop's money goes on: money that went out names one category of a list the workshop keeps, picked with one press; the row of the account is the expense, written nowhere else; what the owner took is kept apart

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 7.3 (7.3b, each month's spending, and 7.3c, the expenses that come again, split from it)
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

```
GET  /panel/expense-categories                     every category, those switched off too: { id, name, kind: expense | other | personal, isActive }
POST /panel/expense-categories                     { name }, always an expense
PUT  /panel/expense-categories/{id}                { name }
POST /panel/expense-categories/{id}/deactivate | activate
POST /panel/money-accounts/{id}/movements          ADR 0093's, with expenseCategoryId: required of money out, refused of money in

expense_categories   id, name (unique), kind (Expense | Other | Personal; one of each of the last two), is_active
money_movements      ADR 0093's, with expense_category_id null (of an Out row alone; null only on what was typed before 7.3)
```

Codes: `expense_category.name_required`, `expense_category.name_too_long`, `expense_category.name_taken`, `expense_category.not_found`. Two
triggers: `guard_money_out` asks a new Out row its category, its words where they are needed and a reversal the category of its row;
`guard_expense_category_kind` keeps a kind.

## Not decided here

- **Each month's spending** by category, beside the month before it, the contractors' payments a line of their own: 7.3b.
- **The expenses that come again** (the rent): the program is to remind, and never to record one by itself, since the money may not have
  gone yet: 7.3c.
- **Money of an expense that came back**, a purchase returned: money that came in, with its words. Whether it lowers what was spent on the
  category is for 7.3b to ask.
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
