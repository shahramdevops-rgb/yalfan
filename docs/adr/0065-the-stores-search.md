# ADR 0065 — The store's search: kept in the address beside the filters, every word found in any of the three languages however it is spelled, run by the store's server, kept by no search engine

- Status: accepted
- Date: 2026-12-20 (1405/09/29)
- Written in: roadmap task 11.3d (search)
- Builds on: ADR 0060 (the store's API: one answer with the whole catalog, each text with its
  language), ADR 0061 (one copy of the catalog per language on the store's server), ADR 0062 (the
  store's policy), ADR 0063 (its screenshots), ADR 0064 (the list: the choice in the address and
  nowhere else), `docs/design/store.md` (the header's field and the phone's sheet, drawn in 11.0)

## Context

The list could be filtered by group and colour (ADR 0064) but not searched. The same bag is typed in
many ways: an Arabic keyboard writes «كوله» where a Persian one writes «کوله»; «کوله‌پشتی» is written
with a half-space, a space or neither; a visitor abroad types "green" on a page in Persian. The plan was
approved by the developer on 1405/09/29 («شروع کن»), with the search run on Enter and not on each
letter, as the drawing had it.

## Decision

### Where it lives

1. **In the address, `?q=…`, beside the group and the colours**, as typed. Why: as ADR 0064 point 1, a
   search can be sent to someone, Back returns to it, and the server draws it whole.
2. **This changes ADR 0064 point 3 for the search alone**: nothing else from an address is written on the
   page. The words searched for are, so they are only ever text (React escapes them), one line, at most 60
   characters, without control characters and the marks that turn a line's direction around, and set
   apart in a `<bdi>`. A search with no letter or digit in it is no search.
3. **They stand under the list's title, «جست‌وجو: کوله», with the link that takes them off.** Not drawn
   in 11.0; added because a phone's field is behind its sign, and a visitor who comes back to the page
   would wonder at so few bags. The title stays the group's or «همهٔ کیف‌ها», as drawn.

### How it is asked

4. **On Enter, or by the sign in the field, never on each letter.** Why: from the first page a search on
   each letter would leave the page while the visitor types, and on a slow connection each pause is a
   request. The drawing searched as one typed; the developer approved the change.
5. **A new search looks among every bag**: the group and colours chosen before it are dropped. Why: the
   field is in the header of every page, and «کوله» searched inside «کیف دستی» would always find nothing.
6. **The browser's own form, sent to the list with its one field**, so it works before the scripts
   arrive and without them; with them the router opens the list in place. On a phone the sheet needs its
   script, as the menu does.
7. **The field follows the address** (Back empties it, the link under the title too) **and never changes
   under the visitor's hands**: the answer of a search he sent does not write over what he types next.

### What it finds

8. **Every word typed must be in the bag**: in its model's name, its group, its fabric or its colour, or
   be the model's whole number, since the workshop says «مدل ۱۰۳» on the phone (ADR 0060 point 7). A
   print is in the same list since 11.5d (ADR 0085). The order stays the catalog's, the newest first.
   **Or be the bag's own code, «۱۰۹-۲», since 11.4n** (1405/10/06), which finds that one bag and no other of its
   model: its page gives the buyer this code (ADR 0070), and typed here it found nothing, its second number being no
   word of any bag. Read whole, with any dash and spaces around it, and with what stands before it on the page («کد
   کیف:»), so «کد» is one of point 12's words.
9. **In the store's three languages at once**, whatever the page's. Why: a visitor types in the language
   he thinks in, and the language switch keeps the address, so the search must find the same there. When
   another language's catalog cannot be read, the search looks without it rather than fail.
10. **The spelling does not count**: the Arabic and Persian yeh and kaf, «ة» and «ه», a letter with and
    without its marks («آ», «ا»), capitals, the tatweel, and Persian, Arabic and Latin digits are the same. A
    half-space, a space and neither are the same, both ways: «سرمه ای» finds «سرمه‌ای», and "buali" finds
    "Bu Ali". Arabic's «ال» may be there or not.
11. **From the start of a word, not inside one**, so «آبی» does not find «گلابی»; the half of a word
    finds it («گلی» finds «گلیم»).
12. **Words true of every bag never stop a search**: «کیف», «مدل», «رنگ», «یلفان» and the like, a list in
    each message file (`search.everyBag`). Why: a visitor calls every one of them «کیف», and «کیف سبز»
    should find a green backpack, whose group's name has no «کیف» in it. **Each counts only whole**, not from
    its start as a name does (point 11): otherwise the first letters of any of them, «پار» of «پارچه» or
    "mo" of "model", would find every bag, and half a name typed is common (found by the review).
13. **No guess at a misspelled word.** Why: with tens of models, a guess is as often a wrong bag; the
    empty answer says what to type instead. Looked at again if visitors' searches show the need.

### With the filters

14. **The filters narrow what the search found, and only what it found is offered**: a group or a colour
    with no bag in it is not there (ADR 0064 point 4). Every chip and page link keeps the search;
    «پاک کردن فیلترها» keeps it too, and the link under the title takes off the search alone.

### Where it runs

15. **On the store's server, over its own copies of the catalog.** No change in the API, no index, no
    package: tens of models in three languages are read through in a moment, and at most eight words are
    looked for. The browser is sent only the list, as before.

### Search engines

16. **A search is kept by none: `noindex`, no canonical, no `hreflang`, and every link that keeps one is
    `nofollow`** (`relOf`), the language switch's included, which keeps the address; that covers a choice of
    colours too, whose language links ADR 0064 point 14 had missed (found by the review; *since ADR 0088 one colour or
    one print alone is followed*). Why not a
    canonical to the list, as a choice of colours has: every word is a new address, and anyone can make one
    with words of his own in the store's title.

## Consequences

- A name typed in Arabic or English in the panel (11.5) is searched the moment the store reads it.
- The words of `search.everyBag` are part of the words the workshop and the Arabic's native reader look
  over before 11.7.
- Every page's header has the field, so every picture of the store changed with this task.

## Left out

- Suggestions while typing: without the photos (11.4) they would be a list of names; asked again after.
- A record of what visitors search for: it would be useful and is data about visitors, so it is the
  developer's to decide, with the store's analytics (11.7, ADR 0088).
