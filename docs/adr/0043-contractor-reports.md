# ADR 0043 — Contractor reports: owed per contractor, work not returned, and the quality of the checks

- Status: accepted
- Date: 2026-12-06 (1405/09/15)
- Written in: roadmap task 2.11 (the API, points 1 to 10); points 11 to 19 in 2.11b (the screens)
- Builds on: ADR 0035 (deliveries and the checks that stand), ADR 0036 (pieces taken back), ADR
  0037 (the ledger, signed entries, every staff role reads an account), ADR 0039 (balances named
  by whose they are), ADR 0040 (a settled work order's counts as typed), ADR 0041 (credits), ADR
  0042 (the `late` rule)

## Context

The roadmap asked for three contractor reports: owed per contractor, work not returned and
overdue, and the reject and rework rate, with the check "each report matches hand-calculated test
data". On 1405/09/08 it added that overdue work orders are shown to the manager in the panel on
their own, because a late work order must tell him (the SMS comes in 10.5). Earlier tasks left
notes for it: a settled work order's counts are read as typed (ADR 0040), a credit names its work
order and owed is the balance, credits included (ADR 0041), and late means pieces still out after
the due day (ADR 0042).

The plan made nine proposals and the developer accepted all of them («همه درسته شروع کن»). They
are points 1 to 9 below.

## Decision

### The task

1. **Split before building**: 2.11 is the API and its hand-calculated check; 2.11b is the screens
   (point 8). Why: each diff and each review stays small, and the check of the figures stands on
   its own, as 2.8 and 2.8b did.

### What is counted

2. **The shares are taken of the pieces finished**, good and rejected, each piece counted once.
   The rework count is how many times a piece was sent back, so its share can pass 100% when
   pieces go back more than once. Why: a piece sent back and brought back right is one piece, and
   the share then reads the way the owner works it out («از ۱۰۰ تکه، ۱۰ تا درست‌کردنی بود و ۲ تا
   خراب»). Not taken: the pieces checked as the base, which counts a fixed piece twice (once as
   rework, once as good) and so shows less bad work than there was. The counts stand beside every
   share on the screen (2.11b), because 1 of 2 is not 50 of 100.
3. **All time, per contractor**, with no period to choose. Why: the data starts at go-live (Phase
   3), so for months "all" is itself a short period; periods and the split by model or part belong
   to 9.4 (contractor performance). Only the checks no reversal takes back are counted (ADR 0035),
   a settled work order's as typed (ADR 0040), and pieces taken back never, because moving work is
   not a fault of the work (ADR 0036). A contractor with checks but nothing finished yet (only
   rework so far) has no share.
4. **Owed per contractor lists the accounts that are not square**, switched-off contractors
   included with their flag, the most owed first and the largest debt last. The workshop's two
   sides are added up apart, what it owes and what it is owed, never netted. Why: the list is read
   to pay, and a net total would hide an advance larger than the work under what the others are
   owed. A balance is positive when the workshop owes him (ADR 0037); the screen names it by whose
   it is («طلب …», «بدهی … به کارگاه», ADR 0039 point 20), never with a minus.
5. **Work not returned is one row per work order with pieces still out**, rework included: its
   number, contractor, model and part, what it holds of the order (given less taken back), the
   pieces still with him and how many of them are rework, the due day, and the days late. The late
   ones come first, the most days late at the top, then the rest by their due day, then by number.
   Why: the manager calls about one slip at a time. Late is `WorkOrder.IsLateOn`, the order
   progress's rule (ADR 0042), so the two never disagree: due today is not late yet, and due
   yesterday and still out is one day late (`WorkOrder.DaysLateOn`, in the Domain beside it). A
   settled or cancelled work order has nothing out and is never listed.
6. **Quality lists the worst first**, by the share of bad pieces (rework and rejected together) of
   those finished; equal shares in Persian alphabetical order; one with nothing finished comes
   last. Why: the report is read to find whom to talk to. Only contractors with a standing check
   are listed.
7. **Every staff role reads the three reports**, as every staff role reads an account (ADR 0037).
   Why: they show nothing an account does not. No IBAN appears in any of them, and work not
   returned and quality carry no amount.
8. **On the screens (2.11b)**: «گزارش‌ها» in the sidebar with three tabs, each in the address so a
   link and the back button work (as `lists/:kind`), and a card on the panel's home page listing
   the late work orders, linked to the report. Why: the manager opens the panel at its home page,
   which is empty today, so the late work orders reach him without his looking for them.
9. **No paging**: about forty contractors, and a few dozen to a few hundred open work orders, fit
   one table. Excel export and printing are 9.5's.

### Where it is read

10. **A Reports module, read only**: no entity, no table, no migration (ARCHITECTURE.md 6). Each
    report is added up from the rows every other screen reads, nothing stored:
    - The balances are summed in the database: an entry's amount is stored signed by its kind and
      an account holds Rial only (ADR 0037), so a balance is the sum of its amounts, the figure
      `LedgerEntry.Balance` gives the account's page.
    - Work not returned reads the unsettled work orders with their rows, a few hundred, and the
      Domain counts the pieces out and the rework, the counts the pay and the settlement read (as
      `open-work` does, task 2.9b).
    - Quality is summed in the database, because the checks grow every day and all of them are
      read. That writes the Domain's rule for a standing check (neither a reversal nor a take-back,
      and named by no reversal) a second time, in SQL; the hand-calculated test compares the good
      and rejected pieces with each work order's own counts, so the two rules cannot drift apart.
      The counts are `long`: one check may hold many millions of pieces (`DeliveryCounts.MaxCount`),
      and their sum over all time must not overflow.

