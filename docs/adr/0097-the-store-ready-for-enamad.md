# ADR 0097 — The store ready for eNamad: the terms of purchase and the privacy page on every footer, the workshop's address and numbers with them; a limit on the pages one address opens; `www` led to the store; a page named in Persian alone kept from search engines in Arabic and English

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 11.7
- Builds on: ADR 0062 (the store in the stack), ADR 0077 (the contact page), ADR 0088 (search engines), ADR 0095 (the workshop's
  texts)

## Context

The showcase release (11.7) is what eNamad is applied for with. Its own list of what a site must have could not be read: the
rules and questions pages of enamad.ir came empty (1405/10/08). Zarinpal's guides (1405/07/07 and 1405/03/26) and Zoomit's
(1404/03/17) say: a page of terms, of returns, delivery and payment, and one on privacy, linked on every page's footer; the
full address, postal code, landline and a working email on the contact page and the footer; each bag's price; the domain in the
applicant's name. **They say as well that at least one thing must be orderable online**, which the store has not (11.7b). The
developer knew all this and said to build it «تا بتونیم درخاست رو بذاریم», and gave the workshop's details from a form it had
filled in for its SMS line.

## Decision

### The task

1. **Split in its plan into three.** 11.7 is what needs neither the server nor content: the code below. 11.7b, an order without
   payment, since the guides ask for one (become the cart, then 12.1 and 12.2, in its own plan). 11.7c, the release that opens the store to search engines, with Search Console, the
   count of visits and the speed from abroad, once the store is on the server and filled. **The proxy's `noindex` (ADR 0062
   point 20) stays until 11.7c**: the next release puts the store on the server empty.

### The two pages

2. **The terms of purchase, `/terms`**: who sells, how a bag is ordered, its price and how it is paid, the photos' colours,
   delivery, returns, and what to do when something is wrong. **Delivery and returns are the workshop's own texts, read from the
   panel** (ADR 0095), not written again: the two would grow apart, and a buyer would hold the workshop to the kinder one.
   With no catalog to read the page fails as a bag's does, rather than say nothing of returns.
3. **How an order is paid is not said, only when the buyer is told**: the workshop's way was asked and not answered. The page does
   say that the site asks for no card number and no password, which is so, and which a forged page would.
4. **The privacy page, `/privacy`, says only what is so.** No cookie and nothing kept in the browser (a test holds it), no other
   company's tool (every browser test fails on a request to another address, ADR 0063). The visitor's address is written in no log
   but Caddy's line of an error, where Docker's rotation ends it. **Whatever changes one of these changes the page with it**: the
   count of visits (11.7c), the cart (11.7b), the login (12.1), the order (12.2). Since 11.7b it names one cookie, the cart's (ADR 0098),
   and since 12.1 the login's, with what is recorded of a number (ADR 0099), and since 12.2 what an order keeps of a receiver and
   a gift's card (ADR 0100).
5. **Their words are in the store's files**, as the story's and the contact page's are (ADR 0077 point 1), apart from what the browser
   is sent (ADR 0089 point 21): they change with what the store does, which is a task's work, and a sentence of the law changed by a
   slip in the panel would be seen by nobody. The Arabic is read by a native reader with the rest. **What they promise beyond the
   program was written here, not told by the workshop**: an order is final when the workshop confirms it, its price does not change
   after that, a buyer's details go to the carrier alone, and he may have them corrected or deleted. The developer was shown the
   pages and said to go on (1405/10/08); a promise the workshop does not keep is taken out, not explained.
6. **On every page's footer, beside the copyright**, small, where such links are looked for; the phone's menu keeps to the shop.
7. **The workshop's address, postal code and both numbers on the footer and the contact page, its email on the contact page alone**, the
   owner's name in the terms. The guides put the email on the footer too, and it was there first: its Latin letters brought
   Vazirmatn's whole Latin file, 34 KB, to every Persian page (ADR 0089 point 2), which `speed.spec.ts` caught. The contact page is one
   press from every footer.
   Of the form the developer gave, nothing else was taken: no national number, no date of birth. The repository is public, so they
   are public there too, as ADR 0077 point 2 has it. The form's address differed from the page's (number 42, not 34; «سطوتی», not
   «سلطانی»); the form's is used, being the one its postal code belongs to (the developer: either).
   The landline is no login number (ADR 0026): it takes no SMS.

### One address's limit

8. **240 pages at once, then 4 a second, for each visitor's address; more is answered 429**, with when to try again, in the page's
   language. Decided for 11.7 by ADR 0062 point 8. Why these: a page cost 3 to 11 ms of one core here, so one address can hold
   some hundredths of a core of the server's two, on which the panel runs as well, a slower core than this one allowed for; and a mobile operator puts many people
   behind one address, who must not meet it: 240 of them may open a page in the same second.
9. **In the store's own code** (`src/security/limit.ts`, from `src/proxy.ts`), not in Caddy: Caddy has none built in, and a
   plugin means building Caddy ourselves, on every update of it. Thirty lines with tests; the store is one process, so its memory is
   the one place to count. At most 10,000 addresses are remembered, nothing is written down.
10. **Pages are counted**, with the sitemap and `robots.txt`, which a visitor does not ask for. Not the built files, the photos and the
    store's icons, files as they are; nor Next.js's prefetch of a link, a dozen to a page and 1 ms each. A prefetch is both of its
    headers with `1` in each: anything else in them is drawn as a whole page, so it is counted, and gets its nonce, which it did not
    before (the first way of it asked only whether the two were there, and `0` in both passed the limit: found by the review).
11. **The address is the one Caddy says**, which replaces any `X-Forwarded-For` a visitor sent (the stack's check tries one, while the address it
    names is being refused).
    With nothing in front, on the developer's machine and in the tests, every visit is from the machine itself and none is counted.
12. **Not a guard against an attack**: many addresses together, or a flood of photos, pass it. That is a CDN's work, and whether one
    stands in front is 11.7c's, with the speed from abroad.

### The addresses

13. **`www.yalfan.ir` leads to `yalfan.ir`**, for good (301), path and query kept: some people type it, and a browser that found
    nothing there would say the store does not exist. It needs a DNS record of its own, which the developer adds before the release
    (docs/server.md, step 12); without it that one certificate waits and nothing else does.
14. **A bag's page, a group's and a print's list whose name is not written in the page's language is kept from search engines**
    (`noindex`) and left out of the sitemap in that language, until the workshop types the name. It settles what ADR 0088 left
    open. Why: whoever searches in English for a bag would open a page headed in Persian. It opens for a visitor as before, and the
    other languages' pages still name it among their own, which a search engine passes over. The first page and the list of every
    bag stay: their own words are in the language.

## Consequences

- No change in the API or the database.
- The next release asks for the DNS record of `www` first.
- `stack-check.ps1` holds `www` and the limit; the limit's part runs here only.

## Not decided here

- Whether eNamad takes a store that is ordered from by telephone (not left to find out: the order is built, docs/ROADMAP.md, Phase 12); the seal's place on the footer comes with it (O.13).
