# ADR 0051 — The contractors' app: his account and his settlements' receipts

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.4e (his account and his settlements, split from 10.4c)
- Builds on: ADR 0050 (the app's work orders, its rows and links, «بازگشت»), ADR 0049 (the app and
  its home), ADR 0047 (his own rows, `/app/account`), ADR 0040 points 4, 34 to 36 (a settlement's
  balance, the printed statement and the receipt), ADR 0037 (the ledger), ADR 0039 (no minus on a
  balance), ADR 0002 and 0024 (Rial with the Toman words)

## Context

10.4e puts in the app what his statement and his settlements' receipts show him on paper: each
entry of his account with its words and the balance after it, what the columns add up to, the
balance brought forward from his last settlement, and each settlement with its work orders, what it
came to, his balance at its moment, and that a settlement moves no money. `/app/account` (10.3)
holds all of it already, so the task is the app's screens and no route or migration.

It was split from 10.4c because the account's running balance and the settlements' place among
its entries are money logic. The plan was approved on 1405/09/19 («ادامه بده») with its three
proposals (the newest entry first, every entry and not only those since the last settlement, no
minus on an entry's amount). The session proposed the review on opus; the developer chose sonnet
(«مرور گر سانت»).

## Decision

### The figures

1. **The ledger's figures are the panel's, moved to `web/shared/src/format/ledger.ts`, unchanged**:
   the balance after each entry (`ledgerRows`), the two columns' sums (`accountSums`), a moment to
   the tenth of a microsecond (`instantKey`), the last settlement (`lastSettlement`) and the
   statement since it (`statementOf`), generic over any entry with `id`, `kind`, `amount`,
   `recordedAt` and `reverses`. Their tests moved with them. Why: he and the office must never read
   two figures for one account (ADR 0047 point 9 for the API, ADR 0050 point 8 for the pay). The
   words stay in each app: the panel speaks of him («طلب حسن»), the app to him («طلب شما»). The
   masked IBAN (`ibanLastFour`, `MaskedIban`) moved to `web/shared` too, so a transfer reads
   «شبای •••• ۱۰۰۱» in both. A commit of its own, before the app's; the panel's tests and its 192
   pictures were unchanged by it.

### His account, `/account`

2. **Opened from the home's balance**, by «حساب و تسویه‌های شما» under it, as «همهٔ برگه‌های شما»
   under the work: one pattern to learn. The balance at the top is drawn by the same part as on the
   home (`Balance`).
3. **Under the balance, the statement's three figures** (ADR 0040 point 34): «مانده از تسویهٔ ۳، ۲۹
   آبان ۱۴۰۵», «کارکرد و جبران از آن روز» and «پرداختی و کسر از آن روز», which add up to the balance
   above them; before his first settlement «همهٔ کارکرد و جبران» and «همهٔ پرداختی و کسر», the whole
   account's. A balance brought forward that he owed carries «بدهی». Why: he sees how his balance is
   reached without reading every row. Nothing for an account with no entry.
4. **Every entry, the newest first** («ردیف‌های حساب»), as every phone shows a history and as the
   panel's own ledger does; the paper keeps the notebook's order. Why every entry and not only those
   since the last settlement: a contractor asking whether a payment of a month ago was sent must
   find it, and the newest are on top, so the older ones cost nothing until he scrolls; no «more»
   button to learn. The API sends them all (no paging, ADR 0047 point 5), so this is watched as
   accounts grow, with it.
5. **Each entry as his statement says it**: its name («کارکرد برگهٔ ۳۱», «جبران برگهٔ ۳۱», «پرداخت»,
   «پیش‌پرداخت», «کسر»; a reversal «برگشت جبران برگهٔ ۳۱، ۳۰ آبان ۱۴۰۵»); under it the delivery and
   good pieces a work entry pays, a transfer's day and masked IBAN and the bank's number, why it was
   given («بابت: …») or taken back («دلیل: …»), and its day; its amount; and «مانده پس از آن» with
   the balance after it and «بدهی» when he owes. An entry taken back stays, struck out, with
   «برگشت خورد». **A reversal of work says no pieces**: its name says what it takes back, the entry
   it takes back still says its pieces, and the reversal's own delivery number («تحویل ۲») would
   contradict the work order's page, which calls that row «برگشت تحویل ۱». The panel's statement
   still prints that line.
6. **No minus on an entry's amount**: its name says which way it goes and the balance after it what
   it did. Why: a «منفی» before a payment or a reversal reads as a debt to someone who reads the
   figure and not the word (ADR 0039 keeps the balance without one for the same reason). The sums of
   point 3 are net, as the statement's columns.
7. **An entry that names a work order is one link to its page** (a work entry, a credit; ADR 0050
   point 2), its name in the link's colour. A transfer, a deduction and a credit's reversal, which
   name none, are plain rows.

### The settlements among the entries

8. **Each settlement stands at its moment among the entries** (`accountLines`), where the notebook
   closed its page: after every entry recorded at or before its moment, the rule the API adds up its
   balance by (ADR 0040 point 4), compared to the tenth of a microsecond (`instantKey`). So the
   balance it shows, the API's own, is the balance of the entry under it. Two settlements of one
   moment go in the order of their numbers. Why among the entries and not in a card of their own:
   he sees which payments came before a settlement and which after, and one list is less to read.
9. **A settlement's row** is set apart on the `subtle` ground with its name in the link's colour:
   «تسویهٔ ۳», «۱ برگه بسته شد», its day, and «ماندهٔ حساب در آن روز» with the balance. **No amount
   where an entry has one**: a settlement moves no money (ADR 0040 point 1), and a figure there would
   read as one added. The whole row opens its receipt.

### A settlement's receipt, `/settlements/:number`

10. **What the receipt says** (ADR 0040 point 36): «رسید تسویهٔ ۳» and its day, never today's; each
    work order it closed, one link to its page, with what it sews, «۶۰ تکهٔ سالم، هر تکه» its rate,
    and its work; «جمع کارکرد»; his balance at its moment, said to him («طلب شما از کارگاه در آن
    روز»); and «تسویه پولی جابه‌جا نمی‌کند؛ پرداخت جدا ثبت می‌شود و در حساب شما می‌آید.», so nobody
    reads it as a receipt of a payment.
11. **Addressed by its number, read from his account.** A work order's answer names only its
    settlement's number (`settlementNumber`), and his account holds only his own settlements, so a
    number of another contractor's reads «این تسویه پیدا نشد.» with nothing asked but his own
    account, and an address that is not a number (`/settlements/abc`, `07`, Persian digits) asks the
    API nothing. Why not an id: no route reads a settlement by itself, so the number leaks nothing,
    and it reads as the paper says it.
12. **A settled work order's page links to its receipt**: «رسید تسویهٔ ۳» under the line that says it
    is closed (ADR 0050, Consequences).
13. **«بازگشت»** as in 10.4c (ADR 0050 point 9): back where he came from; opened from outside the
    app, the account goes to the home and a receipt to the account.

### The rows' links

14. **`rowLink`**, the style of a row that is one link (the ring around the whole row, as tall as a
    thumb needs), shared by the work orders' rows, the account's and the receipt's; each list adds
    its own gap and ground.

## Tested

Unit tests (`web/contractor/src/features/account/account.test.ts`): the list the newest first with
each settlement after the entries recorded before it; the balance after each entry; each
settlement's balance equal to the entry under it; the cut to the tenth of a microsecond with two
saves of one millisecond either side of a settlement and one at its very moment (taken out once: with
`<=` in place of `<` the test fails); two settlements of one moment; a settlement before every entry
and one after; the statement from the last settlement adding up to the balance; each entry's name,
a reversal's name with its day, each entry's lines (a corrected check with no pieces), the work
order an entry opens; a settlement found by its number in his own account only; the address's
number (`07`, `0`, `۷`, `1.5`, ten digits refused); whose the balance was. The moved figures' tests
in `web/shared`.

In the browser against the sample API (`screens/account.spec.ts`, phone width): the account opens
from the home's balance, its balance and the figure brought forward from settlement 3 shown, the
newest entry first with the account's balance after it, read from memory with only `/app/` asked;
a settlement opens its receipt, the receipt its work order, and «بازگشت» comes back step by step;
an entry naming a work order opens it; a settled work order opens its receipt; opened from outside,
«بازگشت» leads to the page above; another's settlement number reads as not found with only
`GET /app/account` asked; an address that is not a number asks nothing. Pictures at phone and
desktop width: the account (two settlements, a payment, a deduction, a credit taken back, a
corrected check), a newcomer's account in debt before his first settlement, and settlement 3's
receipt; the home's pictures and the settled work order's changed by their new links. The sample
account adds up: its entries match the sample work orders' checks, and each settlement's balance is
added up from them as the API does.

## Review

`reviewer` on sonnet (the developer's choice on the plan) found no broken rule and no bug: the move
unchanged but for its types and one local name, sums in `bigint`, every amount through `Money` with
its Toman words and none with a minus, the settlement's place matching the API's `<=`, a receipt
found only in his own account with nothing more asked, no words in components, logical CSS and the
colours' role names only. Three questions, answered:
1. A reversed entry's name is `faint`, which the guide gives to what is inactive. Kept: an entry
   taken back no longer counts, as the panel's ledger and the app's work order rows draw it (ADR
   0050), and its word «برگشت خورد» and the line through it carry the meaning, never the colour alone.
2. `instantKey` throws on a moment it cannot read, now while drawing his account. Kept: the API
   writes every moment in one fixed form, the panel has read it so since 2.10c, and a throw while
   drawing reaches the router's `ErrorPage` («مشکلی پیش آمد.»), not an empty screen.
3. `accountLines` leans on the entries arriving in the order they were saved: now said in its
   comment, as `ledgerRows`, which leans on it too (ADR 0037 point 10).

Also checked against the real API on a throwaway database, seeded through the panel's routes with
two contractors: every settlement stood after the entry recorded just before it, with that entry's
balance, cut by the database's own microseconds; the other contractor's settlement number read as
not found with only `GET /app/account` asked; no error in the page.

## Consequences

- **10.4d** installs the app; the account needs nothing more for it.
- **A longer account** is one longer list; if real accounts grow past what a phone scrolls well,
  the older settlements' periods can fold, decided then with the API's paging (ADR 0047 point 5).
- **The panel's statement** still prints the pieces line under a corrected check's reversal (point
  5); changing it is the panel's, not decided here.
