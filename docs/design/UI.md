# The panel's UI rules

How screens of the staff panel (`web/panel`) are built, so every session builds them the same way.
Begun in task 1.7b (ADR 0029); 1.7c added the overlays (ADR 0030), 1.7d the keyboard and data
entry (ADR 0031), 1.7e the data table (ADR 0032). Printing came with its first use, the work
order slip (2.9d, ADR 0003 points 23 to 27). Read this before building or changing a screen.

Where things are:
- Colours: `web/shared/src/theme.css`, the only place a colour value is written, shared with the
  contractors' app (ADR 0048); each app's `src/index.css` imports it.
- Shared parts: `web/panel/src/shared/ui/`; a part the contractors' app uses too moves to
  `web/shared/src/ui/` (ADR 0048), unchanged. Moved in 10.4b (ADR 0049): `Money`, `Button`,
  `TextField`, `FieldError`, `Card` (with `CardHeader`, `FormCard`), `StatusBadge`, `Notice`,
  `BagMark`, the Enter-moves-on keys (`formKeys`), the balance's side (`sideOf`, `magnitude`), and
  the login form of both doors (`web/shared/src/auth/LoginForm.tsx`).
- The colour check: `web/checks/colours.test.ts` (part of `npm test` from `web/`), for each app.
- The screenshots of the main pages and the behaviour tests: `web/panel/screens/` (ADR 0028,
  ADR 0030).
- The prototypes of Phase 2's daily flows, and the owner's choice among them: `docs/design/flows.md`
  (task 2.0).

## Who it is for

The owner (often on his phone), the workshop manager, and one office operator who is not
technical (CLAUDE.md). So: few fields per screen, workshop words, large targets (fields and
buttons `h-12`), safe defaults, and no button where a direct action does the job (a name is
edited by tapping it, a switch turns a thing on and off, a list is put in order by dragging;
docs/ARCHITECTURE.md section 9).

**The desktop first** (the developer, 1405/09/08): the work is done mostly on a computer or a
laptop, because the system is big, and the phone is used mostly to check. So every screen is
designed for the desktop first, Phase 2's issuing and receiving included, and also works on a
phone, where it is checked at the end. The phone width is not where a screen's layout is
decided: a desktop screen is never a stretched phone screen. The screenshots keep testing both
widths (ADR 0028).

## Colours

Only these names, by what they are for (`web/shared/src/theme.css`). Tailwind's own palette is switched off: `text-stone-500`,
`bg-white`, `bg-[#fff]` or a class built from pieces (`bg-${tone}`) fails the colour check.

| Name | For |
|---|---|
| `page` | The ground behind the cards: the cream of the workshop's business card |
| `surface` | A card, a field, the sidebar and the header |
| `subtle` | A row under the pointer; a sunken box inside a card (the whole IBAN, a rate's history) |
| `fill` | A badge, a loading bar, a quiet button under the pointer |
| `fill-strong` | A stronger fill under the pointer |
| `fill-off` | A switch turned off, a disabled main button |
| `line-soft` | Between the rows of a list; the line above a form's button |
| `line` | The edge of a card, the header and the sidebar |
| `line-strong` | The edge of a field, a chip, a secondary button |
| `ink` | Names, amounts, what is typed: the main text |
| `ink-soft` | Text a little quieter than `ink` (a secondary button) |
| `label` | A field's label, a menu item |
| `body` | A sentence that is not the point of the page (an empty list, a status line) |
| `muted` | A hint, the line under a name, the Toman words under an amount |
| `faint` | Inactive, disabled, a field's empty example |
| `brand` | The olive green of the workshop's logo: the main button, a link, the focus ring, a switch turned on |
| `brand-strong` | The main button under the pointer; a chosen item's text; a model's number |
| `brand-line` | The edge of the field being typed in; a chosen chip's edge |
| `brand-edge` | The frame of a small form opened inside a card (`InsetForm`) |
| `brand-glow` | The glow around the field being typed in |
| `brand-soft` | Behind a chosen item (the menu, a chip, the current rate) |
| `on-brand` | Text and marks on `brand` |
| `danger`, `danger-strong`, `danger-line`, `danger-edge`, `danger-soft` | A refusal, a wrong field (`danger-line`), a step that takes something away |
| `warning`, `warning-strong`, `warning-soft`, `warning-fill` | Something to notice before going on: an inactive record, a missing IBAN or rate, a raise to come |
| `success` | Something saved that the page does not show by itself |
| `swatch-black` … `swatch-purple` | The thirteen colours a buyer finds a bag by, as circles on a bag's strip (ADR 0071); the panel's own, in `web/panel/src/index.css`, and never for anything but those circles |

- Each `-soft` ground takes its `-strong` text («این مدل غیرفعال است…» is `warning-strong` on
  `warning-soft`).
- Text on the `page` ground (outside a card) is `body` or darker, never `muted`: `muted` on the
  cream is 4.26 to 1, below the 4.5 text needs; inside a white card it is 4.81.
- A state is never told by colour alone: it always has a word (`StatusBadge`, `Notice`). The
  swatches are the one place a colour is the thing itself; each circle still has its word as its
  accessible name and tooltip, and a tick when it is chosen.
- A new colour is a new name, added on purpose to `theme.css` and to this table, never written
  out in a page. There is no `info` colour yet (ADR 0029 point 4).
- No dark theme; Chrome's Auto Dark Mode is left alone (ADR 0014).
- The colours a page cannot name by role are the theme's values written out, and a test holds them
  to it: each app's manifest and `theme-color` (`surface` above the page, `page` behind the
  start-up) and the ground of its icons, the logo's bag and leaves on `page`, drawn by
  `npm run icons` from `web/` (ADR 0052). After changing `page` or `surface`, run it and commit the
  new pictures.

