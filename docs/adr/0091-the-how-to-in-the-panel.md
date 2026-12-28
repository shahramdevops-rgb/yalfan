# ADR 0091 — The how-to is a page of the panel: one short piece per job, asked as people ask it, whose buttons' names come from the screens' own words

- Status: accepted
- Date: 2026-12-26 (1405/10/05)
- Written in: roadmap task 3.5b
- Builds on: ADR 0014 (the panel's words in one file), ADR 0028 (its pictures), ADR 0031 (the keyboard), ADR 0048 (the
  shared code)

## Context

The go-live (3.5) needs "a short Persian how-to" for an office operator who is not technical, and the panel's assistant
(3.11) is to answer from it. The developer accepted the plan on 1405/10/05, with one thing taken out: nothing in it about
the orders that began on paper («با سفارش های قدیمی کاری نداریم تماااام»), so the working rules under 3.4 are not in it.

## Decision

### Where it is

1. **A page of the panel, «راهنما», last in the menu**, and not a printed booklet or a file: it is open where the work is
   done, it is as new as the panel itself, and each piece can lead to the page it speaks of. Any page of the panel prints
   without its frame, so a piece can still be put on the wall.
2. **For every staff role, with nothing of the workshop's records in it**, so it asks the API for nothing of its
   own. A job only the owner and the manager may do is shown to the operator too, saying whom to ask, because
   not finding it would leave them looking.
3. **One address per piece** (`/help/give-work`), never changed, since a piece may be linked to.
4. **No button «?» on each page.** One item in the menu is enough, and every page keeps its few controls (the developer's
   rule since 1.6.1).

### How it is written

5. **One piece per job, its title the question** («کنتراتی کار آورده؛ چطور تحویل بگیرم؟»), then two to five steps, then «اگر
   اشتباه شد» before what is only good to know, because a person who comes back to a piece comes back with a mistake.
6. **Two parts**: the day's work now (orders, contractors' work, their accounts: 14 pieces), and the rest in 3.5c (models and
   rates, people, the store, the owner's pages), because the developer reads every word and the day's work is wanted first.
   **The second part set aside 1405/10/06** by the developer: two or three people use the panel and soon know it, so more
   pieces are not worth their work; these fourteen stay, with the storeroom's three (6.2b), for the assistant (3.11) to be
   built and tried on. **Two more in 3.11**, a new model with its rates and a new contractor, because questions about them were
   among the first anyone would ask it: nineteen now. **Changed 1405/10/07** by the developer («همیشه راهنما رو بروز رسانی کن که هیچ
   موقع عقب نمونه از برنامه»): a task that brings a new job brings its piece. «بانک و صندوق», built the day before without
   one, got its three in 7.1c: twenty-two. The older jobs without a piece are still 3.5c.
7. **No pictures of the screens.** A picture is old at the first change of a screen, and nobody sees that it is; the link
   to the page itself takes its place.
8. **A button's or a page's name is never written out in a piece: `word('order.open')` reads it from `fa.ts`.** A button
   given another name has it in the how-to the same moment; a key taken away fails the build; and a test refuses a name put
   in quotation marks by hand. What this cannot see is a step added to or taken from a screen, so docs/design/UI.md says that
   a screen changed changes its piece.
9. **In TypeScript, `web/panel/src/shared/i18n/help.fa.ts`, not in Markdown**, though the roadmap said "text in the
   repository": point 8 needs the names read, and Markdown would need a package to draw it. It is still plain sentences in one
   file, and 3.11 can write them out for its search.

### Finding a piece

10. **The search takes a question as it is said**, «پول پیمانکارو چجوری بدم»: words that say no job («چجوری», «کنم») are left
    out, «آماده» and «اماده», «پیش‌پرداخت» and «پیش پرداخت» are the same, a word may still be being typed or carry an ending
    of speech. The pieces that hold the most of its words come, first those that are about them. Each piece carries other
    words people use for its job («مساعده», «پرینت»), never shown.
11. **In the page, with no request**: fourteen short texts need no server. 3.11 searches in PostgreSQL, as it was decided there,
    and can take these words and the test's questions with it. **Changed 1405/10/06 in 3.11** (ADR 0092 point 6): this search
    stays the first answer, and the assistant's model reads the whole how-to, with no search before it.
12. **With nothing found, the whole list still stands** under the sentence that says so, so the operator is never left at an
    empty page.

## Checked

- Unit tests: twenty questions as people type them each find their piece first; no name written by hand; no gap left in a
  text.
- In the browser: each piece opens and leads to a page that is there; the question still in the box on the way back; the
  operator's menu; an unknown address.
- Every piece done step by step in the running panel, on a throwaway database, as an operator and as an owner.

## Review

`reviewer` on sonnet held every sentence against the screens and the API's permissions. All taken:
1. **The way to a delivery typed wrong led to the count form while pieces were still out**, where the right counts typed again
   are a second delivery, paid again. The walk had missed it: it corrected a work order with every piece back, and passed
   over a link that was not there. The piece now starts at the work out, says where one with every piece back is found, and
   warns of the second delivery; the walk does both, and passes over nothing.
2. A closed order refuses a move as well: said in both pieces.
3. A part switched off is one more reason a job is not offered.
4. "Do not take back money really sent" read as forbidding the repair of a mistyped amount. It says now when to take back, and
   that a transfer of more than 30 days ago cannot be recorded again on its own day.
5. A wage's own mistake is corrected only until its work order is settled.
6. Two statements here: the number of steps, and that the page opens with the API down (the panel's session needs it).
