# ADR 0090 — A group's and a print's address in the store: a word from its English name to be read, and a number of its own to be found by, `handbags-1`; an address sent before the name was changed opens the same list

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 11.6c
- Builds on: ADR 0006 (names in translation rows), ADR 0016 (model numbers from a sequence), ADR 0060 (the store's API,
  point 7 what can be read from an id), ADR 0064 (the choice in the address alone), ADR 0084 (the English names,
  optional), ADR 0085 (the prints), ADR 0088 (a print's list a page of its own; this task split from it)

## Context

A group and a print stood in the store's addresses by their ids: `/fa/bags?group=0b9d5c1e-4a2f-…`, 36 characters nobody
can read or say, which also tell when the row was made. An address sent to people or kept by a search engine cannot be
taken back, so it is settled before the store is public (11.7). *Done when:* a group's and a print's list open at a
short address a person can read, in fa, ar and en, and the ids are in no address of the store.

Two things were to be settled: where the word comes from, and what an old address does when the word is changed. The
developer accepted the plan with the form `handbags-1` the same day («بکن»).

## Decision

### The address

1. **A word and a number: `/fa/bags?group=handbags-1`, `/fa/bags?print=leopard-2`.** The number finds the list, the word
   is for people and search engines to read. So a name put right or changed breaks no address: the old one opens the
   same list, and its canonical is today's (`choiceIn`, `canonicalQuery`), which moves a search engine to it.
2. **Why not the word alone, `?group=handbags`**, which is prettier: every word a group ever had would have to be kept,
   never given to another, and refused when two names make one word («Hand bags», «Hand-bags»). All of that is code and
   refusals the operator would meet, for one digit less. A bag's page is found by a number as well (`/bags/109?p=2`).
3. **The number after the word, not before it**: the word is what is read. An address whose end was cut off by a
   messenger opens every bag, as any the catalog does not know (ADR 0064 point 3).
4. **The word is made from the English name** (ADR 0084), which the workshop types in «فهرست‌ها» already: no field more
   in the panel, and nothing for the operator to learn. **With no English name the number stands alone**, `?group=3`,
   and gets its word when the name is typed.
5. **The same in the three languages**, so the language switch keeps the choice. A Persian word becomes
   `%DA%A9%DB%8C%D9%81…` when its address is copied, longer than the id was.
6. **Still in the query and not in the path** (`/bags/handbags`): a group, prints and colours are chosen together and
   taken off one by one, and the colours stand there already by a word, `colour=yellow`.
7. **An id of before opens every bag**: the store was never public, so nobody has one.

### The number

8. **A column of `categories` and of `prints`, given once from a sequence of its own** (`IStoreNumbers`), 1, 2, …, never
   changed and never given to another, a row being switched off and not deleted (ADR 0022). By the application and not
   by the column's default, as a model's is, so the audit records the number that was given.
9. **Those already there are numbered in the order they were added**, by the migration's own SQL, so with no audit
   entry: the audit sees what the application saves (ADR 0013).
10. **It is not shown in the panel**: nobody there needs it.

### The word

11. **Small letters, digits and hyphens** (`AddressWord`): «Men's Bags & Totes» is `mens-bags-totes`, «Café» `cafe`. A
    name of nothing else has no word. Two may have the same: the numbers tell them apart.

### The API

12. **`number` and `word` in place of the id**, for a group and a print, in both answers (`StoreTag`, `StoreGroup`;
    `groupNumber`, `printNumbers`), so the id does not leave at all and its moment with it (ADR 0060 point 7). The word
    is sent on the Persian and Arabic answers too, whose catalogs do not have the English name. A fabric keeps its id:
    it is in no address. The store writes the address (`addressOf` in `links.ts`), the one place that writes them all.
13. **A group and a print may have the same number**, so the store's search keeps the names of each kind apart.

## Consequences

- One migration, `StoreAddressNumbers`. As with every one that changes the schema, a release from before it needs a
  restore and not a rollback alone (docs/server.md, "Roll back"): on the newer database it could add no group or print.
- An address may be written with any word before a number, `?group=anything-2`; it opens group 2, says nothing of the
  word, and points a search engine at the real one.
- How many groups and prints the workshop has can be guessed from a number, as its models from theirs (ADR 0060 point 7).
- A group or a print with no English name has an address that says nothing. Before 11.7 each should have one (roadmap,
  11.7).
