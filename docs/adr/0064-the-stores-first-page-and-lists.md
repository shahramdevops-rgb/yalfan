# ADR 0064 — The store's first page and lists: the choice in the address and nowhere else, links for filters, forty cards a page, the photo's frame kept until the photos come

- Status: accepted
- Date: 2026-12-19 (1405/09/28)
- Written in: roadmap task 11.3 (the home and the lists)
- Builds on: ADR 0060 (the store's API: one answer with the whole catalog, a card per pattern, its
  key), ADR 0061 (the store's shell, the catalog kept by its server, no i18n library), ADR 0062 (the
  store's policy: no inline style), ADR 0063 (its screenshots), `docs/design/store.md` (variant B in
  olive, 11.0)

## Context

The drawing of 11.0 is built on photos, prices, prints and two collections. The catalog has none of
them yet: photos come in 11.4 and 11.4b, prices and what the workshop types for the store in 11.5, and
a bag in the panel has a fabric and a colour, not a print. The plan proposed building the pages first,
with the photo's place kept, and the developer approved it on 1405/09/28 («خوبه این رو انجام بده»):
a bag with no photo yet is a state the store always has, and the photos' speed is measured on these
pages. The search was split off in the same plan (11.3d).

## Decision

### The choice

1. **What a visitor chooses lives in the address alone**: `/fa/bags?group=<id>&colour=<id>,<id>&page=2`
   (*since ADR 0069 and ADR 0090 `?group=handbags-1&colour=green,navy&page=2`*).
   No state in the browser, so a filtered list can be sent to someone, Back returns to it, the language
   switch keeps it (the ids are the same in every language), and the server draws it whole. One choice
   has one address: the colours stand in the catalog's order whichever was chosen first, and the first
   page has no number.
2. **Filters are links, not buttons or a form.** A chip is the address with that choice made or undone,
   so the list works with no script, opens in a new tab, and a search engine follows the groups. With
   scripts, the router changes the list in place: the page does not jump, the focus stays on the chip,
   and the count under the filters is read out (`role="status"`).
3. **What an address names and the catalog does not have is left out**, never an error: a mistyped id,
   a group switched off since the link was sent. Nothing from the address is written on the page, only
   what the catalog has *(but the words of a search, as text: ADR 0065 point 2)*. A page past the last
   opens the last.
4. **No choice offered leads to an empty list.** Only the colours the chosen group is made in are
   offered, with those already chosen so they can be taken off; another group keeps of the chosen
   colours those it is made in. «کیفی با این انتخاب پیدا نشد» is left for an old or hand-made address.
5. **One group at a time, any number of colours** (a bag in any of them), as drawn. **Colours by name,
   not as the drawing's dots**: the workshop's list has their names alone, and a name is read by
   everyone.

### The pages

6. **A card per pattern** (11.0b), the whole card one link and one stop of the keyboard, named «model
   fabric colour»; in English the colour comes before the fabric, as it is said.
7. **The list shows forty cards a page, with links to the next and the previous**, full rows at two,
   four and five across. Why pages and not «more» or endless scrolling: the models are many, each page
   has an address a search engine can read, and Back returns to it.
8. **The first page shows every bag when there are twenty or fewer, as drawn; otherwise twenty, with
   the way to the rest** beside its heading and after the last card. **Each model gives its first
   pattern before any gives its second**, because one new model in a dozen patterns would otherwise
   fill the page. A model's patterns still stand together. *Eight since 11.4h, as the second look draws it, the way
   to the rest beside the heading alone (ADR 0087).*
9. **Cards, chips and page links are not fetched ahead** (`prefetch={false}`): a page holds tens of
   them, each a request on a phone's connection. A chip's words go quiet while its page is on its way.
10. **On a phone the filters' rows are swiped sideways** to the screen's edge, as drawn; on a computer
    they wrap. A page opened with a colour chosen far along its row is brought to it, once, so the
    visitor sees why there are few bags (since 11.5 after the font has arrived: measured before it, on a
    slow connection, the chosen chip ended half out of sight).

### What waits, and what stands in its place

11. **The photo's frame, 4:5, stands in every card**, so nothing moves when a photo comes. Until then it
    carries the small label sewn on every Yalfan bag, which is the product's own mark, not a grey box.
12. **With the photos (11.4)**: the prints as circles in the first page's band, and the photo beside the
    workshop's steps, whose heading stands in its place. *Built in the second look instead, the prints as squares
    and a photo of each step (ADR 0087).*
13. **With 11.5**: the price and the order by it (built, ADR 0079); the collections among
    the bags, since their photo and words must be the workshop's own to change (Phase 11; not built with the first page
    either, ADR 0087 point 18); and **a bag's print** («پلنگی», «گلیم»), a filter beside the colours (built, ADR 0085). The developer, 1405/09/28: «میتونه خوب باشه که با طرح هم ببینه … ولی
    این ها فقط برای سرچ کردن هستش». So a print is a word for finding a bag, not a part of it: it does
    not change what a bag is (fabric, colour, size; ADR 0016) and production never asks for it.

### Search engines

14. **A group's list is a page of its own**: its name as the title, its own description, canonical,
    `hreflang` and place in `/sitemap.xml`. Each further page has its own title and canonical too, and is
    reached by the page links, not listed in the sitemap. **A choice of colours is not a page of its
    own**: its canonical is its group's list, and every chip or page link that keeps a colour is
    `nofollow` (`relOf`, the one place that says so; *the language links too, since ADR 0065 point 16*), since it is the same bags again, and every mix of
    colours would be an address to crawl. *Changed by ADR 0088 (11.6):* one colour or one print with nothing
    else chosen is a page of its own, «کیف زرد», when it has four bags or more.
15. **`/sitemap.xml` is drawn from the catalog when asked, and fails when there is none to read**,
    because a search engine asks again later, while a list without the groups would say they are gone.

### Languages

16. **Numbers are written by `Intl` in each language's digits** (Persian, Arabic-Indic, Latin), and a
    count has every form its language's own rules ask for: Arabic's six («حقيبتان», «٣ حقائب»). A test
    asks `Intl.PluralRules` for the forms, so one missing fails.

### Left out

17. **`agentRules: false` in `next.config.ts`**: `next dev` run by a coding agent wrote an `AGENTS.md`
    into the store; the project's rules are in CLAUDE.md.

## Consequences

- The list costs no trip to the API: the store's server filters and pages its own copy (ADR 0060
  point 9, ADR 0061 point 15).
- A card's link answers the store's "not found" until 11.3b builds a bag's page. *(Built, ADR 0066.)*
- The photos of 11.4 cannot set their colour or place with a `style` attribute the server writes, since
  the store's policy allows none (`style-src 'self'`, ADR 0062).
- The screenshots' sample now has nine made-up models in 44 patterns, enough for a second page.
