# ADR 0080 — A production order is a model and a count, per size when it has sizes: no fabric, no colour, no due date

- Status: accepted
- Date: 2026-12-24 (1405/10/03)
- Written in: roadmap task 2.12
- Builds on: ADR 0003 (work orders, their own return day), ADR 0033 (a model's parts), ADR 0034 (production
  orders and the stale save), ADR 0070 (the store's bags made by their photos)
- Changes: ADR 0034 points 1, 4, 5, 6, 16, 18 and 19, ADR 0003 points 11, 16 and 22, ADR 0016's
  variants as what production points at (each marked there)

## Context

The developer tried the panel as the workshop would (1405/09/27) and could not bring an order in and give
its work out («هنوز نمیدونم چجوری باید یه کار رو سفارش بدم و تحویل کنترات کار ها بدم»). An order asked for a
line per bag, fabric × colour × size, and the workshop does not think of an order so: it is a model, how
many, and which size when the model has sizes. Colour does not matter in production («اصلا ما رنگ نداریم»),
the fabric is not wanted on the order either, and the days to bring work back belong to the work given out
(«سفارش که میدیم به کنترات کار موعد تحویل داشته باشه و جای دیگه ای نیاز نیست»). A model with no fabric and
colour entered could not be ordered at all.

Read against the code before the plan: nothing outside the order reads its lines except as a total. The
pieces left of a part, the progress, the work orders, the pay, the reports and the contractors' app all
count the order's whole number (ADR 0003 point 9, ADR 0042), so a line without a fabric and colour changes
no count and no money.

The plan was split into three, each built and reviewed on its own, and accepted as written («موافقم شروع
کن»): **2.12** the order itself (this ADR); **2.12b** giving work out from the order's own page, beside the
part it is for; **2.12c** the fabrics and colours of a model's bags leaving the model's page, and the
colour list deleted.

## Decision

### What is stored

```
production_orders       id, number, product_id, status, revision, opened_at, closed_at, cut_count, ready_count
production_order_lines  id, production_order_id, size_id (null), quantity (> 0),
                        unique (production_order_id, size_id), nulls not distinct
```

1. **A line per size, or one line with no size.** A size stays because it is a different thing to cut and
   sew, and the workshop names it; a fabric and a colour are not. A model without sizes has exactly one
   number. The database keeps one line without a size too (`NULLS NOT DISTINCT`), or two saves could write
   it twice.
2. **No fabric, and no place to note one.** The proposal, taken: a field that is filled in sometimes is
   read as if it always were, and nothing counts by it. When materials come (Phase 6), the need is asked
   there, from what the workshop then does.
3. **No due date on an order, and so no «دیرکرد»** (ADR 0034 points 4, 16 and 19). What can be late is a
   work order: it keeps its return day, its late messages and its place in the reports and on the home page
   (ADR 0043, ADR 0057). One date in one place cannot disagree with another. The dates typed so far were
   test data and go with the column.
4. **The sizes are checked when they are new to the order** (ADR 0034 point 5's rule, kept): one of the
   model's (`production.size_not_found`), the model switched on (`production.product_inactive`), and a
   number with no size refused once the model has sizes (`production.size_required`). A line already on the
   order stays, so an order opened before its model got sizes can still be saved, lowered or moved to the
   sizes; the page gives those pieces a box of their own, «بدون سایز».
5. **After work is given out, nothing of an order's pieces changes** (`production.order_started`, ADR 0003
   point 11), as before; with no due date there is nothing else to change either, so the page shows them
   read only, with no save button. A save of the same pieces is accepted and changes nothing.
6. **A work order still says one number, not one per size** (the plan's question, answered with its
   proposal): a part's rate is the same in every size, and the contractor is told the sizes by the pieces he
   is handed. The note on the slip, on giving out, on receiving and in the contractors' app
   («رنگ‌ها جدا شمرده نمی‌شوند») stays as it is: still true, and the bags he is handed still have colours. Whether it
   should name the sizes too is asked with 2.12c.
   *Changed by ADR 0082 (2.12c):* it does, «رنگ‌ها و سایزها جدا شمرده نمی‌شوند».

### The rows already entered

7. **The migration merges an order's lines of one size into one**, their numbers added, so an order's total,
   what is left of its parts and its progress stay as they were. One row of each size is kept; the
   audit's old entries stay as they were written.
8. **It cannot be rolled back once an order has lines**, and says so: which fabrics and colours a number was
   made of is not stored any more, and inventing them would be worse than stopping. Going back is the
   backup's work (ADR 0045).

### The screens

9. **A new order asks two things**: the model, and «چند تا؟». Picking the model moves on to the number, and
   Enter from there to the button, so an order is entered from the keyboard in three moves. A model with
   sizes has a box per size in a column, empty meaning not ordered, with the sum under them; one number has
   no sum, being its own.
10. **The order's page** shows the same boxes until work is given out, then the numbers alone. The orders'
    list shows the number, the model and the pieces; the jobs offered when work is given out no longer show
    the order's due date.

## Consequences

- A model needs no fabric or colour to be ordered: its name and its outside parts' rates are enough.
- `product_variants` is read by nothing in production from here on, and by the store only where 11.4i left
  it; 2.12c removes what is left from the model's page, with the colour list. *Done, ADR 0082.*
- Finished goods (6.6) were to enter stock per SKU, a fabric × colour × size. An order no longer knows them,
  so the finished pieces are to be counted by the store's bag (made by its photos, ADR 0070) and its size,
  typed when they are ready. Settled in 6.6's plan, noted there.
- Materials (6.4) per colour have no colour to read from an order; asked in that task.
- `variantId` and `dueOn` leave the orders' API. The panel is its only reader and is released with it.
