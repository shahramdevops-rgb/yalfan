# Yalfan — Architecture

Status: **proposed** on 1405/08/24 (2026-11-15). Only the solution skeleton, the database wiring,
the common building blocks, the request pipeline, staff login and the audit exist (tasks 0.1 to
0.6; ADRs 0001, 0002, 0005, 0011, 0012, 0013). Every decision here becomes an ADR in `docs/adr/` when the phase that needs it
starts; until then it can still change.

## 1. What the system is

Yalfan is a bag workshop in Hamedan: about 20 workers inside the workshop and about 40 outside
contractors paid by the piece. Today everything is on paper.

The system is one product with three faces:

| Face | Who uses it | Language | Purpose |
|---|---|---|---|
| **Panel** | Owner, workshop manager, one office operator | Persian only | Production, contractors, workers, attendance, stock, money, reports |
| **Contractor panel** | The 40 contractors, on their phones | Persian only | Their own work orders, deliveries and balance. Nothing else |
| **Store** | Retail buyers, wholesale buyers, foreign buyers | Persian, Arabic, English | Catalog, retail orders, wholesale orders, custom production requests |

The one goal everything serves: at any moment the owner knows what was made, who made it, what it
cost, what was sold, and what profit is left.

### Out of scope (decided)
- **Official accounting and tax** (Moadian, legal ledgers). The workshop issues no official
  invoices. The panel is the only system; Holoo is not used and not integrated.
- **International online payment.** Sanctions make it impossible. Foreign buyers request a
  proforma invoice and settle outside the site.
- **Native mobile apps.** Phones use the web panels (installable PWA).
- **The old Django site.** Its code, data and photos are dropped. Both old domains have lapsed.

## 2. Style

Modular monolith, Clean Architecture, organized by feature inside each layer. Same shape as the
Gym Management project, so its patterns and lessons carry over.

```
Api  →  Application  →  Domain
          ↑
    Infrastructure (implements Application interfaces)
```

One deployable backend, one PostgreSQL database. No microservices: one developer, about 60 staff
users and a small store do not need them, and a monolith keeps money and stock in one transaction.

## 3. The whole picture

```
 Panel (React SPA, fa)          Contractor panel (React PWA, fa)     Store (Next.js SSR, fa/ar/en)
        │                                  │                                   │
        └──────────────────────────────────┼───────────────────────────────────┘
                                           │  HTTPS, JSON, typed client from OpenAPI
 Attendance device ──push──►        ┌──────▼───────┐
 (fingerprint/face, in workshop)    │  Yalfan.Api  │
                                    │  + SignalR   │
                                    └──────┬───────┘
                         ┌─────────────────┼──────────────────┐
                         ▼                 ▼                  ▼
                    PostgreSQL      background jobs      Outside services
                                                         (SMS, Iranian payment gateway,
                                                         the assistant's model)
```

## 4. Solution layout

```
Yalfan/
├── src/
│   ├── Yalfan.Domain/            Entities, value objects, domain errors. No dependencies.
│   │   ├── Common/               Entity base, Result, Error, Money, Quantity
│   │   └── <Module>/             Catalog/, Production/, Ledger/, Attendance/, …
│   ├── Yalfan.Application/       Use cases. References Domain only.
│   │   ├── Common/               IAppDbContext, ICurrentUser, IClock, ISmsSender, IPaymentGateway
│   │   └── <Module>/<UseCase>/   Command or Query, Validator, Handler, Response
│   ├── Yalfan.Infrastructure/    EF Core, Identity, SMS, payment, jobs, device protocol
│   │   ├── Persistence/          AppDbContext, Configurations/, Migrations/, Interceptors/
│   │   ├── Identity/
│   │   ├── Sms/
│   │   ├── Payments/             Customer payment gateway (money coming in)
│   │   ├── Payouts/              Bank and provider adapters (money going out)
│   │   ├── Devices/              Attendance device protocol adapter
│   │   └── Jobs/
│   └── Yalfan.Api/               Program.cs, Endpoints/, Hubs/, auth setup
│       ├── Endpoints/Panel/      Staff endpoints
│       ├── Endpoints/Contractor/ Contractor-only endpoints
│       ├── Endpoints/Store/      Public and customer endpoints (`/store/{locale}/…`, ADR 0060; `/customer/…`, ADR 0099)
│       ├── Endpoints/Device/     Attendance device ingest
│       └── Hubs/                 SignalR: live workshop board
├── web/                          One npm workspace, one lock file (ADR 0048)
│   ├── panel/                    React + Vite, Persian, staff
│   ├── contractor/               React + Vite PWA, Persian, phone-first
│   ├── store/                    Next.js, fa/ar/en, server-rendered for search engines
│   ├── shared/                   What the apps share: money and date formatting, the session,
│   │                             the API's problems, the colours (each app has its own API types)
│   └── checks/                   Checks over every frontend (the colours)
├── tests/
│   ├── Yalfan.Domain.Tests/
│   └── Yalfan.Api.IntegrationTests/  In-memory API on a real PostgreSQL (Testcontainers)
├── docs/                         ROADMAP, ARCHITECTURE, BUSINESS_RULES, adr/
├── deploy/
├── .github/workflows/ci.yml      Build and every test on each push
├── docker-compose.yml
├── Yalfan.slnx
├── global.json
├── Directory.Build.props
└── Directory.Packages.props
```

## 5. Layer rules

| Layer | Holds | May reference | Must not |
|---|---|---|---|
| **Domain** | Entities, value objects, invariants, domain errors | Nothing | Know about EF, HTTP, time zones, languages |
| **Application** | One folder per use case; validation; permissions; transactions | Domain; EF Core core (for `IAppDbContext`) | Reference Infrastructure or any provider package (Npgsql, SMS, bank) |
| **Infrastructure** | EF Core, Identity, SMS, gateway, device adapter, jobs | Application, Domain | Hold business rules |
| **Api** | Endpoint mapping, auth, error mapping, SignalR hubs | Application | Hold business rules or touch `DbContext` directly |

- Business failures are `Result` values with an error **code**, never exceptions and never text.
- Each layer exposes one DI extension: `AddApplication()`, `AddInfrastructure(configuration)`.
- A module may read another module's data through the shared `IAppDbContext`, but changes another
  module's data only through that module's own handlers or domain methods.

## 6. Modules

Each module is a folder with the same name in Domain, Application and Api.

| Module | Main entities | Notes |
|---|---|---|
| **Identity** | User, OtpCode, RefreshToken, CustomerSession | Everyone logs in with mobile + SMS code, no passwords (ADR 0012). Two doors that never open for each other's people: the panel for staff, the app for contractors, whose account is linked to his profile and reads his mobile there (ADR 0046). A third, the store's, for customers, who are no users (ADR 0099). Permissions come later |
| **Catalog** | Product (model, numbered by the system), Size, Category, Fabric, Print, ProductPattern (a bag of the store), ProductTranslation, PriceList, ProductPhoto, StorePagePhoto, StoreNote | One catalog feeds production, stock and the store. A model is its name, its sizes if it has any, and its parts: no fabrics, no colours and no SKU (ADR 0082), since production asks for a model and a count (ADR 0080). The store's bags are made by their photos, each with a fabric from the shared list or none, its colours guessed from the first photo or put right by hand (ADR 0070, ADR 0071). A model is shown in the store only once turned on, a switch of its own, off for a new one (ADR 0060). A model has one price in the store for all its bags, until Phase 8's price lists (ADR 0079). How large a bag is, for the store alone: width, height, depth and strap in whole centimetres, of each size, or of the model while it has none (ADR 0081). A store bag's prints, «پلنگی», «گلیم», up to three from a shared list, are only words a buyer finds it by in the store (ADR 0085). The store's first page shows the bags' own photos until the workshop puts one of its own in a place there: the top, a group, a step of the work (ADR 0087). Three texts, care, delivery and returns, are written once for every bag (ADR 0095). A store bag the workshop has none of left is switched «تمام شد»: it stays in the store and cannot be put in the cart (ADR 0098) |
| **Parties** | Contractor, Worker, Customer, Supplier | Every party that can owe or be owed has a ledger. Contractors do one or more stages; IBANs are stored encrypted and shown masked (ADR 0019). Workers do none or more stages and have a start date (ADR 0020). In-house workers are paid a day wage, contractors by the piece (answered 1405/09/02). A customer is his mobile, made by his first right code at the store (ADR 0099) |
| **Production** | Stage, ProductPart, ProductionOrder, ProductionOrderLine, WorkOrder, WorkOrderDelivery, PieceRate | The heart of the system. See 7.1. A production order is one model and a count, per size when it has sizes, numbered from 1 (ADR 0034, ADR 0080). Stages are one shared list (ADR 0018), in an order the operator drags (ADR 0022). Each model has its own parts, done outside (naming a stage as their kind of work) or inside, never moved between the two (ADR 0033). Piece rates are an append-only rate card per outside part of a model, with start dates (ADR 0021; per part since 2.0c, ADR 0033); an inside part takes none. A work order gives one outside part of an order to one contractor at a rate copied when it is issued, and what it was issued with never changes (ADR 0003). What comes back is a delivery checked as it arrives, three counts in one row; a wrong check is reversed by a row of its own, never edited (ADR 0035). Pieces still with a contractor are moved to another on a new work order, and a mistaken work order cancelled, by rows that take them back (ADR 0036). An order's progress is read with it from its work orders, with the pieces cut and the bags ready typed on it (ADR 0042) |
| **Inventory** | Material, StockMovement, Bom | Stock is a ledger of movements. See 7.3. A material is a unique Persian name, one unit of six fixed in the code, an optional low level and a switch, apart from the store's fabrics (ADR 0004); recipes are not built |
| **Ledger** | LedgerEntry, BankTransfer, Settlement, MoneyAccount, MoneyMovement, ExpenseCategory, Cheque | All money. See 7.2. A contractor's account is append-only entries signed by their kind, a mistake taken back by a reversal, the balance always added up (ADR 0037). A work entry is the pay line of one checked delivery row, never typed (ADR 0038). An advance or a payment records its bank transfer; typed entries carry the account's revision (ADR 0039). A settlement closes a contractor's finished work orders under one number and writes no entry (ADR 0040). A work order that paid too little is made right by a credit naming it, by the owner or the manager (ADR 0041). The workshop's own bank accounts and its cash are rows added up too, seen by the owner and the manager alone; a contractor's payment is a row of the one it left (ADR 0093), and money that went out names its category, the row itself being the expense (ADR 0096) |
| **Attendance** | Device, Punch, Shift, AttendanceDay, Leave | Live board. See 8 |
| **Payroll** | PayPeriod, Payslip, Advance | Reads Attendance and Production, writes to Ledger |
| **Payouts** | PayeeBankAccount, PayoutAccount, PayoutBatch, PayoutItem | Pays workers and contractors through a bank or provider. See 7.5 |
| **Sales** | SalesOrder, SalesOrderLine, PostCharge; later Proforma, Shipment, Return | One order model for every channel. See 7.4 |
| **Notifications** | SentSms, SmsSwitch, LateNotice, LateNoticeDay | OTP, settlement notices, order status. Every SMS handed to the provider is a `SentSms` row, never its text; the words live in the application, not as provider templates, and every message ends with «لغو11» (ADR 0044). The queue in the same table, the login code through memory, each delivery fetched (ADR 0054). One switch per group of messages, turned by the owner and audited, a group off queuing nothing; the business messages sent listed for the owner, never a login code (ADR 0055). Each event of a contractor's work and money queues its one message in its own save, through `ContractorNotices`, the module's way in for Production and the Ledger (ADR 0056). The late messages once a day from 09:00, each work order told once (`LateNotice`, `LateNoticeDay`), the summary to the numbers in the settings (ADR 0057) |
| **Reports** | Read-only queries, no entities | Dashboard, cost and profit per model, contractor statements. The contractors' reports (ADR 0043): owed per contractor, the two sides apart; work orders with pieces still out, the late ones first; good, rework and rejected pieces over all time, the shares taken of the pieces finished. Every staff role reads them; added up from the ledger and the work orders, nothing stored |
| **Assistant** | AssistantQuestion | Which piece of the panel's how-to answers a question, chosen by a model at an outside service; a question is kept 90 days without who asked. See 11 (ADR 0092) |
| **Audit** | AuditEntry | Who changed what, when, old and new value |

