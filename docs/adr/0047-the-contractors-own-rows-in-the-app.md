# ADR 0047 — The contractor's API: his own rows, found from the token, as his papers show them

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.3 (the contractor's API)
- Builds on: ADR 0046 (the app's door, the policy `contractor`, `users.contractor_id`), ADR 0003
  point 26 (what the slip never shows), ADR 0040 points 34 to 36 (the statement and the receipt),
  ADR 0025 (no answer kept by the browser), docs/ARCHITECTURE.md 12 (a contractor reaches only his
  own rows)

## Context

10.3 gives the contractor's app (10.4) what it reads: his work orders with what came back, his
balance and his payments. The architecture's rule has stood since the start: a contractor can reach
only his own rows. The login (10.2, ADR 0046) made him a user linked to his profile and left two
things to this task: the contractor is found from the token's user and checked active on each
request, and every app route names the policy `contractor`.

What he may see had been decided twice already, on paper: his slip (ADR 0003 point 26) shows his
rate and never the model's, which would tell him that his differs; his statement and his
settlement's receipt (ADR 0040 points 34 to 36) show every entry of his account with its reason and
the masked IBAN each transfer went to. One thing was new: the work order's own rows also carry
reasons typed in the office (a corrected check, a cancellation), which no paper of his showed.

The plan was approved on 1405/09/19 («شروع کن») with its proposal on those reasons and the review on
opus.

## Decision

### Whose rows

1. **No app route takes the contractor from the request.** Each query finds him from the token's
   user (`AppContractor.FindAsync`: `users.contractor_id`), on every request. Why: a route or a body
   that named him could be pointed at another's rows; one that cannot name him cannot. A test reads
   the route table and fails on an app route that takes a contractor, a worker or a user in its
   path, its query string or its body, or hands its use case a query or command naming one
   (widened by the review, below).
2. **He is checked active on every request, the account and the profile both.** A contractor
   switched off while his ten-minute token still lives gets **401 `identity.contractor_inactive`**
   on every app route. Why 401 and not 403: his login no longer counts, so the app does what it
   does for any 401 (renew, which his ended sessions refuse, then the login page) and needs no
   handling of its own; 403 would say "logged in, but not allowed here". Both flags are asked,
   though the account follows the profile (ADR 0046 point 4), so the two falling out of step never
   opens the door; each is tested alone, changed in SQL.
   **A new mobile is not checked on each request** (asked by the review): the office's change ends
   every session of his (ADR 0046 point 5), so the old phone renews no more, but its access token
   still reads his work and account for at most ten minutes, as a staff user's does after a number
   change (ADR 0026). Why accepted: cutting it at once needs a session id in every token and a
   session read on every request, a change to the login of 10.2 and to the panel's tokens too, for
   ten minutes after a loss the office learns of later anyway. Proposed to the developer with the
   commit of 10.3; a word from him makes it a task of its own.
3. **Another contractor's work order answers as one that does not exist** (404
   `production.work_order_not_found`, the same body but its trace), so an id tells him nothing. The
   ids are version 7 and cannot be guessed by counting (docs/ARCHITECTURE.md 12), but the answer
   does not lean on that.

### The routes

4. **Three reads, all `GET`, all with the policy `contractor`:**
   - `/app/work-orders`: every work order ever given to him, the newest first (`OwnWork`).
   - `/app/work-orders/{id}`: one of them with its rows (`OwnWorkOrderDetails`: the work order and
     its rows).
   - `/app/account`: his balance, every entry and every settlement (`OwnAccount`).
   No summary route: the app's home (10.4) may want one, and adds it once its screen says what it
   shows.
5. **Whole lists, no paging.** A contractor gets a few dozen work orders and a few hundred entries a
   year, about ten kilobytes compressed (the proxy compresses), and paging the account would part a
   reversal from the entry it takes back. Watched once real accounts grow.

### What he sees

6. **What his papers show him, and never what they hide.** A work order: its number, the order's
   number, the model's number and name, the part and its kind of work, the count, his rate, the day
   it was given and the day it is due, late or not, and of the count the good, the beyond repair,
   the pieces still with him (those back for rework among them), the pieces taken back, cancelled,
   and the settlement's number once settled. His account: the balance, and each entry as his
   statement says it: a work entry its work order, row, good pieces and rate; an advance or a
   payment its day, the IBAN it went to, masked, and the bank's number; a credit its work order and
   reason; a deduction its reason; an entry taken back and its reversal, with the reason. His
   settlements as their receipts say them: the work orders, what they sew, pieces, rate and work,
   and his balance at that moment.
7. **Never:** the model's rate (ADR 0003 point 26); another contractor's name or work order, so a
   move says how many pieces were taken back and not to whom, and a work order issued by a move
   does not say from whom; the revisions; the IBAN on his profile and his mobile; the list a
   settlement is ticked from; who in the office recorded what.
8. **The reasons typed in the office are shown to him, the work order's rows' too** (decided on the
   plan, 1405/09/19): his statement already shows the account's, and a corrected check or a
   cancellation then explains itself, one call to the office fewer. So whatever the office types in a
   reason, the contractor reads.
9. **The app's answers are records of their own** (`OwnWorkOrder`, `OwnLedgerEntry` and the rest),
   mapped field by field, never the panel's (`WorkOrderDetails`, `ContractorAccount`). Why: a field
   added to the panel's for the office would otherwise reach him unseen. The tests check every
   object of the answers against its list of fields. **The figures come from the panel's own code**
   (`LedgerRecords.AccountAsync`, the work order's counts in the Domain), so he and the office never
   read two figures.

### The browser

10. **Every `/app` answer carries `Cache-Control: no-store`**, as every `/panel` one has since ADR
    0025: a contractor's account is personal, a phone may be lost or shared, and the app keeps what
    it needs in memory. Found while planning: the app's login answers of 10.2, which hold the access
    token, carried none until now.

## Tested

Two contractors each read their own work orders and none of the other's; one's work order read by
the other answers as an id that does not exist. A work order issued at a rate other than the
model's: every field as the panel's, the model's rate nowhere in it or in the list, a corrected
check read as the check, its reversal with the office's reason and the check that replaced it. A
move: neither contractor's answers name the other or the other's work order, in the work order or
the list. A cancelled work order with its reason, a settled one with its settlement's number. The
account: the panel's balance, entries and settlements, nothing of another contractor's; each entry
as the statement says it (a work entry's row, pieces and rate; a credit's work order and reason; a
payment's masked IBAN, never the whole one, and its reversal with the reason; a deduction's
reason); the settlement as its receipt says it. Every object of every answer holds only its listed
fields. A contractor switched off is refused with `identity.contractor_inactive` on every route
while his token still lives, and so is one whose account alone, or profile alone, is switched off
in SQL; staff get 403 and no login 401. Every app answer, the login's and a refusal's too, carries
`no-store`. No app route takes a person from its path, query string or body. Each guard was taken
out once and its test failed: the work order's owner check, each active check alone, and a
`contractorId` added to an app route's parameters.

## Review

`reviewer` on opus (approved on the plan) found no broken rule: no path to another contractor's
rows (entries, settlements and work orders are read by his id; pay lines and credits only ever name
his own work orders, kept so by the writes and the ledger's trigger), no model's rate, no other
contractor's name, the clock injected, money in Rial as `long`. Four findings, all acted on:
1. Each active flag alone had no test (the office's switch turns both): added, in SQL (point 2).
2. The route test read only the path's parameters: it now reads the query string, the body and the
   use case's request too (point 1).
3. The work list's top object was not checked for stray fields: it is.
4. A new mobile is not checked on each request: written in point 2, with the reason, and asked.

## Consequences

- **10.4** builds the screens on these three routes, adds the app's API document (`app`, like
  `panel`), and maps `identity.contractor_inactive` and `production.work_order_not_found` to its
  own words. On a 401 of either kind it renews, then shows the login.
- **The office's reasons are read by the contractor.** The panel's reason fields say nothing about
  it yet; if the office should be reminded there, it is a line under the field (asked in 10.4 or
  after the go-live, not decided here).
- **10.6** (in-house workers) follows the same rule: the worker is the token's, never the
  request's, and the route test already refuses a route naming a worker.