## Sizes and spacing

Tailwind's own scales, these steps:
- Page: at most `max-w-3xl` wide; `gap-6` between its parts (`gap-4` in a loading or error state).
- Page title `text-2xl font-bold` (`PageHeader`); card title `text-lg font-bold` (`CardHeader`);
  a smaller title inside a card `font-bold` (`h3`).
- Text `text-base`; hints and labels `text-sm`; badges and the line under an amount `text-xs`.
- Card: `rounded-2xl`, `p-4` on a phone and `p-6` from `sm`, `shadow-sm`, `ring-1 ring-line`.
- Fields and buttons: `h-12 rounded-lg`; chips `h-10 rounded-full`; a button in a list's row `h-9`
  (`ButtonLink` with `inRow`), since one of the usual height would stretch every row.
- Only logical sides (`ms-`, `pe-`, `start-`, `text-end`…); a physical one fails the lint
  (ADR 0015), because the store will also be left to right.

## Parts

Use a part when one fits; a page writes its own classes only for its own layout. No tool enforces
this (only the colours are checked by a test); the review does.

| Part | Use it for |
|---|---|
| `PageHeader` | The top of every page in the frame: the back link, the one `h1`, a sentence under it, the page's own button or link. On a record's own page it carries only the back link and «تاریخچه», and the record's name is the `h1` (`InlineName heading`) |
| `Card`, `CardHeader` | One part of a page in a white panel, with its title and hint. `gap` 4 for a list, 5 by default, 6 or 8 for a long form |
| `FormCard` | A whole page's form in a card (a new model). Give it `labelledBy` when it is one part among several on the page (the new user under the users). Pass the save itself (`onSubmit={submit}`), not `() => void submit()`: a refusal moves the focus once the save's promise has answered |
| `FormFields` | The short fields of a form, one under the other, no wider than they need (`sm:max-w-md`) |
| `FormSection` | A part of a long form with its own title |
| `FormActions` | The end of a form, under a thin line: what saving will do, the refusal (`Notice`), the button (`self-start`) |
| `InsetForm` | A small form opened inside a card by a tap (a new IBAN, a new rate), with «ثبت» and «انصراف». `returnFocus` is the line that opened it, which gets the focus back when it closes; its first field takes the focus when it opens |
| `Field` | A label over something that is not one text field: chips, a name edited in place, a date. It is a group named by the label; never put a `TextField` in it, which has its own |
| `FieldError` | What is wrong with one field, under it |
| `Notice` | A sentence in a soft box: `warning` before going on, `danger` for a refused save |
| `StatusBadge` | A short state beside a name: «غیرفعال» (`muted`), «جاری» (`brand`), «از آینده» (`warning`), an SMS that was not sent or did not arrive (`danger`, ADR 0055 point 14) |
| `Button` | An action: `primary` (one per form), `secondary`, `danger` (a step that takes something away), `link` |
| `ButtonLink` | A link to another page that looks like a button («مدل جدید»). `inRow` for the one thing done from a list's row (a part given out from its order, 2.12b): smaller, and only where that is what the page is opened for; any other way out of a row is a `TextLink` |
| `TextLink` | A quiet link to another page («بازگشت به فهرست», «تاریخچه») |
| `TextField`, `TextAreaField` | Text typed with its label, hint and error |
| `AmountField`, `Money` | An amount typed, or shown: always Rial, with the Toman words under it (ADR 0002, ADR 0024). Never write an amount out by hand |
| `JalaliDateField` | A day picked from three lists (ADR 0024); a number typed on a list picks it, in Latin or Persian digits (ADR 0031) |
| `IbanField` | An IBAN typed (ADR 0025) |
| `Chip` | A choice ticked by pressing it (a fabric, a stage, a role) |
| `Switch` | On and off, instead of two buttons |
| `InlineName` | A text edited where it stands: a tap, Enter or leaving saves, Escape puts it back. `written` is the language of one that is not Persian, which sets its direction; `small` is for one under another (a fabric's or print's name in English, ADR 0084); `inputMode` brings a phone's number keys for an amount (a material's low level, ADR 0004) or a whole number (the day an expense is reminded of, ADR 0096) |
| `NameList`, `SortableList`, `AddNameForm` | The simple lists: a name, a switch, a handle to drag; adding names one after another. `renderDetail` puts one more line under a name (an outside part's kind of work, ADR 0033; a fabric's Arabic and English names, ADR 0084; the day an expense of every month is reminded of, ADR 0096) |
| `SortableGrid` | Tiles put in order by dragging: a model's photos (ADR 0067). A mouse drags the tile from anywhere on it, a finger its handle, the arrow keys from the handle. `renderItem` is told the tile's place now, so the mark on the first moves while one is dragged; what adds one more stands after the tiles as its `children` |
| `DataTable` | A list with several things to say about each row (a model's number, name and category): a table from `sm` up, whose header stays at the top of the window, and a card per row on a phone. Each column says its `place` on the card (`lead`, `title`, `detail`, `amount`, `end`), which also sets how it reads in the table. The whole row opens its page, but only the name is a link; an inactive row is greyed and marked (ADR 0032). A column's `cardCell` says how it reads on the card when its bare value needs its word there, and `wrapDetails` lets the card's line wrap when every detail is needed (an order's parts, ADR 0042 point 14). A row whose `rowLink` is undefined opens nothing (a job with no rate, 2.9). A column's `footer` makes the totals row; `tall` is for rows several lines high (an account's ledger, 2.10) |
| `PagedTable` | A searched, paged list in a `DataTable`, with its loading, error and empty states and the `Pager` under it: the models, the contractors, the workers, the orders. `inactiveLabel` names an inactive row where «غیرفعال» is not the word (a closed order is «بسته») |
| `SearchPicker` | One thing picked from many by typing a few letters: a model on a new order, a contractor given work (2.9), who brought work or the number of a work order (2.9b). Its list stands open under the box; the arrows move, Enter picks, Escape empties the box; once picked it shows in a box with «عوض کردن». The caller gives the items (searched on the server, or filtered in the page) and moves the focus on to its next field after a pick, never to «عوض کردن» (ADR 0034 point 17) |
| `SearchField`, `Pager` | A long list's search box and its pages |
| `TabLinks` | A page's tabs, each a link with its own address, so a reload, a bookmark and the back button open the same tab: the catalog's lists, the reports (ADR 0043 point 12), «بانک و صندوق», what each month cost and what its money goes on (ADR 0096). Marked at its own address alone, not at one that begins with it. The page sends an unknown tab to its first one |
| `ListSkeleton`, `LoadError` | A list still loading; a list that did not load, with «تلاش دوباره» |
| `ConfirmDialog` | The question before a step its person cannot take back from the panel: removing an IBAN, switching off one's own login number. Says what happens and to which record; its button says what it does; «انصراف» has the focus (ADR 0030). `confirmVariant="primary"` when the step records something rather than takes it away: the summary before money is recorded (ADR 0039 point 27) |
| `FormDialog` | A small form in a dialog, where an inset one cannot stand because the data table draws each row twice: taking an entry of an account back (ADR 0039 point 29). Stays open while it is saved, so its refusal is seen; `initialFocus` is its first field |
| `SummaryRow` | One line of a summary in a `dl`: what it is, and what it says. `beside` in a dialog, so it is read on a phone without scrolling |
| `Drawer` | A panel sliding over the page from the inline start: the sidebar on a phone |
| `Modal` | The base of both, the browser's own `<dialog>`; a new overlay is built on it, never on a positioned `div` |
| `PrintSheet` | What a page prints in place of itself: never on the screen, printed alone on its own paper (`a5` or `a4`), from a button (`window.print()`) or Ctrl+P. Give it only while the paper says something true, and one at a time, since every sheet in the page is printed: a second paper takes the first's place for its own print and gives it back on `afterprint` (ADR 0040 point 33). `PaperHeader` starts every paper. A paper longer than a page keeps its padding on each, its rows whole and its table's heads repeated. A new document adds its paper's size to the `@page` rules of `src/index.css`; any other page prints without the panel's frame (ADR 0003 points 23 to 27) |
| `useOneForm`, `useOthersChanges` | A page with several forms on one revision (a work order, an account): one open at a time, none opened while one is saved, and a form opened on an older revision closes while the page says the record was changed (ADR 0035 point 20, ADR 0039 point 30) |
| `toast()` | A short message at the bottom that goes by itself, for something done that the page does not show («کپی شد»). `Toaster` is drawn once, in `App` |

