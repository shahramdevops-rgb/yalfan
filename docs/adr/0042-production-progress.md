# ADR 0042 — Production progress: read with the order from its work orders; the cut and ready counts typed on it

- Status: accepted
- Date: 2026-12-02 (1405/09/11)
- Written in: roadmap task 2.8 (the API); the screen comes with 2.8b
- Builds on: ADR 0033 (each model's parts, outside or inside), ADR 0034 (production orders, the
  order's revision against a stale page), ADR 0035 (deliveries and their counts), ADR 0036 (pieces
  taken back; a work order's share of the order is what it holds), the third round of Phase 2's
  answers (1405/09/08: only what work orders record is counted; in-house sewing is not)

## Context

The roadmap asked, per production order: ordered, at each stage, accepted, finished, with the check
"the '300 ordered, 220 sewn, 180 ready' view comes from one query". Since 1405/09/08 a work order
covers one outside part of a model, its pieces counted as one number for all colours; inside work
(ironing, the hardware and its fitting, packing) and in-house sewing get no work order. So the
system can count the outside parts' work, but not what "finished" means, which the roadmap left
to this plan. Task 2.1 also left the cut count here: one number per order with no worker's name,
because the owner wants to know how many were cut, and cutting is day-wage work whose pay does not
depend on it.

The plan of 2.8 asked one question, what "ready" is, with three options: (a) a number typed on the
order like the cut count, (b) nothing until finished bags enter stock (6.6), (c) no "ready", the
last number being "sewn". It made five proposals: what "sewn" is, each outside part's numbers, the
typed counts' limits, a route of their own, and the progress inside the order's answer; and it
split the screen off as 2.8b. The developer started the task without answering («شروعه»), so, as
in every round before, the recommended option (a) and the five proposals are taken as written.

## Decision

### What is counted

1. **"Sewn" is the bags whose every outside part came back good**: the fewest good pieces over the
   model's outside parts that are switched on. Each bag needs every one of them, and pieces are not
   told apart, so the fewest is how many bags can be finished from what came back. A part switched
   off is no longer given out, so it does not hold the bags back. A model with no outside part
   switched on has no "sewn" (`null`): nothing of it is sewn outside.
2. **Each outside part has its numbers**, listed when it is switched on or has a work order on the
   order that is not cancelled, in the model's order of parts, with its kind of work:
   - `given`: what its work orders hold, given out less taken back (ADR 0036), so a piece moved to
     another contractor is counted once, on the work order that has it;
   - `left`: the order's pieces less `given`, exactly as issuing counts it (`PiecesLeft`);
   - `out`: the pieces still with the contractors, and of them `rework` (sent back to be fixed)
     and `late` (on a work order whose due day has passed, by the workshop's today);
   - `accepted` and `rejected`: what came back good, and what cannot be fixed.

   Always `given = accepted + rejected + out`. Every number is added up from the Domain's own
   counts of each work order (`Given`, `Outstanding`, `ReworkOutstanding`, `Accepted`, `Rejected`),
   the ones the pay (ADR 0038) and the settlement (ADR 0040) read, so progress can never disagree
   with them; nothing is stored. A cancelled work order holds nothing, so it adds nothing and keeps
   no switched-off part on the list. A check taken back is not counted.
3. **Inside parts are not listed**: they have no work order to count. Their work is seen only in
   the ready count.

### What is typed

4. **Two counts on the order, typed from the floor**: `cut_count`, the pieces cut, and
   `ready_count`, the bags ready (ironed, fitted and packed). Each is one number, typed again as the
   work goes on, with no worker's name; `null` means not typed yet, which is not 0. The ready count
   is option (a): the owner sees it from go-live (Phase 3), not only from Phase 6, and it is one
   number that finished bags entering stock (6.6) may replace.
5. **Not capped by the ordered pieces, nor by each other or by "sewn"**: only from 0 to
   `MaxQuantity × MaxLines` (50,000,000), which stops a runaway request. A refusal would make the
   operator type a false number, while the page shows them side by side, so a slip is seen. Nothing
   depends on them: issuing is capped by the ordered pieces (ADR 0003).
6. **They are counts, so a save from a stale page is refused** (Q.13): they are sent with the
   order's revision, refused with `production.order_changed`, and a change raises it; two saves at
   once are kept apart by the revision in the database (ADR 0034 point 10). A save that changes
   nothing keeps the revision. They are audited like every change of the order (ADR 0013), the
   revision left out.
7. **A started order takes them** (no work order depends on them); **a closed order does not**
   (`production.order_closed`): closing says no more change is made to it, and it is opened again
   to be corrected.
8. **A route of their own**, not the bags' change: that one sends the whole list of bags and is
   saved by today's page, which does not send the counts, so a page saving its bags would clear
   them. Both counts go together, as the page shows them; a count left out is cleared. Any staff
   role types them, as any enters the orders from the paper.

### Where it is read

9. **The progress is part of the order's answer** (`progress` in `GET /panel/production/orders/{id}`
   and in every answer that changes the order), so the roadmap's "one query" is the order's read:
   the order's page gets it in one request, with the revision the counts are saved with, and one
   cache entry. "Started" and the progress read the same work orders, loaded once. An order has a
   handful of work orders, so they are read whole and the Domain adds them up, as for "started".

### The API

```
GET /panel/production/orders/{id}          … progress: { ordered, cut, sewn, ready,
                                              parts: [{ part, given, left, out, rework, late,
                                                        accepted, rejected }] }
PUT /panel/production/orders/{id}/counts   { revision, cut, ready }   answers the whole order
```

```
production_orders  + cut_count (integer, null, >= 0), ready_count (integer, null, >= 0)
```

No new error code: a count out of range is a field error (`validation.out_of_range`), the rest
are the order's codes.

### The screen (task 2.8b, 1405/09/11)

The plan of 2.8b made five proposals; the developer took them all as written («درسته شروع کن»).

10. **A progress card on the order's page, under its head and above the bags**: once work is out,
    the page is opened mostly to see how far it is, and the owner looks at it on his phone. Four
    numbers, «سفارش ۳۰۰ · بریده ۳۰۰ · دوخته ۲۲۰ · آماده ۱۸۰» (two by two on a phone), a count not
    typed shown as «—» and offered as «بنویسید», because `null` is not 0. Under them the outside
    parts in a `DataTable`: given, left, with the contractors (and of them «برای تعمیر», and
    «دیرکرد» as a badge, never by colour alone), good and rejected; a switched-off part greyed and
    marked. A sentence says what "sewn" is and that inside work is not counted. A closed order shows
    the same card read only.
    *Changed by ADR 0080 (2.12):* the pieces per size stand in the place of the bags under it.
11. **The cut and ready counts are typed by tapping them**, as a name is: a tap or Enter opens a box,
    Enter or leaving it saves, Escape puts the number back, an emptied box clears the count; the focus
    comes back to the number after Enter or Escape. No button and no form, because the developer
    wants no button where a direct action does the job (1405/09/03). Each save sends both counts, the
    other as the order has it, since one left out is cleared (point 8); a number above 50,000,000 is
    refused beside the box before it is sent.
12. **Bag numbers typed and not saved are never dropped by a count saved on the page.** The bags'
    form is drawn anew whenever the order comes with another revision, so what is typed starts from
    the order as saved; a revision the page's own counts raised is the one exception, because the
    counts change nothing of the bags. The form's key is read from the order itself (the revision,
    or the one the counts took it from), not set after a save: the query tells the page of a new
    answer a moment later, and a form drawn anew before then was drawn from the order as it was (the
    first build did that, and the stale-page test caught it).
