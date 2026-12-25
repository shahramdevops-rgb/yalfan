# ADR 0085 — A bag's prints: up to three words from one shared list, «پلنگی», «گلیم», by which a buyer finds it in the store; a filter and a search word there, written on no card and no bag's page; never asked by production

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.5d
- Builds on: ADR 0006 (names in translation rows), ADR 0022 (switched off, never deleted), ADR 0027 (the history the
  owner reads), ADR 0060 (the store's API), ADR 0064 (the list's filters, point 13 what waited for this), ADR 0065 (the
  search), ADR 0070 (a store bag of its own), ADR 0071 (choices on its strip saved at each press), ADR 0084 (the
  Arabic and English names)

## Context

The developer asked for it in 11.3's plan (1405/09/28): «میتونه خوب باشه که با طرح هم ببینه مثلا پلنگی مثلا گلیم …
ولی این ها فقط برای سرچ کردن هستش». The list's second look has a row for it between the groups and the colours
(docs/design/store.md), empty until something said which bag is what. Nothing guesses it: a colour is measured in a
photo (ADR 0069), a print is a name.

He accepted this plan (1405/10/03, «اره خوبه همین روشروع کن»): several prints for a bag, the store's row named
«طرح پارچه», and the task cut to the prints alone.

## Decision

### What a print is

1. **A word for finding a bag, of the store's bag (`ProductPattern`) and not of the model.** The bags of one model
   differ by nothing so much as their cloth. It is no part of what a bag is: orders, work orders, rates and the
   telephone's code know nothing of it, as with the fabric since ADR 0082.
2. **Apart from the fabric.** The fabric is what the cloth is («جیر», «کتان»), a print what is drawn on it, and one
   print comes on several fabrics. The two are easily mixed up («گلیم» may be either), so one line above the bags
   tells them apart, once and not on each bag, and each list's tab says which it is.
3. **From one shared list, `prints`**, with a name in Persian and, optional, in Arabic and English, a switch and no
   delete. Why a list and not free words: «گلیم» and «گليم» typed on two bags would be two chips in the filter. The
   rules of its names are the fabrics' (ADR 0084).
4. **None to three on a bag.** None, because the workshop need not say one and a new bag has none. Several, because a
   patchwork is a kilim and floral at once. At most three (`catalog.too_many_prints`), as with the colours: a bag
   found by every word is found by none.
5. **A table of its own, `product_pattern_prints`, with foreign keys**, not a list of ids in the bag's row: a print
   that is not there cannot be pointed at, and the audit writes each one put on or taken off as its own entry.

### In the panel

6. **On the bag's strip under «پارچه»**: a row of chips, a tap puts one on or takes it off, saved at once and shown
   before the answer. With three chosen the others are faded and a line says why. «طرح تازه» at the row's end adds one
   to the list and puts it on this bag, since a missing print is noticed at the bag and not in the lists. Each tap is
   made again on what the save before it left, not on what the page shows, so of three quick taps on a slow line none
   is dropped; the colours (ADR 0071) had the same gap and are saved this way too.
7. **The whole choice is sent, `PUT …/patterns/{id}/prints`**, and the last save stands, as with the colours. Two
   saves of one bag in the same instant may leave more than three, or refuse the second with a general error: three
   people write here and nothing is owed by it, so nothing is locked. Taking some off is never refused, even while
   more than three stay, or such a bag could not be put right.
8. **«طرح‌ها» is a tab of «فهرست‌ها»**, beside the fabrics: names, languages, the switch.
9. **Every staff role may**, and each change is in the model's history («طرح «پلنگی» به کیف ۲ فروشگاه اضافه شد»).

### Switched off

10. **A print switched off leaves the store at once**: no chip in the filter, no bag found by the word. A fabric stays
    on its bags when it is switched off, because it says what the bag is; a print says nothing but where to look, as
    a group does. Its bags keep it, and back on they are found by it again. In the panel it is offered on no bag but
    those that have it (`catalog.print_inactive`).

### In the store

11. **A row «طرح پارچه» between «نوع کیف» and «رنگ»**, as drawn, any number chosen, a bag with any of them found. Not
    «طرح» alone: that is what a bag's page calls the choice among a model's bags. Arabic «النقشة», English "Print".
12. **In the address as `print=<id>,<id>`** (*`print=kilim-1,leopard-2` since ADR 0090*), in the catalog's order, so one choice has one address and the language
    switch keeps it, as the group's is (ADR 0064).
13. **No choice offered is empty** (ADR 0064). The prints offered are those of the group's bags; the colours those of
    the bags with the chosen group and prints; another group, or a print taken off, drops what its bags do not have.
    So the colours narrow by the print and the print not by the colours: each row depends only on those above it.
14. **The row stands only when it can narrow the list.** One print is enough when some bags are without it, unlike
    one colour; none when every bag shown has them all. Until the workshop says the first print, there is no row.
15. **«پاک کردن فیلترها» goes to the end of the last row on a computer**, where the drawing has it, off a line of
    its own. Why now: a row more had put the bags lower, and that line came and went with the first choice, moving
    every bag. On a phone it keeps its line, since the rows there are swiped across the whole box.
16. **The search finds it in the three languages at once**, as the other names (ADR 0065), and «طرح» and «نقش» are
    words true of every bag, so «طرح پلنگی» finds what «پلنگی» does. The field's hint names the print in the fabric's
    place: three words are what fits, and a print is what a buyer remembers.
17. **Written on no card and on no bag's page**, and the page's answer does not carry it, so it cannot be shown by
    mistake: his words, and the photo shows it better.
18. **Not for a search engine**: a list with a print chosen has its group's list as its canonical, and its links are
    `nofollow`, as with the colours: every mix would be an address for the same bags. A print's own page, «کیف گلیم»,
    is a question for 11.6, which knows what people search for. *Answered by ADR 0088:* one print alone, with four bags
    or more, is a page of its own.

## Consequences

- One migration, `StoreBagPrints`: three new tables and nothing changed in the others. Every bag stands as it did,
  with no print, until the workshop says one.
- A print shows in the store within about a minute (ADR 0066).

## Not decided here

- **The prints as squares on the first page**, each opening its list (docs/design/store.md): with the page, 11.4h. The
  address they need is there. *Built (ADR 0087 point 5).*
- **The collections**: moved to 11.4h with the first page, since the second look he chose has none and the only place
  one would be seen is that page. *Not built there either (ADR 0087 point 18).*
- **The care and delivery texts, and the story's and contact page's words**: 11.5e. They are the workshop's own to
  write (ADR 0077 point 1), so they wait for it and not for code.
