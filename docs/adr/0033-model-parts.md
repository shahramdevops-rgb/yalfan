# ADR 0033 — Each model's own parts, done outside or inside the workshop

- Status: accepted; the rates per part are added by task 2.0c
- Date: 2026-11-29 (1405/09/08)
- Written in: roadmap task 2.0b
- Replaces: in ADR 0018, "no route per model" and "a part of a job is one more stage"

## Context

ADR 0018 made the stages one shared list with no route per model, and said that a part of a job
given out on its own ("sewing the handles") would be one more stage. ADR 0021 put the piece rates
on model × stage. On 1405/09/08, with the owner's choice of the three daily flows (task 2.0,
`docs/design/flows.md`), the developer answered otherwise (ROADMAP Phase 2, third round):

- **Each model has its own parts** (قسمت), and a model's sewing may be split into several parts
  with their own rates. Part names are not shared between models: a handle is in many, a back
  pocket in some.
- **Each part is done outside or inside the workshop.** Ironing, the hardware and its fitting,
  and packing are done inside, have no rate and get no work order. Different parts of one bag may
  go to different contractors; their work does not overlap.
- An outside part with no rate refuses a work order (2.2). Cutting and every inside part get no
  work order at all.

The plan for 2.0b was split before building into 2.0b (the parts) and 2.0c (the rates per part),
because together they were the size of 1.6.2 and 1.6.3 together. The developer answered the
plan the same day:

- **Almost every bag has ironing, the hardware and its fitting, and packing**, so every model
  starts with them.
- **Inside work is never moved to a contractor, nor the other way**: "anyone in the workshop may
  do it, and doing that would make the system busy and complicated for nothing".
- The proposals he left unanswered were taken as written: each outside part names one of the
  shared stages as its kind of work; the order is for reading only; the rates entered per stage
  so far (test data on his machine only) are dropped in 2.0c.

## Decision

### What is stored

```
ProductPart: model, name, place (Outside | Inside), stage (outside only), position, active
```

- **In the Production module, not the catalog**: a part exists for production and its rates,
  and the store never shows it. The catalog's model knows nothing of it; a new model asks
  Production's own rule for its first parts (ARCHITECTURE.md 5).
