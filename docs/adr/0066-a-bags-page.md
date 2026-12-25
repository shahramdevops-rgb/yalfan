# ADR 0066 — A bag's page: the pattern and size in the address in one number, its code to say on the telephone, one address per model for search engines, the photos and their zoom built when there are photos

- Status: accepted
- Date: 2026-12-20 (1405/09/29)
- Written in: roadmap task 11.3b (a bag's page)
- Builds on: ADR 0016 and ADR 0023 (models, bags and their SKUs), ADR 0060 (the store's API: a bag's
  answer, its keys, "not found"), ADR 0061 (copies kept by the store's server), ADR 0063 (its
  screenshots), ADR 0064 (the choice in the address, what waits for its data),
  `docs/design/store.md` (a bag's page, drawn in 11.0b)

## Context

The page was drawn in 11.0b around photos, a price, measurements, care and delivery texts and prints.
The catalog has none of them: a bag has a model, its description and group, a fabric, a colour and
perhaps a size. The plan proposed what ADR 0064 did for the lists, the page in what the catalog has
today, and four points beside it; the developer approved all of it on 1405/09/29 («اره»).

## Decision

### The choice

1. **The pattern and the size live in the address alone, in one number**: `/fa/bags/109?p=8`, the bag's
   own in its model (ADR 0060 point 11). A card names a pattern, which opens in its first size; a size
   chosen on the page names one bag. No number, or one the model has not (a bag switched off since the
   link was sent), opens the model's first pattern, not an error.
   *Changed by ADR 0070 (11.4i):* the bag and the size apart, `?p=2&s=2`, every bag being in every size.
2. **Chosen by links, not the drawing's radio buttons**, as the list's filters are (ADR 0064 point 2):
   they work with no script, open in a new tab, and the page changes in place with the focus kept. **A
   choice takes the place of the address before it**, as drawn, so Back returns to the list, not to each
   pattern tried.
3. **Patterns by name until the photos come**, since the drawing's circles are cut from each bag's own
   photo, and the workshop's colours have names alone.
   *Changed by ADR 0070:* a pill per bag with a circle cut from its photo, and its fabric and colours.
4. **Only what is sewn is offered.** Another pattern keeps the size chosen when it is made in it, else
   opens in its first; a size the pattern is not made in is not shown. The only pattern or the only size
   is said in words, not offered as a choice.
   *Changed by ADR 0070:* every bag is offered in every size of the model.

### Ordering until Phase 12

5. **The bag's code, its SKU, stands in the «به زودی» block**, «کد کیف: ۱۰۹-۸». Not in the drawing;
   approved by the developer. Why: the buyer orders on the telephone, and by the code on the label the
   workshop knows the model, the pattern and the size. ADR 0060 point 7 already accepted that it can be
   read from the answer; nothing new is sent. It is made of the model's number and the bag's, as ADR 0016
   makes it, and read out when a choice changes it.
   *Changed by ADR 0070:* the code is the model's number and the bag's, «۱۰۹-۲», the size said under it.
6. **Always written left to right** (`<bdo>`), in the language's digits: Arabic digits around a hyphen
   would otherwise change places, and the code read would not be the one on the label.
7. **No care or delivery text yet** (approved by the developer). Why: the drawing's are made up, and a
   wrong washing line ruins a customer's bag. They come when the workshop writes them, once for the
   whole store; the measurements and the material come with 11.5.
   *Built in 11.5b (ADR 0081):* the measurements; the material has no field, the model's «توضیح» says it.

### The bags beside it

8. **Four, one per model, the same group first, from the model after this one and round again.** Why not
   always the newest: every page would show the same four, and an older model would be met nowhere.

### Reading it

9. **The API is asked for a bag only by a number the catalog's copy has.** Why: a copy is kept for each
   bag asked for, so addresses made up by the thousand would otherwise fill the store's memory and
   reach the API.
10. **A copy older than ten minutes is renewed before it is shown**, the catalog's too (this adds to ADR
    0061 points 15 and 16). Why: the old copy was answered at once however old, which a page opened all
    day never shows; a bag's page may go days without a visit, and its first visitor would see the bag
    of days ago, and from 11.5 its old price. When the API does not answer, the old copy is shown and
    nobody waits again until it does.
11. **"Not found" is never kept** (ADR 0060 point 19): a bag put back in the store is there on the next
    visit. Found while checking against the real API: kept for a minute like any answer, it hid a model
    that had just been turned on again.

### Search engines

12. **One address per model**, `/fa/bags/109`, is canonical for its patterns, and the one in the sitemap.
    Why: a model's patterns are the same words again. Its title names the model; the title with a
    pattern chosen names the pattern too, for a link sent to someone. 11.6 adds the product's structured
    data (built, ADR 0088: with a price only).
13. **The description is the workshop's own words when they are in the page's language**, else a line of
    the store's, since a Persian line under an English title says nothing to the one it is for.

### What waits

14. **The gallery and the zoom are a task of their own, 11.4c, after the photos' upload** (approved by the
    developer). Why: with no photo they can be neither seen nor tried, and what they need (the photos'
    sizes, addresses and placeholder) is decided in 11.4, so built now they would be built twice. Until
    then the frame holds its place with the label sewn on the bags, as on the cards. The patterns'
    circles and the photo growing from the card come with it.

## Consequences

- **A model's «توضیح» in the panel is now public once the model is in the store.** Nothing in the panel
  says so yet. No screen turns a model on before 11.5, which must say it beside the field.
- A change in the panel, a model taken off the store included, shows within about a minute while the
  store is being visited. On a quiet store its first visitor may be answered a copy up to ten minutes
  old, and the next one the new one (asked by the review).
- A name with no English or Arabic row yet stands in Persian in that page's title too, as in the list's,
  until 11.5 gives the workshop the fields.
- The link to the contact page answers "not found" until 11.3c builds it.
- Each language keeps a copy of each bag opened: the models are tens, so some hundred small answers.