## Rules

- Every word comes from `src/shared/i18n/fa.ts` (the lint refuses Persian in a component); the
  shared code's own words, such as «ریال», from `web/shared/src/i18n/fa.ts`, spread into it (ADR 0048).
- Both apps and the SMS say the workshop's words alike: a work order is «برگهٔ کار», never a bare
  «برگه», and a credit is «کم‌پرداخت», never «جبران» (task 10.1c, `docs/design/sms.md`);
  `web/checks/words.test.ts` refuses either old word in any string of either app.
- The how-to is never behind the program (the developer, 1405/10/07: «همیشه راهنما رو بروز رسانی کن که هیچ موقع عقب نمونه از
  برنامه»): a screen whose steps change changes its piece in the same task, and a new job gets one of its own
  (`src/shared/i18n/help.fa.ts`, ADR 0091), with two or three questions as people ask them in `help.test.ts`. The operator and
  the assistant (3.11, ADR 0092) go by it, and `npm test` then rewrites the assistant's copy, `how-to.fa.json`, to be committed
  with it. A button's new name needs nothing, since the how-to reads it from `fa.ts`.
- One `h1` per page; card titles are `h2`.
- A form checks its own fields and says what is wrong in Persian (`noValidate`), and a refused
  save puts the focus on the first wrong field: one marked `aria-invalid`, or the first control
  of a group with a `FieldError` (ADR 0031).
