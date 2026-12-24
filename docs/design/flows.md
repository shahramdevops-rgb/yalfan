# The three daily flows of Phase 2: prototypes and the owner's choice

Task 2.0 (docs/ROADMAP.md). Before any Phase 2 screen is built, the three daily flows were drawn
as clickable prototypes in two or three variants each and shown to the owner, because changing a
drawing takes minutes and changing a built screen takes hours. Built 1405/09/07; **the owner
chose on 1405/09/08**, and the developer answered the questions the same day. The page now holds
only the chosen variants, changed by those answers. Tasks 2.2, 2.3, 2.9 and 2.10 build from it.

## The file

`docs/design/prototypes/flows.html`: one self-contained page with the three chosen flows.
- **One file, no network request** (the font is embedded): it is sent to the owner's phone in a
  messenger and opens offline, with no server.
- **Outside the panel's code**, because the roadmap says "before any code", and a mock-up inside
  the panel would need tests, screenshots and a review for something that is thrown away.
- **The panel's own look**: the colour roles and values of `web/panel/src/index.css`, the sizes of
  `docs/design/UI.md`, Vazirmatn, right to left, every amount in Rial with its Toman words under
  it. The owner then judges the flow, not a different look.
- **Shared made-up data**: a slip issued in the first flow is received in the second and credited
  in the third, so a whole day of the workshop can be shown. Nothing is saved; «از نو» starts
  over. Every name and number is made up.
- **It starts almost empty** (the developer, 1405/09/07, so the owner is not lost in it): only
  three production orders whose pieces are all cut, numbered 1 to 3; no slip, payment, debt or
  settlement yet. Each model has its own parts, after the developer's school backpack
  (1405/09/08): the outer body is sewn outside; ironing, the hardware and its fitting, and packing
  are done inside and have no rate. Outside parts have round rates between 50,000 and 100,000
  Toman. The city backpack's back pocket has no rate, so its refusal can be shown. Every
  contractor has an IBAN, so the no-IBAN refusal is in the page but no sample contractor shows
  it.
- The dark bar at the top belongs to the prototype, not to the panel: it switches the flow and
  the phone frame («نمای گوشی» on a desktop), and in flow 3 the contractor. Every flow opens on
  the desktop, because the work is done mostly on a computer and the phone is for checking
  (`docs/design/UI.md`, "Who it is for"); «نمای گوشی» shows how it reads on a phone.

To change it: edit the HTML. The font block at the end is one long line; do not read the whole
file into a session. The rejected variants are in git: the last commit that has them is
`cd43c4c`.

## The choice

| Flow | Chosen | Why |
|---|---|---|
| Issuing work | **c**, step by step: who, which job, how many and how many days, which rate, check and issue | The owner's choice. Done mostly on a computer, like every screen; the variant's first label «روی گوشی» was not the reason (corrected 1405/09/08) |
| Receiving and checking | **a**, three counters (good, back for rework, rejected) | The owner's choice: "it has every part"; each count is said, nothing is assumed good |
| Account and settlement | **b**, the summary first, the unsettled slips ticked, the full ledger folded | The owner's choice; the balance and what can be settled are read at a glance |

Rejected: issuing from the production order's page (a) and a form typed from the paper slip (b);
receiving as "all good unless said" (b) and in two steps, office then checker (c); the account
as the paper notebook with a running balance (a).

Since 2.12b (1405/10/03) the steps of variant c also open from a production order's page, beside the part
to give out, because the developer looked for them there; the form of variant a is still not built (ADR 0003
points 28 to 34).

## The answers (the developer, 1405/09/08)

Issuing:
- **One slip carries one part of one model for any mix of colours, counted as one number.** If
  a contractor takes 100 pieces of mixed colours, he must bring 100 back; colours are not
  counted. So no slip per colour, and the production order's progress (2.8) counts pieces, not
  colours.
- **The days are a number the operator types** (no «۳ روز، یک هفته…» buttons). A slip not back by
  then tells the manager: first a list in the panel, then an SMS once the service line exists
  (O.11, 10.5), because an in-panel notice needs no outside service and an SMS needs that line.
- **Each model has its own parts** (قسمت), and a model's sewing may be split into several parts
  with their own rates; part names are not shared (a handle is in many models, a back pocket in
  some). Each part is done outside or inside the workshop. Ironing, the hardware and its fitting,
  and packing are done inside, have no rate and get no slip. Different parts of one bag may go
  to different contractors; their work does not overlap. Built in task 2.0b (ADR 0033); the rates
  per part, on each outside part's row, in 2.0c.
- **A part done outside with no rate refuses the slip**, and says that the rate is written on the
  model's page, because the rate is copied onto the slip on the day it is issued.
- **Contractors are not all paid the same.** When a contractor is chosen, the manager is asked:
  the model's rate for this part, or another rate. Another rate is for **this slip only** for now;
  better rules may come once the workshop's way is known better. The step shows the rate given
  last time for this part to this contractor and to the others, read from the slips, because the
  developer wants to know what was given before.
- **In-house workers get no slips for now.** They are paid a day wage, from attendance (Phase 4
  and 5). The developer says when this changes.
- Moving work to someone else stays one step (not answered, so as drawn), and asks the rate
  question for the new contractor.

Receiving:
- **The work is checked the moment it arrives**, by the manager or the office operator; no
  separate checker login is built.
- **A piece that cannot be fixed is not paid, and the manager may also deduct for it**, as a
  separate entry with its reason in the account, or not, as he decides.
- **One count per slip, not per colour or size** (see issuing; the sizes since 2.12, ADR 0080 point 6).

Account:
- Variant b. Not answered, so as drawn: any set of finished slips is ticked and settled, so both
  "all at once" and "slip by slip" work; the bank's reference is optional on a payment. Built so in
  2.10 and 2.10b, with one change: a question before settling, since nobody takes a settlement
  back (ADR 0040 point 25).

## Found while building

- **The Toman words under every amount** (ADR 0024) make a long statement on a phone about twice
  as tall: each ledger row has two amounts, each with its words. Worth showing the owner on the
  phone before 2.10; the rule itself is not changed here. Built so in 2.10, the ledger folded until it
  is asked for; still to be shown to him.
- **A slip cannot be settled while any of its pieces are out**, rework included, because a settled
  slip cannot change and the repaired pieces would still have to be paid on it. So a contractor
  with one piece out for rework waits for that whole slip.
- **Rework pieces taken back to move to someone else** lose their rework mark on the old slip; the
  new contractor fixes or sews them at his own slip's rate. Asked in the plan of 2.2 and taken as
  drawn (1405/09/08, ADR 0003): the first contractor is paid nothing for them. Built in 2.3b.
