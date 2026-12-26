# ADR 0070 — The store's bags from their photos: a bag is made by its first photo, with a fabric or none, its colours its first photo's

- Status: accepted
- Date: 2026-12-22 (1405/10/01)
- Written in: roadmap task 11.4i
- Builds on: ADR 0016 (a model's bags in production), ADR 0060 (the store's API), ADR 0064 (the lists and
  their colour filter), ADR 0065 (search), ADR 0066 (a bag's page), ADR 0067 (the photos), ADR 0068 (the
  photos in the store), ADR 0069 (the colours guessed from a photo)
- Changes: ADR 0060 point 11, ADR 0066 points 1, 3, 4 and 5, ADR 0067 points 1, 3, 5 and 7, ADR 0068 point
  13, ADR 0069 point 9 (each marked there)

## Context

Until now a store bag was a fabric and colour of a model: a production bag (ADR 0016) shown, its photos
put on the fabric and colour (ADR 0067). The developer turned this in 11.4g's plan, from how the workshop
works: colour does not matter in production, the workers are given only the model, and a buyer buys the
bag in the photo («چیزی که توی عکس هستش فروخته میشه»). Two prints under one colour name are two bags to a
buyer and one to production. So the store's bags come from the photos: the operator makes one by putting
its photos in, says its fabric if he wants, and types no colour, which the API guesses from the photo
(ADR 0069). 11.4i was split in its plan (the developer: «شروع کن»): this ADR is the bags from their photos,
with the store moved to them; 11.4j is the operator putting a wrong colour right.

## Decision

### The data

1. **A bag of the store is a row of its own, `ProductPattern`**: its model, its number in the model, an
   optional fabric and when it was made; its photos point at it, no longer at a fabric and colour.
   Production's bags (fabric × colour × size) are untouched, since work orders point at them; 2.12 takes
   the colour out of them. Why a row and not the photos grouped by a key: the fabric and the number belong
   to the bag, and a bag must outlive a photo dragged out of first place.
   *Changed by ADR 0082 (2.12c):* production has no bags any more; these are the only ones.
2. **The first photo makes the bag**, so a bag never exists with none. Why: an empty bag is a card with
   nothing to show, and an empty strip in the panel is a step the operator would have to undo.
3. **Its number is the model's highest plus one, never given again.** A bag whose photos are all taken off
   is gone from the panel and the store; its row stays for the history and keeps its number. Why: a buyer
   may have been told «۱۰۹-۲» on the telephone, and that code must never mean another bag. Two bags of one
   model made in the same moment: the unique number keeps one, and the other answers
   `catalog.pattern_made_meanwhile`, its photo not kept, to be sent again (found by the review).
4. **The fabric is chosen from the fabric list, or none.** A fabric chosen anew must be switched on; the
   bag's own, switched off since, is kept and still named in the store. Why a list and not a word typed:
   its Arabic and English names are typed once, and «جیر» is never spelled two ways (the plan's proposal,
   approved with it). Why none is allowed: the operator may not know, and a store that says nothing is
   better than one that guesses.
5. **Each photo keeps its own guess; a bag's colours are its first photo's.** The first is the one that
   usually shows the bag alone on a plain ground, where the guess reads right (ADR 0069 point 8); dragging
   another first changes them. The operator's correction, kept apart so a new guess never undoes it, is
   11.4j.
   *Built by ADR 0071:* his colours a column of the bag, the store's colours his where he has put them.
6. **The photos already stored**, test data only, became one bag per model, fabric and colour, numbered by
   when their first photo came, with that fabric, and were not guessed again: a guess made again would be
   code for data that is thrown away. **Rolling the migration back refuses while a photo is stored**, in the
   database itself as the ledger's migrations do: a bag has no colour of production's to go back to, and
   one would be made up. With none, as in the tests that roll back over it, the old columns come back; a
   database that must go back with its photos is restored from its backup.

### The panel

