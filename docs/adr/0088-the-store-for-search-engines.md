# ADR 0088 — The store for search engines and messengers: a priced model told as a product, each page's way, one print's and one colour's list a page of its own, a link shared with its bag's photo

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 11.6
- Builds on: ADR 0060 (no price in Arabic and English), ADR 0061 (canonical, `hreflang`, the sitemap), ADR 0062 (the
  pages' policy), ADR 0064 (which list is a page of its own), ADR 0065 (a search kept by none), ADR 0066 (one address
  per model), ADR 0069 and ADR 0085 (the colours and the prints), ADR 0077 (the ways to reach the workshop)

## Context

The developer asked for it on 1405/08/24. Each page task had already given its page a title, a description, one address
and a place in the sitemap; what was left is what a search engine reads beside the words, what a messenger shows of a
link, and whether «کیف پلنگی» and «کیف زرد» are pages (left to this task by ADR 0069 and ADR 0085). The developer
accepted the plan the same day («اره»). Google's own pages on products, breadcrumbs, sitemaps and filters were read for
it.

## Decision

### The task

1. **Split in its plan into three.** 11.6 is what needs nobody: the code below. 11.6b, the pages' weight and speed kept
   under a budget, comes after 11.4h, which draws the first page again. 11.6c, short addresses for the groups and the
   prints, which are 36-character ids today, comes before the store is public, since an address sent to people cannot
   be changed after *(built, ADR 0090)*. Search Console and the count of visits go to 11.7: both need the public site.

### What a page says to a search engine

2. **Only what the page shows and the workshop has said.** No stock, no rating, no delivery time: the system knows none
   of them, and one made up is a lie to a buyer and a reason for Google to drop the site's results.
3. **A model with a price is a product** (schema.org's `Product` with an `Offer` in `IRR`), with each of its bags' main
   photo, told on every address of the model with the model's one address. So a result can show the price.
4. **A model without a price is not told as one**, and so none is in Arabic and English (ADR 0060 point 15). Google
   takes a product only with a price, a review or a rating, and reports one without as an error. Those pages tell the
   way to them alone.
5. **Its bags are not told as variants** (`ProductGroup`): each variant needs an offer of its own on a page it can be
   bought on. With the buying, in Phase 12.
6. **The way to a bag's page and to a list** (`BreadcrumbList`), two steps at least, as the page's own way back has it:
   «همهٔ کیف‌ها / کیف دستی / الوند». A search tells nothing: it is kept by none (ADR 0065).
7. **The workshop on the contact page alone** (`Organization`): its name, number, address and Instagram, which that page
   shows already (ADR 0077).
8. **Written in the page as data, with every `<` as its code.** The names and descriptions are typed in the panel, and
   one holding `</script>` would otherwise end the element and put its own markup into the page. A browser runs none of
   it, so the page's policy asks no nonce of it (ADR 0062); the browser tests fail on anything the policy refuses.

### One print's and one colour's list

9. **A list of one print or of one colour, with nothing else chosen, is a page of its own**: «کیف پلنگی», «کیف زرد» is
   its heading and its title, its address is canonical, links to it are followed and it is in the sitemap. This changes
   ADR 0064 point 14 and ADR 0085 point 18. Why: they are the words people search for, and until now the page said
   «همهٔ کیف‌ها» whatever was chosen. In Arabic the colour is said with «بلون», since a colour alone
   would have to agree with the noun, and the message files hold one form of each. Its description is a
   group's without «با نقش‌های ایرانی»: a leopard print is not one (found by the review).
10. **Only with four bags or more**, a row of the grid (`fewestOfASubject`): a list of one bag says less than that bag's
    own page. With fewer it keeps its heading, and points to the list of every bag; a link to it is followed all the
    same, since a link is drawn without counting what it leads to, and following it costs one page. The
    number is the assistant's proposal, in one place.
11. **Any mix stays as it was**: two prints, a print in a group, an order by price point to the list without them, and
    links to them are `nofollow`. A group with one colour could be a page too («کیف دوشی زرد»), but each such pair is
    one more address with a few of the same bags.
12. **The language switch reads the address as it is written**, several prints in one value with a comma between them
    (`listQueryIn`). It counted that value as one, which did no harm while any print was `nofollow`; with point 9 it
    would have taken two prints for one.

### A link sent to someone

13. **It opens with the photo of what it leads to** (Open Graph): the very bag chosen, a list's first bag, the first
    page's photo at its top (the workshop's own when it has put one there, ADR 0087), and for a page with none of its own
    the newest bag's. In JPEG at 1080 pixels at most, one file that every messenger reads. Its
    title and description are the page's.
14. **No address inside it (`og:url`)**: a messenger that is given one reads that page instead, and a link to a model's
    second bag would then show its first.
15. **All of it in the page's head, for every robot that says its name** (`htmlLimitedBots` in `next.config.ts`).
    Next.js may send a page's title and preview after its first part, into the body, except to the robots on a list of
    its own, and Eitaa, Bale and Rubika are not on it. Measured on the built store, just started and with an API answering in 0.3 to 0.7
    second, they were in the head already, since the page waits for the same bags; this makes it a promise and not a
    matter of timing, and costs no time for the same reason. So the browser test holds what is sent, and would be green
    without the setting today: no page of the store takes its title from anything slower than its bags.

### The sitemap and robots.txt

16. **One sitemap for the three languages**, not one for each as the roadmap had it: Google takes both alike, each
    address already names its other languages in it, and it holds 50,000 addresses where the store has some hundred. No
    date of change in it: the store knows none, and Google ignores a file whose dates are not true.
17. **`/robots.txt` refuses nothing and names the sitemap.** Google suggests refusing filters there; but a search engine
    that may not open a page cannot read that it is not to be kept, and the store has some hundred addresses, not
    millions.

## Consequences

- No change in the API or the database.
- A price typed in the panel is on Google when Google next reads the page: days, not a minute.
- Google shows a price or a way in its results when it chooses to; being told is needed and not enough.
- The page a print or colour has comes and goes with its fourth bag. Google drops an address that stops being
  canonical and takes it back later.
- A bag's measures (ADR 0081) are not told: nothing Google shows of a product uses them.

## Not decided here

- An English page whose names are still in Persian (ADR 0060 point 13) is offered to search engines as any other. Whether
  the store should hold it back is asked before 11.7, when it is known which models have their names. *(Held back since 11.7, ADR
  0097 point 14.)*