## 7. Core models

### 7.1 Production and contractor work

```
ProductionOrder (one model, its pieces per size, or one number without sizes; open or closed)
   └── WorkOrder (one part of the model, one contractor; one count for all its sizes)
          ├── issued:    quantity (the cut cloth of its pieces, nothing else; 7.3)
          ├── delivered: one or many deliveries, each checked as it arrives:
          │              accepted / rework / rejected; a wrong check reversed (ADR 0035)
          ├── taken back: unfinished pieces moved to another contractor's new work order,
          │              or every one when a mistaken work order is cancelled (ADR 0036)
          ├── pay line:  accepted quantity × rate snapshot  →  LedgerEntry (ADR 0038)
          └── settled:   closed into a numbered settlement once nothing is out; no change
                         after it, a mistake fixed in the account (ADR 0040): a deduction,
                         or a credit naming the work order (ADR 0041)
```

- **Production orders** (ADR 0034, ADR 0080): one model, never changed; a line per size of it with its
  number of pieces, or one line with no size; no fabric, no colour, no due date (a work order has its own
  return day); open or closed, reopened by any staff role; "started" is read from the work orders (any not
  cancelled, ADR 0036), not stored; a started order's pieces no longer change (ADR 0003). Numbered from 1 by a
  sequence.
- **Wage method stays open.** Pay is always *part × accepted quantity × rate*. A product whose
  whole bag is paid as one price is simply a product with one outside part. So per-bag, per-part
  and mixed pay all fit, and the real rates can be entered later.
- **Who is paid by the piece** (answered 1405/09/02): outside contractors, by the number of
  pieces (کنترات). In-house workers are paid a day wage, held per worker in payroll (5.1), not in
  the rate card.
- **Rate card** (ADR 0021): append-only `PieceRate` entries of one outside part of a model ×
  amount in Rial × start date (since 2.0c, ADR 0033: a model's sewing is split into its own parts,
  each with its own rate), the same for every fabric, colour and size. The part alone names the
  model. An inside part and a switched-off one take no new rate. The rate in force on a day is
  the latest start date that has come; a mistyped rate is corrected by a later entry with the
  same start date. The database refuses UPDATE and DELETE on the table.
- **Rate snapshot** (ADR 0003, task 2.2). A work order copies the rate when it is issued.
  Changing a rate card later never changes old work orders. The same rule holds for material cost
  and selling price. Since 1405/09/08 the rate copied is the model's rate for the part, or another
  rate the manager gives that contractor for that work order only, because contractors are not
  all paid the same; the model's rate of that day is copied beside it, so another rate reads as
  such. The page sends the rate it showed: a model's rate changed since is refused, never paid
  unseen. What a work order was issued with never changes, in the Domain and by a database
  trigger; a mistaken one is cancelled and issued again (ADR 0036). The rates given before are read
  from the work orders, so no second rate card is kept.
- **Issuing** (ADR 0003): today, from an open order, one active outside part with a rate today,
  to an active contractor who does its kind of work, no more pieces than are left of that part
  (the order's pieces less those its work orders hold: given out less taken back, ADR 0036). Issuing raises the order's revision, so two
  issues at the same moment cannot both pass the count.
- **What gets a work order** (1405/09/08): only a part done outside the workshop, by a
  contractor, with a rate. Parts done inside (ironing, the hardware and its fitting, packing),
  cutting and in-house workers' sewing get none; in-house workers are paid a day wage from
  attendance. A work order counts its pieces as one number, not per colour, and its expected
  return is a date typed as a number of days; a late one is shown to the manager.
- **Rework and rejects** stay on the contractor's record and drive the quality numbers
  (answered 1405/09/06): a bad piece goes back to the contractor and is paid once, when it comes
  back right; while pieces are out for rework, a payment to him warns but is not refused, because
  holding money back is the owner's call. A piece that cannot be fixed is not paid; a deduction
  for it is a separate entry with its reason.
- **Deliveries** (ADR 0035, task 2.3): pieces brought back are checked the moment they arrive, by
  the manager or the operator, as one row of three counts for the whole work order (good, rework,
  rejected), recorded at the moment it is saved. What has come back is counted from the checks no
  reversal takes back, never stored, and never more than the pieces still with him, so it never
  exceeds what was issued. Pieces sent back for rework stay with him, and the pieces each check
  brings back are counted against the rework first. A wrong check is corrected in one step by the
  manager or the owner: a reversal with its reason takes it back, the right counts are entered,
  and both rows stay. The rows are append-only (a trigger), and each delivery or correction raises
  the work order's revision, so a stale page or a second save at the same moment is refused. On the
  screens (2.9b) every count is typed, zero included, and what goes to his account is said before
  the save; a stale page shows the last delivery recorded, since it may be its own.
- **Moving work** to another contractor never edits the work order (1405/09/06, ADR 0036, task
  2.3b): the unfinished pieces are taken back from the first, unpaid, and a new work order goes to
  the second in the same save, an issue in every way with the rate question asked again, so where
  each piece was and at which rate stays clear. Never to the one who has them; a closed order
  refuses it. The untouched pieces are taken back first, so his rework stays with him as long as
  any piece does; rework taken back loses its mark and is paid to nobody on the first work order.
  The pieces taken back are a row of the deliveries' table, numbered and walked with the checks,
  and the order gives them out again. The move raises both revisions.
- **A mistaken work order is cancelled** («باطل», ADR 0036), never edited, while no check of it
  stands: every piece still with him is taken back in one row with its reason, and it stays visible
  as cancelled and takes nothing more. A closed order does not refuse it; an order whose every work
  order is cancelled is not started. Any staff role moves and cancels, as any issues: neither moves
  money. The database refuses a take-back reversed, a move to the wrong work order and any row
  after a cancellation.
- **Pay lines** (ADR 0038, task 2.5): each check posts its good pieces × the work order's copied
  rate to the contractor's account in the same save, naming its row (one entry per row, a unique
  index); a check of no good piece and pieces taken back post nothing. A correction takes the
  wrong check's pay back with its reason, by an entry naming the reversal row, and posts the right
  counts. So rework is paid once, when it comes back good, and a rejected piece never. A trigger
  refuses a pay line that is not its row's good pieces × its work order's rate, for its contractor,
  at its moment. The loser of two corrections at once is told the work order changed.
- **Settlements** (ADR 0040, task 2.7): any set of a contractor's work orders that are not
  cancelled, have no piece still with him (rework included) and had at least one piece back, is
  closed under one number by any staff role; each names its settlement, set once, and takes no
  delivery, correction, move or cancellation afterwards (the Domain and the database). A mistake
  found later is fixed in the account with its reason (a deduction, or a credit naming the work
  order, ADR 0041); a settlement is never taken back. The page sends each ticked work order's
  revision, so one corrected meanwhile refuses the settlement. On the account's page (task 2.10b)
  the finished ones come ticked, each named by what it sews, and are settled after a question;
  the payment's form follows when he is owed.
- **Progress** (ADR 0042, task 2.8) is part of the order's answer, and only what is typed is
  stored: the order's pieces; the pieces cut and the bags ready, two counts typed on the order
  from the floor (null while not typed, not capped, with the order's revision, refused on a closed
  order, by a route of their own so a save of the bags never clears them); "sewn", the fewest good
  pieces over the model's outside parts that are switched on; and each outside part's pieces given
  (what its work orders hold), left, out (with rework and late), good and rejected, added up from
  the Domain's own counts of each work order, the ones the pay and the settlement read. Inside
  work is counted only by the ready count, in-house sewing not at all. On the order's page (task
  2.8b) the two counts are typed by tapping them; the page's saves (counts, bags, the switch) go
  one after another, each from the revision its change was made from moved on by the page's own
  saves only, so a count saved never drops bag numbers typed and a change by someone else is still
  refused (ADR 0042 points 12 and 13).
- **Stages are data, one shared list** (ADR 0018, 1405/09/01): cutting (in the workshop only),
  sewing (contractors or in-house day-wage workers), packing; the operator can add more. The list
  has **one order, the order of the work**, which the operator changes by dragging a stage, and
  every list of stages follows it (ADR 0022). A stage is the kind of work contractors tick on
  their profile and an outside part names.
- **Each model has its own parts** (ADR 0033, 1405/09/08), not shared between models (a handle in
  many, a back pocket in some): done **outside**, by a contractor, naming its stage, or
  **inside**, by whoever is free, with no stage, rate or work order. The side is chosen when the
  part is added and never changes. Every new model starts with three inside parts (ironing, the
  hardware and its fitting, packing). The order is for reading only: outside parts first, then
  inside ones, each dragged within its side; no part must be done before another. This replaces
  ADR 0018's "no route per model" and "a part of a job is one more stage".

### 7.2 Money

- One append-only **ledger**. Every money event is an entry against a party (contractor, worker,
  customer, supplier) and, when cash moves, against a cash or bank account. Built for contractors
  in task 2.4 (ADR 0037): the party by a real foreign key (each later party adds its own column,
  exactly one set); the kinds work, advance, payment and deduction; the amount in Rial, signed by
  the kind (work adds to what he is owed, the rest takes from it), always typed positive.
- **Nothing is deleted or edited.** A mistake is fixed by a reversing entry: the same contractor
  and kind, the amount negated, with its reason; taken back once (a unique index), a reversal
  never. Balances and debts are always calculated from entries, never stored as a number someone
  can type over. A trigger refuses an UPDATE, a DELETE and a TRUNCATE (ADR 0037).