7. **One strip per bag on the model's «فروشگاه» card**, headed «کیف ۲» with «کد تلفنی ۱۰۱-۲» beside it, in
   the store's code, so the operator finds the bag a buyer names on the telephone; since 11.4n (1405/10/06) the
   models' search takes that code whole and finds its model, where it took «۱۰۱» alone. Its fabric as chips, the
   chosen one tapped again for none, and «پارچهٔ تازه» adding one to the list where it is missing (no
   screen of its own: the fabric list's own form, in place). **«کیف تازه» is one more tile**, choosing or
   taking several files: the first makes the bag, the others go into it.
8. **Taking off a bag's last photo says so in its question** («کیف هم از فروشگاه برداشته می‌شود»), since it
   takes the bag with it, and the focus goes to «کیف تازه», the strip being gone.
9. **The routes say bag**: `/models/{id}/patterns` (list, a new bag with its first photo), `…/patterns/{p}/photos`
   (another photo, their order), `…/patterns/{p}/fabric`; a photo is still taken off by its own id.
10. **The history tells a bag by its number and its fabric by name**: «کیف ۲ فروشگاه ساخته شد», its fabric
    changed, its photos added, taken off and moved.

### The store's API

11. **A bag is sent by its number in the model (`key`)**, with its fabric's id or `null` and its colours as
    codes, most first; the catalog lists the colours of every bag it sends in the thirteen's fixed order.
    Neither the model's id nor the bag's is sent (ADR 0060 point 7). Why codes: each frontend has its words
    for them (ADR 0069 point 1).
12. **Every bag in every size of the model.** Why: production sews any cloth in any size, and the store has
    no reason to know which were cut; a size is a choice of its own, not a bag.
13. **A model with no bag is not in the store.** Until now it showed the woven ground (ADR 0068 point 13);
    its bags now come from the photos, so it has nothing to show.

### The store's pages

14. **The address is the bag and the size apart**, `/fa/bags/109?p=2&s=2`: the bag by its number in the
    model, the size by its place among the model's, from 1; the first size has no number, so a bag in it has
    one address, as the list's first page has. A number the model has not opens its first bag, a size it
    has not its first size. Why a place and not the size's id: 36 characters in an address a buyer may send.
15. **A card shows the model and its fabric; its link's name has the colours too.** The eye reads the
    colours in the photo, and a word under it would say what it shows (the developer, 1405/10/01); a screen
    reader reads «الوند کتان کرم», so a model's bags are told apart by ear as by eye.
16. **A bag's name in words is its fabric and colours in the order its language says them**: «برزنت سرمه‌ای
    و صورتی» in Persian and Arabic, «Navy and pink canvas» in English; its fabric alone, its colours alone, or
    nothing, as the workshop and the photo have said. In the page's title, the photo's words for one who
    cannot see it, the heading and the choice. Joined by the store's own words (`join`), not
    `Intl.ListFormat`: its Persian puts a comma before «و», which is not the workshop's, and a browser's data
    and the server's may differ.
17. **The bag's choice is a pill per bag with a circle cut from its photo**, as the drawing's circles; by its
    number too when two read alike or when it has neither fabric nor colour («طرح ۳»), so no two choices
    have the same name. Its heading is «طرح», ar «التصميم», en "Design".
18. **The code is the model's number and the bag's, «۱۰۹-۲», with the size said under it**, both read out
    when a choice changes them. The code names the bag in every size, so the size is said beside it.
19. **The colour filter offers the thirteen's words, in their fixed order**, the same in every language,
    those of the group's bags and those chosen; a bag is found by any of its colours.
20. **The search finds a bag by its colours' words in the three languages and their other names**
    («خاکستری» for «طوسی», «سورمه‌ای», "gray", «بيج»), from the store's message files, never the API's: the
    colours' words are the store's.

## Consequences

- 11.4j narrows to the panel: the thirteen circles on each bag's strip and the operator's correction kept
  apart from the guess. The colours' words in the search, the titles and the photos' words, planned there,
  are done here, since the contract's change touched every one of those places.
- A colour's list as a page for search engines («کیف زرد یلفان») is 11.6's, with the titles and the sitemap
  (built, ADR 0088).
- A bag of one model may now look like another of the same model in words alone (two prints, one colour):
  the store tells them by their numbers and their circles.
- The store's sample (`web/store/screens/sample.ts`) has every bag with a photo, a model with no fabric
  said, and two bags of one model alike in words.
