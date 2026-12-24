# ADR 0050 — The contractors' app: his work orders, and a work order's page

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.4c (his work orders, split from «the other screens»)
- Builds on: ADR 0049 (the app, its home and its rules), ADR 0047 (his own rows, the office's
  reasons shown to him), ADR 0003 point 26 (what the slip shows and never shows), ADR 0035 and 0036
  (a work order's rows), ADR 0041 (credits), ADR 0002 and 0024 (Rial with the Toman words)

## Context

10.4c was planned as «the other screens»: his work orders, a work order's page, his account's
entries and his settlements. Its plan split it in two before building, approved by the developer on
1405/09/19 («بکن»): 10.4c, what his slip shows, and 10.4e, what his statement and his settlements'
receipts show, done before 10.4d. Why: each covers one paper, each diff and review stays small, and
the account's running balance and the settlements' place among its entries are money logic of their
own, reviewed apart on opus, where the work orders are read-only screens on routes 10.3 reviewed.

The plan also asked again a question left open since 10.4: whatever the office types in a reason,
the contractor reads (ADR 0047 point 8); should the panel's reason fields say so? Recommended yes;
answered with the plan's approval.

## Decision

### His work orders

1. **`/work`, «برگه‌های شما»: every work order ever given to him, in two cards.** «پیش شما», those
   of which pieces are still with him, the soonest return day first, as on his home; «برگه‌های قبلی»,
   those all back, the newest first, as the API sends them. Why two: what he must still bring back and
   what is done are two questions, and the second card's name does not repeat the badge «تمام‌شده».
2. **Each work order is one row, the whole row a link** to its page, as tall as a thumb needs: its
   number (in the link's colour), its state in a word, what it sews, and how much is with him and till
   when, or what became of it once all is back («۵۸ سالم، ۲ خراب», «۶۰ پس‌گرفته»). The home's work
   list is the same rows, and under it «همهٔ برگه‌های شما» opens `/work`, so the finished ones are
   found too. Why no button per row: on a phone the row is what the thumb touches.
3. **Its state is the panel's, in the same order** (`stateOf`): «باطل», then «تسویهٔ ۳», then «همه پس
   گرفته شد», then «تمام‌شده», then «دیر شده» while late; nothing for work on time still with him.

### A work order's page

4. **`/work/:id` says what his slip says** (ADR 0003 point 26): its number and state, what it sews,
   the kind of work, the order's number, the count with the slip's line under it while pieces are out
   with him («رنگ‌ها و سایزها جدا شمرده نمی‌شوند؛ همین تعداد باید برگردد.», the sizes added by ADR 0082, or
   what was taken back and what must still come back), the day it was given, the return day, and his rate in Rial with the Toman words.
   Never the model's rate, which the API does not send him. A settled one says that it is closed in
   its settlement and no longer changes, in plain words, not as a warning: it is good news for him.
5. **What came back, as the panel's page of the same work order says it**: given, good, beyond
   repair, taken back (when any), still with him with its rework, and «مزد تکه‌های سالم تا حالا»; then
   the credits the office gave on it, each with its reason, one taken back struck out with the
   reason it was taken back, and the pay with the credits that stand. The credits are read from his
   account (`/app/account`), which his home has read already.
6. **Every row written on it, in order, with the office's reason** (ADR 0047 point 8): his
   deliveries with their counts, a check taken back struck out with «برگشت خورد», its reversal with
   «دلیل: …» and the check that replaced it, pieces taken back from him («۱۰ تکه از شما پس گرفته شد»,
   never to whom, ADR 0047 point 7), and the cancellation with its reason; each with its day and
   hour in Tehran.
7. **An id that is not his reads as one that does not exist**: «این برگه پیدا نشد.», asked for once,
   with no retry, since asking again finds nothing more (ADR 0047 point 3). An address that is not an
   id at all asks the API nothing.

### The figures

8. **The pay and the pay with credits come from the panel's own code**: `payOf` and `payWithCredits`
   moved to `web/shared/src/format/money.ts`, unchanged but for `payWithCredits` taking any work
   order with `accepted` and `rate`, and any credit with `amount` and `takenBack`. Why: he and the
   office must never read two figures for the same work order (ADR 0047 point 9 for the API, the same
   here for the screens). Whole numbers of Rial throughout (ADR 0002).

### Going between pages

9. **«بازگشت» at the top of every page but the home goes back where he came from**, as the phone's
   own back does, so the page he left is found as he left it; a page opened from outside the app (a
   link, a reload) goes to the page above it instead, the work orders' list. A link either way, as
   tall as a thumb needs. Why not always the page above: a work order opened from the home would then
   lead to the list, a page he never saw.
10. **A page opens at its top, and the one he goes back to where he left it** (React Router's
    `ScrollRestoration` in the frame). Why: without it a page opened from far down a list opened far
    down too, and on a phone that reads as an empty page.
11. **Every screen reads only the three routes of 10.3**, through one module (`shared/api/own.ts`,
    the home's reads moved there); TanStack Query shows what it read last at once and reads again in
    the background, so a page is never empty while its newer answer comes.

### The panel's reason fields

12. **Under each field whose reason the contractor reads, the panel says so**: «کنتراتی هم این را در
    اپ خودش می‌بیند.», after the field's own example, under the correction of a check, a work
    order's cancellation, a credit, a deduction and the taking back of an account's entry
    (`reasonHint`). Why: the office writes it to be read by him, and should know it. «کنتراتی» and not
    «پیمانکار», because the panel says «کنتراتی» everywhere (the workshop's word).

## Tested

Unit tests: the two cards' work orders and their order, what a work order all back says, its state
and their order, the slip's line under the count, each row's name (a move never saying to whom), the
counts and the moment of a row in Tehran, a work order's credits read from the account with the
reason each was taken back, an address's id, and `payOf` and `payWithCredits` in `web/shared`, far
past what a floating-point number holds. In the browser against the sample API, at the phone's
width: a work order opens from the home and «بازگشت» returns to it; the list opens from the home, a
finished one opens from it with the office's reason and «بازگشت» returns to the list; opened from
outside, «بازگشت» leads to the list; another's work order reads as not found and is asked for once;
an address that is not an id asks the API nothing; a page opens at its top and the list is found
where it was left. Every request goes to `/app/`. Pictures at phone and desktop width: the list, a
work order with a corrected check, rework and pieces taken back, a cancelled one, and a settled one
with two credits, one taken back. The panel's eight pictures with a reason field open show the new
line; its other 87 pictures are unchanged, and its 192 screen tests pass.

## Review

`reviewer` on sonnet (approved on the plan: read-only screens on routes 10.3 reviewed on opus, the
only new figure a product from the panel's code) found no broken rule: money in whole Rial through
`Money` with the Toman words, only his own rate, a move naming nobody, a credit's reversal matched
through the credit it takes back, the three routes of 10.3 only, nothing of his kept once signed out,
no words in components, logical CSS and the colours' role names only. Two questions, answered here:
1. Could a cancelled work order still read as with him, and late, since the cards part them by
   `outstanding` alone? No: a cancellation takes back exactly what is still out
   (`WorkOrderDelivery.Cancellation(…, Outstanding, …)`), so a cancelled work order has nothing
   outstanding, and the Domain counts one late only while pieces are out (`IsLateOn`). No change.
2. «بازگشت» goes back a step whenever the page was opened from a link of the app, even after a
   reload, when the step behind it is still that page: as the phone's own back does (point 9), a
   conscious choice. No change.

## Consequences

- **10.4e** builds his account's entries as his statement says them and his settlements as their
  receipts do, on `/app/account`, opened from the home's balance; a settled work order's page then
  links to its settlement's receipt.
- **The office's reasons are written for him.** A reason field added later where the contractor
  reads the reason uses `reasonHint` too.