- **The name is one Persian column**, normalized like a stage's (`PersianText.Normalize`), at
  most 50 characters, because parts are shown only in the Persian panels (ADR 0006 puts only the
  store's text in translation rows).
- **A name is used once among the model's active parts**, whatever their side, also in the
  database (a unique index filtered on `is_active`), because two active parts with one name
  cannot be told apart on a work order. Two models may share a name. A switched-off part's name
  may be used again, so a part added on the wrong side is switched off and added again under the
  same name.
- **The side is chosen when the part is added and never changes** (decided 1405/09/08). There is
  no endpoint and no Domain method that changes it, so nothing has to say what becomes of a
  part's rates or work orders when it moves.
- **An outside part names its kind of work, one of the shared stages; an inside part names
  none**, repeated in the database by a check constraint (`(place = 'Outside') = (stage_id IS NOT
  NULL)`). Why the stage: contractors already tick the stages they do (ADR 0019), so 2.2 offers
  for a part only the contractors who do its stage, and progress can be grouped by stage. Why not
  on an inside part: it gets no contractor, so the field would be typed for nothing. The stage of
  an outside part can be changed, for a wrong choice or a change in the work; only a newly chosen
  stage must be active, as for a contractor's stages (ADR 0022).
- **Every new model starts with three inside parts**, «اتوکاری», «یراق‌آلات و نصب» and
  «بسته‌بندی» (`ProductPart.WorkshopPartNames`), saved with the model and audited. A model
  without one switches it off. The migration `AddProductParts` gave every model already entered
  the same three, so old and new models read the same; being written by the migration, those rows
  have no audit entry, like the seeded stages (ADR 0018).
- **Never deleted, only switched off**, as every list of master data (ADR 0022): rates (2.0c) and
  work orders (2.2) will point at parts. A deactivated model takes no new part; its parts may
  still be renamed, dragged, switched and given another kind of work, as its sizes may (ADR 0023),
  because that makes nothing new of it. At most 30 parts to a model, switched-off ones included,
  to stop a runaway request, not the workshop.
- **Two users adding the same name at the same moment**: the handler's check misses the second,
  the unique index refuses it, and it answers 500 instead of `production.part_name_taken`, as the
  stages' and the catalog's names do today. The data stays right; turning a unique violation into
  its code everywhere is a change of its own (found in the review of 2.0b).

### The order is for reading only

- **No part must be done before another**: the workshop gave no such rule, and the parts of one
  bag are sewn at the same time by different contractors. The order helps the operator read the
  model, and the job step of issuing work (2.2) lists the parts in it.
- **Outside parts first, then inside ones, each side in the order the operator drags**
  (`ProductPart.InOrder`). A part's position counts within its side, so a new outside part lands
  above ironing and packing without being dragged.
- **The new order is sent as the whole list**, as for the stages and the sizes (ADR 0022); one
  that does not name every part of the model exactly once was made from an old copy and is
  refused with `production.part_order_outdated` (409).

### The API (`/panel/production/products/{productId}/parts`, every staff role)

- `GET /`: every part, switched-off ones included, in the order above, each with its side and,
  for an outside part, its stage (with the stage's own active flag).
- `POST /` (name, place, stageId), `PUT /{partId}` (name), `PUT /{partId}/stage` (stageId),
  `PUT /order` (partIds), `POST /{partId}/deactivate`, `POST /{partId}/activate`.
- **Every change answers the model's whole list**, so the page shows it as saved; the panel sends
  the changes of the card one after another (ADR 0025).
- A part is reached only through its own model: another model's part is `production.part_not_found`.
- Error codes: `production.part_not_found`, `production.part_name_taken` (409),
  `production.part_stage_required` and `production.part_stage_not_allowed` (400),
  `production.part_inside` (a stage for an inside part, 422), `production.too_many_parts`,
  `production.part_order_outdated`, and the module's `production.name_required`,
  `production.name_too_long`, `production.product_not_found`, `production.product_inactive`,
  `production.stage_not_found`, `production.stage_inactive`.
- The last save wins (Q.13): a part holds no money or count.

### The screen

- **A «قسمت‌ها» card on the model's page, under the name and above the rates**, where 2.0c puts
  each outside part's rate.
- **Two groups, «بیرون کارگاه» and «داخل کارگاه»**, each saying in a line what it means, each a
  `NameList`: the name edited where it stands, a switch, a handle to drag within the group. An
  outside part shows its kind of work on a line under its name, as a list that saves when another
  stage is picked; `NameList` takes that line as `renderDetail`.
- **One form adds a part**: the side (two chips, outside first, because the three inside parts
  are already there), the kind of work for an outside part, then the name, which Enter adds. As
  `AddNameForm`, the name empties as soon as it is sent and a refused name comes back with its
  message. The side and the kind of work stay as they were, so parts of one kind are added one
  after another. The kind of work starts on that of the model's last active outside part; the
  first one is picked, not guessed from a stage's name.
- The form says that the side cannot be changed later, and what to do when it is wrong.
- The model's change history shows each part added on its side (with its kind of work), renamed,
  switched, given another kind of work, and the parts dragged into a new order as one line.

## Consequences

- ADR 0018's shared stage list stays: a stage is now a kind of work that contractors do and an
  outside part names, and cutting and packing stay in it as the workshop's stages.
- 2.0c moves the piece rates from model × stage to model × part; an inside part takes no rate.
- 2.2 issues one outside part with a rate, offering the contractors who do its stage, and refuses
  an inside part and a part with no rate.
- 2.8 counts the outside parts' work orders; an inside part gets none.
