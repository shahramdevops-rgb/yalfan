# ADR 0003 — Rates copied onto the document; work orders issued

- Status: accepted
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.2 (the number was kept for this decision in ARCHITECTURE.md 14); the
  screens (points 13 to 22) in 2.9, the printed slip (points 23 to 27) in 2.9d, giving work out from an
  order's page (points 28 to 34) in 2.12b
- Builds on: ADR 0021 and ADR 0033 (the rate card per outside part), ADR 0034 (production orders,
  the revision, "started" read from the work orders), the developer's answers of 1405/09/08
  (`docs/design/flows.md`, ROADMAP Phase 2, third round)
- Completed by: ADR 0036 (task 2.3b), which builds questions 1 and 2 and point 9's pieces taken
  back: moving work and cancelling a mistaken work order

## Context

A contractor is paid *accepted pieces × rate* (ARCHITECTURE.md 7.1). The rate card changes: a
raise from a later day, or a mistyped rate corrected by an entry with the same start date (ADR
0021). The roadmap's check for 2.2: changing the rate card afterwards does not change an issued
work order. The same rule will hold for material cost (Phase 6) and selling prices (Phase 8).

Decided before the plan (1405/09/08): one part of the model per work order and one count for all
its colours; an inside part or an outside part with no rate is refused; the return is typed as a
number of days; the rate is the model's for the part or another one for this work order only,
asked when the contractor is chosen, with the rates given before for that part shown.

The plan of 2.2 was accepted on 1405/09/08 with its five questions answered as proposed (the
developer's word: what he leaves unanswered takes the proposal):

1. **Rework pieces taken back to move to someone else** lose their rework mark on the old work
   order, the first contractor is paid nothing for them, and the second sews or fixes them at his
   own work order's rate, because the first did not bring them back right and each work order's
   money is counted at its own rate. Built with moving work (2.3b).
2. **A mistaken work order** (wrong count, contractor or rate) is never edited. While none of its
   pieces has come back, it is cancelled («باطل»): every piece is taken back, unpaid, and it stays
   visible as cancelled; the right one is then issued. Built with moving work (2.3b), because it is
   the same "take pieces back" step.
3. **A contractor who has not ticked the part's kind of work is refused**, because the stages on
   his profile then say what he does and the page offers only those; the fix is one tick there.
4. **A deactivated model or kind of work does not refuse** a work order from an open order: its
   pieces are already cut, and switching either off stops new work, not work under way.
5. **Every staff role may give another rate**, because every staff role may already change the
   rate card itself (ADR 0021); the audit records who issued it.

## Decision

### The rule

1. **A document copies the rate or price it is issued at, as an amount on its own row.** Nothing
   reads the rate card or a price list again to work out what an issued document pays or costs.
   The card stays the place where a rate is written; the document is the place where it was used.

### What a work order stores

```
work_orders  id, number (unique, sequence work_order_numbers, from 1),
             production_order_id, part_id, contractor_id     (RESTRICT)
             quantity (> 0), rate + rate_currency (> 0),
             model_rate + model_rate_currency (> 0),
             issued_at, due_on (date), revision (> 0)
```

2. **Two amounts are copied**: `rate`, what each accepted piece is paid, and `model_rate`, the
   model's rate for the part on the day of issue. Another rate is then read as such (the two
   differ) without reading the card again, which could not answer reliably: an entry entered
   later with the same start date changes what the card says for that day. A model's rate chosen
   on purpose as "another rate" with the same amount reads as the model's rate, which is what it is.
3. **What a work order was issued with never changes.** In the Domain every such property is
   init-only and no method changes one. In the database a trigger
   (`reject_issued_work_order_change`) refuses an UPDATE of the number, order, part, contractor,
   quantity, both rates and the time of issue, and any DELETE or TRUNCATE: the copied rate is the
   point of the copy, so it is kept even from a bug or a hand-written query, as the rate card is
   (ADR 0021). The revision (2.3) and the due date may still be updated. A mistaken work order is
   cancelled, not edited (question 2).
4. **Numbers from 1**, from their own sequence, taken after every check that reads the database,
   as for production orders: the number is always written after «برگه‌ی», so it does not read as
   a quantity. A refused issue may use up a number; harmless for a label.
5. **The work order carries its own revision** from 1 (ADR 0034 point 14), raised by its later
   changes (deliveries, 2.3); nothing in 2.2 raises it.

### Issuing