- A step that cannot be undone says what it will do on its button («افزودن ۶ کیف»; ADR 0023).
  The summary before a money action («به … مبلغ … ریال بابت …») is a `ConfirmDialog` where its person
  cannot take it back: a payment, an advance or a deduction (ADR 0039 point 27). Its amount is never
  filled in beforehand, and «انصراف» has the focus. A credit has the summary in its form, with the
  amount on its button and no dialog (ADR 0041 point 15); a rate, corrected from its part's row, has none, and its form warns of an amount
  five times the one it is measured against, or a fifth of it (ADR 0031).
- A list with columns is a `DataTable`, never a table or a list of links written in the page; a
  list edited where it stands (a model's parts: a switch and a refusal per row) stays a list, and so
  does a log whose entries hold several lines of text that open nothing (a record's history, ADR
  0027; the SMS sent, each with its words as the phone shows them, ADR 0055 point 14). No
  sorting by a heading: each list has the workshop's order and a search box. A column that is added
  up says its sum in the totals row (`footer`), net of what was taken back; sums of money are added
  up as whole numbers (BigInt), never as floating-point ones.

## The keyboard and data entry

The operator copies from paper with one hand on the numpad; a page must be usable from start to
finish with the keyboard alone (ADR 0031). `FormCard` and `InsetForm` do all of this with no code
in the page:
- **Enter goes forward**: from a field, a list, a chip or a switch to the next field, from the
  last field to the form's main button, and on a button it presses it. No form is sent by an
  Enter in the middle.
- **A row of chips is one field**: Enter leaves the row, Space ticks a chip (and flips a
  switch), Tab walks chip by chip. A row is the chips' common parent, so give each row its own
  element.
- **Notes keep Enter for a new line**; Tab leaves them.
- **A field that adds one thing at a time** (`AddNameForm`, a model's sizes, `InlineName`) adds on
  Enter; such a field inside a form calls `preventDefault` on that Enter, and lets an empty
  field's Enter move on.
- **A page in steps** (issuing work, 2.9, ADR 0003 points 13 to 22; receiving it, 2.9b, ADR 0035 points
  13 to 19) keeps its choices in the
  address, so the back button goes back one step, and puts the focus on what each step picks next.
  Its last step puts the focus on the summary, not the button, so a second Enter does not send it
  unread; a last step that is itself typed (receiving's counts) says on its button what it records.
  Opened from a record that already answers a step (an order's part, 2.12b, ADR 0003 points 28 to 34),
  the same page leaves that step out, and its first step goes back to the record.
- **A focus the page gives by itself is given as the step is drawn**, in `useLayoutEffect`, never in
  `useEffect`, which runs some milliseconds later and takes the focus back from a Tab pressed in between
  (ADR 0031 point 2; `focusAsDrawn` in `screens/open.ts` tests it).
- **A page that drops what was typed and goes on draws both at once**: `navigate(…, { flushSync: true })`
  (issuing, receiving). The router draws a new address when it has time, so the emptied form is seen
  before the next page (ADR 0003 point 21; `recordDrawings` in `screens/open.ts` tests it). A form that
  stays as it is, its button busy, until the next page comes (a new model) needs none.
- **A page whose numbers are acted on** (what he brought, a correction) waits for its read
  (`isReading`) and draws nothing from an earlier page's copy, nor once that read has failed
  (`useOnlyKept`, with the record's id where one page goes straight to another record; ADR 0094); when its record changes under it, it
  says so (`useOthersChanges`) and never that nothing was saved, since the change may be its own,
  with the answer lost on the line (ADR 0035 point 19).
- **A page with several forms opens one at a time** (`useOneForm`; a work order's move, cancellation,
  credit and correction, 2.9c, ADR 0035 point 20): opening one closes the other, their buttons wait
  while one is saved, and a form opened on a record that has changed since closes. It needs no line
  of saves, unlike a page whose fields are saved side by side (ADR 0042 point 12).
- **A step that cannot be done now says so when it is opened**, with a link to where that is put
  right (a move from a closed order), never after the form is filled in; one that can never be done
  here is not shown (ADR 0036 points 17 and 23).
- **The rate question is one part**, `RateQuestion`, wherever a contractor is given work (issuing,
  moving): nothing chosen at the start, asked again for whoever is picked (ADR 0036 point 21).
- **A count already in a box is selected when the box gets the focus** (`CheckCounts`), so typing
  replaces it.
- **The first field takes the focus** on a page whose purpose is entry (a new model) and in a
  small form opened by a tap; never on a page where the form is one part among others (the new
  user under the users, a name added under a list), where it would scroll past the page's point.
- **When a small form closes**, the focus goes back to the line that opened it (`returnFocus`);
  a dialog gives it back to the button that opened it, also on an iPhone.
- **A date starts on today**, except one that is almost always in the past, where a forgotten
  today costs (a worker's start date starts empty, ADR 0025).
- **A choice is remembered only where it repeats**, and only while the page is open: the start
  date of the last new rate on a model's page, the days of the last work order issued (2.9). Nothing is written to the browser's storage for
  it.
- **When to ask first** (`ConfirmDialog`): only for a step that takes away what its person cannot
  bring back from the panel himself. A switch is undone by switching back and asks nothing; a
  button that says what it makes asks nothing. A question on every step is pressed through
  unread, and then protects nothing when it matters (ADR 0030).
- **A short confirmation is a `toast()`**, never a line left in the page. A refusal is never a
  toast: it stays beside its field (`FieldError`) or at the end of the form (`Notice`) until it
  is put right.
- The login page and the page shown after a crash are the two pages outside the frame; they keep
  their own centred layout and do not use `PageHeader`.

## The contractors' app

`web/contractor` (10.4b, ADR 0049) is built with the same colours and the same shared parts; these
rules are added for it, because its people are not the office's:
- **The phone first.** A contractor reads it on his phone, often on mobile data, with no training.
  One narrow column (`max-w-lg`), also on a wider screen, where the panel designs for the desktop
  first. No menu: the home is the app, and its other screens open from it (10.4c).
- **It speaks to him** («طلب شما از کارگاه», «کار پیش شما»), in its own words file
  (`web/contractor/src/shared/i18n/fa.ts`); the words both apps say alike (the login's steps, «ریال»)
  are the shared ones.
- **Few, large parts.** The one amount a screen is about is `Money` with `hero`; a state has its
  word as well as its colour («دیر شده», `StatusBadge` `warning`), as in the panel.
- **What he reads is his own:** nothing names another contractor, and nothing read for him stays in
  memory once he is signed out (a phone may be shared).
- **A row of a list is one link** to its page, the whole row as tall as a thumb needs, its title in
  the link's colour (`WorkOrderItem`); a link on a line of its own is at least 44 px tall
  (`thumbLink`). No button per row (ADR 0050).
- **«بازگشت» at the top of every page but the home** (`BackLink`) goes back where he came from, as
  the phone's back does; a page opened from outside the app goes to the page above it. A page opens
  at its top, and the one he goes back to where he left it (`ScrollRestoration`, ADR 0050).
- **An amount in a list has no minus** (ADR 0051): the row's name says which way it goes («پرداخت»,
  «برگشت …») and the balance after it what it did; a balance he owes carries «بدهی». A row that is
  not an entry, such as a settlement among the account's entries, stands on the `subtle` ground with
  no amount where an entry has one. A row that is one link uses `rowLink`.
- **Its pictures** are taken at phone and desktop width like the panel's, from `web/contractor`
  (`npm run screens`), with its login's behaviour in `screens/login.spec.ts` and going between its
  pages in `screens/work.spec.ts` and `screens/account.spec.ts`.

## Checking a change

- `npm test` (from `web/`) runs the colour check with the other tests.
- `npm run screens` (in `web/panel`, and in `web/contractor` for the app) compares the main pages
  with their pictures, one changed pixel failing (ADR 0028). A change that should look the same must leave every picture as it is. A change
  meant to show is taken with `npm run screens:update`, looked at, and committed with its
  pictures. The pictures show neither the pointer nor the keyboard's focus.
- What only a browser shows (the focus, the keyboard, an overlay opening and closing) is tested in
  `screens/*.spec.ts` with Playwright, in the same image and against the same sample API
  (`screens/overlays.spec.ts`, ADR 0030; `screens/keyboard.spec.ts`, ADR 0031;
  `screens/table.spec.ts`, ADR 0032; `screens/orders.spec.ts`, the picker and the orders, ADR
  0034; `screens/issue.spec.ts`, issuing work, ADR 0003; `screens/receive.spec.ts`, receiving it and a work
  order's page, ADR 0035; `screens/store-page.spec.ts`, the photos of the store's first page, ADR 0087;
  `screens/store-notes.spec.ts`, the texts under every bag, ADR 0095;
  `screens/post-charge.spec.ts`, what the post costs a buyer, ADR 0100;
  `screens/materials.spec.ts`, a new material and its own page, and `screens/stock.spec.ts`, what was bought and counted of it, ADR 0004;
  `screens/money.spec.ts`, the workshop's own bank accounts and cash, ADR 0093, what its money goes on, what each month cost and what of every month is not recorded, ADR 0096;
  `screens/line.spec.ts`, a lost line, where a new page whose numbers are acted on adds its address, ADR 0094;
  `screens/work-order.spec.ts`, moving, cancelling and credits on it, ADR 0036
  and ADR 0041; `screens/slip.spec.ts`, the printed slip, ADR 0003; `screens/account.spec.ts`, a
  contractor's account, ADR 0039; `screens/statement.spec.ts`, the printed statement and receipt, ADR
  0040; `screens/reports.spec.ts`, the reports' tabs and the home page's late work orders, ADR 0043);
  `npm run screens` runs them with the pictures. A list's rows
  are in the page twice (the table and the cards): find one by its role, or filter its text on
  the visible copy. A new entry form gets a keyboard test: its fields reached by Enter,
  nothing sent before the Enter on its button. Logic without a page stays in Vitest.
