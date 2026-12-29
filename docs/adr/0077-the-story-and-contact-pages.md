# ADR 0077 — The story and contact pages: the workshop's details in the store's own files, a number in public never a login number, the story's photo from the newest bag

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 11.3c
- Builds on: ADR 0026 (the owner's login numbers), ADR 0061 (the store's shell and its words per language),
  ADR 0067 (the bags' photos), ADR 0072 (a bag's page, whose main button leads to the contact page),
  `docs/design/store.md` (the story and contact, drawn in 11.0b; the second look, 11.0c)

## Context

The header, the footer and every bag's page have linked to `/story` and `/contact` since 11.2, and led to the
store's "not found". 11.0b drew both pages in the first look with placeholders, since the repository is
public and no real number or address was to go in until the developer gave one. The second look (11.0c) drew
neither. The plan built both in the second look with 11.0b's content, and asked the developer for the
workshop's details and three choices; he gave the details and kept the three proposals (1405/10/03: «بقیه
پیشنهادات درسته»).

## Decision

1. **The workshop's details live in the store's own files**, not in the panel: the number and the Instagram
   page once, in `web/store/src/shell/contact.ts`, being the same in every language; the address, the hours
   and the story's words in each language's message file. Why: they change perhaps once a year, and a page
   in the panel would need an API, a table and a screen for four lines. If the workshop wants to change them
   itself, they move to the panel with 11.5e. (11.5e was built without them, 1405/10/08: nobody had asked; ADR 0095.)
2. **The repository is public, so they are public there too**: only what the store shows every visitor anyway.
3. **A number in public is never one the panel logs in with** (ADR 0026). A login number in public invites a
   call or a message asking for the code the caller has just had sent to it, and the store's number is
   answered by whoever is at the phone. The number shown is the one the developer chose (1405/10/03: «مهمه
   که اون باشه»), and it was one of the owner's login numbers, so at his word it is switched off for login
   («پس 0912 رو از ورود پاک کن»): in «کاربران», ADR 0026's way, on the server before this task's commit is
   pushed, and its slot emptied in the server's `.env` so no one reads it as a login number again. The
   owner keeps his other number and the developer his own account.
4. **The number is dialled whole** (`tel:+98…`) and shown as each visitor reads it: in Persian as it is
   dialled in Iran, «۰۹۱۲ ۴۲۵ ۰۹۵۴»; in Arabic and English with the country's code, each in its own digits.
   Left to right in a `<bdo>`, as a bag's code is: Arabic-Indic digits are right-to-left text to the bidi
   algorithm, and `dir="ltr"` alone put the Arabic number's groups in the opposite order (seen in the first
   screenshot). It stands in large type, a tap dialling it, since the workshop sells on the telephone. The
   messengers the line answers on (Eitaa, Bale, Rubika) are named on the Persian page only, being Iranian;
   the Arabic and English pages say to call or message the number, and have Telegram in a row of its own,
   for the visitors from abroad (the developer, on seeing the pictures, 1405/10/03: «بگو که تلگرام هم داریم
   که مشتری های خارجی بتونن پیام بدن با تلگرام»): a link that opens a chat with the same number,
   `https://t.me/+98…`. It works only while that Telegram account lets anyone find it by its number; if the
   workshop would rather not, or takes a public name there, the link becomes that name's.
5. **No map and no form**, as 11.0b decided: a map loads another company's script into the store, and a form
   needs somewhere to send to and someone to answer it.
6. **The story's photo is the newest bag's first**, its link opening that bag, its name the caption. Why: the
   page shows the workshop's own bags and changes with them, and there is no photo of its own to choose,
   commit or back up. With no bag photographed, or the catalog unreadable, the woven ground stands in its
   place (ADR 0067) and the story is still told, its words needing no API.
7. **The story's words are the assistant's draft** from what is known to be true (a workshop in Hamedan, fabric
   bags with Persian patterns, cut, sewn and checked in the workshop, its tailors working in it and outside
   it, a code for every bag), until the workshop writes its own. Nothing that is not known: no year, no
   number of people, no claim about the cloth (`docs/design/store.md`, "What was changed in the page he gave").
8. **The hours are "working days, 8 to 8"** for now: the developer means to put an AI assistant on the store to
   answer people (1405/10/03; task 11.8 in the roadmap), when this line changes.

## Consequences

- `/fa/story`, `/fa/contact` and their Arabic and English pages answer, each with its title, description and
  other languages, and the sitemap lists them.
- The workshop's band (`Workshop.tsx`) takes the link under its heading: the story on the first page, every bag
  on the story's own. *Since 11.4h it has a photo of each step on both pages, once the workshop puts one in (ADR 0087).*
- The store's screens hold both pages in three languages at both widths, and the story with the catalog
  unreadable; the menu's test opens the story itself, no longer "not found".
- The Arabic words, like the rest of the store's, are read by a native reader before 11.7.
- *Since 11.7 (ADR 0097):* the landline, the email and the postal code on the contact page, and on every footer with the address,
  as eNamad is said to ask.
