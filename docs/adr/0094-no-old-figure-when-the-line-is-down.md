# ADR 0094 — A figure of an earlier visit is never shown as today's: a read with the line down fails and says so, in the panel and in the contractors' app, and is made again when the line is back

- Status: accepted
- Date: 2026-12-28 (1405/10/07)
- Written in: roadmap task 7.1e
- Builds on: ADR 0035 (point 19, a page whose numbers are acted on is read afresh as it opens), ADR 0043 (point 17, the
  reports the same), ADR 0049 (point 13, an old balance would mislead a contractor), ADR 0093 (the workshop's own accounts,
  the first pages to have it)

## Context

TanStack Query keeps what a page read for five minutes and gives it to the next visit at once while it reads again. The pages
whose numbers are acted on wait for that reading (`isReading`), and yet with the line down they drew the old numbers as today's:
a contractor's balance from before his last payment, pieces already brought back. Nothing wrong could be saved from them, since
the API refuses a stale revision, but a person pays or telephones by what he reads. Two causes:

- **The request fails.** The waiting ends with the failure, the kept numbers are still there, and the page did not ask whether
  they were its own. Found by the review of 7.1b, which put the workshop's own accounts right (`useOnlyKept`).
- **The browser knows it is offline.** By default (`networkMode: 'online'`) no request is sent and no error comes: the read is
  paused, which neither `isReading` nor `useOnlyKept` sees. Found in this task's plan by trying the library itself (5.106). It
  held for every page, those of 7.1b and the contractors' app included.

## Decision

1. **A read with the line down fails and says so**: `networkMode: 'always'` for every read of both apps, where the query client
   is made. Why there and not in each page: a page that forgot it would be wrong without a sign.
2. **It is made again when the browser says the line is back**: `refetchOnReconnect: true`, written out, because the mode of
   point 1 turns it off. Nobody has to press «دوباره امتحان کنید» then. A line the browser never knew was down (the server's, the
   router's) is asked again by that button.
3. **What was kept is drawn neither while it is read again nor once that failed** (`useOnlyKept`), on a contractor's account and
   its card, a work order and its credits, receiving, the rate of a move, the three reports, the home page's two cards and a
   material's stock, as in «بانک و صندوق»; a model's rates go once the read has failed. The error stands in their place, with the
   button.
4. **`useOnlyKept` is told whose numbers they are** where one page goes straight to another record (from a work order to the one
   its pieces moved to) or a form asks for one person after another. Without it the second was judged by when the first was read,
   and its old numbers passed.
5. **On those pages, what the page has read itself stays when a later read of it fails**, with what is being typed beside it. Why: it
   was true when the page opened, a save from it is refused if it no longer is, and taking it away would lose the typing.
6. **The two pages that say what was just saved keep saying it** (a work order issued, a delivery recorded): it is the save's own
   answer, and an error in its place would read as nothing saved, so the same work would be issued again. The issued one did not,
   found by the review of this task.

## Left as it is

- **A searched list** (orders, contractors, materials) says the error above and leaves its last rows under it: a list is for
  finding a record, and the record's own page is read before anything is done.
- **Issuing work, an order's page and a model's rates** draw what was kept while they read again, a second or so, then the new
  numbers or the error; they do not wait with `isReading`. The contractors' app does the same, on purpose (ADR 0049 point 12).
- **The pages that show the error whenever their last read failed** (an order's, a contractor's or a material's own record, issuing
  work's steps, every page of the contractors' app) show no old number either, but take away what they had read themselves too.
  What is typed in issuing work is kept beside the page and comes back; on the others a field left half typed when the line
  returns and drops again at that moment is lost, as before this task.

## Consequences

- With no line the contractors' app shows no balance at all, where it showed the last one without a word.
- A new page whose numbers are acted on uses both, and adds its address to `screens/line.spec.ts`, which loses the line both ways
  on each.