6. **Issued today, at the rate in force today** (the workshop's day, from `IClock`). The work order
   is issued the moment the contractor takes the work; work orders still out on paper on the day
   the system starts are issued that day, with "another rate" for an amount that differs.
7. **The page sends the rate it agreed**: `rateKind` (`model` or `other`) and `rate` in Rial. For
   `model` the amount must still be the model's rate today, or the issue is refused with
   `production.rate_changed` (409) and the page shows the rate again, so a rate corrected while the
   page was open is never paid unseen (Q.13). For `other` any amount above zero is taken.
8. **What is checked**: the order exists and is open; the part is one of the order's model's,
   outside, switched on and has a rate today (`production.part_rate_missing` otherwise, whose
   message points to the model's page); the contractor exists, is active and does the part's kind
   of work; at least one piece and no more than are left; a due date not before today. The
   contractor is checked by the use case (another module's row); the rest by
   `ProductionOrder.IssueWork`.
9. **The pieces left of a part** are the order's pieces less those on its work orders for that
   part. Every part is sewn on every piece, so each part has the order's whole count to give out
   (as on the prototype). Pieces taken back (2.3b) will be added back.
10. **Issuing raises the production order's revision.** The rules that span the order and its
    work orders, no more pieces given out than ordered and a started order's bags unchanged, are
    kept by the order's row: two issues, or an issue and a change of the bags, at the same moment
    both name the same revision in their UPDATE, so only the first is saved and the other answers
    `production.order_changed`. Why not a row lock: it would need SQL the Application layer cannot
    write, while the revision is already the order's guard (ADR 0034 point 11). A page of the order
    left open is then stale after an issue, which is right: the order became started. The audit
    writes nothing for a change of the revision alone.
11. **A started order keeps its bags** (`production.order_started`); only its due date may change,
    because a moved deadline changes no count. "Started" is any work order issued from it, read
    each time (`isStarted` in the order's details), never stored.
    *Changed by ADR 0080 (2.12):* an order has no due date, so nothing of a started order's pieces changes.

### The rates given before

12. **Read from the work orders, not from a second rate card**: for one part, the last work order
    to the chosen contractor and the last one to each other contractor, on any order of the model,
    newest first. A part is given to a few contractors over the years, so its work orders are read
    whole and the last of each picked in memory.

### The API (every staff role, like the rest of Production)

```
POST /panel/production/work-orders            { productionOrderId, partId, contractorId,
                                                quantity, dueOn, rateKind, rate }
GET  /panel/production/work-orders/{id}
GET  /panel/production/orders/{id}/issuing?partId=&contractorId=
       → { piecesLeft, modelRate { amount, startsOn } | null,
           lastToContractor | null, lastToOthers [] }
```

A work order is answered with its number, revision, order, model, part, contractor, quantity,
`rate`, `modelRate`, `issuedAt` and `dueOn`. New codes: `production.work_order_not_found`,
`production.contractor_not_found`, `production.contractor_inactive`,
`production.contractor_stage_missing`, `production.part_rate_missing`, `production.rate_changed`
(409), `production.work_quantity_invalid`, `production.quantity_over_remaining`,
`production.order_started`; and the module's `order_not_found`, `order_closed`, `order_changed`,
`part_not_found`, `part_inside`, `part_inactive`, `rate_not_positive`, `due_date_past`.

### The screens (task 2.9, 1405/09/11)

Task 2.9 was split before building into 2.9 (issuing), 2.9b (the work order's page and
receiving), 2.9c (moving, cancelling and credits) and 2.9d (printing the slip), because it held
seven pieces of work and the messages of more than twenty codes. The plan of 2.9 was accepted
with its eight proposals as written («میتونی ادامه بدی»), with the answer to O.4: the office
printer takes A4 and A5, no receipt roll.

13. **The five steps the owner chose in 2.0** (`docs/design/flows.md`): «به چه کسی؟», «چه کاری؟»,
    «چند تا و چند روز؟», «با چه نرخی؟», «بررسی و صدور», at `/work-orders/new`, with «صدور کار» in the
    sidebar under the orders, because giving work out is the day's other half and should be one
    tap from anywhere.
14. **The choices so far are in the address** (`?contractor=…&order=…&part=…&step=rate|check`), so
    the browser's back button goes back one step and a reload keeps them. What is typed (the count,
    the days, the rate) lives in the page only: a reload of a later step lands on the count, so
    nothing is ever issued from an address alone. After an issue the typed count and rate are
    dropped, so the back button cannot issue the same work order twice by accident; the days are
    kept and offered again on the next one while the page is open (ADR 0031, "a choice is
    remembered only where it repeats"). Considered: steps in the page's state only, where the
    back button leaves the page and loses every step.
15. **Step 1 is the shared `SearchPicker`** over the active contractors, searched on the server,
    each with his kinds of work under his name, because there are about forty and a few letters
    find one, as a model on a new order. The prototype's list of buttons was drawn for a phone with
    three sample contractors.
16. **Step 2 lists his jobs** from a new read, oldest order first and each order's parts in the
    model's order, because the oldest order is most often the most pressing and its due date is
    optional. A part with no rate today is listed greyed, «نرخ ندارد», opens nothing and links to
    its model's page, as drawn, so the operator learns why it cannot be given instead of not seeing
    it. Under the jobs, his work still out, late and rework said in words, and the rework he owes
    above them (as drawn). The focus goes to the first job, so Enter picks it.
    *Changed by ADR 0080:* an order has no due date, so a job shows none.
17. **Step 3: the count is typed and starts empty**, with «همه‌ی … تکه» beside it, because the
    operator types from the paper on the numpad and a count filled in for him would be issued by an
    Enter pressed from habit. The days are required (1 to 365), the day they fall on said under
    them.
18. **Step 4: neither rate is chosen at the start** (as drawn), because the decision of 1405/09/08
    is that the manager is asked. The model's rate today and the rates given before (point 12) are
    shown above the question; another rate warns when it is five times the model's or a fifth of
    it, as a rate typed on the model's page does (ADR 0031).
19. **Step 5 puts the focus on the summary, not the button**, so a second Enter pressed on the step
    before does not issue unread; the button says what it does («صدور برگه: ۶۰ تکه به علی»). It
    shows what the work order pays if every piece comes back good, multiplied as whole numbers so a
    large amount is never rounded.
20. **A refusal takes the operator back to the step whose choice no longer holds**, with that
    step's reads loaded again: a rate changed to the rate, with no rate chosen; too many pieces, or a
    day already past, to the count; a closed order, a part switched off or without a rate, a kind of
    work no longer ticked or a contractor switched off to the jobs; an unknown contractor to the
    first step. Two issues from one order at the same instant (`order_changed`, which the page did
    not cause) stay on the last step, with the pieces left read again.
21. **After the issue, a page that says so**: the work order's number, what went to whom and by
    when, «کار دیگر برای …» (his jobs, where the focus goes) and «نفر دیگر». It does not say that
    the manager is told of a late one, because the late list comes with 2.11; printing joined it in
    2.9d (point 24). It is the next thing drawn after the issue button (1405/10/04, task 2.12e): the
    address is changed with `flushSync`, as receiving does, in one drawing with the typed terms
    dropped (point 14). Left to the router's own time, the count's step was drawn before it, empty
    and with the focus, as if nothing had been issued.
22. **A started order's bags are read only on its page** (point 11), as a closed order's, and only
    its due date is typed, sent with the bags as they are through the page's one line of saves
    (ADR 0042 points 12 and 13).
    *Changed by ADR 0080:* read only whole, with nothing to save.

### On paper (task 2.9d, 1405/09/12)

The developer's answer to the plan: the workshop keeps no signed copy of a slip and may never print
one, but the printing stays in the panel because it may be of use. The plan's other proposals were
not answered, so they are taken as written; what this answer changed is said below.

23. **«چاپ برگه» prints the slip through the browser's own print dialog**, from the page that says the
    work order was issued and from its own page. No package, no PDF made on the server, no route and
    no migration: the work order's answer already holds all of it, and a second copy is a number in
    that dialog. Nothing records a print, since nothing depends on it.
24. **Printing is optional, so it never stands in the way**: it never opens by itself, its button is a
    quiet one after the others, and after an issue the focus stays on «کار دیگر برای …». The plan had
    put it first with the focus, as the next step of every issue; with a slip that may never be
    printed that would be a keypress lost on each one.
25. **A slip is printed only while pieces of it are out**, exactly when they may be moved: a paper for
    a work order cancelled, settled, all back or all moved would say what no longer holds. When some
    were moved it says how many were taken back and how many are still to come, so the paper and the
    page agree.
26. **On the paper**: the workshop's name, the number (large, since receiving finds it by it), the
    contractor, the part and model, the order, the count with the rule of colours, both days, and his
    rate with its Toman words, with no total, which depends on what comes back good. **Never** the
    model's rate, which would tell him that his differs, nor his account, IBAN or mobile. No place to
    sign and no empty rows for deliveries: no signed copy is kept, and a hand-written count would be a
    second book beside the panel's. The logo waits for its files (O.12b).
27. **A5 upright**, about ten lines, named in the stylesheet so the next document (2.10) brings its
    own paper. `PrintSheet` (`docs/design/UI.md`) stands beside the panel's root and is printed alone;
    its margin is its own padding, because in a page margin the browser may print the panel's address
    and the day. Any other page prints without the sidebar, the header and the short messages.

The two reads, for every staff role, with no amount, IBAN or account in either:

```
GET /panel/production/contractors/{id}/jobs
       → { contractor { id, fullName, isActive },
           jobs [ { order { id, number, dueOn }, product, part, piecesLeft, hasRate } ] }
GET /panel/production/contractors/{id}/open-work-orders
       → { contractor, workOrders [ { id, number, productionOrder, product, part, quantity,
                                      outstanding, reworkOutstanding, dueOn, isLate } ] }
```

A job is what issuing would accept: an open order, an outside part switched on, a kind of work he
has ticked, pieces left, as the Domain counts them. A deactivated model or kind of work does not
hide one (question 4). An open work order is one not cancelled and not settled with pieces still
with him, rework included, the one due first at the top; late is `WorkOrder.IsLateOn`, the one
rule the order's progress also reads (ADR 0042). An unknown contractor answers
`production.contractor_not_found` (404). 2.9b picks the work brought back from the second read, which also
lists what is all back and not settled (ADR 0035 point 15); each open work order there opens its page.

### From an order's page (task 2.12b, 1405/10/03)

The developer, trying the panel as the workshop would, opened an order and could not find how to give its
work out («هنوز نمیدونم چجوری باید یه کار رو سفارش بدم و تحویل کنترات کار ها بدم»): the order's page showed
the pieces left of each part, and work was given out from another page that starts from the contractor.
The owner's choice of 2.0 stays (the five steps from «صدور کار», variant c, over issuing from the order's
page, variant a): this is a second way into the same steps, not that variant's form. The plan was accepted
as written, its six points («شروع کن»).

28. **Beside each part that can be given out, «دادن به کنتراتی»**, on the order's page, opens the same steps
    with the job already known, at `/orders/{id}/give?part=…`, under the order's own address, so the menu
    stays on «سفارش‌ها» and the first step goes back to the order. One page holds both ways (`IssuePage`,
    its `way`), because a second form would be a second place for the rules of the count and the rate.
29. **It is offered only where the API would accept it**: the order open, the part switched on, pieces left
    (`giveProblem`). A part with no rate today shows «نوشتن نرخ» in its place, a link to the model's page,
    where a rate is written with its start date and its history. Whether it has one is read from the rate
    card, which a new rate already refreshes, not added to the order's answer, which it does not; a card
    that did not load hides nothing, since the rate step reads the part's rate again.
30. **While pieces are typed on the order and not saved, «اول تعداد را ذخیره کنید» stands in place of the
    links**: the first work order freezes the order's pieces (point 11), so giving work out then would keep
    the old number and lose the one typed.
31. **Four steps, not five**: «چه کاری؟» is not asked. The first offers only the active contractors who do
    the part's kind of work, searched on the server as for a move (ADR 0036), under the part and its pieces
    left. When nobody ticked it, it says where it is ticked.
32. **His work still out and the rework he owes are said on the count's step**, as «چه کاری؟» says them in
    the other way: whoever is given work should be seen to be late before he is given more.
33. **A refusal of the job goes to the first step**, there being no step of jobs. It reads the order again
    and says why nothing can be given (the order closed, the part switched off or all given), or offers
    someone else; a rate missing since is said by the rate step.
34. **After the issue the main button, with the focus, is the way back to the order**, because its next part
    is most often given next; «کار دیگر برای …» and «چاپ برگه» stay beside it. The rules of the last step are
    the same: nothing is issued by an address, nor by an Enter pressed from habit. The days are not offered
    again on the order's next part: point 14 keeps them while the page is open, and going back to the order
    leaves it.

## Consequences

- The screens of issuing (2.9) build on these three routes and the two reads above. The order's
  page shows a started order's bags read only from 2.9 on.
- The work order's page, receiving, moving, cancelling and credits follow in 2.9b and 2.9c, the slip in
  2.9d (points 23 to 27).
- Pay lines (2.5) multiply the accepted pieces by the work order's `rate`, never by the card.
- Moving work and cancelling a mistaken work order (2.3b) record pieces taken back on their own
  rows; the pieces left (point 9) then add them back.
- Material cost (Phase 6) and selling prices on sales orders (Phase 8) follow point 1.
