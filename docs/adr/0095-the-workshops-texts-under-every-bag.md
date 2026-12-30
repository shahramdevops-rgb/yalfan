# ADR 0095 — The workshop's texts under every bag: care, delivery and returns, written once in the panel, folded on each bag's page

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 11.5e
- Builds on: ADR 0060 (a text missing in a language is shown in Persian), ADR 0066 (a bag's page), ADR 0084 (Arabic and
  English typed in the panel), ADR 0087 (the panel's page «فروشگاه»), ADR 0091 (the how-to)

## Context

11.0b drew four folding lines under a bag, with texts made up for the drawing. None was built (ADR 0066), since what the
shop promises a buyer is the workshop's to say. The developer gave the three texts on 1405/10/08: washed easily in a
washing machine, with more added «اگه نیازه»; handed over within three working days, to the post, Tipax or the freight company
Vatan, all three «پس‌کرایه» for now; taken back within five days if the buyer is not satisfied with the quality.
Asked again the same day after the first commit, he settled what was open: **seven working days** for a return, as the law has it (article 37 of the
Electronic Commerce Act: at least seven working days to withdraw from a distance sale, without a penalty or a reason, paying only for sending the
bag back; its text read on a law site, edalatsara.com, not in the official gazette); **the post is paid with the bag**, since it takes no parcel
«پس‌کرایه» (his word), and the other two stay so; and **every bag of the workshop can be washed**. Then, the same day, what the post
costs: **2,000,000 Rial for every parcel by post, and free from a purchase of 60,000,000 Rial on**, one fixed amount and not a percentage of
the basket (his first thought), because the post charges by weight and road, so a percentage asks too much on a dear bag and too little on
a cheap one. The two amounts are his, from what a friend had just paid: 3,000,000 Rial for 300 grams by Tipax, Kermanshah to Tehran. What the
assistant had read was lower and he took it for old: 800,000 Rial for a parcel up to 1 kg by the post's پیشتاز (the newspaper Taadol, spring 1405), and
at least 708,000 at Technolife. And **a bag is taken back when the buyer is not satisfied, or when it has a tear, a worn spot or another fault**:
«کیفیت» taken out at his word. No release had the migration yet, so its first words were put right in place each time.

## Decision

1. **Three texts, one each for the whole store, not per bag.** Why: what he said is true of every bag, and a text per bag would be
   typed some hundred times and grow apart. A bag that is an exception says so in its own «توضیح».
2. **Their names are fixed** (care, delivery, returns), and only the words under them are typed. Why: the headings are the
   store's words in three languages, and a free list would be a small website builder for three lines.
3. **Written in the panel, on «فروشگاه»**, under the first page's photos, by every staff role as the photos are. The page's name in
   the panel is now «فروشگاه» alone, since it is no longer the first page only.
4. **Each in Persian, Arabic and English, each optional.** A language left empty shows the Persian, marked as Persian for the browser;
   a text with neither is not on the page, and with none of the three there is no part at all. The checks are the
   translations' own: no Persian letters in the English, the Arabic's letters made Arabic; at most 1,000 characters.
5. **The panel sends only the languages changed; one not sent is left as it is, and an empty one is taken off.** Why: a page left open since
   the morning would otherwise put back the old words over what a colleague wrote at noon. The same language written by two in turn is the
   later one's, the earlier kept in the audit; in the same instant the second is refused as `catalog.store_note_changed` (found by the
   review; a test lets another's save in before each command of the save).
6. **Folded, closed at first, by the browser's own `<details>`.** Why: few buyers read them, and open they would push the other bags a
   screen further down on a phone. It needs no script, opens by the keyboard, and stays open when another bag of the model is chosen.
   The address does not keep which is open: nobody sends a link to it.
7. **The first words are put in by the migration**, in the three languages, so the pages are not bare until someone types
   them. They are the developer's; the assistant added to the washing (emptied, zips closed, cold water, a gentle cycle, no
   bleach, apart from light clothes the first time, dried in the shade and not in a dryer), that the days on the road
   depend on the carrier and the city, and, in Arabic and English, that shipping abroad is asked of the workshop. They were shown to him on
   a local copy before the commit (1405/10/08). **Visitors see them from the next release on**, not from 11.7: that release
   puts the store on `yalfan.ir` (11.2d) with no password, only kept from search engines (ADR 0062 point 20).
8. **Each change is in the audit log**, one entry per language, as every change by staff is; the migration's first words have none.

## Not decided here

- **The shipping methods**, each with its cost and days: later, in the delivery text or in Phase 12's checkout (his reminder of 1405/10/08). *Settled in 12.2: chosen at the checkout (ADR 0100).*
- **The story's and the contact page's words** stay in the store's files (ADR 0077 point 1): nobody has asked to change them.

## Consequences

- One migration, `StoreNotes`: one new table, nothing changed in the others.
- A change shows in the store within about a minute, ten on a quiet store (ADR 0066 point 10).
- The store's assistant (11.8) reads the same three texts.
- Prices, days and names of carriers in a text are plain words: when shipping changes, the text is changed by hand, and the checkout (12.2)
  must ask what the text says. The two amounts stand in the Persian text alone, in Rial as every price of the store; Arabic and English pages show
  no price (ADR 0079), so theirs say only when the post is paid. *Since 12.2 the two amounts are two fields
  beside these texts and the store writes their sentence itself, so they stand in no text (ADR 0100 points 16 to 18).*