- **Work is earned, never typed** (ADR 0038, task 2.5): a work entry is the pay line of one checked
  delivery row, posted with it; it is taken back only by that delivery's correction. Other credits
  and debits are entries of their own kinds (2.6, 2.7b; a worker's purchases from the workshop, Q.14).
- **Advances, payments and deductions are typed in the account** (ADR 0039, task 2.6). Every
  advance and payment is a **bank transfer** to the IBAN on file, never cash: the entry names its
  `BankTransfer`, which copies the IBAN (encrypted, shown masked), the day it was sent and the
  bank's optional tracking number; Phase 15's payout items create the same record. A deduction
  says what it is for. Any staff role records them; only the owner and the manager take one back.
  Each typed entry takes the next number of its account, and the last number is the **account's
  revision**: a page that did not see it is refused (Q.13), and a unique index refuses the second
  of two saves at the same moment. Work is not numbered, so a check never makes a payment page
  stale. Nothing is measured against the balance: a payment beyond it is his debt, and pieces out
  for rework only warn. A typed amount has at most 15 digits (the panel's field), repeated by a
  check constraint, so no account's sum can overflow.
- **A settlement writes no entry** (ADR 0040, task 2.7): each check posted its pay already, so it
  is a document whose work (its work orders' pay lines) and balance (every entry recorded up to its
  moment) are added up from the entries, never stored. It moves no money and takes no account
  revision; what is owed is still the balance, paid by an entry of 2.6.
- **A credit makes right a work order that paid too little** (ADR 0041, task 2.7b): «کم‌پرداخت» (named «جبران» until 10.1c), a
  typed entry of its own that adds to what he is owed, with its reason, naming his work order (not
  cancelled, with a piece back, settled or not), for good pieces typed as rejected after the
  settlement or a wrong rate, which nothing else can fix. Only the owner and the manager record it
  and take it back; it changes nothing on the work order nor on a settlement made before it. The
  trigger refuses one naming another contractor's work order. Too much is fixed by a deduction.
- **The workshop's own accounts** (ADR 0093, task 7.1): a `MoneyAccount` is a bank account or the cash, and what is in it is
  its `MoneyMovement` rows added up: what was in it on its first day, money in, money out, and a transfer's side. A transfer
  is two rows, one in each account, written and taken back together. Only the owner and the manager read or write them.
  Their screens are «بانک و صندوق» (7.1b). **A contractor's advance or payment names the bank account it left** and is a row of it,
  written and taken back with the entry in the contractor's account, from there alone (7.1c); the database refuses one without the
  other. The operator picks the account by its name and never sees what is in it.
- **An expense is the account's own row** (ADR 0096, task 7.3): money that went out names an `ExpenseCategory`, one of a list the
  owner and the manager keep, and what was spent on one is its rows added up. A category's kind, which never changes, says whether
  it needs words («متفرقه») and whether it is the workshop's expense at all («برداشت شخصی» is not). **What a month cost** (7.3b) is
  those rows and the contractors' payments added up by the day the money went; the API is asked by days, the Jalali month being the panel's.
  **What comes every month** (7.3c) has a day of it on its category, and the panel says on the dashboard and in the month when that day
  has come and nothing of it is recorded; it records nothing itself.
- **Cheques** are first-class: received or issued, due date, status (in hand, deposited, cleared,
  bounced, returned). Wholesale selling in Iran runs on them.
- **No opening balances in a contractor's account** (decided 1405/09/19, roadmap 3.4, which was dropped): the system starts
  gradually. A production order begun on paper finishes on paper, with everything tied to it (its
  pay, a deduction for its pieces); new orders, and every other new entry, live in the system from
  the first day. A contractor's balance from before the system is worked out on paper and added by
  hand, outside the system. Why: no day on which every balance and piece out must be typed and agree
  with the paper to the Rial, and no code for a one-off. The cost: while a contractor's paper is
  open, the system's balance is not his whole balance. This replaces the first plan, opening
  entries dated on the go-live day.
- Amounts are whole numbers with a currency code, in **Rial**: stored, sent by the API, typed
  and shown on every screen and print-out. Under every Rial amount shown, a quieter line says
  it in words, in Toman; Toman is display-only and never stored (ADR 0002, ADR 0024).

### 7.3 Stock

- Stock is also a ledger, of what was **bought** and what was **counted** (ADR 0004, task 6.2): `StockMovement(material, number,
  kind, amount, unit, day)`, and of a purchase of the count's own day, whether it was on the shelf then (6.2b). What there is is the last count and what was bought since, worked out in the Domain
  (`MaterialStock`) and stored nowhere; what was used is never typed, only the difference between two counts. A mistake is taken
  back by a row with its reason, never edited, and a trigger refuses the rest. The last row's number is the stock's revision
  (Q.13). One storehouse, so no warehouse is named. Until its first count a material's stock is not known.
- A contractor is **not** a warehouse (the developer, 1405/10/05; planned as one until then): he is handed the cut
  cloth alone, counted already as his work order's pieces, and a shortfall is a deduction in his account.
- **BOM** per product gives expected usage, so real usage, waste and the material cost of each
  bag can be compared. A model and an order name no fabric and no colour (ADR 0082), so where a recipe
  takes them from is asked in Phase 6, with whether a size changes the quantities.
- Finished bags are stock items too; the store sells from the same numbers.

### 7.4 Sales

- One `SalesOrder` with a **channel**: entered in the panel (in-person and phone sales, which are
  most sales today), store retail, store wholesale, custom production request.
- Price comes from a **price list**: retail, wholesale tiers with minimum quantities, and a
  currency. Until Phase 8 brings the lists, the retail price is one amount on the model (ADR 0079). A foreign-language visitor sees "request a proforma" instead of "pay".
- A wholesale or custom order can create a `ProductionOrder`; that link is how the cost and real
  profit of an order are known.
- **Built so far, an order left at the store (task 12.2, ADR 0100):** prices, the post's cost and the address copied onto it, its total added up and
  never kept, numbers from 1001, held unchanged by the database; refused at a total the buyer was not shown, and one order to one form. It names
  a customer (ADR 0099), who alone reads it, and the audit names him as the doer by his id, without his name, number or address. What the post costs
  is one row, `PostCharge`, typed in the panel. It holds no stock back until finished bags are counted (6.6).

### 7.5 Payouts (money going out)

Decided by the developer on 1405/08/24: paying workers and contractors must end up **through an
API, with no hand transfers**, and the design must **not depend on one bank**. Whether a bank or
provider will actually give the workshop such an API is not known yet (roadmap task 15.0), so the
module is built so that this answer changes one adapter and nothing else.

The module itself is built last (roadmap Phase 15), after the panel and the store are live and
stable. What exists from the start is only what it will stand on: IBANs on contractor and worker
profiles, payments recorded as bank transfers with the IBAN copied, the day and the bank's
reference (ADR 0039), and settlements and payslips that end in approved, unpaid amounts (a
contractor's settlement closes his finished work and holds no amount of its own, so what he is
owed is his account's balance, ADR 0040). Until Phase 15 the owner pays by hand and the operator
records it; afterwards the same payment records are created by payout items instead.

```
Payroll run / contractor settlement / advances
        |  approved amounts that are still unpaid
        v
PayoutBatch (Draft)  -- items: payee, verified IBAN, amount, idempotency key
        |  checks: IBAN verified, no duplicates, total <= payout account balance, daily ceiling
        v
Owner approves (one-time code)        the only human step
        v
IPayoutProvider.Submit(batch)   <-- adapter chosen by configuration
        v
Items: Submitted -> Settled | Failed | Returned      (status polled, never assumed)
        v
Settled  -> ledger entry + SMS to the payee
Failed   -> amount is payable again, reason shown
        v
Reconciliation against the bank statement
```

**The port.** `IPayoutProvider` lives in Application; adapters live in Infrastructure/Payouts.
Providers differ, so each adapter declares its capabilities and the workflow adapts:

| Capability | Used for | If the provider lacks it |
|---|---|---|
| `SubmitBatch` | Sending the payments | Not optional |
| `GetItemStatus` | Final result of each transfer | Statuses come from a statement import or are confirmed by hand |
| `GetBalance` | "Total must not exceed the balance" | The owner confirms the balance |
| `InquireIban` | Account holder's name for a new IBAN | The manager verifies the name by eye |
| `GetStatement` | Reconciliation | Statement file import |
| `Methods` | Which transfer kinds exist (interbank cycle, instant) | Only the cycle transfer is offered |

Two shapes of provider must both fit, so neither is assumed:
- **Bank account model:** the money leaves the workshop's own (dedicated) bank account.
- **Prefunded balance model:** the workshop first tops up a balance held by a payment provider,
  and payouts are made from that balance. Here the provider balance *is* the payout account, and
  the "top up only what this run needs" rule applies to it unchanged.

Each item records its **transfer method** and an **expected arrival time**. Cycle transfers
(Paya) arrive at the next bank cycle after a cut-off; instant transfers, where a provider offers
them, arrive in minutes and usually cost more. Cut-off times and fees are provider settings, not
constants in code. A provider's own automatic retry does not replace the idempotency rule below.

**Adapters.**
- `BankFileProvider`: writes the bank's group-transfer file; a person uploads it. Works with any
  bank from day one. It is the fallback, and the proof that the module does not need an API to be
  correct. It costs little because everything around it is shared.
- `<Bank>ApiProvider` / `<PaymentProvider>ApiProvider`: one class per bank or licensed payment
  provider, added when 15.0 finds one the workshop can sign up for. Switching banks means adding
  an adapter and changing configuration.

**Rules (non-negotiable).**
- **Human release.** Calculation and batch building are automatic; releasing money always needs
  the owner's approval with a one-time code. Why: this is the one feature where a bug or a
  break-in costs real money at once.
- **Separate payout account.** Payouts run only from a dedicated account topped up for each run,
  never from the owner's main account. Why: it caps the worst possible loss at that balance. It
  is an account, not just a card: card transfers have low ceilings and payout APIs use IBAN.
- **Idempotency.** Every item has a unique key sent to the provider, and a batch that timed out
  is re-queried before it is ever re-sent. Why: a lost connection must never pay someone twice.
- **Per-item truth.** Each item has its own status and bank reference; a batch can be partly
  settled. An API "accepted" is not "paid": interbank (Paya) transfers settle in cycles, so the
  ledger entry is posted only when the item is confirmed settled.
- **IBAN care.** IBANs are checksum-validated, stored encrypted, shown masked. A new or changed
  IBAN must be verified (holder name) and waits a holding period before it can be paid. Why:
  swapping an IBAN is the usual fraud in payout systems.
- **Prepare is not approve.** The operator may build a batch; only the owner approves it.
- **Ceilings.** A daily total limit and a per-item limit, set by the owner, checked before submit.
- **Everything audited**, and provider secrets never in the repository.

## 8. Attendance, live

Only the ~20 in-house workers clock in. Contractors do not.

```
Device (workshop LAN, mobile internet)
   │  pushes each punch over HTTP; keeps punches in its own memory while offline
   ▼
POST /device/...   ── raw Punch stored first, idempotent by (device, user, time)
   ▼
AttendanceDay recalculated (in, out, late, early leave, overtime, absent) from Shift rules
   ▼
SignalR hub  ──►  live board: who is in, who is late, how many are inside
   ▼
Payroll reads AttendanceDay at period end
```

Decisions:
- **No computer in the workshop is required.** The device must be a model that pushes to a server
  by itself. Buying criteria: network (LAN or Wi-Fi), HTTP push to a custom server address,
  offline memory, fingerprint or face, a documented protocol. The exact model is chosen in task
  4.0 after a protocol test, before any money is spent.
- **Fallback** if no such device is available: a small agent on the office laptop that reads the
  device and forwards punches. Same server endpoint, so nothing else changes.
- Raw punches are never edited. A manual correction (forgot to clock out) is a separate, audited
  record on top.
- The device adapter lives in Infrastructure behind `IAttendanceDeviceProtocol`; Attendance rules
  in Domain know nothing about the brand.
- The workshop's internet is mobile data, not fibre. Device buffering covers outages; the live
  board shows "last heard from device" so stale data is never mistaken for an empty workshop.

## 9. Frontends

| App | Stack | Why |
|---|---|---|
| `web/panel` | React, Vite, Tailwind, TanStack Query, typed `openapi-fetch` client | Same stack as the gym panel; components and habits carry over. Behind login, no SEO need |
| `web/contractor` | Same stack, built as a phone-first PWA | Simple, big buttons, few screens. Login by phone + SMS code, no password (same flow as staff) |
| `web/store` | Next.js (React), server-rendered | A public, three-language store must be indexed by search engines; a client-only SPA is weak at that |

- **Two apps for the workshop's people, each at its own address** (decided 1405/09/19, the
  developer: «هر دو درسته»):
  - **The panel, `panel.yalfan.ir`, is also the managers' app on the phone**: no app of its own for
    the owner and the manager, because they need the panel's own screens and steps, which already
    work at phone width (cards in place of tables, screenshots at phone width), and a second app
    would build and keep every screen twice. It is installable, as the app is (10.4d, ADR 0052).
  - **The workers' and contractors' app, `web/contractor`, at `app.yalfan.ir`**, served by the same
    proxy and API on the same server, its API routes (`/app/*`, not `/contractor/*` as first
    written: workers use the same app, and one prefix per frontend is one proxy rule and one API
    document; ADR 0046) under its own host, so there is no CORS, as for the panel (ADR 0014). Why not under the panel's address: an
    installable app is one per address, with its own name and icon on the phone; a contractor on
    mobile data should not load the panel's screens; and two addresses keep staff and contractor
    logins wholly apart, so a contractor never sees even the panel's login. Why not on `yalfan.ir`:
    that is the public, three-language store, where a staff or contractor login would only be put
    in front of everyone, and the store may move to a server abroad (section 13) while the
    accounts stay on the Iranian one. A contractor gets the link once by SMS and keeps it as an
    icon; the store may later carry a small «ورود همکاران» link to it.
- The panel holds its own how-to, «راهنما», one short piece per job (3.5b, ADR 0091); what its search does not find is asked of
  the assistant, which answers from it alone (3.11, ADR 0092).
- The panel must be **operable by a non-technical office worker**: few fields per screen, Persian
  labels in workshop words, sensible defaults, undo by reversal instead of delete, printable work
  orders and receipts because contractors are used to paper.
- Pages stay light because the workshop is on mobile internet.
- The panel shell (ADR 0014): the panel and the API share one origin, so there is no CORS and no
  panel page lives under `/panel/`; the access token stays in memory; the typed client comes
  from the committed contract `web/panel/openapi/panel.json`, which a test keeps equal to the
  API; Vazirmatn is bundled, dates and numbers use the browser's `Intl`, every text is in
  `src/shared/i18n/fa.ts`.
- `web/panel/src` is organized by feature like the backend: `app/` (router, frame, guards),
  `features/<module>/`, and `shared/` (API client, session, formatting, texts, small UI parts).
- **Few controls, all direct** (decided 1405/09/03): a name is edited by tapping it, a switch
  turns an item on and off, a list whose order matters is put in order by dragging a handle; no
  button where a direct action does the job. The shared parts are `NameList`, `SortableList`
  (Pointer Events, no library), `InlineName`, `Switch` and `AddNameForm` (ADR 0022). A step
  that cannot be undone, such as adding bags that get codes, collects the ticks and is saved
  with one button that says what it makes («افزودن ۶ کیف»), not on each tap (ADR 0023).
- **The design system** (1.7, ADR 0028 and ADR 0029): colours named by their role in
  `web/shared/src/theme.css` (in the panel's `src/index.css` until 10.4, ADR 0048) with
  Tailwind's palette switched off, a test that fails on any other colour,
  shared page parts (`PageHeader`, `Card`, `StatusBadge`, `Notice`, the form layout), and
  screenshots of the main pages. The rules for building a screen are in `docs/design/UI.md`.
  The overlays (1.7c, ADR 0030) are the browser's own `<dialog>`, with no package: a question
  only before a step its person cannot take back, a toast only for what the page does not show.
  In a form Enter goes forward, from field to field and from the last one to its button, a
  refusal puts the focus on the wrong field, and a small form gives the focus back to the line
  that opened it (1.7d, ADR 0031). A list with columns is one shared data table: a table whose
  header stays in view on a wide screen, a card per row on a phone, the whole row opening its
  page (1.7e, ADR 0032). One thing is picked from many with the shared searchable picker: type a
  few letters, the arrows, Enter (2.1b, ADR 0034). Printing came with the work order slip (2.9d, ADR 0003 points 23 to 27),
  the table's totals row with the contractor's account (2.10, ADR 0032 point 7). Money is recorded in
  a contractor's account after a dialog that says all of it, and on the account's revision the page
  was opened on (2.10, ADR 0039 points 24 to 30).
- **The contractors' app, `web/contractor`** (10.4b, ADR 0049): the panel's stack, phone first,
  one narrow column with no menu. Its API document is `app` (`/app/*` only), committed as
  `web/contractor/openapi/app.json` and kept equal to the API by the same test as the panel's; in
  development it runs on port 5174 and Vite forwards only `/app/`. Its home shows his balance in
  the words of his statement and the work still with him, read from the two routes of 10.3, which
  its other screens read too, so it has no summary route. Its login is the panel's form, shared;
  any 401 it cannot renew past shows the login, and once signed out nothing of his stays in memory.
  His work orders and each one's page (10.4c, ADR 0050) say what his slip says, what came back,
  the credits and every row with the office's reason, opened from the home; «بازگشت» goes back where
  he came from. The pay is worked out by the panel's own code, moved to `web/shared`.
  His account and his settlements' receipts (10.4e, ADR 0051) say what his statement and receipts
  say: every entry the newest first with the balance after it, each settlement at its moment among
  them, opening its receipt. The ledger's figures are the panel's, moved to `web/shared` unchanged.
- **Both apps install on a phone from a manifest each, with no service worker** (10.4d, ADR 0052):
  «یلفان» and «پنل یلفان», opened with no address bar, in the theme's colours, with the same icon,
  the workshop's logo (its bag and leaves) on the theme's cream, drawn from
  `web/shared/brand/logo.png` by `web/scripts/icons.mjs` and committed (the developer's choice,
  1405/09/19). Installed from the browser's menu, the first time by the office or the developer. Why no service worker: it would stand in front of every request, and one
  that keeps anything can show an old app or balance after a deploy, or one person's pages to the
  next on a shared phone, while the apps are no use offline; it would buy only Chrome's own prompt.
- **The app offers to install itself** (10.4g, ADR 0053): a card on the login and at the top of the
  home, on a phone only and never in the installed app: Chrome's offer, caught before the app is
  drawn, as «نصب برنامه» on Android; the Share menu's steps on an iPhone; Chrome instead of Samsung
  Internet; «بعداً» puts it off for 7 days. Still no service worker: Chrome 158 offers without one.
  Why: a contractor will not look in the browser's menu himself. On Android with no VPN Chrome
  still makes a badged shortcut; the office installs it the first time with a VPN on. The panel
  has no card.
- **`web` is one npm workspace** (10.4, ADR 0048): `web/shared` holds the code both apps show the
  same way (money and its Toman words, dates, digits, the API's problems, the session and its
  renewal, the colours), as TypeScript source each app compiles as its own, so it needs no build;
  each app keeps its own pages, words and API types. One lock file, and lint, format, build and the
  unit tests run once from `web/` over every package. Why a workspace and not the app inside the
  panel's project: the shared code that draws (`Money`) needs React, which it finds only in one
  `node_modules`, while each app keeps its own dependencies and build, and the app cannot import a
  panel page.
- **The store's API** (11.1, ADR 0060): `/store/{locale}/catalog`, every shown model in one answer
  for the store's server to keep and filter, and `/store/{locale}/bags/{number}`, a bag's page; no
  login, read only, its document `store` committed as `web/store/openapi/store.json`. A found answer
  may be kept a minute. The proxy forwards `/store` at no host: only the store's server reads it,
  from inside the stack (ADR 0062).
- **The store's shell** (11.2, ADR 0061): `web/store`, Next.js 16 in the workspace, every page drawn
  on its server for each visit from a copy of the catalog it keeps a minute per language (the last
  copy kept when the API cannot be reached; the header and footer drawn without the groups when
  there is none). Its own theme in `src/app/globals.css`, the drawing's values by role, held by the
  same colour test as the panel's; its faces served by itself; its words in `src/i18n/`, three
  files under one type. It requests no other domain: Next.js's usage data and its registry check
  are off. In development it runs on port 5175 and reads the API at `YALFAN_API_URL`. Its build is
  Next.js's standalone server, which `npm run start` and its image run alike (ADR 0062).
- **The store's cart** (11.7b, ADR 0098): on the Persian pages alone, in one cookie of the visitor's own browser, bags' codes and
  how many of each and nothing else; names, prices and what is sold out are read from the catalog each time it is shown. Changed
  by the store's own server (Server Actions), with no route and no table of the API's; the API hears of a purchase first when an order is left
  (12.2). Until then the cart ends in the way to the workshop.
- **A customer's login** (12.1, ADR 0099): on `/fa/checkout`, «تکمیل خرید», which nothing leads to until the payment is there. The store's server
  trades his number and the SMS code for a session at the API's `/customer` door and keeps its secret in a cookie no script reads; the browser never sees the API.

## 10. Three languages

Only the **store** is multilingual: Persian, Arabic, English (English confirmed as the third
language, 1405/09/24, ADR 0060). Panels stay Persian. The infrastructure is built once at the
start; translating real content waits until foreign selling is real.

| Concern | Rule |
|---|---|
| Product text | Names and descriptions of models, categories, fabrics, prints and sizes live in translation rows, one table per kind (`product_translations`, …), never in a single Persian column (ADR 0006). The production screens fill only Persian; Arabic and English are optional, typed on the store's card of a model's page and under a fabric's, print's or category's name in the lists, never the same name twice in a language (ADR 0084). The store's API gives each text in the asked language or in Persian, with the language it is in, each text on its own (ADR 0060) |
| UI text | No text in components. Message files per locale; the store's are `web/store/src/i18n/fa.ts`, `ar.ts` and `en.ts` under one type (ADR 0061) |
| API errors | The API returns error codes; each frontend translates |
| Direction | fa and ar are right-to-left, en is left-to-right, set on `<html>` by the language's root layout. Only logical CSS (`start`/`end`), no `left`/`right`; a catalog text in another language than the page's carries its own `lang` and `dir` (ADR 0061) |
| URLs | Locale in the path: `/fa/…`, `/ar/…`, `/en/…`, with `hreflang` links and `x-default` to Persian; `/` always goes to `/fa`, never by the browser's language; one sitemap with every page in every language, one print's and one colour's list among them from four bags on (ADR 0061, ADR 0088). A group and a print by a word of their English name and a number that never changes, `?group=handbags-1`, the same in every language (ADR 0090) |
| Money | Amount + currency code. Price lists per currency. The store shows a price in Rial on Persian pages only; Arabic and English show none, for now (ADR 0060 point 15) |
| Dates | Stored in UTC, Gregorian. Jalali, Hijri or Gregorian is display only |
| Numerals | Persian, Arabic or Latin digits are display only; input is normalized |

## 11. The assistant

Built 1405/10/06 for the panel's how-to (3.11, ADR 0092), off until a service is chosen and its key set. The `Assistant` module
holds the how-to's text, asks a model which piece answers a question, and hands the panel the piece; the model never writes the
steps. The model is reached through an interface in Application (`IAssistantModel`) with its adapter in Infrastructure, as the
SMS provider is (ADR 0044), because which service can be used from Iran may change: address, key and model are settings.

The whole how-to goes with each question. The plan of 1405/10/04 was to send only the pieces a search finds (RAG), since the
cost follows what is sent; measured, the how-to is about 6,000 tokens and not the 20,000 assumed, and a search would lose the
questions the model is there for. Texts that grow, or a dearer service, open it again.

Next, planned 1405/10/04: 3.11b, questions about the numbers, and 11.8, the store's assistant (docs/ROADMAP.md). The door to
them is open because:
- every capability is an Application use case behind the API, with permissions checked there, so an
  assistant can only do what its user may do;
- the API is described by OpenAPI, which maps directly to tool definitions;
- Reports are read-only queries, the natural first thing to expose ("how much do we owe
  contractors this month?");
- the interface to the model knows neither the panel nor the store: each gives it its own texts, and later its own tools.

## 12. Cross-cutting rules

- **Auth (decided in task 0.5, ADR 0012):** no passwords; everyone logs in with an Iranian
  mobile and a one-time SMS code. Own `User` entity in Domain, not ASP.NET Identity. A user logs
  in with one or more numbers, each switched on and off by itself; owner accounts and their
  numbers come only from the server's configuration, so a stolen phone's number can be switched
  off while the owner logs in with his other phone (ADR 0026). A 10-minute
  JWT access token in the body and a 7-day rotating refresh token in an HttpOnly, Secure,
  SameSite=Strict cookie; a reused refresh token revokes the whole session. Endpoints are closed
  by default. Roles: Owner, Manager, Operator, Contractor (10.2, ADR 0046). Policies: `staff` (every staff role), `owner`,
  `owner-or-manager` for a step that moves money after the fact, such as correcting a check (ADR
  0035), `contractor`, and `customer`, the one with an authentication of its own. **A store's customer is no user and has no role**
  (ADR 0099): one secret for 30 days, looked up on every request of `/customer/*`, which only the store's server reaches; the codes the
  store sends have a ceiling, since anyone may ask for one. Two login doors for the workshop's own people (ADR 0046): `/panel/auth` for staff, `/app/auth` for
  contractors, each finding only its own accounts for a number, with its own cookie; the app's
  sessions last 30 days from the last renewal. A contractor's account has no number of its own:
  his profile's mobile is read at every login, and a new mobile or switching him off ends his
  sessions. Each session keeps the number it logged in with, and a renewal is refused once that
  number is no longer the user's, switched on (ADR 0046 point 9). Fine-grained permissions on top;
  `/panel/*` needs a staff role, and a contractor's token can reach only `/app/*` and only that
  contractor's rows; a test checks every route's door. No app route takes the contractor from the
  request: each query finds him from the token's user and checks him active on every request, so
  one switched off is refused (401 `identity.contractor_inactive`) while his token still lives,
  and another's work order answers as one that does not exist (ADR 0047). The app shows him what
  his papers show (the slip, the statement, the receipt) and never what they hide, such as the
  model's rate or another contractor's name, in answers of their own, never the panel's records,
  so a field added for the office never reaches him unseen. Besides the limits per number, one client
  IP may ask for five codes and try ten in ten minutes (ADR 0008).
- **API enums** travel as camelCase names (`"operator"`), never numbers.
- **A save from a stale page (Q.13, ADR 0034):** a record that holds counts or money carries its
  own `revision`, raised by the Domain on every change and kept by EF as the concurrency token;
  its page sends back the revision it showed, and a different one is refused with
  `<module>.<record>_changed` (409). Its own number, not `xmin`, because a change of child rows
  alone would not move the parent's `xmin`. The Phase 1 lists keep "the last save wins". One
  exception: a model's price in the store has no revision; its page sends back the price it showed,
  and two saves in the same instant are not told apart (ADR 0079 point 8, to be asked again when an
  order copies it, Phase 12).
- **Audit (decided in task 0.6, ADR 0013):** every create, change and reversal records user,
  time, trace id, old and new value. An EF interceptor writes the entry in the same save as the
  change; the table is append-only (a trigger refuses UPDATE, DELETE, TRUNCATE). Security
  records (login codes, session tokens), the record of sent SMS (ADR 0044) and the questions asked of the assistant
  (ADR 0092) are excluded (the SMS switches, which people turn, are audited, ADR 0055); secrets such as IBANs are recorded as
  "changed" without values, only whether there was one (ADR 0027). `ExecuteUpdate`,
  `ExecuteDelete` and raw SQL writes are build errors because they skip the audit. The owner
  reads the change history of a model, a contractor and a worker in the panel (1.6.6, ADR 0027):
  one card per save, names instead of ids, the words in the panel.
- **Time:** `IClock` everywhere; business "today" is Asia/Tehran. Instants are `DateTimeOffset`
  in UTC, calendar days are `DateOnly`; calling `DateTime.Now` and its relatives is a build
  error (ADR 0005).
- **Identity of rows (decided in task 0.3):** every entity has a `Guid` id of version 7,
  created in the Domain. Why: the id exists before saving, so related rows can be built in one
  transaction; version 7 is time-ordered, so the index stays compact; and ids cannot be guessed
  by counting, which matters for contractor and customer endpoints. Numbers people read (work
  order number, settlement number) are separate, sequential fields.
- **Errors:** an `Error` is a stable code (`module.reason`, lower case) and a kind (validation,
  not found, conflict, forbidden, rule). It carries no text; the frontends translate the code.
  On the wire every error is a ProblemDetails with `code` and `traceId`: validation 400 (with
  `errors: [{ field, code, args }]`), not found 404, conflict 409, forbidden 403, rule 422, any
  exception 500 `server.unexpected` with no detail (decided in task 0.4, ADR 0011).
- **Use cases (decided in task 0.4, ADR 0011):** `ICommandHandler` / `IQueryHandler`, no
  mediator library; endpoints inject the interface and get the handler wrapped in a decorator
  pipeline (validation now; permissions and transactions later), so no caller can skip it.
  Endpoints are grouped per module in an `IEndpointModule`.
- **Validation:** FluentValidation in Application, run by the pipeline before the handler.
  Built-in rules are translated to generic `validation.*` codes; a rule can name its own code.
  Invariants that must never break are also enforced by database constraints.
- **Database (decided in task 0.2):**
  - PostgreSQL 18. Tables and columns are `snake_case` (EFCore.NamingConventions), because
    PostgreSQL folds unquoted names to lower case and quoted PascalCase names make every
    hand-written query and every report painful.
  - Migrations live in `Infrastructure/Persistence/Migrations` and are created with the pinned
    local tool (`dotnet ef`, version in `dotnet-tools.json`), so everyone generates the same code.
  - `Database:MigrateOnStartup` applies pending migrations before the API accepts requests. It
    is **off by default**, on only in Development, and refused outside Development and Testing,
    so starting the API never changes a schema by surprise. **Production (decided in task 3.1,
    ADR 0008):** migrations are a step of their own, `dotnet Yalfan.Api.dll migrate`, run with
    the table owner's password; the running API connects as `yalfan_app`, which reads and writes
    rows but cannot change the schema, granted by the migration `GrantApplicationRole`, and it
    refuses to start as a superuser or an owner. Why: the table owner can drop the audit's
    append-only trigger (ADR 0013). The integration tests run the same way, so each of them also
    proves the role's rights.
  - `GET /health` answers 200 when the API can reach the database and 503 when it cannot. The
    compose health check and, later, the reverse proxy and the uptime monitor use it.
  - No password is in the repository, not even a development one: docker compose reads `.env`
    (ignored by git, template in `.env.example`) and the API run from the host reads the
    connection string from `dotnet user-secrets`. Why: one rule with no exceptions is easier to
    keep than "secrets are fine when they are only for development".
  - The development database listens on `127.0.0.1:5433` only: 5432 is usually taken by another
    project's PostgreSQL, and a development database has no reason to be on the network.
- **Jobs:** background services inside the API, their work in our own tables (decided in task
  10.1, ADR 0054, instead of Hangfire, named in the first plan): the SMS queue, `sent_sms`, a
  business message stored by the same save as its event, sent in a round every five seconds,
  tried again with Kavenegar's `localid` so it is never sent twice, each delivery fetched; the
  login code through memory, never stored, answered before it is sent. Why not Hangfire: a
  notice saved apart from its event, a login code readable in its job table, and a schema the
  API's role cannot create. The late messages (task 10.5b, ADR 0057) are the first job on the
  workshop's clock: a worker asks every minute whether the day's run is due (09:00 to 20:00 Tehran
  time, the day not yet run), and the run, its messages and the day's row are one save, the day's
  key keeping a second run out. Later jobs (cheque due reminders, the nightly attendance close) are
  background services of the same kind.
- **Logging:** Serilog, structured, configured in appsettings; Seq in development
  (`http://localhost:5342`). One line per request; bodies and query strings are never logged
  (ADR 0011).
- **Testing:** domain unit tests; integration tests against a real PostgreSQL; Vitest for
  frontend logic; Playwright for the main flows (from 2.9), and since 1.7 for screenshots of
  the panel's main pages at desktop and phone width, run in Playwright's pinned Docker image with
  the API answered by sample data, one changed pixel failing (ADR 0028), and since 1.7c for the
  panel's behaviour tests (focus, keyboard, overlays) in the same image (ADR 0030, ADR 0031); the
  contractors' app the same way (ADR 0049), and since 11.2c the store, built and served in that
  image with a stand-in API for its server, in its three languages (ADR 0063). CI
  (GitHub Actions, `.github/workflows/ci.yml`) builds and runs every test on each push, on Linux
  like the production image.
  - Format and lint (decided in task 0.9, ADR 0015): the .NET analyzers and code style rules run
    inside the build, so a violation is a build error everywhere; `dotnet format whitespace`,
    ESLint and Prettier are CI steps. CI runs every check even after one fails, so one push
    reports every problem. Two ESLint rules enforce right-to-left (logical Tailwind utilities
    only) and no Persian text inside components. Line endings are LF everywhere.
  - Integration tests are kept apart by their data, not by wiping it: one database per test
    class, and each test makes its own rows (`ApiFactory.NextMobile()` for a unique mobile),
    finds them by their own ids, and never assumes a table is empty (count only as a
    before/after difference). Why no reset between tests: one database per class already keeps
    classes apart, and the audit trigger (ADR 0013) refuses `DELETE` and `TRUNCATE` on
    `audit_entries`, so a reset tool would have to switch off the guard the tests prove.
  - The tests of one class share the fixture's fake clock, and it only moves forward. A test
    that needs a fixed instant builds its own `FakeTimeProvider`.
- **Backups:** nightly database dump, copied off the server, restore tested before go-live.
  The IBAN key (`Encryption:IbanKey`, ADR 0019) is kept off the server as well, but never next
  to the dumps: without it the IBANs in a restored database cannot be read, and with it beside
  the dump the encryption protects nothing. The restore test includes reading an IBAN back.
  Decided in task 3.3 (ADR 0045): the stack's one-shot `backup` service, from the database image,
  started at 03:00 by a systemd timer; each dump encrypted with gpg for a key pair whose private
  half only the developer holds (the server can write a backup, never read one), with a manifest
  of hashes and rows per table counted from the dump itself; fourteen kept on the server; pulled
  off it (`scripts/backup-pull.ps1`), never pushed from it; checked by the stack check on every
  push and by the server check. The restore (task 3.3b, ADR 0045 points 24 to 37):
  `scripts/restore.ps1`, into an empty database only, here or on the server; decrypted on the
  developer's machine and streamed to the stack's one-shot `restore` service without touching a
  file; checked against the manifest, restored in one transaction, migrated, and proven by the
  API's `check-ibans`, which reads every stored IBAN with the key. The IBAN key's copy is in the
  developer's password manager, and a restore here proves it. The unattended copy off the server
  is 3.3c.
  **The photos** (task 11.4e, ADR 0074), files beside the database (ADR 0067), are backed up by the same
  nightly run after the dump: each photo's folder once, since a photo never changes, encrypted for the same
  key beside a manifest of its own, in the backups' `photos` folder; a photo taken off (its row too, in
  the night's dump) kept on the server while a database backup there may name it, one lost while its row
  is in use never let go of and said; copied off it by `backup-pull.ps1` with the backups. Given back by
  the restore (task 11.4l, ADR 0075): each photo the database uses whose folder is missing, never one taken
  off, never over one in place; decrypted here and streamed to the API's own `restore-photos`, which checks
  each again and moves it into place whole; on the server after the database and the stack, at most 1500 MB
  a run; `restore.ps1 -Photos` gives back the photos alone.
- **Photos (decided in task 11.4, ADR 0067):** the bags' photos are files in a volume of their own, a
  folder per photo, never in the database, since the nightly dump is made in memory. The API makes
  every size when the photo comes, in AVIF and JPEG, with libvips; the file as it was sent is kept for
  a later size and never served, because a phone writes where it was taken in it. `/photos/*` is open
  to anyone, at an address nobody can guess, and kept by a browser for a year. The store shows them at its own
  address, Caddy handing `/photos/*` there to the API too, each page asking for the width it shows
  (task 11.4d, ADR 0068). The colours a buyer finds a bag by are guessed from its photo as it is stored
  (task 11.4g, ADR 0069), since the workshop types none: colour does not matter in production. A store
  bag is a row of its own, made by its first photo, its colours its first photo's guess (task 11.4i, ADR
  0070); where the guess is wrong, the operator taps the right ones on the bag, kept apart from the guess so
  a new one never undoes him (task 11.4j, ADR 0071). A bag's page shows them in a strip swiped by CSS alone,
  each drawn only one ahead of the one in view, since the browser's lazy loading asks for a strip's photos all at
  once; a card's photo grows into it (task 11.4f, ADR 0072). A folder no photo in use has, left by a server that
  stopped while a photo was made, is removed by the API once a day old, and none of the finished ones when the
  database may not be the one of these photos; a photo in use with no folder is said in the log (task 11.4m, ADR 0083). The photos of
  the store's first page are kept, backed up, given back and looked after with them (task 11.4h, ADR 0087).
- **Encrypted columns (decided in task 1.3, ADR 0019):** IBANs are stored with AES-256-GCM and
  a key from configuration, applied to every `Iban` property of the model by type, together with
  the audit's redaction. The API never returns a whole IBAN except to the owner on request.
- **No browser cache for the panel and app APIs (task 1.6.4, ADR 0025; `/app` since 10.3, ADR
  0047):** every answer under `/panel` and `/app` carries `Cache-Control: no-store`, so personal
  data, a whole IBAN shown to the owner, a contractor's account or a login's token do not stay in
  a phone's browser cache. The panel keeps the whole IBAN in one card's state only.
- **Persian order:** a column people read as a sorted list of Persian names gets the ICU
  collation `fa-x-icu` (contractor and worker names, ADR 0019), so the order does not depend on
  the server's locale.
- **Master data is deactivated, never deleted** (ADR 0022): categories, fabrics, prints,
  stages, contractors and workers have an active flag. An inactive item is left out of pickers,
  the API refuses a new link to it, and whatever already points at it keeps it. Models too
  (ADR 0023): one switched off takes no new order, size or rate.

## 13. Deployment (to be settled in Phase 3)

- Docker Compose on one VPS: API, PostgreSQL, the panels, a reverse proxy with HTTPS.
- The server is bought only when Phase 3 starts; until then everything runs on the developer's
  machine. Why: an idle server is only a cost, and its size may still change.
- **Where the store is served from (decided 1405/09/25, ADR 0062):** the same Iranian server, at
  `yalfan.ir`, because the buyers who pay are in Iran and an Iranian server stays open to them
  during a cut of the international internet; a server abroad would be a second one to pay for,
  reading the catalog across the border. Foreign visitors' speed is measured in 11.7c, and a CDN goes
  in front of the store alone if it is poor. `yalfan.com` still only holds the brand.
- Domains: `yalfan.ir` and `yalfan.com`, bought 1405/09/16 (O.1). **The panel and the API
  live only under `yalfan.ir`; `yalfan.com` only holds the brand for now** (decided 1405/09/16).
  The panel's address is `panel.yalfan.ir` (decided 1405/09/17); the workers' and contractors'
  app's is `app.yalfan.ir` (decided 1405/09/19, section 9). `yalfan.ir` became active on
  1405/09/17. Both domains are for now in the developer's name; they move to the owner's before
  eNamad (O.1, with the reason).
  Why: in November 2026 the `.com` domains of several Iranian sites registered through a US
  registrar were put on `clientHold` and went dark, and the National Cyberspace Center advised
  sites to move to `.ir`. The workshop's office must not stop because of a foreign registrar.
  The store is at `yalfan.ir` (ADR 0062); `yalfan.com` is led to it before the store is public (11.7c); whether it is
  ever more than that is asked when foreign selling is real, with `yalfan.ir` kept as its fallback.
- **Behind the reverse proxy (task 3.1, ADR 0008):** the API reads the client's IP and scheme
  from `X-Forwarded-*` only when the request comes from `Proxy:KnownNetworks`, answers only for
  the domains in `AllowedHosts`, and limits login per client IP; outside Development and Testing
  it does not start without either setting.
- **The images and the stack (task 3.1b, ADR 0008 points 16 to 23):** three images (four since 11.2b, below) tagged with the
  commit, `yalfan/api`, `yalfan/db` (creates `yalfan_app` on its first start) and `yalfan/proxy`
  (Caddy with the built panel), shipped as one file made by `docker save`. `deploy/compose.yml`
  runs a one-shot migrate step as the table owner before the API; the database sits on an internal
  network Caddy is not on; only Caddy publishes ports; no image is ever pulled (`pull_policy:
  never`); Caddy and the API run as users of their own, not root; Caddy adds HTTPS, HSTS,
  `nosniff`, a strict Content-Security-Policy and `frame-ancestors 'none'` on every response.
  `scripts/stack-check.ps1`
  runs the stack from its images and checks all of it from outside, in `check.ps1` and in CI.
- **Two sites, one proxy (task 10.4d, ADR 0052):** Caddy serves the panel at `PANEL_HOST` and the
  workers' and contractors' app at `APP_HOST`, from one snippet given each app's folder and door,
  each forwarding only its own door (`/panel/*`, `/app/*`) to the API, whose `AllowedHosts` holds
  both hosts. The stack check checks both alike, and opens each app in Chrome for its own verdict
  on installing it. On the server from 10.4f.
- **The store in the stack (task 11.2b, ADR 0062):** a fourth image, `yalfan/store`, Next.js's
  standalone server as its own user, read only; Caddy's third site, `STORE_HOST`, all of it to the
  store's server and none of it to the API, whose `/store` door only the store's server reads, from
  inside; the store's pages send their own Content-Security-Policy, the panel's with a nonce per
  page for Next.js's inline scripts. The store's server sits on two internal networks of its own,
  one with Caddy and one with the API, so it has no way out of the stack and no reach to the
  database. **Shipped with the others since 11.2d** (ADR 0062 points 17 to 23): always on, `STORE_HOST=yalfan.ir`
  in the server's `.env`, 512 MB of memory at most, and kept from search engines by the proxy until it goes
  public (11.7c). Since 11.7 (ADR 0097) one visitor's address opens so many pages and then waits, counted by the store's own
  server, and `www.yalfan.ir` leads to `yalfan.ir`. What a release runs is read from its own compose, so a rollback past the store needs none.
- **The developer's personal site beside it (task 3.10, ADR 0078):** another project on the same server, its own
  stack in `/opt/personalsite`; Caddy's fourth site, `PERSONAL_HOSTS`, hands its names to that project's one
  gateway on an internal, isolated network, `personal-front`, and adds nothing of Yalfan's. Of Yalfan's services
  only Caddy is on that network, and it calls the API and the store's server `yalfan-api` and `yalfan-store`,
  names no other project has. One deploy at a time (task 3.10c, ADR 0086): what changes the server holds a lock both
  projects take, `~/server-turn/lock`, and a second deploy is refused with the first's name.
- **On the server (task 3.1c, ADR 0008 points 24 to 31):** `panel.yalfan.ir` runs since
  1405/09/18 from `/opt/yalfan` (its `compose.yml` and an `.env` whose keys were made there),
  deployed by `scripts/deploy.ps1` and checked by `scripts/stack-check.ps1 -Server yalfan`, with a
  Let's Encrypt certificate. DNS is ParsPack's, with its CDN off on every record. Until Kavenegar's
  key, login codes go to the API's log there until a set date (ADR 0044 point 16).
- The server was bought and hardened on 1405/09/16. docs/server.md is its runbook since 3.2
  (ADR 0008 points 40 to 44): numbered steps from nothing, each with a check, then how to run it
  and why it is so; the server check reads the machine's own setup too. Two inputs
  for 3.1 come from it: images are built on the developer's machine and shipped with
  `docker save` / `docker load`, because from an Iranian data centre Docker Hub and GitHub can
  drop during national disruptions; and only the reverse proxy publishes ports, because Docker
  bypasses ufw.

### 13.1 Server to buy (recommended 1405/08/28, accepted by the developer)

Sized from this architecture and from the gym project's server, which runs the same stack
(Docker Compose, PostgreSQL, .NET, Caddy) on 2 cores and 4 GB. To be confirmed in task 3.1 with
ADR 0008. Provider: ParsPack (decided 1405/09/16), where the developer already has an account;
prices were not compared, by his choice.

**One Linux VPS in an Iranian data centre, in the developer's name, sized in two steps:**

| Step | CPU | RAM | Disk |
|---|---|---|---|
| Phases 3–10, panels only | 2 cores | 4 GB | about 80 GB SSD/NVMe |
| From Phase 11, with the store | 4 cores | 8 GB | about 120 GB SSD/NVMe |

Why two steps: until the store, the load is about five office users and sixty phone users, which
is light. The store adds public traffic and a permanently running Node.js process (Next.js).
Why the step is safe: the provider must allow a plan upgrade without reinstalling.

**RAM is the binding limit** (as on the gym server), not CPU or disk. Estimated use with the store:

| Part | RAM |
|---|---|
| PostgreSQL | about 1–1.5 GB |
| API (.NET, background jobs, SignalR) | about 0.5–1 GB |
| Store (Next.js) | about 300–500 MB |
| Caddy (HTTPS, panels' static files) | about 100 MB |
| OS and Docker | about 500 MB |
| Headroom (nightly dump, spikes) | the rest |

About 3–3.5 GB in total: it fits in 4 GB with no margin, hence 8 GB from Phase 11. Swap is set
up as on the gym server, so a spike means slowness rather than the OOM killer stopping Postgres.

**Disk:** SSD or NVMe, because database speed follows disk speed. Business data stays at a few GB
even after years; product images (several sizes and formats each), the last days of nightly
dumps and the previous image tags for rollback take most of the space.

**Why Iran:**
- The panel is used in Hamedan over mobile internet; a domestic server answers faster.
- During past cuts of the international internet, domestic servers kept working for domestic
  users. For a system holding sixty people's pay and accounts this is the strongest reason.
- The payment gateway, the SMS panel and later the payout provider usually work best with a
  domestic server, and some accept only Iranian IPs. Ask each one when signing up.

**Foreign store visitors:** nothing is bought for them now. In Phase 11 (ADR 0008) compare a CDN
for the store's pages and images (usually simpler and cheaper) with a small second server abroad
(only if a CDN is not enough). Whatever sits in front must pass WebSockets for SignalR.
*(ADR 0062: the store is on this server; its speed abroad is measured in 11.7c, and a CDN in front of
the store alone comes then if needed. A CDN can keep its built files, not its pages, which carry a
nonce each.)*

**Choosing the provider:**

| Criterion | Why |
|---|---|
| Dedicated public IPv4 | Domain, HTTPS and the attendance device need it |
| Ubuntu LTS image | The gym server's runbook can be reused |
| Plan upgrade without reinstall | Phase 11 changes the plan, not the installation |
| Inbound 80 and 443 open | Let's Encrypt needs 80; some providers block it until identity is verified |
| A custom inbound port can be opened | Some attendance devices push on a fixed port; the model is chosen in 4.0 |
| Clear monthly traffic quota | Panel traffic is small; store images are not |
| Whole-server snapshots | Optional; a full copy before a large upgrade |
| Responsive support | If the server is down at 9 a.m., the workshop's office is down |

Yearly prepayment is worth considering if the provider discounts it, because monthly prices rise
with inflation.

**Not needed:** a Windows server (.NET runs on Linux, which is lighter and cheaper); a dedicated
physical server; a separate database server; a staging server (production images are tested on
the developer's machine first, as for the gym); Seq in production (console logs, as for the gym).

**Around the server:** backups off the server are mandatory because the data is financial: the
office laptop (O.4) pulls the newest nightly dump and copies it to a flash drive, as at the gym.
HTTPS certificates are free and automatic. Domains and the SMS panel are in the owner's name, the
server in the developer's (both domains are in the developer's name until they are moved, O.1).

## 14. Planned ADRs

| # | Decision | Written in |
|---|---|---|
| 0001 | Modular monolith with Clean Architecture | 0.1 |
| 0002 | Money: stored unit, currency code; the Toman words shown under every amount | 0.3 (amended 1405/09/02 and 1405/09/04) |
| 0003 | Rates and prices are copied onto the document; work orders issued: the model's rate or another, both copied, what was issued never changed; the printed slip; giving work out from an order's page | 2.2, 2.9, 2.9d, 2.12b (written) |
| 0004 | Stock: one list of materials, each counted in one unit; what was bought and counted, never what was used | 6.1, 6.2, 6.2b (written) |
| 0005 | Gregorian UTC storage, localized display | 0.3 |
| 0006 | Three-language store, Persian-only panels, catalog text in translation rows | 1.1 (written) |
| 0007 | Attendance device: push protocol and chosen model | 4.0 |
| 0008 | Deployment: the API behind the proxy, two database roles; where the store is served from | 3.1 (written) / 11.2b (ADR 0062) |
| 0009 | One sales order model for every channel | 8.2 |
| 0010 | Payouts: provider port, chosen bank or provider, safety rules | 15.0 |
| 0011 | Request pipeline: handlers, validation, error responses, logging | 0.4 (written) |
| 0012 | Staff log in with an SMS code; JWT and rotating refresh cookie | 0.5 (written) |
| 0013 | Audit: every change recorded in the same save, append-only | 0.6 (written) |
| 0014 | Panel shell: same origin, token in memory, committed OpenAPI contract | 0.8 (written) |
| 0015 | Code checks: format and lint in the build and on every push | 0.9 (written) |
| 0016 | Catalog: numbered models, variants of fabric × colour × size | 1.1 (written) |
| 0017 | Local checks: one script with short output | outside the roadmap (written) |
| 0018 | Production stages: one shared list, no route per model | 1.2 (written) |
| 0019 | Contractors; IBANs stored encrypted, shown masked | 1.3 (written) |
| 0020 | In-house workers: stages as the job, start date, mobile unique among workers | 1.4 (written) |
| 0021 | Piece rates: an append-only rate card per model and stage (per outside part since 2.0c, ADR 0033) | 1.5 (written) |
| 0022 | Inactive master data; the stages in an order dragged by the operator | 1.6.1 (written) |
| 0023 | The model screens: bags per fabric, every size, sizes added later | 1.6.2 (written) |
| 0024 | The rate card screen (on the parts' rows since 2.0c); the money display, the amount and the Jalali date fields | 1.6.3 (written) |
| 0025 | The contractor and worker screens; the IBAN on screen; no browser cache for the panel API | 1.6.4 (written) |
| 0026 | The users screen; owner accounts with several login numbers from the configuration; a 10-minute access token | 1.6.5 (written) |
| 0027 | The change history of a model, a contractor and a worker; an IBAN as set, replaced or removed | 1.6.6 (written) |
| 0028 | Screenshots of the panel: Playwright in its pinned image, the API answered by sample data | 1.7 (written) |
| 0029 | The panel's colours by role, Tailwind's palette off, and the shared page parts | 1.7b (written) |
| 0030 | The panel's overlays on the browser's own dialog; toasts; behaviour tests in Playwright | 1.7c (written) |
| 0031 | The panel's keyboard and data entry: Enter goes forward, the focus on a refusal and after a small form, typed dates, a rate's warning | 1.7d (written) |
| 0032 | The panel's data table: a table and a phone's cards from one list of columns, and its totals row | 1.7e, 2.10 (written) |
| 0033 | Each model's own parts, done outside (with its kind of work) or inside, never moved between the two; the rates per outside part | 2.0b, 2.0c (written) |
| 0034 | Production orders: a line per bag (per size since ADR 0080), numbers from 1, open and closed; a save from a stale page refused by the record's revision | 2.1 (written) |
| 0035 | Deliveries checked as they arrive, three counts in one row; a wrong check reversed by a row of its own, never edited; append-only | 2.3, 2.9b (written) |
| 0036 | Moving work and cancelling a work order: pieces taken back as rows of the deliveries, never an edit; the untouched pieces first | 2.3b, 2.9c (written) |
| 0037 | The ledger: append-only entries signed by their kind, a balance always added up, a mistake reversed once | 2.4 (written) |
| 0038 | Pay lines: each check's good pieces × the copied rate posted with the check, one entry per row; a correction takes it back with its reason | 2.5 (written) |
| 0039 | Advances, payments and deductions typed in the account: a bank transfer behind each payment, the IBAN copied; the account's revision from its typed entries; the account's page | 2.6, 2.10 (written) |
| 0040 | Settlements: a contractor's finished work orders closed under one number, nothing written to the account, its work and balance added up; no change after it | 2.7 (written) |
| 0041 | Credits: an underpaid work order made right in the account by an entry of its own naming it, by the owner or the manager; the work order and its settlement unchanged | 2.7b, 2.9c (written) |
| 0042 | Production progress: read with the order from its work orders, "sewn" the fewest good pieces over the outside parts; the cut and ready counts typed on the order by a route of their own; the progress card and the page's saves in one line | 2.8, 2.8b (written) |
| 0043 | Contractor reports: owed per contractor, never netted; work not returned, the late ones first by the order progress's rule; rework and rejected shares of the pieces finished, over all time | 2.11 (written) |
| 0044 | SMS through Kavenegar: the application's own words with «لغو11» last, one SMS each; every send recorded without its text; a code not sent answered as one sent; the key kept out of the logs | 3.0 (written) |
| 0045 | Backups: a nightly dump on the server at 03:00 by a systemd timer, encrypted with gpg for a key only the developer holds, with a manifest; pulled off the server, never pushed; the restore into an empty database only, decrypted here and streamed, proven by reading the IBANs back | 3.3, 3.3b (written) |
| 0046 | Contractors log in to the app: an account linked to the profile, with no number of its own; two doors that never open for each other; `/app/*`; 30-day sessions; every route's door tested | 10.2 (written) |
| 0047 | The contractor's API: his own rows, found from the token and checked active on every request; what his papers show, in records of their own; no browser cache for `/app` | 10.3 (written) |
| 0048 | The frontends as one npm workspace: `web/shared` as source each app compiles, one lock file, one set of checks over every package | 10.4 (written) |
| 0049 | The contractors' app: its skeleton on the panel's stack, its own API document, the Development code at each door, one login form for both doors, the home (his balance, the work still with him), the UI parts moved to `web/shared` | 10.4b (written) |
| 0050 | The contractors' app: his work orders and a work order's page as his slip says it, with the office's reasons; «بازگشت» back where he came from; the pay from the panel's code; the panel's reason fields say that he reads them | 10.4c (written) |
| 0051 | The contractors' app: his account as his statement says it, the newest first, each settlement at its moment among the entries; a settlement's receipt by its number; the ledger's figures from the panel's code | 10.4e (written) |
| 0052 | Both apps installable from a manifest, with no service worker; icons drawn from the theme; the app's site beside the panel's, each forwarding only its own door; both checked alike, with Chrome's own verdict | 10.4d (written) |
| 0053 | The app offers to install itself: Chrome's offer caught early, the iPhone's Share steps, Samsung Internet sent to Chrome; on the login and the home, on a phone only; «بعداً» for 7 days; still no service worker; the office installs with a VPN on Android | 10.4g (written) |
| 0054 | The SMS queue: our own table, not Hangfire; a notice saved with its event; the login code in memory, answered first; tried again for a day with Kavenegar's `localid`; each delivery fetched; every message's words, two parts at most | 10.1 (written) |
| 0055 | The owner's SMS switches: one per group, a row each from its migration, audited, checked when a message is queued; the business messages sent, newest first, found by name or number, worded again; never a login code | 10.1b (written) |
| 0056 | A contractor's notices on his work and his money: one message per event, queued in the event's own save through `ContractorNotices`, to the mobile on his profile whether active or not; pieces moved told to the one they go to; a check taken back alone said in words of its own | 10.5 (written) |
| 0057 | The late messages: once a workshop day from 09:00 Tehran time and never from 20:00, in one save with the day's row; once per work order ever, kept by its key; the summary to the numbers in the settings (the owner's one for now) that an active staff user logs in with; a work order found late while «دیرکرد» is off stays untold | 10.5b (written) |
| 0058 | A package or the runtime with a known flaw: a package we do not reference pinned to its fixed version in the lowest project that holds it, removed when the package above asks for it; for .NET's own parts the runtime in the image decides, which NuGet audit does not see; a passing build with audit warnings is `WARN` in `check.ps1`, never hidden | 3.8 (written) |
| 0059 | npm packages with a known flaw: the smallest move to the fix (the lock alone, then the package above, then an override), the two-week wait kept with no exception; an ESLint upgrade checked by its printed config and the build output; `npm audit` a `WARN` step in `check.ps1`, an unreadable answer included, not in CI | 3.8b (written) |
| 0060 | The store's API: `/store/{locale}/…` with no login, read only, its own document; a switch per model, off for a new one; only bags still made, a hidden model answered as a missing one; patterns keyed by their lowest bag number; each text in the asked language or in Persian with its language; no price in Arabic and English for now; kept a minute, no cache inside the API | 11.1 (written) |
| 0061 | The store's shell: Next.js in the workspace, each page drawn for each visit; the language in the address, `/` always Persian; the drawing's theme by role under the colour test; faces served by the store; the catalog kept a minute per language by the store's server, the last copy kept; no request to another domain | 11.2 (written) |
| 0062 | The store in the stack: on the Iranian server at `yalfan.ir`; its own image, Next.js's standalone server; Caddy's third site, none of it to the API, whose `/store` door only the store's server reads; the panel's policy with a nonce per page; two internal networks of its own; shipped since 11.2d, always on, 512 MB at most, kept from search engines by the proxy until 11.7c; a deploy reads the images a release runs from its own compose | 11.2b, 11.2d (written) |
| 0063 | The store's screenshots: built and served by its standalone server inside the pinned Playwright image, its `.next` a volume of its own; a stand-in API on its server's side, and a second store reading an API that is down; 21 pictures in three languages; on every page no error, nothing refused by its policy, no request elsewhere; "not found" and the error page left drawn by their scripts | 11.2c (written) |
| 0064 | The store's first page and lists: the choice of group and colours in the address alone, its filters links the server draws whole; no choice offered is empty; a card per pattern, forty a page, twenty on the first page with every model before any model's second pattern; a group's list a page for search engines, a choice of colours not; the photo's frame kept with the bag's own label until 11.4; a print is a word for finding, never part of a bag | 11.3 (written) |
| 0065 | The store's search: in the address beside the filters, run on Enter; every word in the model, group, fabric, colour or number, in the three languages at once, however it is spelled, from the start of a word; a new search among every bag, then the filters narrow it; run by the store's server over its own copies; kept by no search engine | 11.3d (written) |
| 0066 | A bag's page: the pattern and size in the address in one number, chosen by links, only what is sewn offered; its code in the «به زودی» block, to order by telephone; four bags beside it; asked of the API only for a number the catalog has, a copy older than ten minutes renewed first, "not found" never kept; one address per model for search engines; the gallery and zoom with the photos | 11.3b (written) |
| 0067 | The bags' photos: put in by the workshop on the model's page, under the store's switch, of each fabric and colour, dragged into order, the first the main one; files beside the database, a folder per photo; every size made by the API when the photo comes, AVIF and JPEG, with libvips; the file as sent kept and never served; open to anyone at an address nobody can guess; one taken off loses its files and keeps its row | 11.4, 11.4b (written) |
| 0068 | The bags' photos in the store: each shown pattern's photos from the store's API, the catalog only a card's two; at the store's own address, Caddy straight to the API, the store's server forwarding them only where nothing stands in front; AVIF and JPEG in the width each page shows; the second photo only for a pointer that hovers; the second look's card, list and theme; the sample's photos drawn | 11.4d (written) |
| 0069 | The colours guessed from a bag's photo: thirteen fixed names, up to three a bag, read by the API from a small copy as the photo is stored, its ground set aside and each pixel named by OKLab's lightness, chroma and hue; right for a bag alone on a plain ground, weak with people and streets, so the operator puts a guess right (11.4i); the workshop's photos may be in the repository | 11.4g (written) |
| 0070 | The store's bags from their photos: a bag a row of its own, made by its first photo, numbered in the model and never renumbered, with a fabric of the list or none; its colours its first photo's guess; every bag in every size; a model with no bag not in the store; the address `/fa/bags/109?p=2&s=2` and the telephone code «۱۰۹-۲» | 11.4i (written) |
| 0071 | A wrong colour put right: the operator's colours a column of the bag, null for the guess, empty for none, the guess's own again no correction, at most three; the thirteen as circles with no word on each bag's strip; no «ذخیره» button for the photos, the strip saying they are on their way, the browser asking before the page is left, then «ذخیره شد»; the store's hint says a change shows a minute later | 11.4j (written) |
| 0072 | A bag's page in the second look: one strip of photos swiped by CSS's scroll snap, no package; small photos under it on a computer, dots on a phone, the same buttons; each photo drawn one ahead, not by lazy loading alone; the model's bags as squares of their first photo, the chosen edged in olive; the card's photo growing into the page by React's `<ViewTransition>`, one name for the first page's cards and one for the list's, none beside a bag | 11.4f (written) |
| 0073 | A bag's zoom: the large photo opens the browser's own `<dialog>`, mounted only while open; closer by a click, a tap, two fingers or a trackpad, moved by the mouse, a finger or the keys, every gesture the script's own; from photo to photo by a swipe, the arrows or the bar; a photo's largest file only once it is taken closer | 11.4c (written) |
| 0074 | The photos' backup: each photo's folder once, by the nightly run after the dump, tar straight into gpg for the backups' key, beside a manifest of its own; a second copy on the server, a photo taken off kept while a database backup there may name it; pulled with the backups, a photo taken off kept in the encrypted copies; split into 11.4e, 11.4l (the restore) and 11.4m (files with no row) | 11.4e (written) |
| 0075 | The photos given back: by the restore, after the database, each photo the database uses whose folder is missing, never one taken off, never over one in place; from the copies here, decrypted into memory and sent in one stream, framed by length and SHA-256; written by the API's own image and user (`restore-photos`), each tar checked again, moved into place whole; at most 1500 MB a run on the server, `-Photos` for the rest or a photo lost alone; a photo still missing named and the run failed | 11.4l (written) |
| 0076 | A photo's folder moved into place on Windows: a move refused because another program holds a new file in it for a moment (some part of Windows on drive C, under a millisecond) tried again for about a second, each move that waited logged as a warning, then thrown as before; Windows only, the server and CI unchanged | 11.4k (written) |
| 0077 | The story and contact pages: the workshop's number, Instagram, address and hours in the store's own files; a number in public never a login number; dialled whole, shown as each visitor reads it; Telegram on the Arabic and English pages alone; no map and no form; the story's photo the newest bag's first, its words a draft until the workshop writes its own (task 11.3c) |
| 0078 | The developer's personal site on Yalfan's server: its names in `PERSONAL_HOSTS`, HTTPS ended by Yalfan's Caddy, everything handed to one gateway of that project on an internal, isolated network of the two; Yalfan's services called by names no other project has (`yalfan-api`, `yalfan-store`); nothing else shared |
| 0079 | A model's price in the store: one Rial amount for all its bags, none until typed («قیمت را از کارگاه بپرسید»); changed by every staff role, refused from a page showing another price; sent on Persian pages alone; the list's order by price; an absent optional value audited as null | 11.5 (written) |
| 0080 | A production order is a model and a count, per size when it has sizes: no fabric, no colour, no due date (a work order has its own); the lines already entered added up per size; a work order still one number for every size; no way back once an order has lines | 2.12 (written) |
| 0081 | How large a bag is, in the store: width, height, depth and strap in whole centimetres (1 to 300), each optional, of each size or of a model with none, moved to a model's first size; typed under the price by every staff role, the last save standing; named in the store, never «۴۰ × ۳۲ × ۱۲», in all three languages; no field for the body's material or colour | 11.5b (written) |
| 0082 | A model without fabrics and colours: its name, its sizes and its parts; its bags of each fabric, colour and size, their codes and the colour list deleted, code and rows; the fabric list stays for the store's bags; the count's note names the sizes too; the audit keeps the old bags' entries and no history reads them | 2.12c (written) |
| 0083 | The photos' folders no photo in use has: removed by the API as it starts and once a day, only when a day old by the folder's own time; none of the finished ones when more there are not in use than are, or more than ten, since the database may not be theirs; a photo in use with no folder said in the log, given back by a person | 11.4m (written) |
| 0084 | Arabic and English texts of the catalog: each optional, typed one language at a time on a model's store card, a fabric's and category's under its name; no two alike in a language, capitals aside; English refused with a Persian letter in it, Arabic given its own yeh and kaf; a size's name offered from the last model that has it; in the history a change of the model, never its making | 11.5c (written) |
| 0085 | A bag's prints: none to three words from one shared list, by which a buyer finds it in the store, apart from its fabric; a row of the list's filters (`print=`) and a search word in the three languages, written on no card and no bag's page; switched off, gone from the store until back on; never asked by production | 11.5d (written) |
| 0086 | One deploy at a time on the server two projects share: an exclusive `flock` on `~/server-turn/lock`, held by whatever changes the server, for Yalfan its start script and not its upload; a second deploy refused with the first's name; a log both write |
| 0087 | The store's first page in the second look: every place filled from the bags' photos until the workshop puts its own in, on the panel's page «فروشگاه», one photo for the top, each group and each of the three steps; a table of its own with the bags' files, sizes, backup and restore; the newest bag at the top and its way in; a group's two newest bags side by side; a print a close look at a bag's cloth; no collections for now | 11.4h (written) |
| 0088 | The store for search engines and messengers: a priced model told as a product, none in Arabic and English; each page's way; one print's or one colour's list a page of its own from four bags on; a link opens with its bag's photo, all of it in the page's head; one sitemap, and a robots.txt that refuses nothing | 11.6 (written) |
| 0089 | The store's speed kept: on a phone's first visit at a slow 4G, the first page, a list and a bag's page each held to a weight besides photos, a weight of photos and a time to its large photo, by `speed.spec.ts` with the store's screenshots, alone, through a door like Caddy's; the limits a little over today's, the brief's 1.5 s met on an ordinary 4G; a Persian page's few Latin letters in two pieces cut from the faces' files | 11.6b (written) |
| 0090 | A group's and a print's address in the store: a word from its English name to be read and a number of its own to be found by, `handbags-1`, or the number alone while it has no English name; the same in the three languages; an address with an older word opens the same list; the API sends the two in place of the id | 11.6c (written) |
| 0091 | The how-to in the panel: a page «راهنما» for every staff role, one short piece per job at an address of its own, its title the question; a button's name read from the screens' own words, never written out, so it cannot grow old; no pictures; found by a question as people say it, in the page itself | 3.5b (written) |
| 0092 | The how-to's assistant: a model at an Iranian service chooses the piece that answers a question and says why in a sentence, never the steps; the whole how-to with each question; asked by its button alone, in the how-to's page; the month's ceiling on the service's key, a day's limit here; questions kept 90 days without who asked; the service chosen by a trial on the same questions | 3.11 (written) |
| 0093 | The workshop's own accounts, its bank accounts and its cash: what is in one is its rows added up; a mistake taken back by a row; its first day's balance always asked, and no row of a day before; a transfer two rows, written and taken back together; the owner and the manager alone; their screens; a contractor's payment a row of the bank account it left | 7.1 (written), 7.1b, 7.1c |
| 0094 | A figure of an earlier visit is never shown as today's when it could not be read again: a read with the line down fails and says so in both apps, even when the browser knows it is offline, and is made again when the line is back; what a page read itself stays | 7.1e (written) |
| 0095 | The workshop's texts under every bag: care, delivery and returns, one each for the whole store in three languages, written on the panel's page «فروشگاه» and folded on each bag's page; a language not sent is left as it is; the first words put in by the migration | 11.5e (written) |
| 0096 | What the workshop's money goes on: money that went out names one category of a list the workshop keeps, picked with one press, words only for «متفرقه»; the account's row is the expense, written nowhere else; a category's kind never changes, and what the owner took is no expense; each month's cost is those rows and the contractors' payments added up, by the day the money went; what comes every month has a day from which the panel reminds of it, and never records it | 7.3 (written), 7.3b, 7.3c |
| 0097 | The store ready for eNamad: the terms of purchase, with the workshop's own texts on delivery and returns, and the privacy page, on every footer with the address and the numbers; 240 pages at once and 4 a second for each visitor's address, counted by the store's server; `www` led to the store; a page named in Persian alone kept from search engines in Arabic and English | 11.7 (written) |
| 0098 | The cart: one cookie of the visitor's own, bags' codes and counts alone, open to anyone, on the Persian pages alone; changed by the store's own server and working with no script; the box to buy at the foot of the screen; a bag switched «تمام شد» in the panel stays in the store and out of the cart; it ends in the way to the workshop until a bag is paid for in the store; the store's `Referrer-Policy` is `same-origin`, or its forms fail with no script | 11.7b (written), 12.2 |
| 0099 | A customer's login: a mobile and a code on «تکمیل خرید» alone; a customer is no user; one secret for thirty days, kept by the store's server in a cookie and asked of the database on every request; a door of his own, `/customer`, reached only from inside the stack; ten codes a day to a number, a ceiling over all, and a limit for each visitor's address | 12.1 (written), 12.2, 12.1b |