### The API

```
GET /panel/reports/contractors/balances   { owedByWorkshop, owedToWorkshop,
                                            contractors: [{ contractor, balance }] }
GET /panel/reports/contractors/work-out   [{ id, number, contractor, product, part, given,
                                             outstanding, reworkOutstanding, dueOn, daysLate }]
GET /panel/reports/contractors/quality    [{ contractor, accepted, rework, rejected, finished }]
```

`contractor` is `{ id, fullName, isActive }`, `product` `{ id, number, name }`, `part`
`{ id, name }`. Amounts are Rial; `owedToWorkshop` is positive. `finished` is `accepted +
rejected`, given so the base of both shares is the API's, not each screen's. The percentages are
worked out by the screen. No new error code.

### The screens (task 2.11b)

The plan of 2.11b made nine proposals and the developer accepted all of them («شروع کن»): points 11
to 15 and 18 to 19 below. Points 16 and 17 were decided while building, with their reasons.

11. **«گزارش‌ها» in the sidebar after «تحویل و بررسی»**, for every staff role (point 7), opening at
    `/reports/work-out`; the tabs are «کار بیرون», «طلب و بدهی» and «کیفیت کار», in that order, each
    in the address (`/reports/:tab`), and `/reports` or an unknown tab opens the first in place of
    itself. Why: the daily work stands at the top of the sidebar and the records it is built on under
    it; the work out is read every day and the home page's card leads to it; a link, a reload and the
    back button open the same tab, as the catalog's lists do.
12. **The tabs are one shared part, `TabLinks`**, taken out of the catalog's lists page. Why: two
    copies of one look drift apart. Proven by the screenshots: with the sidebar left as it was, every
    picture but the home page's stayed the same to the pixel, the lists' included.
13. **Work out** is one table of the API's rows in its order: the work order, which opens its page,
    the contractor, the job (part and model), «۲۵ از ۱۲۰ تکه پیشش», the day due back, and «۵ روز
    دیرکرد» and «۱۰ تعمیری» as marks; over it, «۲ برگه از ۴ برگهٔ بیرون دیرکرد دارد». The page works
    out no date: the days late are the API's (point 5), so the report and an order's progress never
    differ.
14. **Owed per contractor** shows the workshop's two sums first, apart, then one column per side,
    «طلب» and «بدهی به کارگاه», each row filling one; the totals row is the API's two sums, never
    netted (point 4). A name opens his account. Why: the first question is what the workshop owes in
    all, the list is read to pay, and a balance in the column of whose it is needs no minus (ADR 0039
    point 20).
15. **Quality** shows the counts and, beside the rework and the rejected, their share of the pieces
    finished, «۲۵ (۱۳٪)»; bare under their headings in the table, each with its word on a phone's card.
    A share is a whole percent **rounded down**, so it never reads more than it is and 100% means every
    piece; a count above none that rounds to nothing is «کمتر از ۱٪», because «۰٪» beside a rejected
    piece reads as none. One with nothing finished reads «هنوز تمام‌شده ندارد» and has no share. The
    shares are worked out in whole numbers (BigInt). A sentence over the table says the base and why
    rework may pass 100%. A name opens the contractor's page.
16. **A switched-off contractor is marked «غیرفعال», never greyed**, in all three reports and on the
    home page's card, unlike a list of records (ADR 0022). Why: a report's row is read for what it
    says, and greyed, what the workshop owes him or the pieces he still holds would read as settled;
    his account stays open and is paid as usual (ADR 0039).
17. **Each report is drawn only from a read made on opening it** (`isReading`), never from one kept
    from an earlier visit while it is read again. Why: the reports are read to act, to call about a
    slip or to pay, and a kept list may name a slip already brought back or a balance a payment has
    since changed.
18. **The home page's card lists every late work order**, with the report's columns and a link «همهٔ
    کار بیرون»; with none late it stays and says «هیچ برگه‌ای دیرکرد ندارد». The greeting moved to the
    line under the page's title, read from the session, and the sentence that the page was empty went.
    Why: one hidden behind «more» is the one the card is there for, and a missing card reads as one
    that did not load. This is the roadmap's check of 2.11b: the manager sees the late work orders on
    opening the panel.
19. **No search, filter, pages or button** on the reports (point 9): about forty contractors and a few
    dozen work orders out fit one table, and every control left out is one less for the operator.

## Consequences

- 2.11b built the screens and the home page's card on these routes (points 11 to 19).
- 9.3 (the owner's dashboard) reads "owed to contractors" from `owedByWorkshop`; 9.4 adds periods,
  the split by model and part, and on-time delivery; 9.5 exports and prints.
- What a work order paid with its credits added (ADR 0041) is not built: no report asked for it.
- Work not returned reads every unsettled work order with its rows. If the open ones ever grow past
  a few hundred, the pieces out can be narrowed in SQL first.
- A test of a report owns its test class's database: a report reads every contractor, so its
  answer is checked whole only when nothing else is there.