13. **Every save of the page goes in one line, from the revision its change was made from moved on
    by the page's own saves** (`revisionToSend`): the counts, the bags and the switch each raise the
    revision, so a count left by pressing «ذخیرهٔ تغییرات» would otherwise make the bags' save, sent at
    the same moment from the same revision, look like someone else's change. A revision raised by
    anyone else is never followed, so that save is still refused as from a stale page (Q.13) and no
    one's change is written over. Considered: sending the latest revision the page holds, which
    after a stale page loaded the order again could write a change over someone else's; and a
    warning before saving the counts while bags are typed, a step with nothing to decide.
14. **On a phone each count carries its word** («۲۲۰ داده‌شده · ۸۰ مانده»): `DataTable` takes a
    column's `cardCell`, and `wrapDetails` lets the card's line wrap instead of being cut, because a
    bare number on a card has no heading to explain it. Zeros are left out of the card's line. No
    totals row: a body and a handle are not the same piece, so their pieces do not add up.

## Consequences

- 2.8b built the screen (points 10 to 14).
- The order list shows no progress yet; adding "sewn" to it means adding up each listed order's
  work orders, asked when a screen needs it.
- 6.6 (finished goods) may replace the typed ready count by the bags entering stock; that task
  says what becomes of the counts typed before.
- In-house sewing is not counted (1405/09/08); if in-house workers ever get work orders (5.2),
  their parts' numbers are added up the same way.
- The overdue list for the manager (2.11) reads the same `late` rule: pieces still out on a work
  order past its due day.
