# Yalfan — Finished tasks

The entries of finished tasks, moved out of `docs/ROADMAP.md` with their «Done» reports, so the
roadmap that every session and every review reads stays short (task 1.6.5b, 1405/09/05). Each
entry is as it was when its task finished: what was asked, what was delivered, how it was
checked and what was found on the way. Search for a task's number rather than reading the whole
file. The decisions each phase rests on, and the open questions, stay in the roadmap.

When a task is finished, its whole entry moves here, under its phase, and one status line stays
in the roadmap with anything still open.

## Phase 0 — Foundation

- **0.1 Solution skeleton.** `Yalfan.Domain/Application/Infrastructure/Api`, central package
  versions, `global.json`, ADR 0001. *Done when:* the solution builds and an empty test project runs.
  **Done 1405/08/24:** build has 0 warnings, 1 test passes. `Yalfan.Api.IntegrationTests` was
  left to 0.7 because it needed a database and auth to test anything; it was created in 0.4
  instead, because the request pipeline can be tested without a database.
- **0.2 Database and Docker.** PostgreSQL in Docker Compose, `AppDbContext`, snake_case naming,
  first migration, health check. *Done when:* `docker compose up` gives a healthy API with a database.
  **Done 1405/08/24:** both containers report healthy; `/health` gives 200, and 503 while the
  database is stopped. Checked by hand: automated database tests start in 0.7. `IAppDbContext`
  is added with the first entity (0.5), because an interface with no members protects nothing.
- **0.3 Common building blocks.** `Entity`, `Result`, `Error` codes, `Money` (amount + currency),
  `Quantity` (amount + unit), `IClock`. ADRs for money unit and date storage. *Done when:* unit
  tests cover Money and Quantity arithmetic and rounding.
  **Done 1405/08/24:** 71 unit tests pass; ADR 0002 (Rial everywhere) and ADR 0005. Only the
  unit `piece` is fixed in code; the real units are asked in Phase 6.
- **0.4 Request pipeline.** Use-case handlers, FluentValidation filter, `Result` → ProblemDetails
  with error codes, Serilog. *Done when:* a sample endpoint returns a coded validation error.
  **Done 1405/08/27:** 94 tests pass (23 new), build has 0 warnings; ADR 0011. Validation runs as
  a decorator in Application rather than an endpoint filter, so jobs and later callers cannot
  skip it. The sample use case lives only in the test project. Seq runs in compose on port 5342.
  `Yalfan.Api.IntegrationTests` exists now, without a database; 0.7 adds PostgreSQL to it.
- **0.5 Staff auth.** Identity, JWT with refresh, roles Owner / Manager / Operator, password policy
  and lockout, seeded Owner. *Done when:* integration tests cover login, refresh, lockout, role denial.
  **Done 1405/08/27:** 172 tests pass, build has 0 warnings; ADR 0012. Changed during the task by
  the developer: **no passwords**, staff log in with mobile + SMS code, so "lockout" became the
  code limits (5 wrong tries, 2-minute wait, 5 codes an hour), and ASP.NET Identity was replaced
  by a small `User` entity. Only the owner adds users, and only managers and operators. SMS goes
  to the log until the real provider (3.0). The PostgreSQL test base (Testcontainers) was brought
  forward from 0.7.
- **0.6 Audit.** Interceptor that records user, time, old and new values for every change.
  *Done when:* changing a record in a test produces a readable audit entry.
  **Done 1405/08/28:** 191 tests pass, build has 0 warnings; ADR 0013. The entry is written in
  the same save as the change; a database trigger keeps `audit_entries` append-only; login codes
  and session tokens are excluded; a field can be recorded as "changed" without its values (for
  IBANs in 1.3); `ExecuteUpdate`, `ExecuteDelete` and raw SQL writes are build errors.
- **0.7 Integration test base.** Real PostgreSQL per test run, authenticated test clients per role.
  Also the day-boundary test of `SystemClock` (ADR 0005), which has no test project until now.
  *Done when:* the auth tests run on it in CI.
  Already done in 0.5: one Testcontainers PostgreSQL per run, one database per test class, a fake
  clock and SMS sender, `CreateClientAsAsync(role)`. Left for 0.7: data reset between tests if
  needed, the `SystemClock` test, and running it all in CI.
  **Done 1405/08/28:** 200 tests pass locally (9 new), build has 0 warnings. CI runs build and
  every test on each push (`.github/workflows/ci.yml`, GitHub Actions on Linux); its first run
  is the developer's next push. **No data reset between tests**, decided in this task: tests are
  already kept apart by one database per class and their own rows, and a reset tool would need
  the audit trigger (ADR 0013) switched off, since it refuses `DELETE` and `TRUNCATE` on
  `audit_entries`. The isolation rule is in docs/ARCHITECTURE.md section 12. The `SystemClock`
  test checks the Tehran day boundary in winter, in summer and in a past daylight-saving summer;
  a fixed +03:30 offset was tried and fails it.
- **0.8 Panel shell.** `web/panel`: React, Vite, Tailwind, RTL, Persian font, login, sidebar,
  typed API client generated from OpenAPI, Jalali dates, money formatting. *Done when:* the Owner
  logs in and sees an empty dashboard.
  **Done 1405/08/28:** checked in Chrome against a throwaway database: login with Persian
  digits, the Persian message for a wrong code, the dashboard, the session kept across a
  reload, logout. 204 .NET tests (4 new) and 23 panel tests pass; build has 0 warnings and 0
  type errors; CI has a panel job. ADR 0014: one origin and no CORS, token in memory, the
  committed contract `web/panel/openapi/panel.json` kept equal to the API by a test, numbers
  only as JSON numbers. Not checked by eye: the phone drawer (the browser window could not be
  narrowed). Found on the way: Vite cannot run from a path containing `#`; the developer moves
  the checkout out of `c#project`.
- **0.9 CI.** Build, tests, lint and format checks on every push. *Done when:* a failing test
  fails the pipeline.
  Build and tests on every push exist since 0.7, brought forward because 0.7's own check was
  "runs in CI". Left for 0.9: lint and format checks (.NET and the panel from 0.8), and proving
  that a failing test turns the run red.
  **Done locally 1405/08/29; the red run on GitHub waits for the developer's push.** ADR 0015.
  204 .NET tests and 26 panel tests (3 new) pass; build has 0 warnings; every check exits
  non-zero on a deliberate error. The .NET lint is the build itself (`AnalysisMode` Recommended,
  code style enforced, warnings are errors); `dotnet format whitespace`, ESLint (type-checked,
  `--max-warnings 0`) and Prettier are CI steps, and every check runs even after one fails. Two
  ESLint rules enforce logical Tailwind utilities and no Persian text in components. LF line
  endings everywhere, because Windows and the Linux runner disagreed. Not adopted: the
  unused-using rule in the build, because it puts XML comments into the panel's contract.
  Found on the way: queries threw a plain object (now `ProblemError`), the drawer closed through
  a `setState` in an effect, and the Docker image needs `.editorconfig` copied in (it failed on
  CA1716 without it; the image builds now). Proof on GitHub: push `main` (the first CI run ever, expected green),
  then the throwaway branch `ci/prove-red`; expected red at .NET Format and Test and panel Lint,
  Format and Test, with both Builds green; then delete the branch.
  *Proven 1405/09/06:* `ci/prove-red` (run 44955474489) failed at exactly those five steps with
  both Builds green; `main` at `ccfb26a` (run 45979151572) passed. The branch was deleted on
  GitHub and locally. Read with `gh`, installed that day so a session can read CI results itself.

## Phase 1 — Master data

- **1.1 Catalog core.** Product (model: system number + name), Variant (fabric × colour ×
  optional size → SKU), Category, Fabric, Colour, Size, `ProductTranslation` with locale
  (Persian filled, others empty). *Done when:* a product with three colours can be created and
  read back through the API.
  **Done 1405/09/01:** 256 .NET tests pass (52 new: 29 domain, 23 integration on PostgreSQL),
  26 panel tests pass, build has 0 warnings; the operator creates a model with three colours and
  reads it back (`ProductTests`). ADR 0006 (Persian-only panels, catalog text in translation
  rows, one table per kind) and ADR 0016 (numbered models, variants, SKUs). API under
  `/panel/catalog`: categories, fabrics and colours (add, rename, list); models (create with
  sizes and variants in one request, add a variant, read, search by number or name with pages).
  Persian names are normalized (Arabic «ي» and «ك», spaces) before checks and search. Found on
  the way: the audit wrote a composite key's enum part as `Fa`, not the stored `fa`; the key now
  goes through the value converter (ADR 0013 updated). Left for 1.6 with the screens: renaming
  a model or changing its category, deactivating models and variants, adding a size to an
  existing model.
- **1.2 Stages.** One shared stage list, no route per model (changed on 1405/09/01 from "stages
  and routes", see the answers above). *Done when:* a new database has the three stages, and a
  stage can be added, renamed and listed through the API, with audit.
  **Done 1405/09/01:** 271 .NET tests pass (15 new: 6 domain, 9 integration on PostgreSQL),
  26 panel tests pass, build has 0 warnings. ADR 0018. API `/panel/production/stages` (list,
  add, rename) for every staff role; the migration `AddStages` inserts «برش», «دوخت»,
  «بسته‌بندی» once, in the order of the work, and the list keeps that order. The name is one
  Persian column, not translation rows, because stages never appear in the store. No delete;
  deactivation comes with the 1.6 screens, like the catalog lists.
- **1.3 Contractors.** Profile, phone, which stages they do, active flag, optional IBAN (checksum-validated, stored encrypted, shown masked; used by Phase 15). *Done when:* CRUD plus
  search by name and phone work, with audit.
  **Done 1405/09/02:** 342 .NET tests pass (71 new: 33 domain, 38 integration on PostgreSQL),
  26 panel tests pass, build has 0 warnings. ADR 0019. API `/panel/parties/contractors` for every
  staff role: search (part of the name or of the mobile in one box, Persian alphabetical order,
  active filter, pages), read, add, save the profile, deactivate and activate, set or remove the
  IBAN on its own request; the whole IBAN only for the owner (`GET …/{id}/iban`, logged). The
  stages are a table with foreign keys to `stages`. IBANs: `Iban` value object (ISO 13616 check,
  Iranian only), AES-256-GCM with the key `Encryption:IbanKey` (`IBAN_ENCRYPTION_KEY` in `.env`),
  applied with the audit's redaction to every `Iban` property by type, so 1.4 needs no new code
  for it. The API refuses to start without the key; losing the key loses the IBANs, so it is
  kept off the server, apart from the backups (ARCHITECTURE.md 12). Found on the way: the audit
  wrote nothing for a row that is only its key (a contractor's stage); such link rows now record
  their key columns (ADR 0013 updated).
- **1.4 Workers.** In-house worker profile, job, start date, active flag, optional IBAN as in 1.3. *Done when:* same as 1.3.
  **Done 1405/09/02:** 382 .NET tests pass (40 new: 11 domain, 29 integration on PostgreSQL),
  26 panel tests pass, build has 0 warnings. ADR 0020. API `/panel/parties/workers` for every
  staff role, the same shape as the contractors: search (part of the name or of the mobile,
  Persian alphabetical order, active filter, pages), read, add, save the profile, deactivate and
  activate, set or remove the IBAN; the whole IBAN only for the owner, logged. The stages are
  `worker_stages` with foreign keys to `stages`; the start date is a `date` column. The IBAN
  needed no new code: the encryption and the audit's redaction apply to it by type (ADR 0019).
  The name and notes checks, the stage lookups and the search box are shared with the
  contractors; there is no common base class, because the two diverge from Phase 4.
- **1.5 Rate cards.** Rate per product × stage, with a start date; history kept. *Done when:* the
  rate valid on a given date can be queried and old rates are never overwritten.
  **Done 1405/09/02:** 412 .NET tests pass (30 new: 12 domain, 18 integration on PostgreSQL),
  26 panel tests pass, build has 0 warnings. ADR 0021. `PieceRate` entries (model, stage, Rial
  amount, start date, entry time) in `piece_rates`, the first money in the database (`amount`
  bigint, `currency`). API `/panel/production/rates` for every staff role: add a rate; the
  model's rate card on a day (default today in Tehran), every stage in the order of the work
  with its rate in force or none; the history of a model or of one stage, newest first, with
  replaced entries flagged. A trigger refuses UPDATE, DELETE and TRUNCATE on the table, proven
  by tests. Found on the way: the audit skipped complex properties, so a `Money` would have been
  saved without its amount in the history; their parts are now audited as fields named after
  their columns (ADR 0013 updated).

### 1.6 Panel screens

The entry of 1.6 itself stays in the roadmap until its last part is finished.

  - **1.6.1 Lists and stages.** The panel's shared list parts; fabrics, colours and categories
    on one page with tabs, the stages on their own: add, rename, deactivate and activate; the
    stages dragged into the order of the work. API: an active flag on the four lists, refusing
    new links to inactive items, a stage position. *Done when:* the operator adds, renames,
    deactivates and activates a category, fabric, colour and stage, and drags a stage into
    place, and the API refuses a new link to an inactive item (with tests).
    **Done 1405/09/03:** 446 .NET tests pass (34 new: 13 domain, 21 integration on
    PostgreSQL), 42 panel tests pass (16 new), build has 0 warnings. ADR 0022. API: `…/deactivate`
    and `…/activate` for categories, fabrics, colours and stages; `PUT
    /panel/production/stages/order` with the whole list (a list made from an old copy is
    refused with `production.stage_order_outdated` and changes nothing); `catalog.*_inactive`,
    `parties.stage_inactive`, `production.stage_inactive` for new links to inactive items. Every
    list of stages (stage list, contractors, workers, rate card, rate history) now follows the
    position instead of the id. Panel: «فهرست‌ها» (`/lists/fabrics|colours|categories`) and
    «مراحل کار» (`/stages`) in the sidebar; names edited where they stand, a switch for active,
    stages dragged by a handle (mouse, finger, or arrow keys) on Pointer Events, no library.
    Changed while building: inactive rows stay in place, greyed, instead of moving to the end,
    so the switch stays under the finger and the stage list never misstates the order.
    Checked in Chrome against a throwaway database (dropped afterwards): adding, the duplicate
    name message, renaming in place and Escape, the switch, the tabs, a stage dragged with the
    mouse and moved with the arrow keys, the order kept after a reload, no console errors.
    Found on the way: an add that took two seconds left the button disabled, so a second Enter
    was lost and the next name typed meanwhile was erased; the field now empties when a name is
    sent and a refused one comes back. Not checked by eye: the phone width (the browser window
    was minimized), so the drag by finger waits for a check on a real phone.
  - **1.6.2 Models.** Search and pages; create a model with its sizes and variants; the model
    page. API: rename a model, change its description and category, deactivate models and
    variants, add a size to an existing model.
    **Done 1405/09/03:** 475 .NET tests pass (29 new: 17 domain, 12 integration on
    PostgreSQL), 56 panel tests pass (14 new), build has 0 warnings. ADR 0023. API under
    `/panel/catalog/products/{id}`: save the name, description and category (`PUT`);
    `…/deactivate` and `…/activate`; several bags in one request, all or none (`POST
    …/variants`, replacing the one-bag request); `…/variants/{variantId}/deactivate|activate`;
    sizes added (`POST …/sizes`), renamed (`PUT …/sizes/{sizeId}`) and reordered (`PUT
    …/sizes/order`). Every change answers the whole model. A deactivated model takes no new
    bag, size (`catalog.product_inactive`) or rate (`production.product_inactive`). Migration
    `SizePositionNotUnique`. Panel: «مدل‌ها» (`/models`, search and pages in the address),
    «مدل تازه» (`/models/new`), and the model's page (`/models/:id`).
    Checked in Chrome against a throwaway database (dropped afterwards), at a phone width of
    390 px: no sideways scrolling on any of the pages; a new model with two sizes and three
    fabric and colour pairs made six codes in order; the duplicate size typed on an Arabic
    keyboard, the empty name, the missing sizes and the taken name are refused with their
    messages; renaming, the category, the description, the model's and a bag's switch, a size
    added to a model with sizes and to one without, sizes renamed, moved with the arrow keys and
    dragged with a real mouse, more bags added with the locked ticks; the search by Persian
    digits and by a name typed on an Arabic keyboard, two pages and the back button; the stages
    and the lists of 1.6.1 again; no console errors. The Chrome window was minimized and could
    not be restored from the tools, so the phone width was a 390 px frame inside the page,
    measured through the DOM, not seen by eye. Found on the way and fixed: a quick drag released
    before React had drawn its last move dropped the row one place short, or not at all (also
    on the stages, ADR 0022 updated); the button that removes a typed size was 28 px, now 36;
    a page change in the model list now scrolls back to the top. Still to check on a real
    phone: the drag by finger.
  - **1.6.3 Rates and the money display.** The Rial figure with the Toman line and words; the
    amount field with its live line; the Jalali date field; a model's rate card, a new rate, the
    rate history. Ends with the check of 1.6: a real model entered with its rates without help.
    **Done 1405/09/04** (except the check of 1.6, which waits for the developer): 475 .NET tests
    pass (none new: the API did not change), 101 panel tests pass (45 new), build has 0
    warnings. ADR 0024. Panel: the «نرخ کنترات» card on the model's page, under the name: each
    active stage in the order of the work with today's rate, its start date, a raise entered for
    later, and its history (today's, still to start, past, corrected); a tap on a rate opens a
    form for a new one, a tap on an entry of the history corrects it on its date, and the form
    says what saving will do. Shared parts: `Money` (the Rial figure and the Toman words under
    it), `AmountField` (grouped in threes while typed, Persian, Arabic and Latin digits, the
    caret kept in place, 15 digits at most), `JalaliDateField` (day, month and year lists through
    the browser's own Persian calendar, Esfand 30 only in a leap year), and the Persian number
    words. Checked in Chrome against a throwaway database (dropped afterwards): a new model with
    no rate; a rate typed in Persian digits; a zero refused with its message; a raise from 1 Dey
    shown on the card; a correction from the history, the old entry marked corrected; a rate
    from 1404 that only joins the history, whose history opened by itself; a digit typed in the
    middle of an amount and deleted, a letter and a comma dropped, the caret in place each time;
    Esfand 30 in 1403 and not in 1404; Escape; an inactive model with no new rate; a deactivated
    stage left out of the card; the lists, stages and models pages again; no console errors.
    The phone width was a 390 px frame inside the page, measured through the DOM (no sideways
    scrolling; the three date lists on one row) and seen in a screenshot. Found on the way and
    fixed: the «اصلاح‌شده» label was struck through and hard to read; the year list fell to a
    second line on a phone.
  - **1.6.4 Contractors and workers.** Search with the active filter and pages; the profile
    form with stages; the IBAN (last four digits; the whole number only for the owner).
    **Done 1405/09/04:** 479 .NET tests pass (1 new: every `/panel` answer, a refusal too, carries
    `Cache-Control: no-store`), 127 panel tests pass (26 new), build has 0 warnings. ADR 0025.
    API: only that header, set by a middleware before the error handler. Panel: «کنتراتی‌ها»
    (`/contractors`, `/contractors/new`, `/contractors/:id`) and «کارگران ثابت» (`/workers/…`) in
    the sidebar, one set of components for both. The list: one search box for part of the name or
    of the mobile, twenty per page, only the active people unless «غیرفعال‌ها هم دیده شوند» is on,
    all in the address. The new-person form: name, mobile, stages, a worker's start date (empty
    until picked, forty years back to this year, newest first), the optional IBAN and notes; every
    refusal under its field. The person's page: name, mobile and notes edited in place, each stage
    tick saved at once (a contractor keeps his last one), a switch, a worker's start date in a
    small form; its changes go one after another, each built from the last answer. The IBAN card:
    «•••• ۱۰۰۱», a form with IR fixed and the digits grouped as on a bank card, «پاک کردن شبا»
    inside it; for the owner «نمایش کامل» with «کپی». Shared parts taken out on the way: the search
    box, the pager and the list's address (the models page uses them now), the choice chip (the
    bag picker uses it), the IBAN field, a notes field, the mobile shown grouped, and an empty
    state for the Jalali date field (the rate form is unchanged).
    Checked in Chrome against a throwaway database (dropped afterwards), 27 contractors and 4
    workers: Persian alphabetical order and two pages; the search by Persian digits of a mobile;
    the back button; the inactive switch; a whole IBAN shown to the owner, copied in Latin digits
    and logged by the API; the notes left by tapping a stage, both saved; a contractor's last stage
    locked; a taken mobile refused with its message, a new one saved from Persian digits and from
    +98; a short IBAN, a mistyped one (refused by the API) and the caret kept when a digit is typed
    in the middle; an IBAN replaced and removed, the whole number on show gone with it; a
    deactivated stage kept on a worker who had it and left out of a new form; a future start date
    refused under the field; the search text not carried from one list to the other; the models
    page, a new model with the shared chips, and the rate form's date field again; no console
    errors. The phone width was a 390 px frame inside the page, measured through the DOM (no
    sideways scrolling on any of the seven pages) and seen in screenshots. Found on the way and
    fixed: a note saved by tapping a stage could be undone by the stage's save, both sending the
    whole profile at once (the page now sends its changes one after another); the IBAN field
    showed its hint under the error, and a refused IBAN left the caret out of the field.
    Fixed after the review the same day (asked by the developer: no bug left behind), each seen
    in Chrome before and after: the models page had the same gap, a description left by choosing
    a category vanished from the screen and the next save would have erased it (its changes now
    go through the same queue, `useSerialWrites`); in all three lists the sidebar link to the same
    list cleared the address but the old search came back from the box, and a page past the last
    one said the list was empty. Checked again: the model's description and category together,
    sizes added and moved, the model's and a bag's switch, new bags; the notes and a stage on a
    contractor; the back button and a space typed in the middle of a search.
    Reviewed the same day by the `reviewer` agent (twice), and fixed: a person's or a model's page
    kept its state when it went straight to another record (now keyed by the id; seen in Chrome
    with an open IBAN form); the contractor's last-stage lock tested through the code the page
    runs; tests for "each change from the last answer"; the search box no longer erases a letter
    typed while its own search reaches the address; placeholder data no longer moves a valid
    page. Left open for the developer: Q.13 (two users saving the same record) and whether the
    panel gets component tests (ADR 0025, "Not decided here"). 135 panel tests pass.
  - **1.6.5 Users and login numbers.** The owner's users screen. API: list users, deactivate and
    activate, change a mobile (ending the user's sessions), correct a name and a role; owner
    accounts with several login numbers from the configuration (added 1405/09/05, ADR 0026).
    **Done 1405/09/05:** 525 .NET tests pass (46 new: 12 domain, 34 integration on PostgreSQL),
    145 panel tests pass (10 new), build has 0 warnings. ADR 0026. A user logs in with one or more
    numbers (`user_login_numbers`, migration `UserLoginNumbers`, which copies each user's number);
    a login code, its wait and its hourly limit belong to one number. `Identity:Owners` replaces
    `Identity:SeedOwner` (the old setting stops the start): owner accounts are created or given
    their missing numbers at start, never switched back on; compose, `.env.example` and the README
    follow. API, owner only: `GET /panel/users`, `PUT …/{id}/name|role|mobile`,
    `POST …/{id}/deactivate|activate`, `POST …/{id}/numbers/{numberId}/deactivate|activate`; a new
    number, a deactivation and a number switched off revoke every session of the user; one number
    always stays on (`identity.last_login_number`); an owner account is locked otherwise
    (`identity.owner_locked`). The access token lives ten minutes; `/panel/auth/me` carries no
    mobile. Panel: «کاربران» (`/users`) in the sidebar for an owner only, «not found» for anyone
    else; a card per user with the name edited in place, the role as two chips, the number edited
    in place with a line saying the user will be logged out everywhere, a switch; an owner
    account with a switch per number, the last one on locked; the new-user form starting at
    «اپراتور دفتر». Checked in Chrome against a throwaway database (dropped afterwards): the two
    owner accounts from the configuration, the developer's single number locked; a name corrected
    in Persian; the empty form and a taken number (the owner's second, typed in Persian digits)
    refused under their fields; a user added; his role changed; his number changed from +98 with
    the line shown while typing; deactivated with its note and activated; the owner's second
    number switched off from his own session, which went to the login at once; that number then
    got no code while the first logged in, with the first locked as the last one on; the second
    switched back on without logging out; a manager saw no «کاربران» and `/users` said not found;
    the contractor and model pages again; no console errors. The phone width was a 390 px frame
    inside the page, measured through the DOM (no sideways scrolling), not seen by eye: the
    Chrome window was minimized and screenshots timed out. Found on the way and changed: the
    stolen-phone hint is shown only on an account with more than one number.
    Reviewed the same day by the `reviewer` agent, and fixed: a thief whose page on the stolen
    phone still worked could switch the stolen number back on, so a number of one's own account
    is now switched back on only by another owner account (`identity.own_number_switch_on`; seen
    in Chrome: locked on the owner's own card, free on the developer's); "one number stays on" is
    also a constraint trigger in the database, against two switches at once; the same number
    under two configured accounts stops the start; a configured account none of whose numbers is
    left is logged as a warning, and compose has a spare slot per account, with the way to change
    a number written in `.env.example` and the ADR; the numbers are listed in number order, since
    ids made in the same millisecond have no order (a test would have failed now and then).
  - **1.6.5b Housekeeping (asked by the developer on 1405/09/05, for the next session).** The
    review of 1.6.5 alone took about 158k tokens and the 1.6.5 session reached 360k in context,
    so the developer asked for these, in one session, before 1.6.6:
    1. **The real login numbers in the local configuration.** The developer's own owner account
       and the workshop owner's account, in the git-ignored `.env` (`DEVELOPER_MOBILE`,
       `OWNER_MOBILE`, with `DEVELOPER_FULL_NAME`, `OWNER_FULL_NAME`) and in user-secrets
       (`Identity:Owners:…`, README). The numbers are in the session's private memory note
       (`owner-login-numbers`), never in the repository. Ask the two names, and whether the third
       number (the one not yet placed) is the owner's second (`OWNER_MOBILE_2`).
    2. **Each task in a new session.** A long session sends its whole context again with every
       message; write it into CLAUDE.md's workflow: when a task is committed, the session ends.
    3. **A lighter roadmap.** Move the «Done» reports of finished tasks into
       `docs/roadmap-done.md` and leave one status line per task here, because every session and
       every review reads this file and it grows with each task (83 KB on 1405/09/05). Update
       "Where things are" in CLAUDE.md.
    4. **Ask before the review, and choose its model.** Before running `reviewer`, the session
       asks the developer, saying which model it chose and why: Sonnet for an ordinary task,
       Opus for one that touches money, access, login or the audit, where a missed rule costs
       most. The session chooses; the developer only says yes or no. Written into CLAUDE.md's
       workflow; the model is passed with each call, not fixed in `.claude/agents/reviewer.md`.
    5. **A narrower review brief.** The session hands the reviewer the risky files and the ADR
       sections to read; the reviewer greps the task's lines in the roadmap instead of reading it
       whole, and skips what no rule covers. Written into `.claude/agents/reviewer.md`.
    6. **Smaller tasks.** When a task grows while it is planned (as 1.6.5 did with the owner's
       numbers), it is split before building, so each diff and each review stays small. Written
       into CLAUDE.md's workflow.
    *Done when:* the numbers log in on the local panel; CLAUDE.md, `.claude/agents/reviewer.md`
    and the roadmap carry the rules above; `scripts/check.ps1` is green.
    **Done 1405/09/05:** no code changed; 525 .NET tests and 145 panel tests pass, build has 0
    warnings. Not reviewed by the `reviewer` agent: asked under the new rule (Sonnet, since only
    docs changed), the developer chose no review for this task.
    (1) The two owner accounts, with the names the developer gave, are in the git-ignored `.env`
    and in user-secrets: the workshop owner with two numbers, the developer with one. Checked by
    logging in with each number through the panel's dev server, the same requests the login page
    sends (the Chrome extension was not connected, so not seen by eye): the owner's two numbers
    reach one account, the developer's number another, and «کاربران» lists the two. The
    development database held only «Test Owner» from 0.5 (a test number) and the three stages;
    at the developer's word «Test Owner» was deleted with its session and its login number (no
    audit entry pointed at it), so no made-up owner can log in there. The sample data of the
    browser checks could not be kept for the developer: each check ran on a throwaway database
    that was dropped afterwards. A grep found none of the numbers or names in the repository.
    (2, 4, 6) CLAUDE.md's workflow: a new session for each task; the reviewer's model chosen by
    the session and asked of the developer (`reviewer.md` keeps `inherit`, so a forgotten model
    falls back to the session's own, never a weaker one) with a brief of the risky files and the
    ADR sections; a task split when it grows while planned; a finished task's entry moved here.
    (3) The entries of 0.1 to 1.6.5 moved here verbatim, checked by a script that found every
    removed line in this file, in order; the roadmap went from 85 KB to about 57 KB; "Where things
    are" in CLAUDE.md and the README name this file. The Phase 1 decisions stay in the roadmap,
    because later tasks rest on them. (5) `reviewer.md`: works from the brief, greps the task's
    lines instead of reading the roadmap, and skips the changes no rule covers.
  - **1.6.6 Change history.** A «تاریخچه» on a model (with its bags, sizes and rates), a
    contractor and a worker (with their stages; an IBAN as «شبا عوض شد», with no number), for the
    owner, on its own page: newest first, one block per save with who and when, each change in the
    workshop's words. API: read the audit of a record with names instead of ids. (Split from 1.6.5
    on 1405/09/05; the shape was accepted with 1.6.5's questions.)
    **Done 1405/09/05:** 535 .NET tests pass (10 new integration tests on PostgreSQL; the two
    IBAN audit tests extended), 156 panel tests pass (11 new), build has 0 warnings; no migration
    (`dotnet ef migrations has-pending-model-changes`: none). ADR 0027; ADR 0013 updated. API,
    owner only on the whole group: `GET /panel/history/models|contractors|workers/{id}`, twenty
    saves a page, `?before=` for the next; each save its moment, the user's name and its changes
    (part, action, label, fields as text with ids already named), fields in a fixed order. The
    audit is read by exact keys with `UNION ALL` on the existing index, through an untracked
    `IQueryable` in `IAppDbContext`; the audited tables are constants shared with the EF
    configurations; every recorded field is named or left out in `HistoryVocabulary`, and a test
    fails on one the vocabulary does not know. The audit now records whether a redacted field had
    a value before and after (`oldSet`, `newSet`), so the history says «شبا ثبت شد / عوض شد / پاک
    شد». Panel: «تاریخچه» on the model, contractor and worker pages for the owner only, «not
    found» on the history page for anyone else; a card per save with the name, the Jalali date and
    the time in Tehran (`formatTime`); sizes dragged into a new order as one line; more than six
    bag lines folded; a new rate with its amount and Toman words; codes and mobiles kept left to
    right inside the Persian lines. Checked in Chrome against a throwaway database (dropped
    afterwards), with a model changed by a manager and the owner, a model of eight bags, a
    contractor and a worker: every card in its order with names instead of ids, the folded bags,
    the IBAN set, replaced and removed, the start date, the stages. Found in Chrome and fixed:
    a mobile read in reverse groups and a bag code reversed (now Unicode isolates, measured
    through the DOM against the model page's left-to-right codes); a Latin user name pulled the
    date around it (now `<bdi>`); fields came in jsonb's key order (the IBAN first) and a new
    model's sizes in today's dragged order (both fixed in the API, and the integration tests now
    assert the order). The phone width was a 390 px frame measured through the DOM (no sideways
    scrolling), not seen by eye; a manager's view (no link, «not found») was not opened in
    Chrome: the API's 403 is tested and the page uses the users screen's check.
    Reviewed the same day by the `reviewer` agent on Sonnet (the developer's choice): no broken
    rule and nothing blocking. Its three questions, answered without a change: a save whose user
    is not found would read «سیستم», which cannot happen since users are never deleted; the page
    never sees a loading session, because `RequireSession` renders the routes only once signed in;
    only the Persian translation is read, as ADR 0027 says.

### 1.7 Design system

- **1.7 Design system (added 1405/09/04, asked by the developer).** Before Phase 2, because
  Phase 2 is the most screen-heavy phase and is used every day: once forty screens exist, making
  them consistent costs many times more. Builds on the shared parts 1.6 already made (`Button`,
  `Card`, `Chip`, `TextField`, `AmountField`, `Money`, `JalaliDateField`, `QueryStates`, …), it
  does not start over.
  - **Tokens** in `index.css`: colours (brand, neutral, and status colours for success, warning,
    danger, info), spacing, type scale, radius, shadow, focus ring. One place to change each.
  - **Missing parts:** a searchable picker (contractor, model) operable by keyboard, a
    confirmation dialog, toasts, a data table (sticky header, totals row, paging, empty state),
    a page header, a status badge (colour **and** text, never colour alone), a form layout.
  - **Library:** proposed Radix UI primitives with Tailwind (the gym's approach, shadcn/ui
    pattern), only where a hand-made part would get focus, keyboard and RTL wrong (dialog,
    popover, picker). Decided in this task's ADR; packages are added the ADR 0014 way.
  - **Data entry rules:** keyboard-only flow, Enter moves to the next field, the first field
    focused, today's date by default, the last choices remembered; every money action shows a
    summary before saving («به … مبلغ … ریال بابت …»), because a mistake can only be reversed.
  - **Print:** a print stylesheet and an A5/A4 layout for slips and statements (used from 2.9).
  - **Screenshots:** automated Playwright screenshots of the main pages at desktop and phone
    width, compared on each change, so an unintended visual change is seen.
  - **Rules written down** in `docs/design/UI.md`, so every session builds screens the same way.
  - The 1.6 screens are moved onto the finished parts.
  *Done when:* every 1.6 screen uses only shared parts; the screenshots exist for both widths;
  a page can be used start to finish with the keyboard alone; `UI.md` and the ADR are written.

  Split on 1405/09/05 into four tasks, accepted by the developer with every proposal as written,
  because the eight parts above are far more than one session. **The screenshots come first**,
  not the tokens: moving about 280 raw colours in some forty files onto tokens is blind without
  them, and with them every unintended change is seen and every intended one is accepted on
  purpose. Each task's questions are asked when it starts; noted for them: the library (Radix,
  and what the picker is built on), whether saving a rate also shows a summary first, whether
  the panel gets component tests (open since 1.6.4), and the first thing printed.
  Split again on 1405/09/06 (1.7c into 1.7c and 1.7d; the old 1.7d became 1.7e), and the
  searchable picker moved to 2.1, both with the developer's answers in the roadmap. Finished
  with 1.7e on 1405/09/06; the totals row moved to the first screen that adds up a column (2.9 or
  2.10) and printing to 2.9 (ADR 0032).

  - **1.7 Screenshots.** Playwright screenshots of the main pages at desktop (1280) and phone
    (390) width, compared on each run of `scripts/check.ps1` and in CI. Decided with the
    developer: Playwright runs **inside its official Docker image**, pinned, on his PC and in
    CI alike, because fonts render differently on Windows and Linux and a picture taken on one
    always fails on the other (about 2 GB pulled once); the API is **answered by fixed sample
    data** in the browser and the clock is frozen, so no database, SMS or backend is needed and
    every run is the same; the comparison runs **on every run of the check script**, not only
    in CI, because the developer runs it before each commit. *Done when:* the pictures exist for
    both widths, a changed pixel fails the check with the page named, and the ADR is written.
    **Done 1405/09/06:** 535 .NET tests and 156 panel tests pass (none changed), and 28
    screenshots pass: 14 pages, each at both widths, the whole page. Build has 0 warnings. ADR 0028;
    ADR 0014 point 7 and ADR 0017 point 1 updated. `@playwright/test` 1.65.0, exact, installed
    with `--before=2026-11-12`; the image `mcr.microsoft.com/playwright:v1.65.0-noble` pinned by
    digest (about 1 GB, not 2). `npm run screens` and `npm run screens:update`
    (`scripts/screens.mjs`) run it in Docker with `--shm-size=1g` rather than Playwright's
    suggested `--ipc=host`, which would share the host's memory; `node_modules` lives in a
    Docker volume and the production build in the container's `/tmp`, so the PC's own are not
    touched. The API is answered in the browser from sample data typed by the contract and
    type-checked by the build (`screens/api.ts`, `screens/sample.ts`: made-up names, mobiles
    `0912 000 0xxx`); the clock is frozen at 1405/09/04, ten in the morning in Tehran. A request
    with no answer or an error thrown in the page fails the test naming it. `check.ps1` has a
    `panel screens` step that prints each failed page and width with its reason; CI has a
    `Screens` step and keeps the pictures of a failure as the artifact `screens`. How it was
    checked: runs with no change were all green, five times; a text moved one shade
    (`stone-500` to `stone-600`, the stages under the names in the contractor and worker lists)
    **passed with Playwright's default `threshold` of 0.2**, so the tolerance is now none, and
    it then failed on exactly those two lists at both widths, with the diff picture marking the
    line; a sample answer taken out failed as «requests the sample API has no answer for: GET
    /panel/users»; the version check stops a mismatched image before Docker; the `subst` drive
    resolves to the real path for Docker. The pictures were looked at: real pages with their
    data, not errors or grey placeholders. Found for 1.7b: the model, contractor and worker
    pages have no `h1`.
    Reviewed the same day by the `reviewer` agent on Sonnet (the developer's choice): nothing
    blocking. Its three findings, fixed: `@playwright/test` was `^1.65.0`, so an `npm update` could
    move it away from the image (now exact, and the script compares the lock with the image);
    a failed run could have left its pictures in `web/panel/test-results` if the script was
    bypassed (now always the mounted `artifacts/check/screens`); three pages (a new model, a new
    contractor, the history) waited only for their heading (now every page that loads data waits
    for a text from it). Its question, whether `screens:update` takes the picture of a page just
    added, answered from the first run, which took all 28 that way. Its note that the container
    runs as root, which matters only on a Linux PC, is in ADR 0028.
  - **1.7b Tokens and the simple parts.** The tokens by role (surface, line, muted text,
    danger, warning, success, info, brand) with Tailwind's default colours switched off, so
    each is changed in one place and a raw colour cannot creep back; a page header, a status
    badge (colour and text), a link that looks like a button, the form layout; the 1.6 screens
    moved onto them; `docs/design/UI.md` begun. Found while planning: `ring-brand-200` on the
    IBAN form names a shade that does not exist, so the ring is drawn in the text colour. Found
    in 1.7: the model, contractor and worker pages have no `h1`, which the page header gives
    them. The pictures of 1.7 show every change this task makes: one that should look the same
    must leave them unchanged.
    Decided with the developer on 1405/09/06, who accepted every proposal and left the look to
    the session: each role keeps the value it had, so the pictures prove the move; the name of
    a record, edited where it stands, is its page's `h1`; component tests wait for 1.7c, where
    the parts have behaviour. Mid-task he sent the workshop's logo, business card and hang tag
    and asked that they be used where needed: the panel took their olive green and cream, in a
    second commit, so the first one still shows the move changing nothing.
    **Done 1405/09/06:** 535 .NET tests and 159 panel tests pass (3 new: the colour check), and
    28 screenshots pass. Build has 0 warnings. ADR 0029; `docs/design/UI.md`; a line in
    `CLAUDE.md` and in `docs/ARCHITECTURE.md` section 9.
    - Colours: 376 raw colour classes in 39 files moved onto 32 roles in `src/index.css`
      (`page`, `surface`, `ink`, `muted`, `brand`, `danger-soft`…), each first with Tailwind's
      exact value; Tailwind's palette is off. No `info` yet: nothing uses it, and an unused
      colour is never seen in a picture.
    - `web/panel/checks/colours.test.ts` gives every colour class in `src` to Tailwind's own
      compiler and fails on one that makes no CSS (a raw colour, a misspelt role, under any
      variant), on a colour written out and on a class built from pieces. It lives with the Node
      project, because the app's has no Node types.
    - Parts: `PageHeader`, `StatusBadge`, `Notice`, `ButtonLink` and `TextLink` (Button's
      classes shared through `buttonStyle.ts`), `Field`, `FieldError`, `FormFields`,
      `FormSection`, `FormActions`, `InsetForm`, `FormCard`, `CardHeader`, and `InlineName
      heading`. Gone: five hand-written «غیرفعال» badges, eight hand-written card frames, two
      copies of `Field`, nine back and history links, ten warning and refusal boxes. The login
      page and the crash page keep their own centred layout.
    - The workshop's colours (second commit): `brand` is the logo's olive green (`#4b5a34`;
      white on it 7.5 to 1, teal gave 5.4) and its lettering `#3c4829` for `brand-strong`; the
      page ground is the business card's cream (`#f5f1e8`); cards stay white. The hint under a
      page title, the login page's subtitle and the loading line moved from `muted` to `body`,
      because `muted` on the cream is 4.26 to 1, below the 4.5 text needs (it was 4.41 on the
      grey already). The card's thin gold line is kept for the store. The bag mark of the panel
      stays as drawn, in the olive, until the logo's own file arrives (O.12b).
    How it was checked: right after the colours moved, before any part, all 28 pictures passed
    with no pixel changed. Three mistakes planted in `Card.tsx` (`hover:bg-subtel`,
    `text-stone-500`, `bg-[#fff]`) each failed the colour check, naming the file. After the
    screens moved onto the parts, 23 pictures stayed equal and five changed, from three pages,
    each looked at and taken on purpose: the history page's header now like every page (back
    link above a `text-2xl` title), the new-user form ends with a line and its button like the
    other two forms, the dashboard card's padding on a phone like every card. No picture shows
    an open IBAN or rate form (their new `brand-edge` frame changed no picture). The record
    pages' `h1` changed no pixel. The second commit changed all 28 pictures, which the developer
    looked at before it was committed. Not seen by eye: the pointer and focus states; the colour
    check proves each of their classes makes CSS, and their values did not change in the first
    commit.
    Reviewed the same day by the `reviewer` agent on Sonnet (the developer's choice): nothing
    blocking; no access, money, IBAN or audit rule broken, every handler, id and `role="alert"`
    kept. Its two findings, fixed: the colour check skipped a class under a variant with
    brackets (`data-[state=on]:`, `@md:`) and a piece built as `'bg-' + tone` (now found, with a
    test of its own); a record's `h1` was read by screen readers as «تغییر نام …» (its button now
    has no `aria-label` when it is the heading). Its questions, answered in ADR 0029: `Field` is
    a named group in every use, because a value edited in place («۰۹۱۲ …») needs its label read
    with it, and a text field never goes inside one; the new-user `FormCard` is a named form
    because it is one part among several; the docs now say that only the colours are enforced
    by a tool, the parts by the review.
  - **1.7c Overlays.** The confirmation dialog, toasts and the phone drawer on the browser's
    `<dialog>`; behaviour tests in the screenshots' Playwright image. Found while planning: an
    IBAN is removed with one click and no question, and the phone drawer neither closes on
    Escape nor keeps the focus inside it. Proposed and accepted: switching off a login number of
    one's own account also asks first, because it logs the owner out at once and only another
    owner account can switch it back on (ADR 0026); the other switches do not, because they are
    undone by switching back.
    Decided with the developer on 1405/09/06, who accepted every proposal of the plan as written:
    1.7c split in three (the keyboard and data entry became 1.7d, the data table and print 1.7e);
    the overlays on the browser's own `<dialog>`, with no package; the searchable picker moved to
    2.1, its first screen; the behaviour tests in Playwright in the screenshots' image, which
    closes the question of component tests open since 1.6.4.
    **Done 1405/09/06:** 535 .NET tests and 167 panel tests pass (8 new: the toasts' time, pause
    and limits), and 33 Playwright tests in the pinned image: the 28 pictures, unchanged to the
    pixel, and 5 behaviour tests holding 4 new pictures. Build has 0 warnings. ADR 0030;
    `docs/design/UI.md`, `docs/ARCHITECTURE.md` section 9, ADR 0028 and `CLAUDE.md` updated.
    - `shared/ui/Dialog.tsx`: `Modal` on `showModal()` (drawn only while open; Escape and a tap
      on the dimmed page call the page's `onClose`; the focus goes back to the opener; a tap
      counts only when it begins and ends outside); `ConfirmDialog` (an `alertdialog`, «انصراف»
      focused, only the question); `Drawer`. The page behind does not scroll while one is open
      (`index.css`).
    - Removing an IBAN asks «شبا پاک شود؟» with the person's name and `•••• ` and the last four
      digits; switching off a number of one's own account asks first and, confirmed, still logs
      the page out (ADR 0026). No other step asks.
    - The phone drawer is a `Drawer`: Escape, a tap beside it, a link or a window grown to the
      desktop's width closes it, and the focus stays inside it.
    - `shared/ui/toasts.ts` and `Toaster.tsx`: one `role="status"` region, always present; five
      seconds, held while the pointer is on a message; the same message once; at most three.
      «کپی شد» (the IBAN) and «… اضافه شد» (a new user) moved from lines in the page to toasts;
      the copy failure stays beside the number.
    - `screens/overlays.spec.ts` with `screens/open.ts` (the page-opening steps, shared with the
      screenshots); the sample API answers the IBAN's `DELETE`, a new user, a number switched off
      and the logout, keeping nothing.
    How it was checked: the behaviour tests in Chromium (the drawer through twelve Tabs, Escape,
    a tap, a link and a wider window; the IBAN's question through Enter, Escape, a tap outside
    and a press slid in from outside, none sending the `DELETE`, then its own button sending it
    once; the own number's question cancelled and confirmed, ending on the login page; the
    toast in the status region). The 4 new pictures were looked at: the IBAN's question at both
    widths, the open drawer on a phone, the toast. Not seen by eye: the keyboard's focus ring in
    the dialog and the drawer; the real API (the browser tests use the sample API, and no API
    route changed); an iPhone and the Android back gesture.
    Reviewed the same day by the `reviewer` agent on Sonnet (the developer's choice): nothing
    blocking; no IBAN digit beyond the last four reaches a dialog or a toast, no refusal is a
    toast, only one's own number asks and cancelling sends nothing. Its findings, fixed: an open
    drawer stayed over a window grown to the desktop's width (it now closes); a press begun
    outside and slid onto a button closed the dialog (both ends now count); the toasts' pause
    never ended if the message under the pointer was pushed out (it now ends); the test worked out
    the last four digits with the panel's own formatter (now written out). Its questions,
    answered in ADR 0030: Escape stopping at the dialog is a guard, since the IBAN's question is
    drawn beside its form; the focus on an iPhone and after a disabled opener is left for 1.7d.
  - **1.7d The keyboard and data entry.** The data entry rules (Enter to the next field, the first
    field focused, the last choices remembered, a summary before every money action); a page
    used start to finish with the keyboard alone, as a test. Its questions: whether saving a
    rate also shows a summary first; and «today's date by default» against a new worker's start
    date, which the developer chose to start empty (ADR 0025). Left to it by 1.7c (ADR 0030):
    where the focus goes when an IBAN's small form closes, and after a dialog on an iPhone,
    where Safari does not focus a tapped button.
    Found while planning: Enter in any field sent the whole form (Enter after a new contractor's
    name came back with three refusals); a refusal left the focus where it was; a small form that
    closed, or the start date's form opening, dropped the focus to the start of the page; the
    date lists, labelled in Persian digits, could not be typed from the numpad.
    Decided with the developer on 1405/09/06, who accepted every proposal of the plan as written
    (ROADMAP, answers for 1.7d): Enter goes forward; no summary dialog before a rate, but a
    warning at five times or a fifth; a worker's start date still starts empty; only the start
    date of a new rate is remembered, on its model's page.
    **Done 1405/09/06:** 535 .NET tests and 180 panel tests pass (13 new: the digits typed on a
    list, the mistyped rate, the rate before a correction), and 40 Playwright tests in the pinned
    image: the 32 pictures, unchanged to the pixel, the 5 behaviour tests of 1.7c, and 7 new
    keyboard tests at desktop width. Build has 0 warnings. ADR 0031; `docs/design/UI.md` (a
    section on the keyboard), `docs/ARCHITECTURE.md` section 9 and the testing line updated.
    - `shared/ui/formKeys.ts`: Enter goes forward in `FormCard` and `InsetForm` (a field, a
      list, a chip or a switch to the next field, the last to the main button; a row of chips is
      one field, Space ticks; notes keep their Enter); a refused save focuses the first wrong
      field, once the save's promise has answered (the pages now pass `onSubmit={submit}`); the
      phone's Enter key says «بعدی» in these forms (`enterKeyHint`).
    - `shared/ui/focusReturn.ts`: `InsetForm` takes `returnFocus`, the line that opened it, and
      gives it the focus when it closes (the IBAN, a stage's rate, a worker's start date, whose
      form now focuses its day list as it opens); `Modal` gives the focus back to the button
      pressed, also when Safari did not focus it.
    - `JalaliDateField`: a number typed on a list picks it, in Latin, Persian or Arabic digits
      (`shared/format/typedNumber.ts`); its lists are marked `aria-invalid` with an error.
    - The rate form warns while the amount is typed, at five times today's rate or more, or a
      fifth or less (a correction against the rate before the corrected entry, found while
      building); the next new rate on a model's page opens on the last one's start date.
    - A model's size field: Enter in an empty field moves on.
    - `screens/keyboard.spec.ts`; the sample API answers a new contractor, an IBAN set and a new
      rate, keeping nothing.
    How it was checked: the keyboard tests in Chromium (a whole new contractor with the keyboard
    alone, nothing sent before the Enter on its button, the body sent written out; each refusal
    focusing its field, the stages' first chip for a group; a new model's switch, list, sizes and
    rows of chips; the rate form by keyboard, its warning, `۱۰` and `10` typed on the lists,
    `2026-12-31` sent for 10 Dey 1405, the next form opening on it; the IBAN's and the start
    date's focus back on their line; a tap as Safari makes it, a press and a click with no
    focus, the question and the form giving the focus to the button and the line). With the new
    behaviour switched off, all seven failed. Not seen by eye: Chrome on Windows (whether Enter
    in an open list reaches the page: either way the list takes the choice) and an iPhone.
    Escape in a date list still does not close its small form, as before.
    Not reviewed by the `reviewer` agent: the developer chose not to run it for this task.
  - **1.7e The data table.** Planned as «data table and print»: the data table (sticky header,
    totals row, paging, empty state, rows as cards on a phone); the print stylesheet and the
    A5/A4 layout. Found while planning: the three searched lists each wrote out the same loading,
    error, empty, dimmed and pager code; no Phase 1 screen adds up a column; nothing is printed
    before 2.9, and the office has no printer yet, nor a chosen paper (A4, A5 or an 80 mm roll).
    Decided with the developer on 1405/09/06, who accepted every proposal of the plan as written
    (ROADMAP, answers for 1.7e; ADR 0032): the table on the three lists; a model's bags stay a
    list; the totals row waits for the first screen that adds up a column (2.9 or 2.10); printing
    waits for 2.9, and the owner is asked for the printer and paper now (O.4).
    **Done 1405/09/06:** 535 .NET tests and 180 panel tests pass, and 44 Playwright tests in the
    pinned image: the 28 page pictures, the 12 behaviour tests of 1.7c and 1.7d (holding the
    other 4 pictures), and 4 new table tests.
    Build has 0 warnings. ADR 0032; `docs/design/UI.md`, `docs/ARCHITECTURE.md` section 9,
    `CLAUDE.md` and the roadmap (O.4, 2.9, 2.10) updated.
    - `shared/ui/DataTable.tsx`: `DataTable`, a `<table>` from `sm` up and a card per row on a
      phone, both drawn from one list of columns, each with its place on the card (`lead`,
      `title`, `detail`, `end`); the header sticks to the top of the window; the whole row opens
      its page, only the name being a link (the row's own click skips the link's, a modifier, a
      control and a selection of text); an inactive row greyed with «غیرفعال» beside its name.
      `PagedTable` adds the loading, error and empty states, the dimmed rows of the last page,
      the page past the last one, and the `Pager`.
    - The models, contractors and workers lists moved onto `PagedTable`; the separator text is
      now `list.separator`.
    - The sample API pages its lists twenty at a time, and the models list has 26 models;
      `waitUntilLoaded` finds a row's text on its visible copy.
    - `screens/table.spec.ts`.
    How it was checked: when the lists moved onto the table, every phone picture stayed equal to
    the pixel and only the three desktop pictures changed; with 26 models the models' phone
    picture changed too (twenty cards and the pager, which no picture had shown). All four were
    looked at. The table tests in Chromium: the header at the window's top after a scroll; one
    Tab per row and the focused row shaded; the pager reached by Tab, Enter giving `?page=2`;
    Enter on a name opening the model; a click beside the name opening it as one step of the back
    button, the name's own click also one step; a text selection in a cell opening nothing; on a
    phone no table and the card one link. With the sticky header, the link's guard, the focused
    row's shade, then the selection's guard each switched off, its test failed. Not seen by eye:
    the real API (no API route changed; the tests use the sample API), Safari, an iPhone held
    sideways.
    Reviewed the same day by the `reviewer` agent on Sonnet (the developer's choice): nothing
    blocking; no colour, side, text, access or data rule broken, nothing of the old lists lost.
    Its findings, fixed: a table with no `title` column, or two, would have rows with no link or
    two (it now throws, and the crash page fails the page's screenshot test, tried with the
    models' name moved to `detail`); the cards' list lost its meaning in Safari (`role="list"`);
    the rows loading the next page were not marked busy (`aria-busy`); a selection anywhere on
    the page stopped a row's click (now only one inside the row). Its question whether the phone
    pictures really stayed equal: they did, in the run made before the models list grew to 26.

## Phase 2 — Contractor work and accounts

- **2.0 Prototypes of the three daily flows (added 1405/09/04).** Issuing work, receiving with
  QC, and a contractor's statement and settlement, drawn as clickable mock-ups in two or three
  variants each, before any code, and shown to the owner (and the operator once there is one).
  Why: changing a drawing takes minutes, changing a built screen takes hours. *Done when:* one
  variant of each flow is chosen and saved in `docs/design/`.
  **Built 1405/09/07** in one offline page, `docs/design/prototypes/flows.html` (3 + 3 + 2
  variants), sent to the owner's phone, with the questions to ask him in `docs/design/flows.md`;
  started almost empty, with round rates, at the developer's word.
  **Done 1405/09/08.** The owner chose issuing step by step (c), receiving with three counters
  (a) and the account with the summary first (b). Corrected the same day: the page first opened
  issuing and receiving in the phone frame, an assumption taken from variant c's own label («روی
  گوشی»); the developer said the work is done mostly on a computer and the phone is for checking.
  The page now opens on the desktop, with the three counters side by side and the count beside
  the days, and the rule is in `docs/design/UI.md`. The developer answered the questions
  the same day (ROADMAP Phase 2, third round), and his answers changed the chosen variants:
    - One count per slip, not per colour, in issuing and in receiving.
    - A box for the number of days instead of the three buttons; the done page says a late slip
      tells the manager.
    - A rate step after the count: the model's rate for the part or another for this slip
      only, nothing chosen before the answer, with the rates given last for that part to this
      contractor and to the others; moving work asks the same.
    - Each model's own parts (the developer's school backpack): the jobs offered are the outside
      parts the contractor can do; inside parts are never offered; a part with no rate is shown
      refused at the job list, before anything is counted, rather than at the last step.
    - No in-house worker in the lists; receiving done by the office operator, with no checker
      login; a rejected piece says the manager may deduct for it.
    - The rejected variants and the questions bar deleted (the last commit that has them is
      `cd43c4c`); 974 lines instead of 1,233.
  How it was checked: the script's syntax with `node --check`, then a throwaway Playwright walk
  in the installed Chrome (not a project test): two slips of the city backpack's body, the second
  with another rate after seeing the first one's; 20 pieces moved to a third contractor; 70 good,
  5 rework and 2 rejected received; the account showing 70,000,000 Rial earned and the rework
  warning, and the payment's confirmation offering «پرداخت در هر حال». No page error, and every
  expected text found. The phone screenshots of the job list, the rate step, receiving and the
  account were looked at. Not seen: on a real phone; by the owner, as changed.
  No reviewer run, because nothing in it is product code; the money display (Rial with its Toman
  words) was kept on every amount the page adds.
- **2.0b Each model's parts (added 1405/09/08, split from the rates the same day).** From the
  third round of answers: a model gets its own list of parts, each done outside (by a
  contractor, with a piece rate from 2.0c) or inside (no rate, no work order). Why before 2.1:
  2.2 issues a part, not a stage, and the operator should not type models and rates twice.
  **Split while planned (1405/09/08):** the parts and the move of the rates together were the
  size of 1.6.2 and 1.6.3 together, so the rates move in 2.0c; they stay per stage until then, so
  nothing breaks between the two. Builds: the parts on the model's page, the API, the change
  history, ADR 0033 (replacing ADR 0018's "no route per model").
  Decided by the developer on the plan, 1405/09/08:
  - **Every new model starts with three inside parts**, «اتوکاری», «یراق‌آلات و نصب» and
    «بسته‌بندی», because almost every bag has them; a model without one switches it off. The
    models already entered get them too, so old and new models read the same.
  - **A part stays on the side it was added on, outside or inside**, and is never moved to the
    other, because anyone in the workshop may do inside work, and moving parts would make the
    system busy and complicated for nothing (his words). A part added on the wrong side is
    switched off and added again, so a name need be unique only among the model's active parts.
  - **Each outside part names its kind of work**, one of the shared stages (usually «دوخت»), so
    2.2 offers only the contractors who do it; it can be changed. An inside part names none,
    because it gets no contractor (proposal, not answered).
  - **The order is for reading only**, dragged as the stages are; no part must be done before
    another (proposal). Outside parts are listed first, then inside ones, each dragged within its
    own group, so a new outside part lands above ironing and packing without being dragged.
  - As every list of master data: never deleted, only switched off (ADR 0022); every staff role;
    the last save wins (Q.13: a part holds no money or count). At most 30 parts to a model,
    switched-off ones included, to stop a runaway request.
  *Done when:* a model's parts are added in the panel, renamed, dragged, given their kind of work
  when outside, and switched off; a new model starts with the three inside parts; each change is
  in the model's history.
  **Done 1405/09/08** (ADR 0033). Delivered:
    - `ProductPart` in the Production module, with its rules in the Domain: a name once among a
      model's active parts, the side fixed, an outside part naming a stage and an inside one
      none, the order kept within each side, at most 30 parts. The table `product_parts`, with a
      unique index on the active names and a check constraint for the stage rule.
    - Every new model gets the three inside parts in the same save; the migration
      `AddProductParts` gave the models already entered the same three (no audit entry, as the
      seeded stages).
    - The API `/panel/production/products/{productId}/parts`: list, add, rename, another kind of
      work, order, switch off and on; each answers the whole list; every staff role.
    - The «قسمت‌ها» card on the model's page, above the rates: two groups, an outside part's kind
      of work as a list under its name, one form to add (side, kind of work, name with Enter).
      `NameList` got `renderDetail`.
    - The model's change history shows each part added on its side with its kind of work,
      renamed, switched, given another kind of work, and a new order as one line.
  How it was checked: `scripts/check.ps1`, all 8 green: 576 .NET tests, 41 of them new for parts,
  among them a migration test from the database before parts with one model in it; 187 panel
  tests; 44 screenshots, the model page's two pictures updated and looked at. A headless walk in
  the installed Chrome against a throwaway database: a new model showed its three inside parts;
  an outside part was refused without a kind of work, then added; the next kept the kind of work;
  a name used twice was refused and came back into the field; an inside part went to the end;
  «دسته» dragged above «تنه» with a real mouse; a kind of work changed, a part switched off, one
  renamed in place; all as saved after a reload; the history's lines read right; no sideways
  scroll at 390 px. Not seen: on a real phone, by the owner.
  Found while building: Windows had reserved the ports 5041–5666, which hold the project's 5433,
  5080 and 5173, so `docker compose up db` failed; the check ran on other ports and a throwaway
  container, and the developer was told how to free them.
  Review (`reviewer` on sonnet, the developer's choice): nothing broken; three questions. Two
  users adding one name at the same moment get a 500 from the unique index, as the stages' names
  do (left, written in ADR 0033); a deactivated model's parts may still be renamed, dragged and
  switched, as its sizes may (written in ADR 0033); a stage sent for an inside part is refused as
  inside before the stage is looked at (as meant).
- **2.0c Rates per part (split from 2.0b on 1405/09/08).** The rate card moves from model ×
  stage to model × part; the entries, their history and "never overwritten" stay (ADR 0021). The
  rate is shown and entered on the outside part's row on the model's page, and the separate card
  of rates per stage goes. An inside part takes no rate. Decided 1405/09/08: the rates entered
  per stage so far (test data on the developer's machine only; nothing is live) are dropped, not
  converted, because converting them would make parts named after stages («برش» with a rate,
  while cutting is inside), and parts and rates are never deleted (proposal, not answered). ADR
  0033 gets its rates section and ADR 0021 its new status. *Done when:* an inside part takes no
  rate, an outside part's rate is entered with its history, and the rate on a day is read per
  part.
  Decided by the developer on the plan, 1405/09/08 (both as proposed):
  - **A switched-off part takes no new rate**; its rate is shown greyed with no form, because
    nothing new is given to a switched-off item (ADR 0022) and switching it on is one tap.
  - **The rate stands on the part's row**, after its kind of work, as the plan drew it.
  - **The test rates per stage are dropped by the migration**: the proposal above was left
    unanswered in 2.0b and so taken as written; this plan named it again, and he accepted it.
  Chosen while planning, each with its reason in ADR 0033: a rate names only its part (no model
  column that could disagree); `production.part_inside` is the one code for "outside parts only";
  the addresses of task 1.5 stay, with `partId` for `stageId`; no stale-page check, because a
  rate overwrites nothing.
  **Done 1405/09/08** (ADR 0033, "The rates per part"). Delivered:
    - `PieceRate` names one part; `PieceRate.Create` takes the part and refuses an inside one
      (`production.part_inside`) and a switched-off one (`production.part_inactive`, new);
      `RateCard` reads per part. A deactivated stage no longer touches the rates.
    - The migration `RatesPerPart`: the rates per stage emptied with the truncate trigger off for
      that one statement, `product_id` and `stage_id` dropped, `part_id` added with a `RESTRICT`
      key to `product_parts` (the tool's rename of `stage_id` replaced, because a stage's id is
      not a part's).
    - `/panel/production/rates`: `partId` in the body and the history's filter; the card lists
      every outside part in the page's order, switched-off ones flagged; another model's or an
      inside part is `production.part_not_found` in the history.
    - The model's page: the separate rate card removed (`RateCardSection` deleted); `PartRate`
      on each outside part's row with the same form, history and warnings, `useRates` holding
      what the rows share. A part with no rate says so in the warning colour.
    - The model's change history names the part of a rate («نرخ تنه از …»).
  How it was checked: `scripts/check.ps1`, all 8 green (583 .NET tests, 187 panel tests, 44
  screenshots), then the .NET checks again after the migration test was added: 584 of 584. New or
  rewritten: the Domain's rules per part (inside, switched off, a correction replacing only its
  own part); the API's rates per part (two parts of one kind of work, an inside part 422, a
  switched-off part 422 with its history kept, another model's part 404, the audit naming
  `partId` and no model); a migration test from the database of 2.0b with one rate per stage,
  which finds the rows gone, both triggers on again and a `TRUNCATE` still refused. The model
  page's two screenshots updated and looked at; the keyboard test of the rate form now runs on
  the parts' rows. A headless walk in the installed Chrome against a throwaway database: a new
  model showed no rate on its inside parts; two outside parts showed «هنوز نرخ ندارد»; rates
  entered, a correction on the same day marked «اصلاح‌شده» in the history; a switched-off part lost
  its form and kept its rate; all as saved after a reload; the history read «نرخ تنه از ۸ آذر
  ۱۴۰۵»; no sideways scroll at 390 px; no page error. Not seen: on a real phone, by the owner.
  Review (`reviewer` on opus, because rates are money): no blocker; two to fix and one question,
  all taken. The migration's `Down` emptied the append-only table too, so a routine rollback would
  have erased real rates: it now refuses (written in ADR 0033). ADR 0022 and ADR 0027 and an
  endpoint comment still stated the stage rules for rates: ADR 0022 got a status note, ADR 0027 a
  line on the dropped rows, the comment fixed. Whether dropping the test rates was really agreed:
  the records now say how (proposed, left unanswered, named again in this plan and accepted).

- **2.1 Production orders: the API (split from 2.1 on 1405/09/08).** As planned: model, colours
  and quantities, due date, status. *Done when:* an order can be opened, changed while unstarted,
  and closed. The screens and the shared searchable picker went to 2.1b, because together with
  the API, the stale-page rule, the picker's Playwright tests and the screenshots the task was the
  size of 1.6.5.
  Decided by the developer on the plan, 1405/09/08:
  - **The due date is optional, typed as a number of days** (as a work order's return), the system
    counting from the workshop's today and writing the day under the field «موعد تحویل: …» so the
    operator sees it (the field is 2.1b's; the API takes and stores the day).
  - Left unanswered, so taken as written (marked "proposal" in the roadmap): any staff role closes
    and reopens an order, with no «لغو»; the cut count is recorded in 2.8; after the first work
    order only the due date may change (2.2). The split itself was stated in the plan, not asked.
  Chosen while planning, each with its reason in ADR 0034: a line per bag (variant), not per
  colour; numbers from 1 by their own sequence; the model never changes on an order; a new bag
  must be in use, a bag on the order switched off later stays; "started" read from the work orders
  (2.2), not stored; a revision of the order's own as the stale-page check (not `xmin`, which a
  change of the lines alone would not move); no note or customer field (8.6 links sales orders).
  **Done 1405/09/08** (ADR 0034). Delivered:
    - Domain: `ProductionOrder` (`Open`, `Change`, `Close`, `Reopen`; every change names its
      revision, a save that changes nothing leaves it), `ProductionOrderLine`, `OrderedBag`,
      `ProductionOrderStatus`; nine new codes in `ProductionErrors` (`order_not_found`,
      `order_changed` 409, `order_closed`, `order_bags_required`, `order_quantity_invalid`,
      `order_bag_duplicate`, `due_date_past`, `variant_not_found`, `variant_inactive`).
    - Application: open, change, close or reopen (one use case with a flag), get, search; the
      shared rules of lines and revision; a save that maps EF's concurrency failure to
      `production.order_changed`.
    - Infrastructure: the tables `production_orders` and `production_order_lines` with their
      checks (closed exactly when `closed_at` is set, revision and pieces above zero, a bag once
      per order), `RESTRICT` keys to models and bags, the lines deleted as orphans; the sequence
      `production_order_numbers`; `revision` as EF's concurrency token. Migration
      `ProductionOrders`.
    - API: `/panel/production/orders` (list, open, get, change, close, reopen) under the staff
      policy; `web/panel/openapi/panel.json` regenerated (additions only).
  How it was checked: `scripts/check.ps1`, all 8 green (609 .NET tests, 187 panel tests, 44
  screenshots unchanged). New: 12 Domain tests (the rules of bags, due dates, revisions, closing)
  and 13 API tests: the whole "Done when" (opened, read back, changed, closed, a change refused
  while closed, reopened); numbers one after another; a stale save and a stale close refused with
  409 and nothing changed; five saves at once from one revision, exactly one kept; two DbContexts
  loading the same order, the second save refused by the database itself; another model's bag
  404, a switched-off bag, colour or model 422; a bag switched off after being ordered kept, a new
  one refused; each wrong field by name; the audit with the order, a line's changed number and a
  removed line, and no revision; the list's order and the search in Persian digits; every staff
  role allowed, an anonymous call 401. No screen, so no browser walk. Not seen: by the owner.
  Review: `reviewer` not run, at the developer's word (1405/09/08), after the checks were green.

- **2.1b Production orders: the panel's screens.** The orders' list, a new order and the order's
  page, on the API of 2.1 (ADR 0034). *Done when:* the operator opens an order, changes it and
  closes it in the panel, and a save from a stale page says so and loads the order again. Builds
  the shared searchable picker (moved from 1.7c on 1405/09/06), as 2.0's chosen prototype shows
  it, operable by keyboard and tested in the Playwright image (ADR 0030); 2.2 reuses it for the
  contractor. Decided on 2.1's plan: the due date is typed as a number of days, with the day it
  falls on written under the field.
  Built in the same session as 2.1, at the developer's choice (1405/09/08), after he was reminded
  that CLAUDE.md starts each task in a fresh session to keep the context small.
  Decided by the developer on the plan, 1405/09/08 (all five proposals as written): after a pick
  the focus goes to the first bag, not to «عوض کردن»; a row per bag under each fabric, not a grid;
  a switch «سفارش باز است», not a button, closes and reopens; «دیرکرد» on an open order past its
  due date; the days from 1 to 365. Chosen while building, with their reasons in ADR 0034 points
  15–21: «سفارش‌ها» first in the sidebar; an untouched due date sent as saved; the data table's
  `inactiveLabel` («بسته» for a closed order).
  **Done 1405/09/08** (ADR 0034, "The screens"). Delivered:
    - `SearchPicker` (`shared/ui`): a combobox with its listbox open under it, the arrows, Enter,
      Escape, «عوض کردن»; the focus to the picked box, the page moving it on.
    - `OrdersPage`, `NewOrderPage`, `OrderPage`, `OrderFields` (`OrderBags`, `DueDaysField`),
      `orderForm.ts` with its Vitest tests, `ordersApi.ts`; routes, the sidebar item and its icon;
      the texts and the nine error codes of 2.1 in `fa.ts`.
    - `DataTable` and `PagedTable`: an optional `inactiveLabel`; every other list unchanged.
    - From the review: `GET /panel/catalog/products?isActive=true` (filtered before the paging,
      with an API test), used by the picker under its own cache key.
    - The sample API's answers for the orders and a real filter on the models' search; three
      screens at two widths; `screens/orders.spec.ts` with four behaviour tests.
  How it was checked: `scripts/check.ps1`, all 8 green (610 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests). The new pictures were looked at (the list with a late and two
  closed orders, the picker's list, the order's bags and due date, at 1280 and 390 px); every
  desktop picture and the phone's open menu changed only by the new sidebar item. Behaviour tests:
  a whole order from the keyboard alone (search, arrows, Enter, pieces typed in Latin and Persian
  digits, days with the date under them, nothing sent before the Enter on the button, the body
  sent); the picker's keys (nothing found, Escape, a click, «عوض کردن», an Enter before the list
  has caught up picks nothing, a save with no model); a stale save (409, the note, the new numbers
  shown); the close switch. A headless walk in the installed Chrome against the real API on a
  throwaway database: the order saved exactly as typed (due date 1405/09/18, ten days on), changed
  and saved (revision 2), a real stale save after another user's `PUT` (refused, the other's
  numbers shown), closed and reopened, found by its model's number, no sideways scroll at 390 px
  on the three pages; the only console errors were the login page's session probe (401) and the
  stale save's own 409. The walk found two bag boxes with the same name («مشکی · کوچک» in two
  fabrics); each box is now named with its fabric too. Not seen: on a real phone, by the owner.
  Review (`reviewer` on sonnet, the developer's yes; panel only, no money or access): no blocker.
  Taken: an Enter pressed while the models' search was still settling picked from the old list
  (now it picks nothing; tested); the picker filtered switched-off models after the paging, so
  one in use could hide behind them (now filtered by the API before the paging); `aria-expanded`
  stayed true over an empty list. Answered and written in ADR 0034 point 20: closing drops numbers
  typed and not saved, with no question, because closing ends changes and a question would be
  pressed through unread. Kept: «۱۰۰٬۰۰۰» written in the message, as the API's constant is.

- **2.2 Work orders: issue.** A part of a production order given to a contractor: quantity, date,
  expected return date, rate snapshot. ADR on snapshots. *Done when:* changing the rate card
  afterwards does not change an issued work order.
  Decided 1405/09/08 (`docs/design/flows.md`): one part per work order and one quantity, not per
  colour; an inside part or an outside part with no rate is refused; the return is typed as a
  number of days and stored as a date; the rate is the model's for the part or another one for
  this work order only, chosen when the contractor is chosen, with the rates given before for
  that part shown; moving work asks the same. To ask in its plan: rework pieces taken back to
  move to someone else (`flows.md`, "Found while building").
  From 2.1 (ADR 0034, proposal taken as written): the first work order starts the production
  order, read from its work orders, not stored; a started order's bags no longer change, only its
  due date, because a moved deadline changes no count; a closed order gets no work order. The work
  order carries its own revision, as the production order does (ADR 0034 point 14).
  Split on the plan (1405/09/08): moving work and cancelling a mistaken work order went to 2.3b,
  because the pieces still with a contractor need the deliveries of 2.3; the screens and the lists
  they need stay in 2.9. API only, as 2.1 was.
  Decided by the developer on the plan, 1405/09/08 (all five proposals as written, at his word):
  rework pieces moved to someone else lose their mark and the first contractor is paid nothing for
  them; a mistaken work order is never edited but cancelled while nothing has come back (2.3b); a
  contractor without the part's kind of work is refused; a deactivated model or kind of work does
  not stop an open order; every staff role may give another rate. Chosen while planning, each with
  its reason in ADR 0003: the model's rate copied beside the rate; the page sends the rate it
  showed and a changed model's rate is refused (409); a trigger keeps what was issued; issuing
  raises the order's revision instead of a row lock; issued today, at today's rate; numbers from 1.
  **Done 1405/09/08** (ADR 0003, written under the number kept for it). Delivered:
    - Domain: `WorkOrder` (init-only, its own revision), `RateKind` and `AgreedRate`;
      `ProductionOrder.IssueWork` and `PiecesLeft`; `Change` takes `started` and refuses new bags
      on a started order; nine new codes in `ProductionErrors` (`order_started`,
      `work_order_not_found`, `contractor_not_found`, `contractor_inactive`,
      `contractor_stage_missing`, `part_rate_missing`, `rate_changed` 409,
      `work_quantity_invalid`, `quantity_over_remaining`).
    - Application: issue (the contractor checked by the use case, the number taken after every
      read, the save mapping EF's concurrency failure to `order_changed`), get, the issuing read
      (pieces left, the model's rate today, the last rate to him and to each other contractor);
      `isStarted` in the order's details, read from the work orders.
    - Infrastructure: the table `work_orders` (checks above zero, `RESTRICT` keys to the order, the
      part and the contractor, two pairs of Money columns, `revision` as EF's concurrency token), the
      sequence `work_order_numbers`, the trigger `reject_issued_work_order_change` (UPDATE of what
      was issued, DELETE, TRUNCATE). Migration `WorkOrders`.
    - API: `POST /panel/production/work-orders`, `GET /panel/production/work-orders/{id}`,
      `GET /panel/production/orders/{id}/issuing`, under the staff policy;
      `web/panel/openapi/panel.json` regenerated (additions only); `production.order_started` in
      `fa.ts`; `isStarted` in the screenshots' sample order.
  How it was checked: `scripts/check.ps1`, all 8 green (643 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 10 Domain tests and 23 API tests. The "Done
  when": a work order at the model's rate and one at another rate keep their rates after the card
  is corrected for the same start date and raised from a later one, while a new work order takes
  the new rate. Also: read back as issued, numbers one after another; another rate leaves the card
  alone; a model's rate changed meanwhile refused with 409 and nothing issued; 200 + 51 of 250
  refused, the handle with its own 250; five issues at once never give out more than the order
  (one or two kept, the others `order_changed` or `quantity_over_remaining`); a started order:
  `isStarted`, a page loaded before the issue stale, fewer bags refused, a new due date saved;
  every refusal by its code (unknown order, another model's part, an inside part, no rate, a
  switched-off part, unknown, inactive or non-sewing contractor, past due date, closed order); a
  deactivated model and kind of work not refusing; wrong fields by name; the rates given before,
  across two orders of the model, newest first; the issuing read's refusals; the database refusing
  seven raw changes (each rate, the count, the contractor, the time, DELETE, TRUNCATE) and letting
  the revision and due date change; the audit with both rates in Rial and no entry for the order's
  revision; every staff role allowed, anonymous 401; an unknown work order 404. The first full run
  failed one test, which compared the issue's answer to the read-back time at 100 ns while the
  database keeps microseconds; the test now compares to the microsecond, as the orders' test does.
  No screen, so no browser walk. Not seen: by the owner.
  Review (`reviewer` on sonnet, the developer's choice over the proposed opus): no finding. Kept, as
  noted by the review: a contractor switched off at the same moment as an issue is not caught,
  because he was active when checked and the work order is right, as for a bag switched off while
  an order is saved (ADR 0034).
- **2.3 Work orders: delivery and QC.** One or many deliveries; accepted, rework, rejected
  quantities. *Done when:* totals can never exceed the issued quantity, proven by tests.
  Decided 1405/09/08: counted for the whole work order, checked the moment it arrives by the
  manager or the operator (no checker role).
  A wrongly typed check is corrected, never edited (asked by the developer, 1405/09/08): the
  wrong check is reversed, taking its credit back out of the account, and the right counts are
  entered; both stay visible. After a settlement the work order no longer changes, so the fix is
  an entry in the account with its reason; money paid beyond the right amount becomes his debt.
  To ask in its plan: who may correct (proposal: the manager and the owner, because a correction
  moves money in or out of an account), and whether a reason is required (proposal: yes, because
  a correction with no reason means nothing later).
  Decided by the developer on the plan, 1405/09/08 (all four proposals, «اوکیه»): only the manager
  and the owner correct; a reason is required, at most 200 characters; the pieces brought back
  are counted against the rework first, as on the prototype, so no fourth count is typed; a closed
  order or a switched-off contractor does not refuse a delivery or a correction, because the
  pieces are sewn and he is owed for them. Chosen while planning, each with its reason in ADR
  0035: a delivery and its check are one row, recorded at the moment it is saved; a correction is
  one step (reversal and right counts in one save); a reversal is a row of its own that copies the
  counts; the work order's revision refuses a stale page and the second of two saves; no money
  posted yet (2.5). Found while building and decided with its reason (ADR 0035 point 11): no unique
  index on the number or on `reverses_id`, because nothing makes EF raise the revision before it
  writes the new rows, so the loser of two saves at once could fail with a server error instead of
  the 409; the trigger keeps a check from being reversed twice instead.
  **Done 1405/09/08** (ADR 0035). Delivered:
    - Domain: `WorkOrderDelivery` (a check, or a reversal with its reason; never changed) and
      `DeliveryCounts`; on `WorkOrder` the deliveries, `RecordDelivery`, `CorrectDelivery`, and
      `Accepted`, `Rejected`, `Outstanding`, `ReworkOutstanding` counted from the standing checks;
      seven new codes in `ProductionErrors` (`work_order_changed` 409, `delivery_empty`,
      `delivery_over_outstanding`, `delivery_not_found`, `delivery_reversed`, `reason_required`,
      `reason_too_long`).
    - Application: record a delivery and correct one (every count sent, zero included; the save
      mapping EF's concurrency failure to `work_order_changed`); the work order's details with the
      totals and the deliveries (a check names the reversal that took it back, a reversal the check
      and the reason).
    - Infrastructure: the table `work_order_deliveries` (counts not negative and some, a reason
      exactly on a reversal, `RESTRICT` keys to the work order and to the check reversed), the
      trigger `guard_work_order_delivery` (UPDATE, DELETE, TRUNCATE refused; a reversal must take
      back one standing check of its work order with its counts). Migration `WorkOrderDeliveries`.
    - API: `POST /panel/production/work-orders/{id}/deliveries` (every staff role) and
      `POST …/deliveries/{deliveryId}/correction` under the new policy `owner-or-manager`; the
      work order's read with the totals and the deliveries; `web/panel/openapi/panel.json`
      regenerated (additions only). The Persian messages of the new codes come with the screens
      (2.9), as for 2.2.
  How it was checked: `scripts/check.ps1`, all 8 green (671 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 12 Domain tests and 16 API tests. The "Done
  when": a delivery one piece over what is still with him refused, by the Domain and the API,
  after several deliveries and after a correction (the right counts may use the wrong check's
  pieces, no more); every last piece back and then nothing more; five deliveries sent at once from
  one revision keep exactly one, the others `work_order_changed` (nine runs, never a server
  error). Also: the three counts read back; rework that stays out and comes back; the rework
  counted first, and recounted when an earlier check is taken back; a stale page refused for a
  delivery and a correction; a correction with both rows visible and its reason trimmed; a check
  only taken back; a check taken back once and a reversal never; every refusal by its code; wrong
  fields by name, a missing count included; a closed order and a switched-off contractor not
  refusing; the operator answered 403 for a correction, anonymous 401; the database refusing an
  UPDATE, a DELETE and a TRUNCATE of a delivery, and five malformed reversals (other counts,
  another work order's check, a check already taken back, a reversal, an unknown row) while the
  right one passes; the audit with who checked, the counts, the reversal's reason and no entry for
  the revision alone. Changed: the work orders' TRUNCATE test now runs `truncate … cascade`,
  because the new key makes PostgreSQL refuse a plain one before the trigger. The first runs failed
  three tests, all in the tests: a sum miscounted by hand, `InclusiveBetween` answering
  `validation.out_of_range` both ways, and a read-back compared at 100 ns while the database keeps
  microseconds. No screen, so no browser walk. Not seen: by the owner.
  Review (`reviewer` on sonnet, the developer's choice over the proposed opus): no finding. Noted
  by the review, both already decided: a correction has no settlement guard until 2.7, and a closed
  order or a switched-off contractor still takes deliveries (ADR 0035, question 4). Not covered,
  as the review notes: the audit of a refused or conflicting save, which writes nothing because
  the save is rolled back.
- **2.3b Work orders: moving work and cancelling.** Pieces still with a contractor taken back,
  unpaid, and given to another on a new work order, with the rate question asked again; a
  mistaken work order cancelled («باطل») while none of its pieces has come back, every piece taken
  back and the work order kept visible as cancelled. Split from 2.2 on its plan (1405/09/08),
  because the pieces still with him are those given less those delivered (2.3). *Done when:* the
  pieces taken back are given out again on the order, and neither the first work order's rate nor
  its count changes. Decided on the plan of 2.2 (ADR 0003): rework pieces taken back lose their
  rework mark, the first contractor is paid nothing for them, and the second sews or fixes them at
  his own work order's rate; a mistaken work order is never edited.
  From 2.3 (ADR 0035): the pieces still with him are `WorkOrder.Outstanding` (given less good less
  rejected); pieces taken back come off it too, and the walk of `ReworkOutstanding` must drop the
  rework mark of those taken back. "None of its pieces has come back" is: no standing check.
  Decided by the developer on the plan, 1405/09/08 (all five proposals, «ادامه بده»): in a partial
  move the untouched pieces are taken back first, so his rework stays with him as long as any
  piece does, as the prototype draws it; a cancellation says why, at most 200 characters, and a
  move asks no reason; every staff role moves and cancels, because neither moves money; a closed
  order refuses a move (it gives work out) but not a cancellation; an order whose every work order
  is cancelled is not started, so its bags may be fixed. Chosen while planning, each with its
  reason in ADR 0036: pieces taken back are a row of the deliveries' table, numbered and walked
  with the checks, because the rework count needs one order; a row's kind is read from its
  columns, never stored, and so is "cancelled"; a take-back is never reversed and is no check to
  correct; a move is one save that raises both the work order's and the order's revision; never
  to the contractor who has the pieces, because that would change their rate; the trigger keeps a
  move to its own order and part, another contractor and exactly the pieces taken back, and
  refuses any row after a cancellation.
  **Done 1405/09/08** (ADR 0036). Delivered:
    - Domain: `DeliveryKind` (check, reversal, move, cancellation, read from the row); on
      `WorkOrderDelivery` `TakenBack` and `MovedToWorkOrderId`; on `WorkOrder` `TakenBack`, `Given`,
      `IsCancelled`, `Cancel`, the take-back a move makes, `Outstanding` less what was taken back
      and the rework walk through the take-backs; on `ProductionOrder` `MoveWork` (the issue's
      checks shared with `IssueWork`) and the pieces left counted from `Given`; five new codes in
      `ProductionErrors` (`work_order_cancelled`, `work_order_delivered`, `nothing_outstanding`,
      `take_back_over_outstanding`, `move_same_contractor`).
    - Application: move work and cancel a work order; the contractor's checks of issuing shared by
      both; the save answering `order_changed` when the order's row moved under a move; the work
      order's details with `takenBack`, `isCancelled`, `movedFrom`, and each row's `kind`,
      `takenBack` and `movedTo`; "started" counts only work orders not cancelled.
    - Infrastructure: the columns `taken_back` and `moved_to_work_order_id` (`RESTRICT` to
      `work_orders`), the check constraints of a row's shape, and the trigger
      `guard_work_order_delivery` replaced with the take-backs' rules. Migration
      `WorkOrderTakeBacks`.
    - API: `POST /panel/production/work-orders/{id}/moves` and `…/{id}/cancellation` (every staff
      role); `web/panel/openapi/panel.json` regenerated (additions only). The Persian messages of
      the new codes come with the screens (2.9), as for 2.2 and 2.3.
  How it was checked: `scripts/check.ps1`, all 8 green (696 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 12 Domain tests and 13 API tests. The "Done
  when": 100 given, 70 good and 10 rework back, 15 moved at another rate: the first work order
  still reads 100 at the card's rate, in the API and in its database row, with 15 still with him,
  all ten rework among them; the new work order has 15 at its own rate and names where they came
  from; the pieces left on the order are 150 before and after; a cancelled work order of all 250
  gives them back, and 250 are issued again. Five moves sent at once from one revision keep
  exactly one, the others answered 409 (eight runs, never a server error). Also: the untouched
  pieces taken first and rework losing its mark; the rework recounted when an earlier check is
  taken back after a move; moved pieces moved on, never back to the one who has them; a
  cancellation after a move takes only the rest; every refusal by its code, nothing saved; a stale
  page refused for both; wrong fields by name; a closed order refusing a move and not a
  cancellation; an order whose only work order is cancelled not started and its bags changed;
  every staff role allowed, anonymous 401; the database refusing three malformed rows by their
  constraints and five by the trigger (a take-back reversed, another order's work order, the same
  contractor, other pieces, a work order already given another move's pieces) while the right move
  passes, and any row after a cancellation; the audit with who moved and cancelled, the pieces,
  the work order moved to, the reason, and no entry for the revision alone; a cancelled work
  order's rate not offered as a rate given before. The first runs failed nothing but the contract
  test, which rewrote `panel.json` as it should. No screen, so no browser walk. Not seen: by the
  owner.
  Review (`reviewer` on sonnet, as proposed in the plan): nothing important; two minor findings,
  both fixed. A cancelled work order was still offered by the issuing step as the last rate given
  to its contractor, while a cancellation is most often of a mistyped rate: it is left out now (ADR
  0036 point 8, with a test); also found by the session's own search before the review came back.
  The migration's `Down` with take-back rows would have failed on a check constraint with an
  unclear message: it now refuses first and says why. Not covered, as the review notes: it read the
  tests' names, not their bodies.
- **2.4 Ledger core.** Append-only entries per party, calculated balance, reversal instead of
  delete. ADR on money. *Done when:* a reversed entry leaves the balance as before and both
  entries stay visible.
  Decided by the developer on the plan, 1405/09/09 (all four proposals, «اره درسته»): every staff
  role reads a contractor's account, because the operator records the payments; the kinds the
  roadmap names (work, advance, payment, deduction) are defined now with their direction, the
  opening balance with 3.4; a unique index lets an entry be taken back once even by two saves at
  the same moment; the route is under `/panel/ledger`, where all money is. Chosen while planning,
  each with its reason in ADR 0037: the party by a real foreign key (later parties add their own
  column, exactly one set); one signed amount, its sign from the kind, always typed positive; Rial
  only for a contractor; recorded at the moment of saving; a reversal of the same kind, so a
  kind's sum is its net amount; no route writes an entry yet (2.5 the work, 2.6 the rest), and no
  revision of the account until the first page that writes money (2.6); a new ADR rather than
  growing ADR 0002.
  **Done 1405/09/09** (ADR 0037). Delivered:
    - Domain: the module `Ledger`: `LedgerEntry` (`ForContractor` signs by kind, `Reverse` with its
      reason, never of a reversal nor recorded before its entry, `Balance` adds them up),
      `LedgerEntryKind` with its `Sign`, `LedgerErrors` (six codes).
    - Application: `GetContractorAccount` (the contractor, the balance, every entry in order with
      `reverses` and `reversedBy`); `LedgerRecords.ReverseAsync` for the use cases of 2.5 and 2.6
      (the entry of that contractor, not taken back already, the reversal added to the caller's
      save).
    - Infrastructure: the table `ledger_entries` (`RESTRICT` to `contractors` and to itself), check
      constraints of kind, sign, currency, reason, a blank reason and a reversal of itself; the
      partial unique index on `reverses_id`; the trigger `guard_ledger_entry` (no UPDATE, DELETE
      or TRUNCATE; a reversal mirrors one entry of its contractor and kind, not before it); a
      rollback that refuses while entries exist. Migration `LedgerEntries`. `MoneyMapping` shared
      by the rate card, work orders and the ledger (same columns, the snapshot only grew).
    - API: `GET /panel/ledger/contractors/{contractorId}` (every staff role);
      `web/panel/openapi/panel.json` regenerated (additions only). No screen (2.10).
  How it was checked: `scripts/check.ps1`, all 8 green (734 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 12 Domain tests (19 cases) and 12 API tests (19
  cases). The "Done when": work of 1,200,000 Rial, a payment of 500,000 (balance 700,000), the
  payment taken back: the balance is 1,200,000 again and all three entries read in order, the
  payment naming its reversal and the reversal the payment with its reason; in the Domain the
  balance after the reversal equals the balance before the payment. Also: each kind's sign; an
  amount of zero or less refused; another currency and an unknown kind thrown; an advance beyond
  the work as his debt; a switched-off contractor keeping his account; only his own entries; an
  unknown contractor 404; every staff role 200, anonymous 401; no IBAN in the answer; an entry
  taken back once, a reversal never, another contractor's entry not found, a blank reason refused,
  nothing saved by a refusal; two reversals saved from two contexts that both asked first: the
  second refused by the unique index, the balance right; the database refusing an UPDATE, a DELETE
  and a TRUNCATE, six malformed reversals by the trigger (amount, contractor, kind, of a reversal,
  unknown, before its entry), a second reversal by the index, a blank reason, a wrong sign, kind
  or currency by their constraints, while the right reversal passes; the audit with the amount,
  kind, the entry taken back and the reason. The first runs failed a time compared to the tick
  (PostgreSQL keeps microseconds) and the contract test, which rewrote `panel.json` as it should.
  No screen, so no browser walk. Not seen: by the owner.
  Review (`reviewer` on sonnet, the developer's choice; opus was proposed because the task is
  money): nothing important; two minor findings fixed, three notes answered. A blank reason could
  reach the table by a hand-written insert: a check constraint refuses it now (with a test). A
  reversal recorded before its entry would read before it: the trigger and the Domain refuse it
  now (with tests). The 2.5 note now asks for a test of two corrections at once meeting the unique
  index. Answered, no change: the table's owner can switch the trigger off, which ARCHITECTURE.md
  12 already answers (in production the API's database user cannot change the schema, task 3.1);
  a balance overflowing `long` would be a server error, out of reach of real Rial amounts. Not
  covered, as the review notes: the first half of the API tests line by line, and the rollback's
  refusal (no test; the code only).
- **2.5 Pay lines.** Accepted quantity × snapshot rate posts to the contractor's ledger; rework
  and rejects handled by the decided rule. *Done when:* the sample from the brief (100 issued, 92
  accepted) gives the expected payable.
  From 2.3 (ADR 0035): one entry per delivery row, posted in the same save as the row: a check
  credits its good pieces × the work order's `rate`; a reversal takes the same amount back.
  From 2.3b (ADR 0036): a row of pieces taken back (a move or a cancellation) posts nothing.
  From 2.4 (ADR 0037): a check posts `LedgerEntry.ForContractor(contractor, Work, rate × good,
  now)` in the same save as its row (none for a check of no good piece); a reversal takes that entry
  back through `LedgerRecords.ReverseAsync` with the correction's reason, so the entry needs to
  name its delivery row (a column to add) to be found. Two corrections at the same moment may meet
  the ledger's unique index before the work order's revision: answer that unique violation as
  `production.work_order_changed` (ADR 0037 point 7), with a test of two corrections at once.
  Decided by the developer on the plan, 1405/09/09 (all three proposals, «شروع کن»): the migration
  posts the pay lines of the checks saved before, so every check of good pieces has its entry and
  the code needs no exception; work is never typed in the account, any other credit would be a
  kind of its own; the account says what each work entry pays (work order, delivery, pieces, rate).
  Said on the same plan, for later: a worker may buy from the workshop (bags, thread, needles,
  hardware, scissors), charged to his account, once stock and sales exist: Q.14, Phase 8. Chosen
  while planning, each with its reason in ADR 0038: the entry names its row by a real foreign key,
  unique, set exactly on work; the reversal entry names the reversal row, so it is one entry per
  row; the posting is the Ledger module's code called by Production's use cases (ARCHITECTURE.md
  5); the amount is the work order's rule (`PayFor`); the trigger repeats the amount, contractor,
  moment and reversal; the race answered by reading the revision again, not by the provider's
  error code (layer rules); a new ADR rather than growing ADR 0037.
  **Done 1405/09/09** (ADR 0038). Delivered:
    - Domain: `WorkOrder.PayFor` (good pieces × the copied rate; a take-back is worth zero; a row of
      another work order throws); `CorrectDelivery` answers the rows it added
      (`DeliveryCorrection`); `LedgerEntry.WorkOrderDeliveryId`, `ForWork` (a pay line of nothing
      or with no row throws), `ForContractor` refusing `Work`, and `Reverse` of a work entry naming
      its reversal row (another kind naming one throws).
    - Application: `PayLines` in the Ledger module (`PostCheck`, `PostCorrectionAsync`), called in
      the same save by recording a delivery and correcting one; `LedgerRecords.ReverseAsync` with
      the reversal row; `WorkOrderRecords.SaveAsync` answering a failed save as
      `work_order_changed` when the work order's revision moved (every save of a work order);
      a correction whose entry was taken back meanwhile answered the same way; the account's
      entries with `payLine`.
    - Infrastructure: the column `work_order_delivery_id` (`RESTRICT` to `work_order_deliveries`),
      its partial unique index, the check constraint that only work names a row; the trigger
      `guard_ledger_entry` replaced with the pay lines' rules; the backfill of the checks saved
      before; a rollback that refuses while pay lines exist. Migration `PayLines`.
    - API: `GET /panel/ledger/contractors/{id}` entries with `payLine`; no new route or code;
      `web/panel/openapi/panel.json` regenerated (additions only). No screen (2.9, 2.10).
    - Tests: the shared `WorkOrderApi` (issue at the card's or another rate, deliver, correct),
      used by `DeliveryTests` and the ledger's tests.
  How it was checked: `scripts/check.ps1`, all 8 green (759 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 7 Domain tests of the pay, 5 Domain tests of
  work entries (the rest of `LedgerEntryTests` moved off typed work), 12 API tests and one case in
  the constraints' theory. The "Done when": 100 issued at 120,000 Rial, 92 good, 5 rework, 3
  rejected: the account holds one work entry of 11,040,000 naming work order, delivery 1, 92 pieces
  and the rate, at the check's moment; the five come back fixed: 11,640,000; the three rejected are
  never paid (in the Domain and through the API). Also: a check of no good piece posts nothing;
  another rate is what he is paid, and a rate card raised afterwards changes nothing; a wrong check
  of 80 corrected to 70 good and 10 rework: three entries, the reversal naming the entry and the
  reason, balance 8,400,000, then the fixed ten paid; a check only taken back; a check of no good
  piece corrected to good pieces, with nothing to take back; a move and a cancellation posting
  nothing to either contractor; five deliveries at once paid once; five corrections at once: one
  saved, four told the work order changed, never a server error, one reversal in the account; the
  audit of a pay line with its row; the database refusing a pay line of the wrong amount, another
  contractor, another moment, no such row, a take-back, a reversal on the check's own row, a
  reversal of another check's pay and a reversal with another reason, a second pay line for one
  row by the unique index, and a payment naming a row; the 2.4 tests now earning work through a
  real delivery. The migration's test: a database stopped before 2.5, seeded by SQL with a work
  order at another rate, a check, a corrected check, a check of no good piece and a move; after the
  migration, four entries at each row's moment and rate with the reversal's link and reason,
  nothing for the rest, and the rollback refused. Before that, a one-off check (not kept): pay lines
  written by the API, deleted with the trigger off, the backfill run again: the same seven rows.
  Found while building: PL/pgSQL ends an `IF` condition at its first `THEN`, so a `CASE` inside
  it broke the migration (the amount is worked out before the `IF` now); a plain `TRUNCATE` of the
  deliveries now meets the ledger's foreign key first (the test truncates with `CASCADE`); a
  temporary log showed the losers of five corrections at once meeting the ledger's unique index
  (five times in four runs) and once the deliveries' trigger, never the revision, so the fallback
  is what answers them, and it also closes a server error two corrections at once could meet in
  2.3. The first runs failed a time compared to the tick, a clock moved two days that expired the
  login, and the contract test, which rewrote `panel.json` as it should. No screen, so no browser
  walk. Not seen: by the owner.
  Review (`reviewer` on sonnet, the developer's choice; opus was proposed because the task is
  money): no blocker and nothing to fix; five notes. Fixed: the trigger now also refuses a
  reversal pay line whose reason is not the correction's (with a test), so the reason in the
  account always matches the delivery's. Answered, no change: the fallback answers any failed save
  as «changed» when the revision moved, so a real bug met at the same moment as another save reads
  as a stale page once; EF logs the failed command either way, and the reload meets the real error
  (ADR 0038 point 9). Reversing a work entry through the typed route would throw: 2.6 must refuse
  it with its own code first, written in ADR 0038 and the 2.6 entry. The backfill's reversals need
  no `taken_back = 0`: a check constraint keeps a take-back from being a reversal. Plain `TRUNCATE`
  no longer reaches the deliveries' trigger: the foreign key refuses it first, which is as safe.
- **2.6 Advances and payments.** Advance, payment, deduction; method (cash, transfer, cheque as
  plain text for now) and an optional bank reference, so that a payment created by a payout
  item in Phase 15 is the same record as one typed by hand. *Done when:* balance = earned − advances − payments in every test case.
  From 2.4 (ADR 0037): the entries of kinds `Advance`, `Payment` and `Deduction` exist, signed
  negative, typed positive (`ledger.amount_not_positive`); the payment's own record names its
  entry. To decide in its plan: who takes back an entry typed in the account (the route, its policy,
  `LedgerRecords.ReverseAsync`), and whether the page sends a revision of the account so a payment
  typed twice from two open pages is refused (Q.13); whether a payment carries the day of the
  transfer.
  From 2.5 (ADR 0038): a work entry is taken back only by its delivery's correction, so the route
  that takes back an entry must refuse a work entry with a code of its own (the Domain throws on
  it: `LedgerEntry.Reverse` of a work entry needs its reversal row). A test of an account with work
  earns it through a real delivery (`WorkOrderApi`).
  Decided by the developer on the plan, 1405/09/09 (all eight proposals, «درسته»): the owner or
  the manager takes a typed entry back, a work entry refused with its own code; the account has a
  revision, the number of its typed entries, a check not moving it; a payment carries the day of
  the transfer, today by default, not ahead, at most 30 days back; no method box, every advance and
  payment a transfer to the IBAN on file, the IBAN copied (a cheque, if ever, with Phase 7); no
  IBAN refuses an advance and a payment, not a deduction; a deduction says what for, in the
  entry's reason; every staff role records; the account gives `reworkOutstanding` and the masked
  IBAN, and a payment beyond the balance is not refused. The review on sonnet (the developer's
  choice; opus was proposed because the task is money). Chosen while planning, each with its reason
  in ADR 0039: the entry names its transfer (a check constraint, as a work entry names its row),
  not the other way round; the revision as a per-account number on the entries with a unique
  index, not a stored row; the screens left to 2.10 as 2.2 to 2.5 left theirs, the summary dialog
  promised by 1.7d with them.
  **Done 1405/09/09** (ADR 0039). Delivered:
    - Domain: `BankTransfer` (the IBAN, the optional reference trimmed and in Latin digits, ≤ 40,
      the day today or within 30 days); `LedgerEntry.ForTransfer` (an advance or a payment naming
      its transfer) and `ForDeduction` (with its reason) in place of `ForContractor`;
      `TypedNumber` and `BankTransferId`; `ReverseTyped` (the next number) and `ReverseWork` (the
      correction's row) in place of `Reverse`; six new codes in `LedgerErrors`.
    - Application: `RecordTransfer`, `RecordDeduction`, `ReverseEntry` (each checks the contractor,
      the revision, and answers the whole account); `LedgerRecords.AccountAsync` shared by the read
      and the writes, with the revision, the masked IBAN, each transfer and `reworkOutstanding`;
      `SaveTypedAsync` answering a failed save as `account_changed` when the revision moved;
      `ReverseWorkAsync` for `PayLines`; `LedgerRules` (revision ≥ 0, amount on its field, reason).
    - Infrastructure: the table `bank_transfers` (the IBAN encrypted by type, append-only by
      `guard_bank_transfer`); on `ledger_entries` the columns `bank_transfer_id` (`RESTRICT`,
      unique) and `typed_number` (unique per contractor), the check constraints for both, the reason
      on a reversal or a deduction; `guard_ledger_entry` replaced to refuse a number that is not the
      last + 1. Migration `BankTransfers`, refusing typed entries written before it and refusing to
      roll back over typed entries or transfers.
    - API: `POST …/contractors/{id}/transfers` and `…/deductions` (staff), `…/entries/{entryId}/reversal`
      (owner-or-manager); the account with `revision`, `reworkOutstanding`, `contractor.maskedIban`
      and each entry's `transfer`; `web/panel/openapi/panel.json` regenerated (additions only). No
      screen (2.10).
    - Tests: the shared `LedgerApi` (account, transfer, deduction, reversal, and
      `AssertBalanceAddsUp`, the roadmap's check, called after every step); `LedgerTests` typing its
      entries through the routes instead of the Domain.
  How it was checked: `scripts/check.ps1`, all 8 green (790 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 5 Domain tests of the transfer
  (`BankTransferTests`), 6 of the typed entries (the rest of `LedgerEntryTests` moved to
  `ForTransfer`, `ForDeduction`, `ReverseTyped`, `ReverseWork`), 16 API tests in `PaymentTests`
  (one a theory of four), and `LedgerTests` rewritten onto
  the routes with every balance checked by `AssertBalanceAddsUp`. The "Done when": an advance of
  2,000,000 before any work (−2,000,000), 92 good at 120,000 (9,040,000), a deduction of 100,000
  (8,940,000), a payment of 8,000,000 (940,000), the same payment typed twice and taken back (940,000
  again), a payment beyond the balance (−60,000): at each step balance = work − advances − payments
  − deductions, each kind net of its reversals. Also: the transfer keeps the IBAN, the day and the
  reference (Persian digits stored Latin) after his IBAN is changed, and the whole IBAN never in
  the answer; no IBAN refuses an advance and a payment, not a deduction; a stale revision refused
  for each of the three routes; a check arriving meanwhile does not make the page stale; five
  payments at once from one revision: one saved, four told the account changed; four reversals of
  one entry at once: one saved; two saves held open in two transactions, the second waiting on the
  first, refused by the unique index on the number; the day ahead or 31 days back refused, 30 days
  back taken; every field refused by name, an amount over 15 digits included; every staff role
  records, the operator refused a reversal (403), the owner and the manager take back; a work entry
  refused from the account; `reworkOutstanding` over two work orders (5), a payment still taken,
  then 2 once fixed pieces come back; a deduction's reason and its reversal's; a switched-off
  contractor still paid; the database refusing a number out of turn, a typed entry with no number,
  a deduction with no reason, an advance or a payment with no transfer, an amount over 15 digits, a
  second entry naming one transfer, and any change to a transfer; the audit of a transfer with the
  IBAN redacted and of a typed entry with its number. The migration's test: a database stopped at
  2.5 with a payment written by hand refuses the migration with its reason; a migrated database
  with a transfer refuses to roll back. No screen, so no browser walk. Not seen: by the owner.
  Found while building: a project rule bans `ExecuteSqlRawAsync` in tests (raw SQL skips the
  audit), so the migration's test writes through Npgsql as 2.5's does; the `TRUNCATE … CASCADE` of
  transfers meets the transfers' own trigger first.
  Review (`reviewer` on sonnet, the developer's choice): one to fix, two notes. Fixed: a typed
  amount had no ceiling, so an amount near the end of a `long` sent straight to the API would be
  saved and then overflow the account's checked sum on every read, an account answering a server
  error for ever and append-only; now at most 15 digits, the panel's field (ADR 0024), on the field
  (`ledger.amount_too_large`), in the Domain and by a check constraint, with tests in all three
  (ADR 0039 point 4). Fixed in the ADR: `ledger.bank_reference_too_long` is the Domain's guard, and
  the API answers `validation.too_long` on the field first, as for a reason. Answered, no change: a
  failed save is answered as «changed» when the revision moved, so a real bug met at the same moment
  reads once as a stale page; the reload meets the bug (ADR 0039 point 13, as ADR 0038 point 9).
- **2.7 Settlement.** Close a set of work orders for one contractor into a settlement with a
  number and a remaining balance. *Done when:* a settled work order cannot be changed, only reversed.
  From 2.3 (ADR 0035): a settled work order refuses a delivery's correction (the fix is then an
  entry in the account with its reason), and a work order is settled only when nothing is
  outstanding, rework included.
  From 2.6 (ADR 0039): the account's `reworkOutstanding` reads every work order of the contractor
  with its rows; a settled one has none out, so settlements may narrow the read to the open ones.
  If a settlement writes to the account, it takes the account's revision like any typed entry.
  Decided by the developer on the plan, 1405/09/09 (all six proposals, «تاییده»): a settlement
  writes nothing to the account (each check posted its pay already, 2.5), and is a numbered
  document of one contractor's work orders whose work and the balance at its moment are added up
  from the entries, never stored; it settles his own work orders that are not cancelled, not
  settled, with nothing out (rework included) and at least one piece back, any set of them; a
  mistake found after a settlement is fixed in the account with its reason (a deduction, or the
  credit of 2.7b), a settlement is never taken back; every staff role settles; the page sends
  each ticked work order's revision, one moved refuses the whole settlement
  (`ledger.account_changed`); the account gives the unsettled work orders and the settlements,
  and `reworkOutstanding` reads only the unsettled ones. Split before building: the credit for an
  underpaid settled work order went to 2.7b. The review on opus (proposed: money and locked work
  orders).
  **Done 1405/09/09** (ADR 0040). Delivered:
    - Domain: `Settlement` (number, contractor, moment; never changed); on `WorkOrder` the
      `SettlementId` set once, `CheckSettle` and `Settle` (not cancelled, not settled, nothing out
      with rework, something back; raises the revision), `IsSettled`, `IsSettleable` (asking
      `CheckSettle`), and every change refused once settled; three new codes in `ProductionErrors`,
      `ledger.work_order_duplicate`.
    - Application: `SettleWork` in the Ledger module (the contractor's own work orders only, each
      checked before the number is taken, settled through `WorkOrder.Settle`, a moved revision or a
      failed save answered `ledger.account_changed`); `ISettlementNumbers`; the account with
      `unsettledWorkOrders` and `settlements`, their work and balance added up from the entries,
      and `reworkOutstanding` over the unsettled work orders only; the work order's answer with its
      `settlement`.
    - Infrastructure: the table `settlements` (append-only by `guard_settlement`), the sequence
      `settlement_numbers`, `work_orders.settlement_id` (`RESTRICT`); `reject_issued_work_order_change`
      replaced to set it once, only into a settlement of the same contractor for a work order with
      nothing out and something back; `guard_work_order_delivery` replaced to refuse any row of a
      settled work order. Migration `Settlements`, refusing to roll back while a settlement exists.
    - API: `POST /panel/ledger/contractors/{id}/settlements` (staff); `web/panel/openapi/panel.json`
      regenerated (additions only). No screen (2.9, 2.10).
    - Docs: ADR 0040; ARCHITECTURE.md 7.1, 7.2, 7.5, the modules and the ADR list; ADR 0035, 0038
      and 0039 completed by 0040; the notes for 2.9, 2.10 and 2.11; 2.7b added.
  How it was checked: `scripts/check.ps1`, all 8 green (816 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 9 Domain tests of settling a work order
  (`WorkOrderSettleTests`), 2 of the settlement, and 15 API tests in `SettlementTests` (one a theory
  of four), the class run four times with no failure. The "Done when": a settled work order refuses
  a correction, a delivery, a move, a cancellation and a second settlement (422
  `production.work_order_settled`), its revision and rows unchanged, and a deduction makes the
  overpaid pieces right while the settlement still shows its own balance. Also: two work orders of
  four settled together, read in the order of their numbers, the work 950,000 and the balance at
  its moment 190,000 (the third's checked work too, less the advance), unchanged after a payment;
  the third settled later by a switched-off contractor; a cancelled work order and one whose every
  piece was moved not listed; pieces out, rework out, nothing back, cancelled, another contractor's
  and an unknown work order each refusing the whole settlement; a stale revision after a
  correction refused, a payment meanwhile not; the same request twice refused; five at once: one
  saved; a correction and a settlement at once: one saved, the account and the work order agreeing
  either way; every field refused by name, a `null` item included; every staff role settles; the
  database refusing a work order with pieces out, another contractor's settlement, clearing or
  changing a settlement, a row on a settled work order, and any change to a settlement; the audit
  of the settlement and of the work order it closed, by the same user; the migration rolled back
  and forward on an empty database, refused over a settlement. No screen, so no browser walk. Not
  seen: by the owner.
  Found while building: a `null` item in a request's list passed FluentValidation (it skips the
  child rules of a null item) and met the handler as a server error; refused by name now
  (`workOrders[1]`, `validation.required`). The same gap is in the production order's lines
  (`ProductionOrderRules.EachBagOnce` reads each line), found here and not fixed, to be fixed on its
  own. EF wrote the migration and the contract with CRLF; converted to LF as the repository keeps.
  Review (`reviewer` on sonnet, the developer's choice; opus was proposed because the task is money
  and locks work orders): no finding, three notes. Fixed: `IsSettleable` and `CheckSettle` said the
  rule twice, so the page's tick could drift from what a settlement takes; `IsSettleable` now asks
  `CheckSettle`. Answered, no change: an unsettled work order's work is its accepted × rate, the
  work order's own rule (`PayFor`), which the ledger's trigger makes every pay line equal (ADR 0038
  point 7), so it cannot differ from the settled view's sum of pay lines; the balance's cut-off at
  the settlement's moment is ADR 0040 point 4, as written.
- **2.7b A credit for an underpaid work order.** Added 1405/09/09 on the plan of 2.7: when a
  settled work order turns out to have paid too little (good pieces typed as rejected, or the
  wrong rate copied), the fix is an entry of a kind of its own in the account, with its reason,
  recorded by the owner or the manager only, because it adds to what he is owed; the same entry
  fixes a wrong rate, which no correction can (the rate is never changed). Too much is fixed by a
  deduction (2.6). *Done when:* an underpaid settled work order is made right in the account,
  and the entry is taken back like any typed entry. Asked in its plan: the kind's name, whether
  it also serves an unsettled work order with a wrong rate, and whether it names the work order.
  Decided by the developer on the plan, 1405/09/11 (all three proposals, «درسته شروع کن»): the
  kind is `Credit` in the code and «جبران» in the panel, the mirror of «کسر»; it serves a work
  order not settled too, when its rate is wrong, because nothing else can fix that while it is
  open (its counts stay the correction's); it always names the work order, so the statement reads
  «جبران برگه‌ی ۱۲», the reports know whose money it is, and the database holds that the work
  order is the contractor's own. Taken as proposed: a work order not cancelled, with a piece back.
  The review on sonnet (the developer's choice; opus was proposed because the task adds money and
  limits who may).
  **Done 1405/09/11** (ADR 0041). Delivered:
    - Domain: `LedgerEntryKind.Credit` (sign +1); `LedgerEntry.ForCredit` (positive, at most 15
      digits, a reason, a typed number, the work order) and `WorkOrderId`, which a reversal does not
      repeat; `WorkOrder.CheckCredit` (not cancelled, a piece back, good or rejected).
    - Application: `RecordCredit` in the Ledger module (his own work order only, else not found;
      the account's revision; saved through `SaveTypedAsync`, so two saves at once answer
      `ledger.account_changed`); each entry of the account names a credit's work order
      (`workOrder: { id, number }`). No new error code.
    - Infrastructure: `ledger_entries.work_order_id` (`RESTRICT`, indexed where set); the check
      constraints of the kind, the sign and the reason widened to the credit, and
      `ck_ledger_entries_credit_names_work_order`; `guard_ledger_entry` replaced to refuse a credit
      whose work order is another contractor's, cancelled, or with no piece back, counted from the
      rows that stand. Migration `LedgerCredits`, refusing to roll back while a credit exists.
    - API: `POST /panel/ledger/contractors/{id}/credits` (owner-or-manager); taken back by the
      reversal route of 2.6; `web/panel/openapi/panel.json` regenerated (additions only). No screen
      (2.9, 2.10).
    - Docs: ADR 0041; ARCHITECTURE.md 7.1, 7.2, the modules and the ADR list; ADR 0037 to 0040
      completed by 0041; the notes for 2.9, 2.10 and 2.11.
  How it was checked: `scripts/check.ps1`, all 8 green (838 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 5 Domain tests of the credit (two theories of two), 4 of
  `CheckCredit` (`WorkOrderCreditTests`), and 11 API tests in `CreditTests`. The "Done when": a work
  order issued at 100,000 where the card says 120,000, 90 good and 10 rejected, settled at
  9,000,000; a credit of 1,800,000 makes the balance 10,800,000, the settlement still shows 9,000,000
  of work and of balance, and the work order its revision and rows; the credit taken back by its
  reason leaves 9,000,000 and both entries, a second reversal refused, the credit made again. Also:
  good pieces typed as rejected on a settled work order paid by a credit; an open work order with a
  wrong rate credited, its revision, rate and counts unchanged, its next check taken; nothing back,
  rework only, every piece moved, cancelled, another contractor's, an unknown and a zero work order,
  and an unknown contractor refused with nothing recorded; a stale page refused, a check meanwhile
  not; five at once: one saved; every field refused by name; the operator refused both the credit
  and its reversal (403), anonymous 401, the owner and the manager allowed; the database refusing a
  credit for another contractor's, a cancelled or an untouched work order, with no work order, a
  deduction naming one, a negative credit, one with no reason, no number or over 15 digits; the
  audit of a credit with its work order and its user; the migration refused to roll back over a
  credit, and rolled back and forward on an empty database (the test of 2.7). No screen, so no
  browser walk. Not seen: by the owner.
  Found while building: an id of zeros passes `NotEmpty` on a `Guid?` (it only catches null), as
  on every route, and is answered as a work order not found, so the test says that instead of a
  field error. EF wrote the migration's designer and the snapshot with CRLF, and the panel's
  contract test too; converted to LF as the repository keeps.
  Review (`reviewer` on sonnet): no finding. Fixed, a note: the reversal use case's comment named
  only an advance, a payment and a deduction; it names the credit now.
- **2.8 Production progress.** Per production order: ordered, at each stage, accepted, finished.
  *Done when:* the "300 ordered, 220 sewn, 180 ready" view comes from one query.
  Since 1405/09/08 it counts only what work orders record: the outside parts, in pieces, not in
  colours. Inside work (ironing, hardware, packing) and in-house sewing get no work order, so
  what "finished" means is asked in its plan.
  From 2.3b (ADR 0036): a work order's share of the order is what it holds (`given`: its quantity
  less the pieces taken back), never its quantity, or pieces moved would be counted twice.
  From 2.1 (proposal taken as written): the cut count is recorded here, one number per production
  order with no worker's name, so "300 ordered, 300 cut, 220 sewn" reads in one place; no work
  order depends on it, since issuing is capped by the ordered pieces.
  Asked in its plan: what "ready" is, (a) a count typed on the order like the cut count, (b)
  nothing until finished bags enter stock (6.6), or (c) no "ready", "sewn" being the last number;
  and five proposals. Decided on the plan, 1405/09/11: the developer started the task without
  answering («شروعه»), so, as in every round, option (a), the recommendation, and the five
  proposals as written: "sewn" is the fewest good pieces over the outside parts switched on; each
  outside part's given, left, out (rework, late), good and rejected; the two counts not capped,
  null while not typed; their own route with the order's revision, a started order taking them and
  a closed one not; the progress inside the order's answer. Split before building: the screen went
  to 2.8b.
  **Done 1405/09/11** (ADR 0042). Delivered:
    - Domain: `ProductionOrder.CutCount` and `ReadyCount` (null or 0 to `MaxCount`, 50,000,000) and
      `RecordCounts` (a stale revision and a closed order refused; a save of the same numbers keeps
      the revision); `OrderProgress.Of` with `PartProgress`, added up from each work order's
      `Given`, `Outstanding`, `ReworkOutstanding`, `Accepted` and `Rejected` and the order's
      `PiecesLeft`, a cancelled work order left out, "late" by the workshop's today.
    - Application: `progress` in `ProductionOrderDetails` (every answer of an order), the model's
      parts and the order's work orders read once for "started" and the progress;
      `RecordProductionOrderCounts` (the revision required, each count 0 to `MaxCount`). No new
      error code.
    - Infrastructure: `production_orders.cut_count` and `ready_count` (integer, null), each checked
      `>= 0`. Migration `AddProductionOrderCounts`.
    - API: `PUT /panel/production/orders/{id}/counts` (every staff role); `web/panel/openapi/panel.json`
      regenerated (additions only); the screenshots' sample order given its progress. No screen
      (2.8b).
    - Docs: ADR 0042; ARCHITECTURE.md 7.1, the modules and the ADR list; ADR 0034 and 0036 pointed
      to 0042; the note for 2.11.
  How it was checked: `scripts/check.ps1`, all 8 green (861 .NET tests, 198 panel tests, 54
  screenshots and behaviour tests unchanged). New: 10 Domain tests of the progress
  (`OrderProgressTests`), 4 of the counts (`ProductionOrderTests`), and 9 API tests in
  `ProductionProgressTests`. The "Done when": an order of 300 with two outside parts, 220 of the
  body back good and of the handle 250 good, 10 back for rework and 5 rejected, cut 300 and ready
  180 typed: one read answers 300 ordered, 300 cut, 220 sewn, 180 ready, the body 220 given, 80
  left, the handle 300 given, 0 left, 45 out of which 10 rework, and the count route's answer is the
  same progress. Also: a new order with nothing typed and nothing sewn; a check taken back not
  counted; 30 pieces moved counted once (100 given, 200 left); a cancelled work order holding
  nothing and keeping no switched-off part on the list; a part switched off since keeping its
  numbers but no longer holding "sewn" back; a model with no outside part has no "sewn"; pieces
  late only after their due day, three days on through the API; the counts typed again, above the
  ordered pieces, emptied, the same numbers keeping the revision, the bags' save keeping them; a
  started order taking them, a stale page and a closed order refused; five saves of the counts at
  once from one revision: one kept, four refused; each wrong field named; an
  unknown order not found; the audit of the cut count with its user and without the revision; every
  staff role allowed, anonymous 401. No screen, so no browser walk. Not seen: by the owner.
  Found while building: `CreditTests.Rolling_the_migration_back_refuses_while_a_credit_exists`
  asserted no migration pending after the refused rollback, true only while `LedgerCredits` was the
  last one: rolling back to `Settlements` first undoes the later `AddProductionOrderCounts`; it now
  asserts that `LedgerCredits` stays applied, as the settlement's test does.
  Review (`reviewer` on sonnet, the developer's yes): no finding, three notes. Fixed, a note: no
  test raced two saves of the counts at once (the order's revision is EF's concurrency token, and
  the bags' route had such a test); the counts route has its own now. Answered, no change: the
  Domain's `ArgumentException` for parts or work orders of another order is a caller's bug, as in
  `PiecesLeft`; counts above the ordered pieces are ADR 0042 point 5, as decided.
- **2.8b Panel screen: production progress.** Split from 2.8 on 1405/09/11 (ADR 0042). On the
  order's page, a progress card: "300 ordered, 300 cut, 220 sewn, 180 ready", each outside part's
  numbers (given, left, with the contractors and of them back for rework and late, good,
  rejected), and the cut and ready counts typed and saved by `PUT …/orders/{id}/counts` with the
  order's revision, a 409 saying so and loading the order again; a closed order shows them read
  only; inside work said not counted. Saving the counts raises the revision the bags' form was
  drawn from, so bag numbers typed and not saved must not be dropped in silence (decided in its
  plan). The Persian labels; `screens/api.ts` answers the new route; the screenshots updated.
  *Done when:* the operator types the cut count and the ready count and sees the order's progress
  on its page, read as "300 ordered, 300 cut, 220 sewn, 180 ready".
  Decided on the plan, 1405/09/11 (all five proposals, «درسته شروع کن»): the card under the order's
  head; the counts typed by tapping them; the bags' form not drawn anew by the page's own counts;
  `cardCell` on `DataTable` for the phone; no totals row.
  **Done 1405/09/11** (ADR 0042 points 10 to 14). Delivered:
    - `OrderProgress.tsx`: the card, four numbers in a `<dl>` (two by two on a phone), «—» and
      «بنویسید» for a count not typed; `CountBox` (a tap or Enter opens it, Enter or leaving saves,
      Escape puts back, empty clears, above 50,000,000 refused beside it, the focus back on the
      number); the parts' `DataTable`, «برای تعمیر» in the out column and «دیرکرد» as a badge, a
      switched-off part greyed.
    - `progress.ts`: reading a typed count, both counts sent together (`countsWith`), the bags'
      form key (`formRevision`, `keepForm`) and the revision a save is sent from (`revisionToSend`,
      `recordRaised`); `OrderWrite`.
    - `OrderPage.tsx`: `useOrderWrites`, one line for the switch, the counts and the bags, each
      sent from its own revision moved on by the page's own saves, the answer stored before the
      next; the bags' form keyed by `formRevision`.
    - `DataTable`: a column's optional `cardCell`, and `wrapDetails`; every other table unchanged
      (their pictures identical). `ordersApi.recordCounts`; 29 Persian labels under `progress.*`.
    - Screens: the sample order started, with real progress (rework, late, a switched-off part
      with work); the sample API given the bodies sent, answering the counts route and the bags'
      save on the revision after the one sent; `order-desktop` and `order-phone` taken again.
    - Docs: ADR 0042 "The screen" (points 10 to 14); UI.md (`cardCell`, `wrapDetails`);
      ARCHITECTURE.md 7.1 and the ADR list; 2.9 told of the page's one line of saves.
  How it was checked: `scripts/check.ps1`, all 8 green (861 .NET tests, 214 panel tests, 57
  screenshots and behaviour tests). New: 16 Vitest tests (`progress.test.ts`) and three behaviour
  tests: `order-counts` (the keyboard, Enter, Escape, emptying, too large, the second count sent
  from the revision the first answered with the first's count), `order-counts-keep` (a bag number
  typed survives a count saved; a count left by pressing the bags' save goes first and the bags
  go from the revision it answered, no stale note), `order-counts-stale` (a 409 says so and shows
  the other's count); `order-close` now also finds no count to type. In Chrome (headless, a
  throwaway database, seeded through the API: a model with two outside parts, two work orders
  with deliveries), 13 checks passed: the card read 300 ordered, 220 sewn; the cut typed from the
  keyboard; the due days typed on a started order kept across a count saved, then the ready count
  and the due date saved in one press with no stale note (counts sent from revisions 3 and 4, the
  form from 5, all accepted); a count typed by someone else meanwhile refused the page's save
  (409), said so and showed 305; a number too large refused; a closed order read only; on an order
  not started, a bag number kept across a count saved and saved with it. The page read
  «۳۰۰ سفارش، ۳۰۰ بریده، ۲۲۰ دوخته، ۱۸۰ آماده». Not seen: by the owner, nor on a real phone.
  Found while building: the first build counted how often the bags' form was drawn and raised the
  count after a save; the query tells the page of a new answer a moment later (`setTimeout`), so
  the form was drawn from the order as it was, and `order-stale` failed. The key is now read from
  the order itself. The walk also found that a started order's bags are still offered by the form
  and refused by the server (`production.order_started`), as 2.9 plans to show them read only.
  Review (`reviewer` on sonnet, the developer's yes): no finding; it tried a lost update through
  `revisionToSend`, a queued count built from a stale cache, the form drawn from old data and a
  count saved twice (Enter then leaving, or the box removed). Answered, no change, two notes by
  design: a count typed is dropped after a stale page, which the page's note says (Q.13, as the
  bags); a save on leaving the box that is refused keeps the box open with its message and no
  focus, as `InlineName` does.
- **2.9 Issuing work.** Split on 1405/09/11, before building, from "2.9 Panel screens: work
  orders" into 2.9 (issuing), 2.9b (the work order's page and receiving), 2.9c (moving,
  cancelling and credits) and 2.9d (printing the slip), because it held seven pieces of work and
  the Persian messages of more than twenty codes. The five steps as drawn in 2.0 («به چه کسی؟»,
  «چه کاری؟», «چند تا و چند روز؟», «با چه نرخی؟», «بررسی و صدور»), «صدور کار» in the sidebar; the two
  reads shaped by them; a started order's bags read only on its page; the Persian messages of
  2.2's codes. *Done when:* the operator goes from the first step to the issue with the keyboard
  alone, and a refusal takes him back to its step with its Persian message.
  Decided on the plan, 1405/09/11 (all eight proposals, «میتونی ادامه بدی»): the split; «صدور کار»
  in the sidebar; the shared `SearchPicker` in step 1; the jobs oldest order first, a part with
  no rate greyed with a link to its model; the count typed, starting empty, with «همه‌ی … تکه», the
  days typed last offered again; no rate chosen at the start; the choices in the address; after
  the issue a page that says so, with «کار دیگر برای …» and «نفر دیگر». O.4 answered the same day:
  the printer takes A4 and A5, no receipt roll (which one the slip uses: 2.9d).
  **Done 1405/09/11** (ADR 0003 points 13 to 22, "The screens"). Delivered:
    - API: `GET /panel/production/contractors/{id}/jobs` (the open orders' outside parts, switched
      on, of his kinds of work with pieces left, oldest order first, each with `hasRate`) and
      `GET …/contractors/{id}/open-work-orders` (not cancelled, not settled, pieces still with
      him, the one due first at the top, `isLate` by the workshop's today); neither names an
      amount, IBAN or account; an unknown contractor is `production.contractor_not_found` (404).
      `WorkOrder.IsLateOn(today)`, the one rule of lateness, now also read by the order's
      progress (ADR 0042).
    - Panel: `IssuePage.tsx` (the steps, the address, what is typed, the refusals, the page after
      the issue), `IssueJobs.tsx` (step 2, the rework notice, the open work card for 2.9b),
      `IssueTerms.tsx` (steps 3 to 5), `issueSteps.ts` (the step the address and the typing
      allow, each step's address, the terms, the refusal's step, the pay as whole numbers),
      `workOrdersApi.ts`; «صدور کار» and its icon in the sidebar at `/work-orders/new`.
    - `OrderPage.tsx`: a started order's bags in a `DataTable` with «از این سفارش کار داده شده
      است…» and only its due date typed («ذخیرهٔ موعد»), sent with the bags as they are through the
      page's one line of saves, keyed as the bags' form is; the due days' logic shared
      (`useDueDays`).
    - Shared: `DataTable`'s `rowLink` may be undefined for a row that opens nothing;
      `useSettled` and `focusVisible` moved to `shared/ui`; the Persian messages of the eight new
      codes of 2.2 and 81 labels under `issue.*`.
    - Screens: an order not yet started (15) beside the started one (14), the sample API looking
      orders up by id and finding contractors by name, and answering the two reads, the rate
      step, the issue and the work order; every desktop picture taken again for the sidebar's new
      item; new pictures `order-open`, `issue`, `issue-jobs`, `issue-count`, `issue-rate`,
      `issue-check`, `issue-done` at both widths.
    - Docs: ADR 0003 "The screens" (points 13 to 22, the two reads); UI.md (a page in steps, the
      days remembered, `rowLink`, printing in 2.9d); CLAUDE.md names `screens/issue.spec.ts`; the
      roadmap's split.
  How it was checked: `scripts/check.ps1`, all 8 green (865 .NET tests, 226 panel tests, 71
  screenshots and behaviour tests). New: 4 integration tests (`ContractorWorkTests`: the jobs
  and what they leave out, a cancelled work order's pieces counted as left, his open work orders
  ordered and late after three days, 404 and 401), 12 Vitest tests (`issueSteps.test.ts`), and
  behaviour tests: `issue-keyboard` (the five steps from the keyboard alone, too many pieces said
  on the count, no rate chosen said on the question, an Enter on the summary sends nothing, the
  body sent, the days offered again), `issue-refused` (a rate changed meanwhile, with the new
  rate already shown when the message is; a mistyped other rate warned; too many pieces back to
  the count), `issue-reload` (an address of the last step lands on the count), `order-started`
  (the bags read only, the due date saved with the bags as they are); `order-stale` and
  `order-counts-keep` moved to the order not yet started. In Chrome (headless, a throwaway
  database, seeded through the API, logged in as a new operator), 18 checks passed: the picker
  focused, the real jobs (a body with a rate, a handle without), 100 left, the model's rate and
  «never given before», 40 issued at the model's rate due in five days and in his open work, 60
  left after, the days offered again; a rate corrected through the API while the page was on the
  last step refused the issue (409), said so, showed the new rate and chose nothing; the started
  order's due date saved with its bags; no error in the page. Not seen: by the owner, nor on a
  real phone.
  Found while building: the walk on the real API showed the rate step drawn with the old rate
  for a moment after `production.rate_changed`, under a message telling the operator to look at
  the new one (the screen tests' sample API answered too fast to show it). The page now reads
  again before it goes back to the step; `issue-refused` answers the read slowly to keep it so.
  The progress card calls the contractors «پیمانکار» (2.8b) where the rest of the panel says
  «کنتراتی»; left as it is, for the developer to choose.
  Review: not run; the developer said no (asked with `opus`, since the page chooses the rate each
  accepted piece is paid at).
- **2.9b The work order's page and receiving.** From 2.3 (ADR 0035): the work order's page, read
  only (its counts, its rows with the reversals, moves and cancellation shown, a settled or
  cancelled one marked); receiving as drawn (who brought work, which work order, three counters,
  every count said) on the delivery route; correcting (the manager and the owner only, with a
  reason); a stale revision says so and loads the work order again; the Persian messages of 2.3's
  seven codes. The roadmap's check (issue and receive in under a minute) is made here, the first time
  both exist.
  Decided on the plan, 1405/09/12 (all nine proposals, «انجام بده»): «تحویل و بررسی» under «صدور کار»
  with the counters on a page of their own; switched-off contractors listed and the slip's number
  found in the same box; a work order all back and not settled kept in reach, greyed; three empty
  counts, each typed, with no stepper and no «همه سالم»; the amount and what stays said before the
  save, no question; a page that says what was recorded; the correction filled in with the counts as
  typed, an unchanged one refused, its effect on the account said; the totals row left to 2.10;
  «پیمانکار» on the progress card becomes «کنتراتی». Not split: the correction uses the same three
  counts, and a reversal's row cannot be checked without it.
  **Done 1405/09/12** (ADR 0035 points 13 to 22, "The screens"). Delivered:
    - API: `GET /panel/production/open-work` (who has work, switched-off ones too, in Persian order,
      each with his work orders' numbers, pieces out and late); `finished` beside the open work
      orders (all back, not settled, the newest first); `isLate` on every answer of a work order
      (`WorkOrder.IsLateOn`, one rule). No migration, no new code, no amount in either read.
    - Panel: `ReceivePage.tsx` (the three steps, the stale notice with the last delivery, the page
      after the save), `CheckCounts.tsx` (the three counts, shared with the correction),
      `WorkOrderPage.tsx`, `WorkOrderRows.tsx` (the rows and the correction), `receiveSteps.ts` (the
      addresses, what a name or number finds, the counts, what stays, what a correction changes and
      starts from), `useOthersChanges.ts`, `OpenWorkTable.tsx` and `SummaryRow.tsx` (taken out of the
      issuing files), `StepBar.tsx`; `shared/api/reading.ts`; «تحویل و بررسی» and its icon; the open
      work under a contractor's jobs opens each work order's page; the seven messages of 2.3 and
      about 95 labels; `payIfAllGood` renamed `payOf`.
    - Screens: `openWork`, `workOrder` (31, with a reversal and a move), writes answered by a work
      order kept for the page; `onPage` takes a `before`; new pictures `receive`, `receive-which`,
      `receive-count`, `receive-filled`, `receive-done`, `work-order`, `work-order-correction` at both
      widths; every desktop picture taken again for the sidebar's new item, the two orders' for the
      word «کنتراتی».
    - Docs: ADR 0035 "The screens"; ADR 0003, UI.md, ARCHITECTURE.md, CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (867 .NET tests, 241 panel tests, 94 screenshots
  and behaviour tests). New: 2 integration tests (`ContractorWorkTests`: finished work
  orders with a settled, a cancelled and a rework one left out; who has work, the alphabetical order, a
  switched-off and a cancelled one, late here and on the work order's page, 401), 15 Vitest tests
  (`receiveSteps.test.ts`), and 11 behaviour tests in `receive.spec.ts`: `receive-keyboard` (the three steps
  from the keyboard alone, an empty count refused by name, too many said, nothing sent before the
  Enter on the button, the body sent, the back button), `receive-number`, `receive-stale`,
  `receive-finished`, `work-order-correct` (as a manager), `work-order-take-back`,
  `work-order-rework-back`, `work-order-stale`, `work-order-operator`, `work-order-settled`,
  `work-order-cancelled`. In Chrome (headless, a throwaway database, seeded through the API), 24
  checks passed: issued and received from the keyboard alone at 250 ms a key and 1.5 s a step in 16.7
  seconds and 26 keys; the account credited 22,500,000 Rial for 50 of 60, not twice when someone else's
  delivery made the page stale, and moved by exactly the correction; the operator with no «اصلاح»; a
  settled, a cancelled, a moved and a moved-to work order; a switched-off contractor received; a save
  whose answer was lost on the line not recorded twice, and shown. Not seen: by the owner, nor on a
  real phone; a person's own time.
  Found while building: the walk showed the correction opening on «بیشتر از…» when the check's rework
  had come back since (point 22), and step 1 drawn for a moment from an earlier page's list (now
  `isReading`). The stale message first said that nothing was recorded, which is false when the save's
  answer was lost; it now shows the last delivery (point 19).
  Review: not run; the developer said no (asked with `opus`, since the correction moves money and is
  limited by role). He was handed a running local copy with sample data before the commit and closed
  the task without additions («بازبینی نیاز نیست، تمومه»).
- **2.9c Moving, cancelling and credits on the work order's page.** From 2.3b (ADR 0036):
  «انتقال به دیگری» as one inset, as drawn (how many, to whom, the rate step of 2.9, the days),
  and the cancellation with its reason; the Persian messages of 2.3b's five codes. From 2.7 (ADR
  0040): a settled work order shown closed, as «تسویه‌ی ۳», without its receiving, correction, move
  and cancellation; the message of `production.work_order_settled`. From 2.7b (ADR 0041):
  «جبران» for the owner and the manager, on a settled work order, and on an open one for its rate
  only (its counts are corrected instead), posting to `…/credits` with the account's revision.
  Decided on the plan, 1405/09/12 (all nine proposals, «اوکی شروع کن»): the actions beside «تحویل
  گرفتن», shown only when they can be done; the move as one inset with an empty count and «همهٔ …
  تکه»; only active contractors of the part's kind of work, without the one who has the pieces; what
  stays and the rework that goes said before the save; a closed order said when the form opens; the
  cancellation without a dialog; the credits listed for every role and the button for two; one form
  open at a time; taking a credit back left to 2.10. Not split: the three share the page's one form.
  **Done 1405/09/12** (ADR 0036 points 17 to 24, ADR 0041 points 11 to 16, ADR 0035 point 20). Delivered:
    - API: `stageId` on the contractors' search (counted and paged with it); `isClosed` on a work
      order's order. No migration, no new code, no new route.
    - Panel: `MoveForm.tsx`, `CancelForm.tsx`, `WorkOrderCredits.tsx`, `useOneForm.ts`,
      `workOrderChanges.ts` (what may be done, what a move leaves, the credits and the pay with
      them), `RateQuestion.tsx` (taken out of issuing's rate step, drawn the same to the pixel),
      `features/ledger/accountApi.ts`; the page's «همه منتقل شد»; the correction on the page's one
      form; the Persian messages of seven production and six ledger codes.
    - Screens: `movingRates`, `account`, and the writes answered by a work order and an account kept
      for the page; new pictures `work-order-move`, `work-order-cancel`, `work-order-credit` at both
      widths; `work-order` and `work-order-correction` taken again (the actions and the credits).
    - Docs: ADR 0036, 0041 and 0035 point 20; UI.md, ARCHITECTURE.md (the ADR table), CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (868 .NET tests, 252 panel tests, 115 screenshots
  and behaviour tests). New: 1 integration test (`ContractorSearchTests`: by kind of work, counted and
  paged) and `isClosed` before and after closing (`WorkOrderMoveTests`), 11 Vitest tests
  (`workOrderChanges.test.ts`), and 15 behaviour tests in `work-order.spec.ts`: `move-keyboard`,
  `move-missing`, `move-rate`, `move-stale`, `move-all`, `move-closed`, `cancel-keyboard`,
  `cancel-delivered`, `cancel-refused`, `credit-keyboard`, `credit-settled`, `credit-operator`,
  `credit-stale`, `one-form`, `credits-unread`. In Chrome (headless, a throwaway database, seeded
  through the API) every check passed: a move from the keyboard alone in 9.9 seconds and 14 keys; the
  rework stays, the account and the order's counts unmoved; the lost answer of a move and of a credit
  not recorded twice; a double click moves once; a rate changed meanwhile; a stale form closes; a
  closed order; a cancellation gives the pieces back; an operator offered no credit and refused by
  the API (403); the manager's credit on a settled work order, which does not change; the account
  changed meanwhile; a zero too many warned of; a correction keeps the credits; the phone no wider
  than its screen; no server error.
  Found while building: the strike over a credit taken back was darker than its text.
  Review: not run (asked with `opus`, since a move chooses the rate and a credit adds to what is owed).
  The developer was handed a running local copy with sample data before the commit and closed the
  session with no additions, without a separate answer about the review. Not seen: by the owner, nor
  on a real phone.
- **2.9d Printing the slip.** The panel's printing (moved from 1.7e on 1405/09/06, ADR 0032): the
  print stylesheet and the slip's layout, A4 or A5 (O.4, answered 1405/09/11: no receipt roll),
  printed from the page that says a work order was issued and from the work order's page.
  Decided on the plan, 1405/09/12: no signed copy is kept, and the slip may never be printed, but the
  printing stays in the panel because it may be of use («نسخه امضا شده نگه نمیداریم، شاید اصلا برگه رو
  هم چاپ نکنیم ولی این رو توی سیستم نگه میداریم شاید به درد خورد»). So the print button is quiet, the
  focus after an issue stays where it was, and the paper has no place to sign. Not answered, so as
  proposed: A5, the rate on it without a total, the workshop's name alone at its head, no empty rows.
  **Done 1405/09/12** (ADR 0003 points 23 to 27). Delivered:
    - Panel only, no API change and no migration: `PrintSheet.tsx` (shared, for 2.10 too), the print
      rules and the A5 in `index.css`, `PrintSlip.tsx` (the button and the paper), `mayPrint`; any
      other page prints without the sidebar, the header and the messages.
    - Screens: `slip` (the paper); `issue-done` and the `work-order` pictures taken again (the button).
    - Docs: ADR 0003 points 23 to 27, ADR 0032, UI.md, ARCHITECTURE.md, CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (868 .NET tests, 253 panel tests, 125 screenshots
  and behaviour tests). New: 1 Vitest test and 10 tests in `slip.spec.ts`: `slip`, `slip-issued`,
  `slip-moved`, `slip-long`, `slip-operator`, `slip-issued-cancelled` and `slip-none-` cancelled,
  settled, moved and finished. With the paper's size, the model's rate, the panel's frame and
  `mayPrint` each broken on purpose, a test failed. In Chrome (headless, a throwaway database, seeded
  through the API) every check passed: issuing, printing and receiving from the keyboard alone in 3.8
  seconds and 29 keys (a script's time, not a person's); one A5 page; no paper after a cancellation;
  another page without the frame; the phone no wider than its screen; no server error.
  Found while building: with `mayPrint` broken the `slip-none-` tests stayed green, because the work
  order's page draws no actions when nothing is out; `slip-issued-cancelled` was added for the page that
  does rely on it.
  Review: not run; asked with `sonnet` (no money, access or login changed), and the developer answered
  with the commit alone. He was handed a running local copy with sample data before it («کامیت کن»).
  Not seen: by the owner, on a real printer, in the real print dialog, nor on a real phone.
- **2.10 Panel screens: contractor account.** Statement, balance, payments, settlement, printable
  receipt. *Done when:* a contractor's full statement prints on one page. The data table's totals
  row is built by the first screen that adds up a column, this one or one of 2.9 (moved from
  1.7e on 1405/09/06, ADR 0032): a `<tfoot>` in `DataTable`.
  From 2.6 (ADR 0039): the payment form as drawn in 2.0 (advance, payment or deduction as chips;
  the masked IBAN; the bank's reference; the day, today by default; a deduction's «بابت چه؟»),
  posting to `…/transfers` and `…/deductions` with the account's `revision`; the summary before
  saving promised by 1.7d; the warnings: pieces out for rework (`reworkOutstanding`), a payment
  beyond the balance, no IBAN (`contractor.maskedIban` null) with a link to his page; «برگشت
  زدن» on a typed entry for the owner and the manager only, with its reason; a stale page
  (`ledger.account_changed`) says so and loads the account again; each transfer's day, masked
  IBAN and reference in the statement; the Persian messages of `account_changed`, `iban_not_set`,
  `work_entry_not_reversible`, `paid_on_future`, `paid_on_too_old`, `amount_too_large`.
  From 2.7 (ADR 0040): the unsettled work orders ticked as drawn (`unsettledWorkOrders`: the
  settleable ones ticked, the others with why not), the model's and the part's names added to that
  read; the settlement posting each ticked work order's `revision` to `…/settlements`, a 409 loading
  the account again; the settlements card with each one's work and balance; the receipt printed;
  the payment form offered after a settlement whose balance is positive; the Persian messages of
  `production.work_order_outstanding`, `production.nothing_came_back`, `ledger.work_order_duplicate`.
  From 2.7b (ADR 0041): a credit in the statement as «جبران برگه‌ی ۱۲» with its reason
  (`workOrder`, `reason`), its reversal by the owner and the manager; the label of the kind
  `credit` (no new code); asked here: whether a deduction names a work order too.
  Split on its plan, 1405/09/13 («به نظرم به دو تا تسک تقسیمش کن»), because it held the account, the
  payments, the settlement and the printing: 2.10 the account's page and what is recorded in it (panel
  only), 2.10b the settlement and the two papers; the 2.7 part above is 2.10b's.
  Decided on the plan, all ten proposals («درست است، شروع کن»), and three questions, each as recommended:
  a deduction names no work order; the amount starts empty with «همهٔ طلب»; the summary is a dialog.
  **Done 1405/09/13** (ADR 0039 points 19 to 30, ADR 0032 point 7). Delivered:
    - Panel only, no API change and no migration: `AccountPage` at `/contractors/:id/account`,
      `AccountCard` on the contractor's page, `LedgerTable`, `PaymentForm` with its summary,
      `TakeBackDialog`, and what they work out in `account.ts`.
    - Shared: `DataTable` has `footer`, the place `amount` and `tall`; `FormDialog`; `ConfirmDialog` has
      `confirmVariant`; `SummaryRow` (`beside`), `useOneForm` (generic) and `useOthersChanges` moved from
      production to `shared/ui`.
    - Screens: `account` with `account-ledger`, `account-pay`, `account-summary` and `account-take-back`
      are new; `contractor` and `iban-remove` taken again (the account's card). No other picture changed.
    - Docs: ADR 0032, 0035, 0037, 0039, 0040, 0041, UI.md, flows.md, ARCHITECTURE.md, CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (868 .NET tests, 267 panel tests, 153 screenshots and behaviour tests). New: Vitest tests of `account.ts`, and 20 behaviour tests and
  4 pictures in `account.spec.ts`. Sixteen behaviours broken on purpose (the sums not net, the oldest first, no
  summary, «انصراف» recording, the rework unsaid, the amount filled in, an operator taking back, work
  taken back, a stale page not read again, not busy while saving, the dialog closing while saving, an
  old day, the revision, no IBAN, no totals row, beyond the balance unsaid): each failed a test. In
  Chrome (headless, a throwaway database, seeded through the API) every check passed: a payment recorded
  by an operator from the keyboard alone (24 keys); figures, balances and the totals row equal to the
  entries added up apart; an answer lost on the line recorded once; two pages open, the second
  refused; a double click recorded once; an entry and a credit taken back by the manager, the credit
  struck out on its work order's page; a debt, no IBAN, a switched-off contractor; the API refusing an
  old day, a stale revision, no IBAN and a work entry; 360 pixels wide with nothing wider; no server
  error and no whole IBAN in an answer.
  Found while building: the picture of taking back changed from run to run by 19 pixels (the ring of the
  focused field, on half a pixel), so it is taken without the focus, 20 runs the same; the summary was
  longer than a phone, so its rows stand beside their labels (`beside`).
  Review: run on `sonnet` (asked with `opus`, because money is recorded; the developer chose the simpler
  model). No broken rule; it did not read the second half of `account.spec.ts`, `account.test.ts`,
  `sample.ts` nor ADR 0030 to 0032. Its three notes: an IBAN replaced while the page is open is not
  the one the summary shows (written in ADR 0039 point 28, accepted in 2.6); a change the page read
  by itself left the ledger folded, which a line that drops and comes back does reach (fixed,
  `pay-reconnected`); `pay-once` did not assert that the summary is not asked twice (added).
  Not seen: by the owner, nor on a real phone.
- **2.10b Settling, the receipt and the printed statement.** From 2.7 (ADR 0040): the unsettled work
  orders ticked as drawn (`unsettledWorkOrders`: the settleable ones ticked, the others with why not),
  the model's and the part's names added to that read; the settlement posting each ticked work
  order's `revision` to `…/settlements`, a 409 loading the account again; the settlements card with
  each one's work and balance; the payment form offered after a settlement whose balance is
  positive; the Persian messages of `production.work_order_outstanding` and
  `ledger.work_order_duplicate` (`production.nothing_came_back` exists). The settlement's receipt
  printed, and the statement printed on one page, the oldest entry first, each transfer with its day,
  masked IBAN and reference, a credit with its work order (`PrintSheet`, 2.9d; a new paper adds its
  `@page`). *Done when:* a contractor's full statement prints on one page.
  Asked on its plan: what the receipt and the statement carry, and on which paper.
  Split on its plan, 1405/09/13, because settling alone touches the account's read, the page and its
  focus, while the two papers are printing: 2.10b settling, 2.10c the receipt and the statement (its
  four answers are in its entry in `docs/ROADMAP.md`). Decided on the plan, all eight proposals and the
  four questions of 2.10c, each as recommended («انجام بده همش درسته»).
  **Done 1405/09/13** (ADR 0040 points 21 to 30). Delivered:
    - API, no migration: the account's read names what each work order sews, `product { id, number,
      name }` and `part { id, name }`, on the unsettled and the settled ones, read in three queries
      whatever the number of rows (`JobsAsync`); `panel.json` additions only.
    - Panel: `SettleCard` (the list with its ticks, the sum, the question, a refusal), `SettlementsCard`,
      what they work out in `settling.ts`; on `AccountPage`, settling is the page's one form, a payment
      offered after it when he is owed and has an IBAN, the focus on the settlements otherwise;
      `accountApi.settle`; `CardHeader` takes `heading`; `list.comma` and the `settle.*` messages.
    - Screens: `account-settle` and `account-settle-ask` are new; the account's pictures taken again
      (the unsettled card between the summary and the ledger); `onWholePixel` in `open.ts`.
    - Docs: ADR 0039, 0040, flows.md, ARCHITECTURE.md, CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (868 .NET tests, 274 panel tests, 165 screenshots
  and behaviour tests). New: in `SettlementTests`, each unsettled and settled row's model and part
  compared with the work order's own answer; Vitest tests of `settling.ts`; 10 behaviour tests and 2
  pictures (at both widths) in `account.spec.ts`. Twelve behaviours broken on purpose (the ticks turned
  over, the revision not sent, settled without the question, a stale refusal not read again, no payment
  after it, a payment after an entry typed meanwhile, the ticks open while saving, a lost answer not
  said to be maybe this one, the focus not back on the button, nor on the settlements, nor on the
  card's title with no button, a payment after the page said an entry came): each failed a test. The
  sixth at first failed none, because `useOneForm` closes the form anyway; a focus check in
  `settle-meanwhile` catches it. In Chrome (headless, a throwaway database, seeded through the API)
  every check passed: two finished work orders ticked and the one with pieces out greyed; their sum;
  settled from the keyboard in three keys from the button, «انصراف» focused in the question; the
  settlement's work and balance equal to the account's, nothing written to the account and no
  revision moved; the payment's form opened on the amount, and with no IBAN the focus on «تسویه‌ها»;
  two pages open, the second told and read again, settled once; 360 pixels wide with nothing wider; no
  server or page error; the contractor left for the developer untouched.
  Found while building: on a phone the amount squeezed the work order's words, so it goes under them;
  a sum of nothing and a waiting button stood in the way while nothing could be settled, so both are
  drawn only when something can; the summary's picture of 2.10 changed from run to run (its dialog on
  half a pixel), so the window is made a pixel taller then (`onWholePixel`), 72 of 72 runs the same; a
  first settlement with no IBAN lost the focus, because the settlements' card is drawn only with the
  answer, after the focus was asked for (found in Chrome, now a layout effect, `settle-no-payment`);
  a space stood before the comma between work orders, so the comma holds on to the number, and its
  wrapper then made the row 4 pixels taller (found by the pictures, given the link's size); on the
  plan the ticks reset after a refusal, built instead to keep what was unticked (ADR 0040 point 23).
  Review: run on `opus` (money and the account's read). No broken rule; two findings, both fixed: a
  refusal that left nothing to settle lost the focus to the top of the page (now the card's title,
  `settle-stale`, `settle-reconnected`); a payment was offered after a settlement although the page
  already said an entry came meanwhile, which may be its own lost payment (now none, ADR 0040 point 27,
  `settle-after-told`). Its note that the entry had not moved here was right for 2.10b, not for 2.10.
  It did not read `PaymentForm.tsx`, the settlement's save path, `screens/api.ts`, `schema.d.ts` nor
  the pictures.
  Not seen: by the owner, nor on a real phone.
- **2.10c The settlement's receipt and the printed statement.** Split from 2.10b on its plan, 1405/09/13.
  «چاپ رسید» on each settlement of the settlements' card (ADR 0040 points 21 and 29: the work orders with
  what they sew, their pieces, rate and work, the work and the balance at its moment); «چاپ صورت‌حساب» on
  the account's page; both through `PrintSheet` (2.9d), each paper adding its `@page`. The statement the
  oldest entry first, each transfer with its day, masked IBAN and reference, a credit with its work order.
  *Done when:* a contractor's full statement prints on one page.
  Answered on the plan of 2.10b, each as recommended («انجام بده همش درسته»): the statement starts at his
  last settlement, with the balance brought forward from it («مانده از تسویهٔ ۷»), because the notebook
  closes a page at each settlement and so it fits one page, while its sums still reach the balance; the
  statement on A4 upright, the receipt on A5 upright like the slip, because five columns with their Toman
  words do not fit A5; the Toman words stay under every amount on paper (ADR 0024), because the paper's
  reader is the one most likely to read Rial as Toman; no place to sign on the receipt, as on the slip
  (2.9d), because the workshop keeps no signed paper.
  Decided on its plan, 1405/09/13, all seven proposals as written («بریم»). Asked again while building,
  once measured: one A4 holds about ten entries since the settlement, not the eighteen the plan said;
  kept as decided («همه‌چیز مثل تصمیم»), over the Toman words only under the totals (about thirteen) and
  smaller type (about fourteen). The *Done when* is met for a statement of up to ten entries since the
  last settlement; a longer one prints on two pages, its heads repeated.
  **Done 1405/09/14** (ADR 0040 points 31 to 38). Delivered:
    - Panel only, no route and no migration: `statement.ts` (the last settlement, the cut to the tenth of
      a microsecond with `instantKey`, the balance brought forward, the sums); `AccountPapers.tsx` (the
      statement on A4 and the receipt on A5, one sheet in the page at a time); «چاپ صورت‌حساب» in the
      account page's header and «چاپ رسید» on each settlement, both waiting while a save is on its way,
      the receipt drawn with `flushSync` before the print dialog and the statement given back on
      `afterprint`; `PrintSheet` takes `a4` and gives `PaperHeader`, which the slip now uses too;
      `EntryDetail` exported, smaller on paper; `@page a4` and `box-decoration-break: clone` in
      `index.css`; the `receipt.*`, `statement.*` and `paper.workshop` messages (the slip's
      `slip.workshop` renamed).
    - Screens: `statement.png` and `receipt.png` (one width: the paper does not depend on the screen);
      the account's pictures taken again with the two buttons; `busyMonth` and `onePage` in `sample.ts`.
    - Docs: ADR 0040 points 31 to 38, ADR 0039, `docs/design/UI.md`, CLAUDE.md.
  How it was checked: `scripts/check.ps1`, all 8 green (868 .NET tests, 286 panel tests, 176 screenshots
  and behaviour tests). New: 12 Vitest tests of `statement.ts` (moments to the tenth of a microsecond and
  their offset, the last settlement, the cut at the settlement's moment as the API cuts, a reversal of an
  entry before it, the sums reaching the balance, no settlement, nothing since, an empty account); 11
  behaviour tests in `screens/statement.spec.ts` (what each paper says, counted on Chrome's own PDF: ten
  entries since the settlement on one A4, eighteen on two with their heads repeated and no row cut, eight
  work orders on one A5, the longest names no wider than the paper; one sheet at a time and the statement
  given back after a receipt, and printed by its button when the browser never said the receipt was
  done; the focus kept on the button; no paper for an empty account); two checks in `account.spec.ts`
  that both buttons wait while a save is on its way. Five behaviours broken on purpose (the cut at the
  moment itself, the statement never given back after a receipt, the receipt beside the statement, the
  balance not brought forward, the statement's button printing a receipt left in place): each failed a
  test. In Chrome (headless, a throwaway database seeded through the API): the statement brought forward
  the settlement's balance and its sums reached the account's; one before any settlement started at the
  first entry; the receipt listed both work orders; one sheet at each print; nothing wider than the
  paper nor than a 360-pixel screen; no server or page error.
  Found while building: the plan's eighteen entries took 1,650 pixels of the A4's 1,123; the header put on
  one line, the details smaller and the balance on one line still left every row two lines high, so the
  developer was asked (above); the dates of a narrow column broke in two in the PDF though not on the
  screen, so they do not wrap; a probe once counted two pages for a sheet shorter than one, at the edge
  of the page, so the one-page test keeps a margin; the slip's row stays its own, as only the slip uses it.
  Review: run on `sonnet` (the developer's choice over the proposed `opus`). No broken rule; one finding
  and two questions, all answered: a comment's «−» had been garbled when PowerShell 5.1 wrote the file
  back while a mutation was undone (retyped, and every changed file scanned for the same); a browser that
  never fires `afterprint` would have left the receipt in place, so «چاپ صورت‌حساب» printed it (now the
  button puts the statement back first, `receipt-unclosed`, ADR 0040 point 33); Ctrl+P is not stopped
  while a save is on its way, only the buttons are (said in point 32). It did not read the roadmap,
  ADR 0002 and 0024 beyond `Money`, `UI.md`, `ARCHITECTURE.md` nor the pictures, and ran nothing.
- **2.11 Contractor reports.** Owed per contractor, work not returned and overdue, reject and
  rework rate. *Done when:* each report matches hand-calculated test data.
  Added 1405/09/08: overdue work orders are also shown to the manager in the panel, on their own,
  because a late work order must tell him (the SMS comes in 10.5).
  From 2.7 (ADR 0040): a settled work order's counts are read as typed; a mistake fixed after its
  settlement is an entry in the account, whose reason says what was wrong.
  From 2.7b (ADR 0041): a credit names its work order, so what a work order paid can add its
  credits; owed per contractor is the balance, credits included.
  From 2.8 (ADR 0042): a work order is late when pieces are still with him after its due day, by
  the workshop's today; the order's progress already counts them per part (`late`).
  Decided on its plan, 1405/09/15, all nine proposals as written («همه درسته شروع کن»; ADR 0043 points
  1 to 9): split into the API (2.11) and the screens (2.11b); the shares taken of the pieces finished
  (good and rejected), each piece once, because a piece sent back and fixed is one piece; all time, per
  contractor, periods and the split by model in 9.4; owed lists the accounts not square, switched-off
  ones too, the two sides never netted; work not returned one row per work order, the late ones first;
  quality the worst first; every staff role reads; on the screens a home-page card of the late work
  orders; no paging.
  - **2.11 The reports' API.** Three reads under `/panel/reports/contractors` for every staff role:
    the balances that are not zero, with what the workshop owes and is owed apart; the work orders
    with pieces still out, the late ones first; and each contractor's good, rework and rejected
    pieces over all time, the share of bad pieces taken of the pieces finished (good and
    rejected), the worst first. *Done when:* each matches hand-calculated test data.
    **Done 1405/09/15** (ADR 0043). Delivered:
      - A Reports module, read only, no table and no migration: `GetContractorBalances` (a sum of the
        signed amounts in the database, the accounts not square, the most owed first, `owedByWorkshop`
        and `owedToWorkshop` apart), `GetWorkOut` (the unsettled work orders with their rows, the
        Domain's counts of the pieces out and the rework, the late ones first, each with its model and
        part) and `GetContractorQuality` (the standing checks summed in the database as `long`,
        `finished` = good + rejected, the worst share first, nothing finished last); `ReportEndpoints`
        with the policy `Staff`; `WorkOrder.DaysLateOn` in the Domain beside `IsLateOn`.
      - `web/panel/openapi/panel.json` regenerated (three routes, six schemas, additions only).
      - Docs: ADR 0043, `docs/ARCHITECTURE.md` (sections 6 and 14), the roadmap.
    How it was checked: `scripts/check.ps1`, all 8 green (872 .NET tests, 286 panel tests, 176
    screenshots and behaviour tests). New: a hand-calculated workshop alone in its test class
    (`ContractorReportTests`: five contractors, nine work orders, with a corrected check, a settlement,
    a deduction and a credit, a move, a cancellation, a rework-only check, a square account and a
    switched-off contractor in debt; each answer checked whole, totals included, ten days on), each
    balance compared with the account's page and each quality row with its work orders' own counts;
    `ContractorReportAccessTests` (every staff role reads, anonymous refused, empty before any work);
    a Domain test of the days late (due today not late, rework keeps it late). One rule broken on
    purpose, the reversed check counted in the quality's SQL: the scenario failed (Bahram 100 good and
    30 rejected instead of 50 and 20).
    Review: run on `sonnet` (proposed and accepted: nothing is written and no access rule is new). No
    broken rule and no finding; the hand calculations recomputed and correct. Two low questions,
    answered: the quality's `TakenBack == 0` repeats the Domain's rule though a take-back's counts are
    zero, kept so the SQL reads as the Domain does; for the same reason no test can fail on it, which
    is said here. It did not run the tests.
  - **2.11b Panel screens: the reports and the late work orders.** «گزارش‌ها» in the sidebar with
    three tabs, each in the address; a card on the panel's home page listing the late work orders, so
    the manager is told without looking for it (added 1405/09/08: a late work order must tell him in
    the panel; the SMS comes in 10.5); the counts beside each percentage, every amount with its Toman
    words, a balance named by whose it is (ADR 0043 points 2, 4 and 8). *Done when:* the manager sees
    the late work orders on opening the panel.
    **Done 1405/09/15** (ADR 0043 points 11 to 19). Decided on the plan, all nine proposals as written
    («شروع کن»), the review's model with them. Delivered:
      - `/reports/:tab` (`work-out`, `balances`, `quality`, the work out first; `/reports` and an
        unknown tab open the first), «گزارش‌ها» in the sidebar after «تحویل و بررسی», for every role.
      - Work out: the API's rows in its order, the work order opening its page, the contractor, the
        job, the pieces still with him of those given, the day due, «۵ روز دیرکرد» and the rework as
        marks, a sentence of how many are late; no date worked out in the page.
      - Owed: the workshop's two sums first, then one column per side, each row filling one, the
        totals row the API's two sums; a name opens his account.
      - Quality: the counts, and beside the rework and the rejected their share of the pieces finished,
        a whole percent rounded down in BigInt, «کمتر از ۱٪» for a count that rounds to nothing,
        «هنوز تمام‌شده ندارد» with nothing finished, a sentence on the base; a name opens his page.
      - Decided while building, with their reasons in the ADR: a switched-off contractor is marked,
        never greyed (point 16); each report draws only from a read made on opening it (point 17).
      - The home page: the greeting under the title, from the session (the `/panel/auth/me` query
        and the sentence that the page was empty went), and the card of every late work order with
        the report's columns and «همهٔ کار بیرون»; with none late it says so.
      - `TabLinks` in `shared/ui`, taken out of the catalog's lists page; `ReportsIcon`.
      - Docs: ADR 0043 (points 11 to 19), `docs/design/UI.md` (`TabLinks`, the new spec), CLAUDE.md,
        the roadmap.
    How it was checked: `scripts/check.ps1`, all 8 green (872 .NET tests, 298 panel tests, 192
    screenshots and behaviour tests). New: `reports.test.ts` (12: the tabs, the late rows and their
    sentence, the shares rounded down, under one percent, past 100%, none finished, exact past a
    floating-point share, a balance in its column with no minus); six pictures (three tabs, two
    widths) and the home page's two; `screens/reports.spec.ts` (each tab in the address and the back
    button, an unknown tab, a row opening its work order, the home card with only the late ones and its
    links, the card with none late, the manager and the operator reading the reports). Before the
    sidebar's item was added, every other picture was compared and stayed the same to the pixel, the
    lists' included, which proves `TabLinks` changed nothing; the item then changed every desktop
    picture by its one line. A headless walk in the installed Chrome against a throwaway database
    seeded through the API (six contractors, four work orders made late by moving their dates in that
    database): the card listed the four late ones, and the three reports matched the API's figures,
    each checked by hand.
    Review: run on `sonnet` (accepted with the plan: nothing is written and no access rule is new). No
    finding; it did not read the specs or run the tests.
    Left open: the owner has not seen the reports; the developer's look at them on his machine.
- **2.12 The production order as the workshop gives it.** Added 1405/09/27 from the developer's
  own try of the panel; not started, its plan in a session of its own. He did not know how to
  bring an order in and give its work to the contractors («هنوز نمیدونم چجوری باید یه کار رو سفارش
  بدم و تحویل کنترات کار ها بدم … خیلی به نظرم جالب طراحی نشده»), and «سفارش تازه» asks for
  colours the workshop does not have («اصلا ما رنگ نداریم و کلا باید غیر فعال بشه»). An order, in
  his words: a model, its number of pieces, its size if it has sizes, and the sewing parts given to
  the contractors; the days to bring work back are set when it is given out, per work order
  («موعد تحویل رو هم توی دادن کار به کنترات کار ها مشخص میکنیم»). Not to be changed now («نمیگم
  الان بشینیم تغییرش بدیم»). Today an order is a line per bag, fabric × colour × size (ADR 0016,
  ADR 0034), with a due date of its own, optional.
  **Answered the same day** («این ها رو بذار توی یه برنامه که بعدا انجامش بدی»):
  - **No fabric on an order** («پارچه هم نمیخاد بمونه روی سفارش، اگه تعیین شد که هیچ، اگه نشد
    نمیخاد بمونه»): an order does not ask for it; whether it may still be noted when it is known is
    asked in the plan, the proposal being no.
  - **The days to bring work back only on the work order** («سفارش که میدیم به کنترات کار موعد
    تحویل داشته باشه و جای دیگه ای نیاز نیست»): the order's own due date goes, and with it
    «دیرکرد» on an order; a work order keeps its days, its late messages and its place in the
    reports (ADR 0043, ADR 0057).
  - **Colours stay, for the store only** («رنگ هم برای فروشگاه بمونه»): a bag per colour with its
    photo stays in the catalog (ADR 0016, Phase 11); production no longer asks for one.
    **Changed 1405/10/01** (11.4g's plan): the store's colour comes from its photos too, so neither
    production nor the store may need the colour list; settled in 11.4g's plan, and here in 2.12's.
  The plan's outline, to be checked against the code in its session: an order is a model and its
  pieces, a number per size when the model has sizes, else one number; work is given out of it by
  its outside parts as today (ADR 0033, ADR 0003); a new model needs no fabric or colour to be
  ordered, while the store's bags keep theirs. To settle in the plan: what an order line points at
  once it is no longer a bag (ADR 0034 point 1, and what 2.2 to 2.11 read from it, the contractor's
  app included); stock (Phase 6), which counts bags; a new ADR superseding ADR 0034's lines and due
  date; the orders already entered, test data only (on the server and here). Probably split before
  building (the API, then the screens), as 2.1 was.
  **Its plan, 1405/10/03**, accepted as written («موافقم شروع کن»). Found first, in the code: nothing outside the
  order reads its lines except as a total, so taking fabric and colour off touches no count, pay or report; and
  the order's page has no way to give work out, only a link to the model, which is why he could not find it.
  Split into **2.12** (the order), **2.12b** (giving work out from its page) and **2.12c** (the model's fabrics and
  colours). The two questions, answered with their proposals: a work order says one number, not one per size,
  because the rate is the same in every size; the colour list is deleted, not hidden.
  **Done 1405/10/03** (ADR 0080), in a worktree beside 11.5, whose migration it follows.
  - The data: `production_order_lines` names a size or none, once each per order (nulls not distinct);
    `production_orders.due_on` gone. The migration adds up an order's lines of one size, so no total changes; it
    refuses to be rolled back while any order has a line, rather than make up a fabric and colour.
  - The API: `lines: [{ sizeId, quantity }]`, no `dueOn`, no `bagCount`; the jobs of a contractor show no due date.
    New codes `production.order_pieces_required`, `order_size_duplicate`, `size_not_found`, `size_required`; the
    three of the bags gone. A number with no size on an order whose model got sizes later stays, and can be
    lowered or moved to the sizes.
  - The panel: «سفارش تازه» asks the model and «چند تا؟», or a box per size with their sum; a started or closed
    order's pieces read only with nothing to save; the list without «موعد» and «دیرکرد».
  - The checks, `check.ps1` whole on top of 11.5, 12 of 12: .NET 1,331 passed and 1 skipped (Linux only), web 493,
    screens 231, 51 and 144, the stack 102 checks. New: the migration's two tests (lines of one size added up,
    the way back refused while an order has a line), an order of a model without sizes from the keyboard, its page
    in pictures. After the review's fixes, words in comments and docs alone, `-Only dotnet` and `-Only web` again.
  - Seen by eye: a local copy with sample data walked in the installed Chrome (both kinds of order opened from
    the keyboard alone, 0 refused, a change saved, the jobs), then the developer's own look and his yes.
  - Docs: ADR 0080; ADR 0003, 0016 and 0034 marked where it changes them; docs/ARCHITECTURE.md; the notes under
    6.4 and 6.6.
  - Reviewed by `reviewer` on sonnet (named before it ran, the developer agreeing; no money, access or login):
    no blocker; three, each taken:
    - ADR 0080 said the note about colours names the sizes too, which it does not: the sentence put right, and the
      note's own words left for 2.12c, since the contractors read it.
    - ADR 0034 still showed the old lines and due date in its point 8, its API and its consequences: marked.
    - Comments and test names in the work order, the progress and its page still spoke of an order's bags.
    Said by it, nothing done: the migration's merge writes no audit entry, being SQL over test data; and a merged
    line could pass 100,000 pieces, which no order of the workshop comes near.
  - Not seen here: the migration on the server's own test orders, which comes with the next release.
- **2.12b Giving work out from the order's page.** Split from 2.12 on its plan, 1405/10/03, because this is what
  the developer could not find («هنوز نمیدونم چجوری باید یه کار رو سفارش بدم و تحویل کنترات کار ها بدم»): the
  order's page only shows the pieces left, and work is given out from another page that starts from the
  contractor. Beside each outside part with pieces left, «دادن به کنتراتی»: the order and the part are known, so
  only the contractor (those who do the part's kind of work), the count and days, and the rate are asked. A part
  with no rate shows «نوشتن نرخ» in its place. «صدور کار» stays as it is, since the owner chose it (ADR 0003);
  this is a second way in, to the same steps. The contractors' search already takes a stage, so it likely needs
  no new API. *Done when:* an order is opened and its parts given out without leaving its page's path.
  **Its plan, 1405/10/03**, accepted as written, its six points («شروع کن»): the link beside each part that can be
  given out; «نوشتن نرخ» for a part with no rate; four steps, the first offering only those who do the part's kind
  of work; his open work and the rework he owes on the count's step; the way back to the order after the issue;
  pieces typed and not saved asked to be saved first. «صدور کار» unchanged.
  **Done 1405/10/03** (ADR 0003 points 28 to 34). The panel only: no API route, no table, no rule of money changed.
  - One page, two ways in: `IssuePage` with its `way`, `/orders/{id}/give?part=…` beside `/work-orders/new`, the
    steps, addresses and refusals of each in `issueSteps.ts`. A second form would have been a second place for the
    rules of the count and the rate.
  - The order's page: `giveProblem` says whether a part can be given out, the same as the API would; the rate card
    says whether it has a rate; `piecesChanged` whether the order has pieces typed and not saved.
  - Shared: `ButtonLink` has a small form for a list's row (`inRow`, 36 px), since as a plain text link «دادن به
    کنتراتی» was hardly seen, and it is what the page is opened for (docs/design/UI.md).
  - The checks, `check.ps1` in its three parts, 12 of 12: .NET 1,331 passed and 1 skipped (Linux only), web 503,
    screens 238, 51 and 144, the stack 102 checks. After the review's fixes, in the panel and in docs alone, `-Only web`
    and `-Only stack` again; .NET not, since no file of it is in this task. New: six pictures (who, how many and
    issued, at both widths), the order's pictures again, and the way from the keyboard alone, back step by step, a
    refused job, pieces not saved, and a contractor's jobs kept from before the order.
  - Seen by eye: a local copy with sample data walked in the installed Chrome against the real API, 17 of 17 (work
    given out from the keyboard, the order then showing 120 given and 180 left, a real refusal of a contractor who
    no longer does the kind of work, no sideways scroll on a phone), then the developer's own look and his yes.
  - Docs: ADR 0003; docs/ARCHITECTURE.md; docs/design/flows.md and UI.md; the tests' line in CLAUDE.md.
  - Reviewed by `reviewer` on sonnet (named before it ran, the developer agreeing; no money, access or login): no
    blocker; five:
    - The count's step could say «این کار دیگر برای او نمانده است» for a moment, from a contractor's jobs read before
      the order was made: a test showed it, and the step now waits for the second read.
    - UI.md did not name the small button: written.
    - The days typed last are not offered again on the order's next part: left so, the page being left between two
      parts, and said in ADR 0003 point 34; the developer is told, to be changed if he misses it.
    - No test of the cut count saved while pieces are typed: added.
    - The old number typed back while a save is on its way brings the links back too soon: nothing done, since
      the API refuses a count above what is left (`production.quantity_over_remaining`).
  - Found beside it, not of this task and not fixed: the store's `screens/bag.spec.ts` failed once on the page's
    place after a colour is chosen (120 expected, 0 found), with the stack's check and another session's tests
    running at the same time, then passed 15 times of 15 and in the next whole run. The cause is not known.
  - Not seen here: on the server, with the next release. The owner has not seen it.
- **2.12c A model without fabrics and colours.** Split from 2.12 on its plan, 1405/10/03: production asks for
  neither (ADR 0080) and the store's bags come from their photos (ADR 0070), so «کیف‌ها» on a model's page and on
  the new model's, and the colour list, are read by nothing that matters. Both go, code and rows (test data
  only), not hidden, because a list nobody uses is one more thing to ask about. The fabric list stays: the
  store's bags name one. To settle in its plan: whether the note «رنگ‌ها جدا شمرده نمی‌شوند» on the slip, on giving
  out and receiving, and in the contractors' app names the sizes too (found by 2.12's review); what still reads `product_variants`; the audit's and the
  history's words for the rows already written; ADR 0016 and ADR 0023 superseded in part. *Done when:* a new
  model is its name, its sizes if it has any, and its parts.
  **Its plan, 1405/10/03**, accepted as written, its four proposals with it («شروع کن»): the note names the sizes
  too; a model's history no longer tells of its old bags; nothing in place of the models' list's «کیف‌ها»; the
  words beside a model's first size.
  **Done 1405/10/03** (ADR 0082).
  - The database: `ModelsWithoutFabricsAndColours` drops `product_variants`, `colours` and `colour_translations`,
    which no table pointed at. Its test migrates a filled database: the order, sizes, measures, price, store bag,
    fabric and audit stay as they were; back and forth again.
  - The API: `/panel/catalog/colours` and `/products/{id}/variants` gone, `variants` from a model and from the
    request that makes one, and six error codes; the store's API unchanged.
  - The panel: a new model is one short form; its page has no «کیف‌ها»; «فهرست‌ها» has two tabs; the models' list has
    no count of bags. About 1,800 lines fewer, the migration aside.
  - Found on the way: the test of a click on a model's row clicked the last cell, now the category whose text it had
    just selected, and a click on selected text only lets go of it. The page was right; the test clicks the number.
  - The checks, `check.ps1` in its three parts, 12 of 12: .NET 1,330 passed and 1 skipped (Linux only; 22 fewer in
    all, those of the bags and the colour list), web 501, screens 246, 51 and 145, the stack 102 checks. Twenty-two
    pictures drawn again and looked at; three of them (the measures' form, the price's, a photo's removal) differ
    from the old ones by 4 to 32 pixels at their edges and in nothing else. After the review's fixes only .NET ran
    again, since they touched a test, a comment and docs.
  - Walked in the installed Chrome on a local copy with sample data, 14 of 14: a model made and given its first
    size, its history, the two lists, the old address of the colours going to the fabrics, a store bag standing
    with its fabric and measures, no sideways scroll on a phone.
  - Docs: ADR 0082, and the ADRs it changes marked; docs/ARCHITECTURE.md; docs/design/UI.md and flows.md.
  - Reviewed by `reviewer` on opus (named before it ran, the developer agreeing; a table dropped and what the history
    reads from the audit changed): no blocker; three, each answered:
    - The test of the history's silence on old bags could hardly fail: its entry had nothing that tied it to the
      model, and a save that touched only a bag was not tried. Both are in it now.
    - Words now false in ADR 0006, 0030, 0031, 0032 and 0070 and in a comment of `StoreShelf`: marked or taken out.
    - The words above a model's outside parts still name fabrics and colours: left so, being true of the rate and
      of the pieces given out (ADR 0082 point 4).
  - A local copy was handed to the developer before the commit; his word: «ادامه بده».
  - Not seen here: on the server, with the next release. The owner has not seen it.
- **2.12d Two browser tests red now and then.** Added 1405/10/03, each seen red once, in 11.5b's and 2.12b's last
  runs, while other test suites ran on the same computer, and green in the run after. `issue.spec.ts`,
  `give-keyboard` (desktop): the last step stood open with its button, and the Enter on it issued nothing. Not made
  to happen in 280 more runs (60 as they are, 40 with the processor slowed twelve times, 30 with React's own tasks
  120 ms late, 150 with 32 browsers at once), so **the cause is not known**; the focus put on the summary after the
  button is drawn was suspected and is not it, since the delayed runs passed too. The store's `bag.spec.ts`
  (desktop): the page's scroll read as 0 in place of 120, then 15 of 15 green. To settle in its plan: a trace kept
  from a failed run (`trace: 'retain-on-failure'`), which would name it the next time. *Done when:* the cause is
  known, and whether an operator working fast by the keyboard could meet the first one.
  **Its plan** (1405/10/04: «اره بکن») came with both causes made to happen; no trace is kept from failed runs, since it
  was wanted only to name the cause. **Done 1405/10/04** (ADR 0031 point 2, ADR 0063 point 9), in the worktree
  `D:\Yalfan-wt\2.12d`.
  - The panel's cause was the one suspected and ruled out: the summary took the focus in `useEffect`, some milliseconds
    after the button was on the page. When that fell between the Tab and the Enter, the focus went back from the button
    to the summary, and the Enter did nothing. The trials that ruled it out held React's tasks back by 120 ms, longer
    than both keys took, so they passed it by; held back by 2 to 40 ms, 7 of 90 issued nothing, each with that order
    in its log.
  - Could an operator meet it: hardly, since both keys must fall within some hundredths of a second of the drawing; and
    nothing wrong would be issued, only the Tab and the Enter pressed again.
  - The fix: `useLayoutEffect`, the focus given in the drawing itself, there and in the eleven other places where a page
    gave it by itself with `useEffect`: the other steps of issuing and receiving, moving work, the cut count, a new
    order's pieces, `SearchPicker`, `IbanField` and `NewListName` (the account's pages had it already). The plan had
    counted nine; `NewOrderPage` and `NewListName` were found while building.
  - After it, 210 of 210 trials showed the work order issued, and 96 of 96 sent exactly one request for it. In a run
    between the two, 4 of 96 looked like failures and were the trial's own two seconds of patience, too short on a busy
    computer: their logs had the Enter on the button.
  - A test that is red every time and not now and then: `issue-focus` looks at the focus in the very drawing of each
    step (`focusAsDrawn`, `screens/open.ts`). Red 5 of 5 with the old code, and 5 of 5 with only the last step's put
    back. One like it for receiving was written and taken out: it stayed green with the old code, so it proved nothing.
  - The store's cause: a card's photo growing into its page puts the new page in place, then waits for its photos, half
    a second at most, before the page goes to its top; the test scrolled in between and was put back at 0. Made to
    happen, once with nothing slowed. The store is right and is not changed; `waitUntilDrawn` waits for that moment,
    for every test that opens a bag: 170 of 170 after it.
  - Found beside it, there before and not fixed: the count's step seen again for a moment after issuing (2.12e).
  - The checks, on top of 3.9f, the three parts at once from three checkouts, under three minutes: .NET 1,384 passed and
    1 skipped (the Linux test), web 518, screens 260, 51 and 150, the stack 102.
  - `reviewer` on sonnet (named before it ran, the developer agreeing; no money, access or login): no findings. It read
    the order of the focuses, the picker's and then its page's, and found no other `useEffect` that gives one.
  - Not shown to the developer on a local copy, as said in the plan: nothing looks different. On the server with the
    next release.
- **2.12e A step seen again for a moment after issuing.** Added 1405/10/04, found in 2.12d's trials and there before
  it: once a work order is issued, the count's step is drawn, empty and with the focus in its box, until the page that
  says it was issued takes its place: 5 to 370 ms, on a computer kept busy. Read in the code, not yet tried: what was
  typed is cleared at once (`setTyped`, `IssuePage.tsx`) while the router draws the new address a little later.
  Nothing wrong is issued by it. *Done when:* after the issue button the next thing drawn is that page, with a test.
  **Done 1405/10/04** (ADR 0003 point 21), started on the developer's word («شروعش کن») with no plan of its own, since
  the fix is one option on one call.
  - The cause was the one read: the router draws a new address in React's `startTransition`, which waits behind the
    cleared terms. `flushSync: true` on that `navigate` draws both in one, as receiving has done since 2.9b.
  - Two tests, `issue-straight` and `give-straight` (from an order's page), write down every drawing after the issue
    button (`recordDrawings`, `screens/open.ts`): both red on the old code, with the count's step in the list, and
    80 of 80 green after it.
  - Not done: leaving the terms uncleared until the page comes. The summary would stay with its button free to press,
    and a second Enter could issue the same work twice.
  - The same shape was looked for elsewhere: a new model, a new contractor or worker and a new order keep their form,
    its button busy, until the next page comes, and need nothing.
  - Found beside it, there before and not fixed: when an issue is refused because the job itself is gone (the order
    closed, his kind of work unticked), «این کار دیگر برای او نمانده است» is drawn for a moment before the step that
    says why. What it says is true, and the step after it says more.
  - The checks, on top of 2.12d: .NET 1,384 passed and 1 skipped (the Linux test), web 518, screens 262, 51 and 150,
    the stack 102.
  - `reviewer` on sonnet (named before it ran, the developer agreeing; no money, access or login): no findings. Asked
    above all whether the same work could now be issued twice, it read the router's own code and found no drawing with
    a free issue button.
  - Not shown to the developer on a local copy: nothing looks different. On the server with the next release.

## Phase 3 — First release

- **3.1 Production images.** Dockerfiles, production compose, reverse proxy with HTTPS, secrets
  outside the repository. ADR on deployment. *Done when:* the stack runs from images on a clean
  machine, and from outside: the security headers are on every response, plain HTTP redirects to
  HTTPS, a burst of login requests from one IP is refused, and the API's database user cannot
  drop a table.
  Added 1405/09/02, after the project was checked against a generic security checklist. Each item
  needs the proxy, the domain or the production database, which is why it waits for this task:
  - **Security headers and HTTPS in Caddy:** HTTP redirects to HTTPS, HSTS,
    `X-Content-Type-Options: nosniff`, `frame-ancestors 'none'`, `Referrer-Policy`, and a
    Content-Security-Policy for the panel. Why in the proxy: one place covers both the panel's
    static files and the API. None of them exists today and no other task names them.
  - **Forwarded headers, then a per-IP rate limit on `/panel/auth/*`** (the ASP.NET Core rate
    limiter), and a wrong login code logged as a warning with the IP. Why in this order: until
    the API trusts the proxy's `X-Forwarded-For`, every request seems to come from the proxy, so
    a per-IP limit would block everyone at once and the logged IP would be useless. The
    per-number code limits (ADR 0012) stay; this adds a limit on one machine trying many numbers.
  - **Two database users:** the table owner runs migrations only; the API connects as a user
    that can read and write rows but cannot change the schema. Why: the owner of `audit_entries`
    can drop its append-only trigger (ADR 0013), so while the API connects as the owner, a bug or
    a break-in can still erase the audit. The running API therefore does not hold the owner's
    password (see the migration note in docs/ARCHITECTURE.md).
  - **`AllowedHosts`** set to the real domains instead of `*`, so a request with a forged `Host`
    header is refused.
  - **Fresh production keys:** the JWT signing key, the IBAN key and the database passwords are
    made new for the server, never copied from a development `.env`, because development keys
    sit on the developer's machine and in its logs.
  **Split 1405/09/17**, before building, into 3.1 (the API's side), 3.1b (images and the stack) and
  3.1c (the server), ADR 0008 point 1; the items for Caddy went to 3.1b, the fresh keys to 3.1c.
  - **3.1 The API behind the proxy.** **Done 1405/09/17** (ADR 0008 points 1 to 15). Decided on the
    plan («تأیید است، شروع کن»), with the login limits the developer's («اونم بشه ۵ کد و ۱۰ ورود»,
    the plan said six and twelve) and the plan's `Off` SMS provider replaced by his answer: 3.0 no
    longer waits for the service line, it is built against a mock, every message gets an on/off
    switch except the login code (ADR 0008 point 2, the roadmap's 3.0). Also decided at the start:
    the server holds test data only until he says otherwise (point 3). Delivered:
      - `dotnet Yalfan.Api.dll migrate`: applies the migrations with the owner's connection string
        and exits, starting nothing else (`DatabaseMigration`, shared with the Development migrator).
      - The migration `GrantApplicationRole`: `yalfan_app` gets rows and sequence numbers, default
        privileges for later tables, nothing on `__EFMigrationsHistory`; only where the role exists.
      - Start-up guards outside Development: `Database:MigrateOnStartup` refused (also in Staging and
        Production, allowed in Testing); `DatabaseUserGuard` refuses a superuser, the database's
        owner, a table's owner, or a member of any of them; `Proxy:KnownNetworks` empty or not CIDR
        refused (blank entries ignored, as compose passes them); `AllowedHosts: *` refused.
      - Forwarded headers first in the pipeline, from one hop and only from `Proxy:KnownNetworks`.
      - The login limits per client IP (`LoginRateLimits`): a sliding ten-minute window in ten steps,
        `/otp` five and `/login` ten, IPv6 by its /64, the session routes free; 429
        `request.too_many` with `Retry-After` of the window; «برای ورود بیش از اندازه تلاش شد. ده
        دقیقه صبر کنید و دوباره امتحان کنید.» in the panel. Development 100 and 200.
      - Warnings with the IP for a refusal and for a wrong code, never the number.
      - The tests: each class's database migrated by its owner, the API connected as `yalfan_app`;
        the container allows 300 connections and the owner's pool is emptied after migrating.
      - Docs: ADR 0008, docs/ARCHITECTURE.md 12 and 13, CLAUDE.md (the `migrate` command), the
        roadmap (3.1 split, the order 3.1, 3.0, 3.1b, 3.1c, the decisions above, 3.2 and 3.3 notes).
    How it was checked: `scripts/check.ps1`, all 8 green (917 .NET tests, 298 panel tests, 192
    screenshots and behaviour tests). Every integration test ran as `yalfan_app`; the first run
    without the connection fix failed 61 tests on «remaining connection slots are reserved for roles
    with the SUPERUSER attribute», the cause recorded in ADR 0008 point 9. New: `DatabaseRoleTests`
    (eight schema changes refused with 42501, from DROP and TRUNCATE to `DISABLE TRIGGER` and
    `session_replication_role`; no rights on the migration history; a table made later by the owner
    open to the role; the API refused as a superuser, a table's owner, the database's owner, a member
    of a table's owner and a member of a superuser, and started as another role with the same rights
    as the control); `LoginRateLimitTests` (the sixth code request refused with the code and
    `Retry-After`, another IP free, the eleventh try refused, the two limits apart, one IPv6 /64 one
    limit, `X-Forwarded-For` from outside the proxy's network ignored, the session routes free);
    `ProxySettingsTests` (a forged `Host` refused, Production starting only with the domain and the
    network, the validators); `StartupGuardTests` (migrations on start). The two warnings were seen in
    the test log with the address taken from `X-Forwarded-For`.
    Review: run on `sonnet`, the developer's choice (the plan proposed `opus`). No blocker; two
    questions. A member of the owner's role or of a superuser passed the guard while holding their
    power: fixed, the guard checks membership and two tests prove it (ADR 0008 point 8). `migrate`
    skips the guards and the validators: by design (point 6); run with the application role it fails
    at its first schema change, loudly.
    Left open: the `migrate` command's own lines in `Program.cs` run first in 3.1b's stack.
  - **3.1b Images and the stack.** Dockerfiles, a database image whose first start creates
    `yalfan_app` with its password before any migration, the production compose (a one-shot
    `migrate` service before the API, only Caddy publishing ports, the database on a network the
    proxy cannot reach, a fixed subnet for the Caddy–API network that `Proxy:KnownNetworks` names,
    `AllowedHosts` and a health check sending that `Host`), the Caddyfile, a production `.env`
    template, the script that ships images with `docker save` / `docker load`, and a CI job that
    runs the whole stack from its images. Carried over from 3.1:
    - **Security headers and HTTPS in Caddy:** HTTP redirects to HTTPS, HSTS,
      `X-Content-Type-Options: nosniff`, `frame-ancestors 'none'`, `Referrer-Policy`, and a
      Content-Security-Policy for the panel. Why in the proxy: one place covers both the panel's
      static files and the API. None of them exists today and no other task names them.
    *Done when:* the stack runs from its images on a clean machine (CI, and the developer's machine
    on `localhost` with Caddy's own certificate), and there the security headers are on every
    response, plain HTTP redirects to HTTPS, a burst of login requests from one IP is refused, and
    `yalfan_app` cannot drop a table.
    **Done 1405/09/17** (ADR 0008 points 16 to 23). Decided on the plan («انجام بده»), with two changes
    to the text above: the host is `panel.localhost`, not `localhost`, because HSTS on `localhost`
    would force the developer's Vite and API onto https in Chrome; and the ship script's remote half
    (copy over ssh, `docker load`, `up` on the server) moved to 3.1c, because it cannot run before
    the server has Docker. Delivered:
      - `scripts/build-images.ps1`: `yalfan/api`, `yalfan/db`, `yalfan/proxy` for `linux/amd64`,
        tagged with the commit (refused on a tree with uncommitted changes unless `-Tag`), the commit
        as a label; `-Save` pulls the bases fresh and writes `artifacts/images/yalfan-<tag>.tar.gz`
        (281 MB for the three, base layers included).
      - `deploy/db`: PostgreSQL 18 and `create-app-role.sh`, which creates `yalfan_app` on the first
        start with the password read by psql's `\getenv`.
      - `deploy/proxy`: the panel built with Node 24 inside Caddy's image, its own dockerignore, the
        Caddyfile validated while building: `/panel/*` to the API, the panel with `index.html` for
        client routes, the five headers on every response (Caddy's own errors through
        `handle_errors`), compression only for the panel's files, a year's cache for built files and
        none for `index.html`, the admin endpoint off.
      - `deploy/compose.yml` and `deploy/.env.example`: the one-shot `migrate` as the owner, the API
        as `yalfan_app`, an internal `data` network, the `proxy` subnet written once for the network
        and `Proxy:KnownNetworks`, `PANEL_HOST` for every place the host is named, only Caddy
        publishing, logs limited, restart on reboot, no new privileges, no capabilities and read-only
        filesystems for the API, the migrate step and Caddy, GSS encryption off in the connection
        strings.
      - `scripts/stack-check.ps1` (24 checks, 25 with `-Ship`) and `web/panel/scripts/stack-browser.mjs`;
        the `stack` step of `check.ps1` (`-Only stack`, last in a full run); CI's `stack` job with
        `-Ship`.
      - Docs: ADR 0008 points 16 to 23, docs/ARCHITECTURE.md 13, CLAUDE.md and README (the commands),
        docs/server.md (the published ports), the comments of the API's Dockerfile and the
        development compose, the roadmap (3.1c's new items).
    How it was checked: `scripts/check.ps1`, all 9 green (952 .NET tests, 298 panel tests, 192
    screenshots and behaviour tests, 24 stack checks); `stack-check.ps1 -Ship` 25 of 25, from the
    shipped file after removing the images (both after the review's fixes; before them, 20 and 21
    of 21). The first run passed 18 of 20 and found two things:
    Caddy's own 404 for a missing file had no security headers (fixed with `handle_errors`, which
    also covers a 502 while the API is down), and the API answers an unknown `/panel/` route 401 to
    a caller who is not logged in, as it should, so the check uses its validation 400 instead. Its
    log showed three more, fixed: the error check missed Serilog's `[18:32:00 ERR]` form; Npgsql
    tried GSS encryption and the runtime image could not load `libgssapi_krb5` (an error at every
    start); Caddy tried to install its root into the container. Seen and kept: EF Core's failed read
    of `__EFMigrationsHistory` on a new database (the check allows exactly that one), the
    DataProtection in-memory warning (nothing uses it, ADR 0008 point 21). By hand on the running
    stack: the API reaches `api.kavenegar.com:443` and the database cannot even resolve it; the API
    runs as uid 1654 on a read-only filesystem with no capabilities and no owner's password in its
    environment; the login page as Chrome rendered it (stylesheet, Vazirmatn, no refusal).
    Review (`reviewer` on opus, approved «اجرا کن»; secrets, the networks, the headers and the
    role found sound), six findings, all acted on:
      1. Nothing stopped compose from pulling: `yalfan/api` is Docker Hub's `yalfan` namespace, not
         the workshop's, so an image missing on the server would have been fetched from a stranger
         and given the keys. `pull_policy: never` on every service, and a check that each has it.
      2. The database's health check asked over the socket, which the image's temporary first-start
         server already answers, so the migrate step (no retry) could be refused on a slow disk.
         It asks over TCP now, in the development compose too.
      3. The limit checks would pass even if the API believed no proxy and counted every visitor as
         Caddy. New check: a login sent from the proxy's network naming another client gets the
         wrong-code answer, not a 429. Shown by hand: with `Proxy:KnownNetworks` set to another
         subnet the burst still ended in a 429 as before, and the new check got a 429 (fails);
         with the right subnet, a 401 (passes).
      4. ADR 0008 claimed the browser step catches an injected style anywhere; it sees only the
         login page. The text says so, with what is left open.
      5. Caddy ran as root (the base image's default). It runs as its own uid 10001 with no
         capability, binding 80 and 443 through `ip_unprivileged_port_start`; a check that neither
         Caddy nor the API runs as root.
      6. "Never part of the SQL text" was wrong: the statement psql sends carries the password, and
         PostgreSQL logs a failing one. The session turns `log_min_error_statement` off; the
         wording is corrected.
  - **3.1c On the server.** Docker (from 3.2's list, because this task cannot run without it), the
    application's directory and `.env` (from `deploy/.env.example`), the first deploy with 3.0's
    adapter, the real certificate for `panel.yalfan.ir`. Carried over from 3.1b (ADR 0008 point 23):
    - **The ship script's remote half:** copy the file made by `build-images.ps1 -Save`, with
      `compose.yml`, over ssh (the server's address from the developer's ssh config, never the
      repository), `docker load` and `docker compose up -d --wait` there, skipping an image the
      server already holds. Moved from 3.1b because it cannot run before the server has Docker.
    - **The client's real IP over IPv4 and over IPv6:** the API's log must show each request's own
      address; over IPv6 Docker's own proxy may show the network's gateway instead, which would put
      every IPv6 visitor under one login limit. If so, the `proxy` network gets IPv6.
    Carried over from 3.1:
    - **Fresh production keys:** the JWT signing key, the IBAN key and the database passwords are
      made new for the server, never copied from a development `.env`, because development keys
      sit on the developer's machine and in its logs.
    *Done when:* from outside, on `panel.yalfan.ir`: the security headers are on every response,
    plain HTTP redirects to HTTPS, a burst of login requests from one IP is refused, and on the
    server `yalfan_app` cannot drop a table. Waits for 3.0 (`yalfan.ir` is active since 1405/09/17,
    O.1). **Open for its plan** (ADR 0044, found in 3.0's review): in Production the API starts
    only with Kavenegar and its key, which comes with 3.0b; so either 3.1c waits for 3.0b, or the
    server runs with a key that cannot send, under which nobody can log in there; none of the
    checks above needs a login.
    **Done 1405/09/18** (ADR 0008 points 24 to 31, ADR 0044 point 16; 3.1d split from it). Decided
    on the plan, with one change to the text above: neither waiting for 3.0b nor a key that cannot
    send. The developer asked for a way to log in before Kavenegar answers («نمیشه یه رمز بذاریم
    که فعلا خودمون وارد بشیم»); a password was not taken (a second way in, built to be removed);
    instead the login code goes to the API's log on the server until a date at most 30 days ahead
    («اره همونجور که گفتی روی لاگ سرور باشه»). The DNS was set up with the developer in ParsPack's
    panel step by step; he installed Docker and opened access through an ssh agent. Delivered:
      - The log provider outside Development only with `Sms:LogUntil` (future, at most 30 days
        ahead at start); from that instant it writes no code and fails every send with `closed`,
        without a restart; the number logged as its last four digits; the outbox empty outside
        Development and Testing; every reader takes the options validated at start.
      - `deploy/compose.yml` and `.env.example`: `SMS_PROVIDER` (default `Kavenegar`) and
        `SMS_LOG_UNTIL`; the key no longer required by compose, since the API refuses Kavenegar
        without it.
      - `scripts/deploy.ps1`: the tag's images uploaded only when the server lacks them, resumable
        sftp (`reput`) under a name carrying the file's hash, SHA-256 compared, `docker load`, the
        tag written into `.env`, the commit's own `compose.yml`, `up -d --wait`, a reboot note.
      - `scripts/stack-check.ps1 -Server yalfan`: the 3.1b checks against `https://panel.yalfan.ir`
        (real certificate, IPv4) and over ssh, plus the certificate's trust and days left, the
        logged client IP against the ssh client's, the server's listening sockets, and the bare
        domain getting no panel; logs filtered on the server.
      - On the server: Docker 29.1.3 and Compose 2.40.3 from Ubuntu's packages (Docker's own
        repository answers Iranian addresses with 403); `/opt/yalfan` (750) with `compose.yml` and
        an `.env` (600) whose keys were made there by `openssl rand` and never left it, the owner
        accounts' lines copied from the developer's `.env`; `SMS_PROVIDER=Log` until
        2027-01-07. DNS in ParsPack's CDN service, free plan, CDN off on every record: `panel` and
        `@` A, TTL 5 minutes, no AAAA (the server has no IPv6 address), name servers
        `sunshine`/`peninsula.parspack.net`. The Let's Encrypt certificate on the first start.
      - Docs: ADR 0008 points 24 to 31, ADR 0044 point 16, ADR 0012 (a pointer to it),
        docs/server.md (DNS, Docker, the application; still to do), docs/ARCHITECTURE.md 13,
        CLAUDE.md (the server's commands and the agent), the roadmap (3.1d).
    How it was checked: `scripts/check.ps1`, all 9 green (962 .NET tests, 298 panel tests, 192
    screenshots and behaviour tests, 24 stack checks), after the review's fixes as before them.
    On the server, the stack built from the working tree as the tag `try1`: `stack-check.ps1
    -Server yalfan` 25 of 25, so the "done when" holds from outside: the headers on every
    response, HTTP redirected to HTTPS, the eleventh login try from one IP refused (and not
    avoided with a forged `X-Forwarded-For`), `yalfan_app` refused the DROP; and the API logs the
    visitor's own address, the certificate is trusted with 89 days left, only 22, 80 and 443
    listen. The first run passed 25 of 26: all six closed ports looked open, because from the
    developer's home every TCP connection opens, even to 192.0.2.1; the ports are judged by the
    server's own sockets since. Found on the way: plain DNS from the developer's home is
    intercepted (checked through Cloudflare over HTTPS instead); the first upload was reset after
    141 of 295 MB, nine minutes in, about 2 Mbit/s (hence the resumable copy, and 3.1d).
    After the commit, `deploy.ps1` shipped its images (`bdc0527802e8`, 281 MB) in one go and
    started them; `stack-check.ps1 -Server yalfan` then stopped after the shared checks: since
    the review's finding 5, the server sends back only error lines, none here, and Windows
    PowerShell's strict mode refuses `.Count` on a single empty line. Fixed in the follow-up
    commit (the images do not hold the scripts, so the deployed tag stands); run again after the
    login limiter's ten minutes, 25 of 25 on the commit's images, the local stack 24 of 24.
    Review (`reviewer` on opus, approved «درسته اجرا کن با همین opus»), eight findings, all acted
    on:
      1. Blocker: in `-Server` mode the check sent `DROP TABLE audit_entries` to the real
         database; had the guard ever broken, the check would have deleted the audit. It runs in
         a transaction that is rolled back now.
      2. `ValidateOnStart` checks the `IOptionsMonitor` copy, while the senders read `IOptions`,
         a copy built and validated again on its first read: a first code asked for after the
         date would have been a 500, not `closed`. Every reader takes the monitor's copy; a test
         starts before the date and sends first after it (it fails on the old code, checked).
      3. `-PanelHost` reached a shell on the server unchecked; it must be a host name now.
      4. Appending `YALFAN_TAG` to an `.env` without a final newline would have glued it onto the
         last value; a newline is added first.
      5. The checks fetched the API's whole log over ssh, login codes included, though only error
         and address lines were used; those are picked out on the server now.
      6. A rollback copied today's `compose.yml` with old images; the script sends the compose of
         the commit the tag names, and the docs say a rollback runs today's `.env`.
      7. No test for an empty `Sms:LogUntil`, which compose sends when the line is unset; added.
      8. ADR 0012 still said the log provider is refused outside Development; it points to ADR
         0044 point 16 now.
  - **3.1d Ship only the layers the server lacks.** Split from 3.1c on 1405/09/18 (ADR 0008 point
    24): every deploy uploads all three images, 295 MB, about 20 minutes from the developer's home
    connection, which also drops long uploads; yet most releases change only the API's and the
    panel's layers, and the base images (PostgreSQL, .NET, Caddy) rarely. `deploy.ps1` asks the
    server which layers it already holds and sends only the rest; the server still loads exactly
    what the commit's images contain, and pulls nothing. *Done when:* a deploy that changes only the
    API uploads a few tens of MB, and `stack-check.ps1 -Server yalfan` passes after it.
    **Done 1405/09/18** (ADR 0008 points 32 to 39). The developer accepted the plan («اره انجام
    بده») after asking for it in two lines («ببینیم چه چیزی تغییر کرده و دقیقا همون رو بفرستیم»:
    yes, by layer, not by file), and brought a reason of his own: ParsPack caps the server's
    traffic at 2 GB a day, counting the uploads to it (docs/server.md, O.6). Measured before
    building, read-only: both ends run Docker's containerd image store; the server's own `docker
    save` of the running release gave exactly the 35 blob names of the file shipped from here, in
    about 10 s; between two builds a day apart, 10 of 35 blobs differed, 4.6 MB of 295. Delivered:
      - `scripts/deploy.ps1`: the survey names the release the server runs (the tag in `.env`,
        the only line read) and lists its blobs; `New-PartialFile` writes every entry of the
        shipped file but those blobs, headers and contents byte for byte, plus `yalfan-blobs.txt`,
        gzipped by .NET so the same input gives the same bytes (Windows' `tar.exe` warns on every
        entry and rewrites the headers); on the server the whole file is rebuilt in
        `/opt/yalfan/load` (700, removed on every exit) from what was sent and the running
        release's own `docker save`, must hold exactly the listed blobs, every blob is checked
        against its SHA-256, and only then `docker load`; nothing that runs is touched before.
        With nothing to lend, the whole file travels; `-Full` sends it without asking; a copy left
        by an abandoned deploy is removed after the next successful one.
      - Fixed on the way (found while planning): with neither the server nor this machine holding
        a tag's images, the script built the working tree under that tag, so a rollback could have
        run today's code under an old commit's name; it builds only HEAD's clean commit or a tag
        that is no commit, and otherwise says how to build the old commit.
      - Docs: ADR 0008 points 32 to 39 (and point 24's pointer), docs/server.md (the traffic cap,
        deploy and rollback), CLAUDE.md (the deploy command), the roadmap (O.6, 3.3's question
        about the cap).
    How it was checked: locally, a partial file of `bdc0527802e8` against `try1`'s blobs (10 of 35
    sent, 4.33 MB, 1.5 s in Windows PowerShell 5.1; PowerShell 7 is not installed here), rebuilt
    with GNU tar 1.35 into exactly the files of the whole one, every blob matching its name,
    `index.json` identical, `docker load` taking it, and two runs giving the same bytes. On the
    server: a build with one comment added to the API, `try-3.1d`, deployed over `bdc0527802e8`:
    the server lent 28 of 35 blobs, 4 MB travelled where the whole file is 281 MiB, copied in
    under a minute, loaded and started; `stack-check.ps1 -Server yalfan` 25 of 25. The comment
    was removed before the commit. `-Tag 2e6b093`, held neither there nor here, stopped with the
    message before building anything. Not run on the server: `-Full` (a whole upload).
    Review (`reviewer` on opus, approved with the plan), no blocker ("no path where `docker load`
    gets content other than what `docker save` wrote locally"); six findings, all acted on:
      1. `compose.yml` was copied over the running one before the new checks, so a failed check
         left the new compose beside the old tag in `.env`, for the next `docker compose up` by
         hand; it travels as `compose.yml.new` and moves into place only once the images are
         loaded, just before `.env` changes.
      2. A hash-shaped tag git does not know (a mistyped rollback) was built from the working tree
         as "a tag that is no commit"; it is refused now.
      3. The partial path stopped reading at the archive's end, so the gzip CRC was never checked
         and a corrupted local file's `index.json` could pass; the file is read to its end now,
         only zeros after the archive.
      4. The cleanup removed every `yalfan-*.tar.gz` in `/opt/yalfan`; only the names a deploy gives
         its copies now.
      5. A failure to list the running release's blobs ended in an unreadable ssh error; the
         survey answers `lend-failed` and the script names `-Full` (not sent unasked, because of
         the daily cap).
      6. Docs: the help named points 32 to 38; sizes are labelled MiB in the scripts, as divided.
    Also taken from it: the shape checks before the remote shell are case-sensitive and anchored
    with `\z`, which a trailing newline cannot pass.
    After the fixes: the partial file came out with the same bytes as before; a copy with its gzip
    CRC altered was refused; `-Tag deadbeef1234` was refused before building; a second trial,
    `try-3.1d-b`, from the clean tree over `try-3.1d`: 32 of 35 blobs lent, 4 MiB sent,
    `compose.yml.new` moved into place, the cleanup removed a planted
    `yalfan-old-0123456789ab.tar.gz` and kept `yalfan-keep.tar.gz` (removed by hand afterwards);
    `stack-check.ps1 -Server yalfan` 25 of 25. `scripts/check.ps1`: all 9 green before the review
    (962 .NET tests, 298 panel tests, 192 screenshots and behaviour tests, 24 stack checks), and
    the stack step again after it (24 of 24), the only step that runs a changed script
    (`build-images.ps1`, a label).
- **3.0 SMS provider (moved from 10.1 on 1405/08/27).** Adapter for the chosen provider (O.11; likely Kavenegar) behind
  `ISmsSender`, the login-code template on the service line, delivery status recorded. Staff
  cannot log in without it (ADR 0012). *Done when:* a real login code reaches a real phone and
  the log provider is no longer configured outside Development. Added 1405/09/04: until then
  the Development login page shows the code at its top (ADR 0012); the real adapter has no
  outbox, so with it the page shows nothing, and the route never exists outside Development.
  Added 1405/09/17: no provider template is used (O.11), so the message's text lives in the
  application, not in the provider's panel; changing it then needs no one's approval.
  Added 1405/09/17 (while 3.1 was planned, ADR 0008 point 2): it does not wait for the service
  line. The adapter is built and tested against a mock of the provider's API; at the end the
  developer gives the API key and a real send is tested. **Every message has an on/off switch**, as
  in the developer's gym project, so one can be held back for a while («هر پیامکی دکمه خاموش و روشن
  داشته باشه»), **except the login code, always on** («کد ورود تنها چیزیه ک خاموشو روشن نمیشه»):
  switched off, nobody, the owner included, could log in to switch it back. For now the login code
  is the only message («فعلاً فقط کد ورود»); later ones (10.1) join with their switches. Where the
  switches live and who may turn them is asked in 3.0's plan.
  **Split 1405/09/17**, before building, into 3.0 (everything a stand-in for Kavenegar's API proves)
  and 3.0b (the real send), ADR 0044 point 1, because the API key comes only with the active line
  («الان کلید رو ندارم»).
  **Done 1405/09/17** (ADR 0044). The developer gave the login text («کد ورود یلفان اون عدد جلوش
  رو پاک کن و همون پایینیه کافیه») and the rule that «لغو11» ends every message («واجبه باید در
  انتهای تمام پیام ها نوشته بشه»). Not answered, built as the plan proposed and recorded: no switch
  yet, who may turn them asked in 10.1 (point 15); the delivery status moved to 10.1 (point 12).
    - Application: `SmsMessage` carries a kind (`SmsKinds`, was `SmsTemplates`); `ISmsSender`
      returns an `SmsReceipt` (accepted with the provider's id, or failed with a reason) instead of
      throwing; `RequestLoginCode` records every send, not cancelled with the request, and keeps
      the stranger's answer when the provider does not take the code.
    - Domain: `SentSms` (Notifications), never changed; table `sent_sms` (migration `AddSentSms`)
      with a check constraint on the outcome, out of the audit (ADR 0013 amended).
    - Infrastructure: `KavenegarSmsSender` (POST `sms/send` with a form body, ten seconds, no
      retry, the client factory's logging removed, each refusal logged with its meaning);
      `SmsTexts` (the words, «لغو11» added after every kind); `SmsOptions` with `PanelHost` and
      `Kavenegar` (key, line), validated, the host short enough for one SMS; the provider chosen
      from the validated options; `EmptySmsOutbox` with Kavenegar; `Microsoft.Extensions.Http`.
  How it was checked: `scripts/check.ps1`, all 8 green (952 .NET tests, 298 panel tests, 192
  screenshots and behaviour tests; OpenAPI and screenshots unchanged). New, 35: 6 Domain tests of
  `SentSms`; `KavenegarSmsSenderTests` (12: the request with the key in the path, the number, the
  line and the whole text; no line when none is set; 403, 418, 501 and 409 with their meanings;
  an answer that is not Kavenegar's; a character set that cannot be read; an unreachable host; a
  provider that never answers; neither the key nor the code in any log line of any category,
  scopes included; the outbox empty with Kavenegar); `SmsTextsTests` (3: one SMS and «لغو11» last
  for every kind, the login text exactly with the code on one line); `StartupGuardTests` (10:
  Kavenegar allowed in Production and Development, refused without its key, with spaces in it,
  without the host, with a scheme, a port or a host too long for one SMS, with a line in Persian
  digits; an unknown provider refused); `LoginCodeSmsTests` (4: a sent code recorded with the
  provider's id and no text; a failure answered as a stranger and recorded; the send not
  cancellable by the request; no row for a number with no account).
  Review: run on `opus`, the session's proposal, accepted by the developer. No blocker; seven
  findings, all answered. Fixed: the send and its record are no longer cancelled with the request,
  so a dropped connection cannot lose the row of an SMS already paid for (point 11, a test); a body
  in an unreadable character set is a failure, not a 500 only staff numbers could get (point 10, a
  test); a panel host too long for one SMS stops the start (point 13, a test); the log capture
  keeps scopes, which Serilog writes onto every event; ADR 0013's list of tables out of the audit
  names `sent_sms`; this report, which the roadmap pointed to before it was written. Recorded:
  a staff number's answer still takes longer than a stranger's, accepted until 10.1's queue sends
  after answering (point 10, with the reason); 3.1c's plan chooses between waiting for 3.0b's key
  and a server with a key that cannot send; a future tracing exporter must redact the key from
  `url.full`.
  Left open: 3.0b (the real send, with what the phone offers with «لغو11» last, the form POST, a
  reply of `11`, and the key limited to the server's IP); 10.1 (the queue, the delivery status, the
  switches).
  - **3.0b The real send.** Split from 3.0 on 1405/09/17 (ADR 0044 point 1), because the API key
    comes only once the service line is active (O.11). The key in user-secrets (`Sms:Provider`
    `Kavenegar`, `Sms:PanelHost`, `Sms:Kavenegar:ApiKey`, `Sms:Kavenegar:Sender`), a first try in
    Kavenegar's debug mode (sends nothing, charges nothing), then a real login code to a real
    phone. Checked there (ADR 0044, Consequences): what the phone offers with «لغو11» after the
    host line; that `sms/send` takes a form POST; whether replying `11` stops the codes; afterwards
    the key limited to the server's IP, if Kavenegar's panel allows it. *Done when:* a real login
    code reaches a real phone from the developer's machine; on the server, 3.1c sets Kavenegar.
    Added by 10.2 (ADR 0046 point 15): Kavenegar also needs `Sms:AppHost` (`app.yalfan.ir`, in
    user-secrets here), and the server's `.env` needs `APP_HOST=app.yalfan.ir` before it is
    switched to Kavenegar, or the API does not start; a contractor's code is tried on a phone too.
    **Done 1405/09/27** (ADR 0044 point 17). The line, 9982000226, and its key came that morning;
    the developer had already tried both with his own `curl` (a send, and the account's credit), so
    the debug mode was not needed. He typed the key into user-secrets himself, after it had passed
    through the chat (so limiting it to the server's IP matters more); the session set the provider,
    the line and both hosts, and read the key from nowhere. His first login codes were refused
    with 420, «استفاده از لینک در متن پیام برای شما محدود شده است» (Kavenegar's REST documentation):
    it reads `@panel.yalfan.ir #code` as a link, found in Seq and in `sent_sms`. With the site's
    line taken out for a try («یه لحظه اون لینک رو بردار … ببینیم که میره اصلا»), the next code was
    accepted, its message id on its row, and reached his phone («پیامک اومد و خوب و درست بود»); the
    queue's round brought its status back a few minutes later (5, with the operator). He opened a
    ticket with Kavenegar for the links the same day and chose «نشانی لازم نیست برداشته بشه، ولی
    برای شروع فعلا برش میداریم»; the session proposed a switch rather than words changed back later,
    accepted («اینجوری خیلی بهتره»), and no release now («الان نیازی نیست فعلا چون توش داده هم وجود
    نداره»). His machine went back to the log provider afterwards, keeping the key and the line.
    - Infrastructure: `SmsOptions.Links` (`Sms:Links`, off by default); `SmsHosts.From` gives no
      hosts while it is off, and Kavenegar words through it too; `SmsTexts.For` takes no hosts:
      the login code's last line is then the code alone, and a work order cancelled, a deduction
      and the late summary leave their site's line out. The validator still words the code with
      its host, so turning the switch on cannot stop the start.
    - The stack: `Sms__Links: ${SMS_LINKS:-false}` (`deploy/compose.yml`), `SMS_LINKS=false` in
      `deploy/.env.example`; docs/server.md: the key's step names the line and the switch, and a
      code read from the server's log is found by its kind, as the site is no longer on its line.
    - Docs: ADR 0044 point 17 and its Consequences; `docs/design/sms.md`; O.11 closed.
  How it was checked: `scripts/check.ps1`, all 12 green (1213 .NET tests, 402 web tests; 204 panel,
  51 contractor and 30 store screenshots and behaviour tests, unchanged; the stack's 74 checks), with
  one warning: `web audit` found `vite` 8.3.5's critical flaw (GHSA-p4f5-76q4-ffq7, development
  tools only), new since 3.8c and not from this task, so 3.8d was added for it. New or changed, 19:
  `SmsTextsTests` (18 new: with links off, no kind names a site and each still ends with «لغو11»;
  each door's code alone on its last line; the three messages without their site's line; the
  approved words stay as they were, with links on); `KavenegarSmsSenderTests` (the whole text sent
  with links off; each door's host with links on, a theory of two); `LoggingSmsSenderTests` (the
  host no longer looked for in the log line). The first real sends are the rows of `sent_sms` on
  his machine: two failed with 420, one accepted with its message id.
  Review: not run, as the plan said and the developer accepted: the words and one setting, nothing
  of money, access, the audit or the architecture.
  Left open: on the server, with the next release and before 2027-01-07 (the log stopgap's end):
  the key typed into its `.env` by the developer, `SMS_PROVIDER=Kavenegar`, `KAVENEGAR_SENDER`,
  `SMS_LOG_UNTIL` emptied, a real code on each door; Kavenegar's answer on the links, then
  `SMS_LINKS=true` and what the phone offers with «لغو11» after the site's line; the key limited to
  the server's IP; a reply of `11` (not tried); a contractor's code on a phone (the same words as
  the panel's while links are off).
- **3.2 Server setup.** Hardening, firewall, non-root deploy user, written runbook.
  *Done when:* a second person could repeat the setup from the document.
  Partly done 1405/09/16 by the developer (docs/server.md): non-root user, key-only SSH, ufw,
  fail2ban, daily security updates, swap. Left: the root key removed, a first snapshot, and the
  page rewritten as numbered steps; Docker moved to 3.1c on 1405/09/17.
  **Done 1405/09/18** (ADR 0008 points 40 to 44). The developer accepted the plan («بقیه رو هم
  اوکی میتونی انجام بدی») without the snapshot («اسنپ شات نمیگیرم خیلی هزینه اش زیاده»; point
  44), and ran the root steps himself. Delivered:
    - docs/server.md rewritten as a runbook: part 1, fifteen numbered steps from buying the server
      to the checks, each ending with a check; part 2, running it (deploy, rollback, settings,
      Kavenegar's key, reboots, an unban, locked out of ssh, the certificate, renewal); part 3,
      why it is so. The scripts that reach the server run from Git Bash, where `ssh` reaches the
      agent.
    - `deploy/new-env.sh` and `scripts/new-env.ps1`: the server's `.env` from
      `deploy/.env.example`, its four secrets made on the server, the owner accounts copied from
      the developer's `.env` on ssh's standard input, an existing `.env` never replaced (point 41).
      The local stack check makes its `.env` with the same script on every push, and checks the
      refusal to replace it.
    - `stack-check.ps1 -Server` reads the machine too, without sudo (point 42): ssh offers only
      keys, fail2ban, ufw and the security updates run and start on boot, the sshd jail and the
      daily upgrade, swap, `/opt/yalfan` and `.env` modes, no login account but root and yalfan,
      yalfan alone in `docker` and `sudo`. The control for faked connections is a closed port on
      the server, no longer 192.0.2.1.
    - On the server, by the developer: root's password locked and root's key removed (point 43;
      `passwd -S root` had shown `P`, the password ParsPack set). His Google account, through
      which he reaches ParsPack's panel, has 2-Step Verification on.
    - Docs: ADR 0008 points 40 to 44, docs/server.md, deploy/.env.example, docs/ARCHITECTURE.md
      13, CLAUDE.md (the server's commands), the roadmap.
  How it was checked: `scripts/check.ps1`, all 9 green (962 .NET tests, 298 panel tests, 192
  screenshots and behaviour tests, 26 stack checks, the two new ones making and refusing the
  `.env`), before the review's fixes and after them. `deploy/new-env.sh` in the database image's
  base: the lengths, mode 600, the rest of the file equal to the example, a BOM and CRLF on its
  input, the refusals (an existing file, a key the example lacks, a secret given, a line that is
  not KEY=value, an example without a secret), two runs giving different keys. On the server,
  read without sudo: `jail.local`, `20auto-upgrades`, the swap and sshd files match the steps
  (step 8 corrected to the server's own `jail.local`); by the developer with sudo: root `L`,
  `/root/.ssh` empty, `sshd -T`, `ufw status verbose`, fail2ban and the timers active.
  `scripts/new-env.ps1` into a temporary directory on the server: the four lengths, mode 600, the
  owner lines byte for byte equal to the developer's `.env` (Persian names included), the
  temporary directory gone; the same under a UTF-8 console; `/opt/yalfan/.env` refused with its
  hash unchanged; a missing directory named. `stack-check.ps1 -Server yalfan`: the six host checks
  green on every run; the stack's checks green across the runs. Two kinds of red, neither from
  this task: the login burst after an earlier run (the ten minutes of its limit), and once the
  panel's 667 kB script timing out at 15 s from the developer's home connection (2.8 to 7.7 s
  when timed right after; the timeout left as it is, by the developer's choice). Found on the
  way: the home network faked connections to the server's closed ports but not to 192.0.2.1 (the
  control moved to a closed port of the server); Git's `ssh.exe` garbles a command of about
  9,000 characters (the script and example moved to standard input); an agent started from the
  assistant's shell answered it alone (the developer starts his own; CLAUDE.md says so).
  Review (`reviewer` on opus, approved «بکن»), five findings, all acted on:
    1. The security-updates check read `unattended-upgrades.service`, which is only the shutdown
       helper; a disabled `apt-daily-upgrade.timer` would have passed. The check and step 9 read
       the two apt timers now (both active and enabled on the server).
    2. Under a UTF-8 console, Windows PowerShell writes a byte order mark into the child's input,
       which would shift the byte counts and stop new-env (safely). Confirmed with `od`; the
       console's input encoding is UTF-8 without a mark while ssh starts, tried on the server.
    3. The fail2ban check reads the configuration, not the running jail: renamed "configured",
       and ADR 0008 point 42 says step 15's `sudo fail2ban-client status sshd` proves it runs.
    4. Two stale texts: `stack-check.ps1`'s help for `-Server` (now names the host checks and the
       control port), and ADR 0008 point 27 (the check's `.env` now writes
       `SMS_PROVIDER=Kavenegar` out, so the compose default is no longer what it exercises).
    5. On Windows the mode-600 check read nothing yet said "mode 600"; it says "not checked on
       Windows" there now, and CI's Linux run checks it.
  Left open: the steps have not been run from nothing (first on the next server); the DNS TTL
  raised to an hour once the server is settled; the copy of `IBAN_ENCRYPTION_KEY` off the server
  (3.3).
- **3.3 The nightly backup on the server.** Split from 3.3 Backups on 1405/09/18, before building,
  with 3.3b (the restore) and 3.3c (the unattended copy off the server); ADR 0045 point 1. A
  one-shot `backup` service in the compose, from the database image, encrypting with the public
  key in that image; fourteen kept on the server, each with a manifest; a systemd timer at 03:00
  Tehran time, catching up a missed night; `scripts/backup-pull.ps1` copies new ones off the
  server and checks them; the server check fails on a stale or failed backup; the local stack
  check takes one and opens it with a throwaway key on every push. *Done when:* the first nightly
  backup is made on the server, pulled here, and its hashes check out after decrypting with the
  developer's key.
  **Done 1405/09/18** (ADR 0045). The developer accepted the plan and the encryption («اره بریم
  برای انجامش»), made the key pair in his own Git Bash (ed25519 with a cv25519 subkey, fingerprint
  `5370 E728 9FAF 3738 FF92 5DAC 6017 4C80 1B0E 66B7`; its private half and passphrase in his
  password manager), and ran the root steps. Delivered:
    - `deploy/db/backup.sh`, baked into the database image as `yalfan-backup`, with the public key
      (`deploy/db/backup-key.asc`) and its fingerprint beside it (`backup-key.fingerprint`): the
      dump in `/tmp` (memory), the rows per table counted from the dump itself, gpg for the public
      key, the dump then the manifest renamed into place, one run at a time, the newest
      `BACKUP_KEEP` (14) kept. The `backup` service in `deploy/compose.yml`: a profile, the `data`
      network only, read-only, no capabilities, as the table owner; `BACKUP_DIR` must exist.
    - `deploy/systemd/yalfan-backup.service` and `.timer` (03:00 Asia/Tehran, `Persistent`), run as
      yalfan; installed on the server by the developer.
    - `scripts/backup-pull.ps1`: new backups over sftp under part names, each checked against its
      manifest and its key, the manifest last; `-Verify` decrypts the newest in memory.
    - `stack-check.ps1`: five backup checks on every push (the image's key, a backup and its modes,
      keeping the newest, opening it and its manifest, the rows against the database with seeded
      rows that read like the dump's format) and five on the server (the timer and the last run
      since boot, the installed units, the newest backup's age and hash, its key, the modes).
    - docs/server.md: step 15 Backups (the checks are step 16 now), part 2 Backups (by hand, the
      pull, a change to the units, a new key pair, rolling back past 3.3), part 3 Backups;
      docs/ARCHITECTURE.md 12; ADR 0008 point 4 (the backup also uses the owner); CLAUDE.md.
  Checked: the script on a scratch database with rows holding a newline, a tab, `\.` and a
  trailing backslash (counts right), pruning, an unwritable directory, the database down (each
  refused with a message); `scripts/check.ps1`: all 9 steps passed (962 .NET tests, 298 panel
  tests, 192 screen tests, 31 stack checks). On the server (test data only): a backup by hand in
  about a second, 104 KB, 32 tables, 59 rows, both files 600 yalfan's; the timer installed and its
  own run (`yalfan-20261209T184238Z`) in the journal; `backup-pull.ps1` copied it, a second run
  copied nothing; `-Verify`, run by the developer, opened it with his key and matched its
  manifest; the fixed build deployed as `try33b-backup` (5 of 38 blobs sent, under 1 MiB);
  `stack-check.ps1 -Server yalfan`: 36 of 36.
  Found while building: `COPY --chmod=644` gave the folder it made, `/etc/yalfan`, mode 644, so the
  backup, which runs as yalfan, could not reach its key (the stack check found it; the folder is
  made first now); Docker Desktop lets only uid 1000 write to a Windows folder, so the check runs
  the backup as 1000 there.
  Review (`reviewer` on opus, approved «بازبینی با opus»), nine findings, all acted on:
    1. Blocker: `.gitignore`'s template line `Backup*/` ignored `deploy/backup/` on Windows (git
       ignores case there), so the units would never have been committed. The folder is
       `deploy/systemd` now, and `deploy/backups/` has an ignore line of its own.
    2. Nothing checked which key the backups were made for: the fingerprint file, checked by the
       stack check (the baked key), the server check (the newest manifest) and the pull.
    3. The private half also sits in the gpg keyring of the developer's machine, beside the pulled
       copies: recorded in ADR 0045 point 4 (locked by a passphrase kept only in the password
       manager; never on the office laptop or the flash drive).
    4. A row reading like a `COPY` header restarted the count: the header is looked for only
       between tables, and the stack check seeds such rows (without the guard the count reads
       `public.x 1` for the seeded table's 4 rows, tried).
    5. systemd says `success,0` for a unit that has not run since boot: the check reads the start
       timestamp and says "none since boot", leaving it to the age check.
    6. compose.yml and ADR 0008 point 4 said only the migrate step used the owner: both name the
       backup now.
    7. "Never reaches a disk" was too strong with a swap file: "never written to a file on disk".
    8. Rolling back past 3.3 stops the nightly backup: said in the runbook's rollback.
    9. `journalctl` as yalfan shows only the backup's own lines: `-q`, and a line saying systemd's
       own need sudo.
  Left open: the first 03:00 run, seen by the next server check; the copy off the server is by
  hand until 3.3c; the copy of `IBAN_ENCRYPTION_KEY` off the server and the restore (3.3b).
- **3.3b The restore.** Split from 3.3 Backups on 1405/09/18, before building (ADR 0045 point 1).
  `scripts/restore.ps1` into an empty database only (one with tables is refused), here or on a
  server; the rows per table compared with the manifest; migrations run after it; a `check-ibans`
  command in the API that reads every stored IBAN with the configured key and prints only how many
  were read; the whole round trip in the stack check; a copy of the server's `IBAN_ENCRYPTION_KEY`
  in the developer's password manager, not next to the backups. *Done when:* a restore into an
  empty database is done and timed, by the developer, from a copy pulled off the server, with the
  IBANs read back.
  **Done 1405/09/19** (ADR 0045 points 24 to 37). The developer accepted the plan («ادامه بده»; he
  did not know «شبا» as the IBAN, explained) and let the assistant run the steps, except typing
  gpg's passphrase and keeping the key's copy. Delivered:
    - `scripts/restore.ps1`: the backup checked against its manifest; the target asked first
      (`restore --check`), so a full database is refused before the passphrase; decrypted here with
      gpg and streamed through memory into the stack's `restore` service, on the server through
      ssh opened only after gpg's first bytes; the rows compared; the migrate step; `check-ibans`
      (with none stored: «the key is NOT proven»); on the server only then `up -d --wait`; each
      step timed. Here a throwaway stack `yalfan-restore` (a `.env` from `new-env.sh`, the IBAN key
      typed unseen and held only in the process environment); on the server `-Backup` is required.
    - `deploy/db/restore.sh` in the database image (`yalfan-restore`): refuses a database with any
      relation or without `yalfan_app`, checks the plaintext's SHA-256, `pg_restore` in one
      transaction. `deploy/compose.yml`: the one-shot services `restore` (as `postgres`) and
      `check-ibans` (the API image, `yalfan_app`), both on the data network alone.
    - The API's `check-ibans` (`IbanCheck`): every `Iban` column from the model, each value opened
      on its own outside EF's converter, counts only; seven integration tests.
    - `stack-check.ps1`: four restore checks on every push (a wrong plaintext hash refused, the
      round trip with a contractor's IBAN sealed beforehand with a test key, a full database
      refused, another key reading none); the second backup now waits past the first one's second.
    - docs/server.md: step 13 (the IBAN key copied by the developer himself, a server for a restore
      keeping the old one, that warning first), part 2 Restoring (here, on the server, a new
      server, after a break-in), part 3; docs/ARCHITECTURE.md 12; CLAUDE.md.
  Checked: `scripts/check.ps1`: all 9 steps passed (969 .NET tests, 298 panel tests, 192 screen
  tests, 35 stack checks). On the server (test data only), as `try-3.3b` (8 of 39 blobs sent,
  4.1 MiB): a contractor, a worker and an advance added through the API with the registry's example
  IBANs (`check-ibans`: 3 of 3); a backup by hand (32 tables, 75 rows) pulled here; the database
  volume deleted and `restore.ps1 -Server yalfan -Backup yalfan-20261209T200907Z` run: 104 KB
  restored in 5.9 s, 75 rows as counted, 3 of 3 IBANs, the stack started, 50.5 s in all;
  `stack-check.ps1 -Server yalfan`: 36 of 36. Here, by the developer in a PowerShell window: the
  same backup restored in 81.7 s with the key typed (the restore itself 1.4 s), 3 of 3 IBANs read.
  Found while building: Windows PowerShell's .NET writes a UTF-8 BOM into a child's standard input
  (the service refused the dump for its SHA-256, so nothing was restored); Git's gpg takes only
  `/d/x` as `--homedir`; `run api` cannot join the proxy network's fixed subnet beside another
  stack, hence the `check-ibans` service; on the server's first try the ssh connection, open while
  gpg waited for the passphrase, was closed after twenty idle minutes (nothing restored), so it
  now opens after gpg's first bytes, with a keepalive; two backups in one second in the stack check
  (3.3's flake). Windows PowerShell's `Invoke-RestMethod` got a 400 from the server where curl's
  same request passed (seeding only).
  Review (`reviewer` on opus, approved «انجام بده»), ten findings, all acted on:
    1. Step 13 put the copy step before «a server for a restore», so a new server's useless key
       could be copied over the real one: the warning first, a new labelled entry, never over one.
    2. `check-ibans` passed «0 of 0» with any key: a warning, and «the key is NOT proven».
    3. The newest copy may be the backup just taken of the data being undone: `-Backup` required
       with `-Server`; after a break-in, only a copy pulled before it (ADR 0045 point 34).
    4. A service that stopped early was reported as gpg failing: the service's answer first.
    5. The key copy is the developer's step, never an assistant's: docs/server.md and CLAUDE.md.
    6. A wrong key went live before `check-ibans`: migrate, `check-ibans`, then `up`.
    7. The «remove the kept stack» hint lacked `--file` and `--env-file`: the whole command.
    8. «Never written to a file»: Docker keeps the key in the short-lived container's settings;
       said in ADR 0045 point 32.
    9. The wrong-check-digits and bad-base64 branches had no test: two added.
    10. The `-Server` path had no run: run on the server, above.
  Left open: the IBAN key's copy in the developer's password manager (he took it from the server
  for the restore; asked to save it); a restore drill every month or so once real data is on the
  server (docs/server.md, Still to do); the unattended copy off the server (3.3c).

- **3.8 A package with a known flaw (added 1405/09/20).** Found while building 10.1: NuGet's audit
  warns that `Microsoft.Bcl.Cryptography` 10.0.2, which the API gets through another package
  (it is not in `Directory.Packages.props`), has a known high-severity flaw (GHSA-jhxf-6qff-p2jg).
  The developer chose a session of its own for it («اون مشکل هم در جلسه جدا حل بشه»), so the
  SMS queue's diff and review stay about the queue. To find in it: which package brings it, whether
  the flaw touches what the API does with it, and the fixed version within Microsoft's `10.0.x`
  (CLAUDE.md, "Add a package"). Why before the go-live: a known high-severity flaw should not reach
  real data. *Done when:* the build shows no NuGet audit warning, with the checks green.
  **Plan approved 1405/09/21** («شروع کن»), with its three small decisions: 3.8b split for the
  development tools' npm flaws, an open point under 3.5, `reviewer` on sonnet since no login, money
  or access code changes.
  **Done 1405/09/21** (ADR 0058). Found: the package comes under `Microsoft.IdentityModel.Tokens`
  8.23.0 (the login's tokens: `JsonWebTokens` in Infrastructure, `JwtBearer` in the Api), and its
  newest, 8.25.0, still asks for 10.0.2, so no upgrade of it helps. The flaw (CVE-2026-128145) is a
  denial of service with no login: crafted JSON or CBOR takes excessive CPU. The package's own code
  on `net10.0` is only the certificates' post-quantum key accessors, which the API never calls (its
  tokens are HMAC-SHA256); the same flaw in the runtime's `System.Text.Json` is what reaches the API,
  on every JSON body and every bearer token. The image shipped last, `yalfan/api:445c46fd71ce`
  (10.4g), runs the fixed runtime: `DOTNET_VERSION=10.0.16` and `ASPNET_VERSION=10.0.16`, read from
  that image's config inside `artifacts/images/yalfan-445c46fd71ce.tar.gz`, since `build-images.ps1
  -Save` pulled the base image fresh. Built: `Microsoft.Bcl.Cryptography` 10.0.16 in the group
  «Security pins» of `Directory.Packages.props` and referenced by `Yalfan.Infrastructure`, the lowest
  project that holds it (not `CentralPackageTransitivePinningEnabled`, which would pin every listed
  package beneath others); taken four days after its release, as the fix itself, signed by Microsoft
  (ADR 0058 point 4). `scripts/check.ps1` marks a passing build with NuGet audit warnings (NU1900 to
  NU1904) `WARN`, each warning once with its projects, the run still passing with its last line
  naming the step; `.claude/agents/checker.md` copies them. Docs: ADR 0058, ARCHITECTURE.md (the ADR
  list), CLAUDE.md (the check's `WARN`; a pin's place under "Add a package"), the roadmap (3.8b, the
  open point under 3.5). Checked: `dotnet list Yalfan.slnx package --vulnerable
  --include-transitive` lists nothing in any project, and `dotnet nuget why` shows 10.0.16 on every
  path; with the pin taken out for a moment, `check.ps1 -Only dotnet` printed `WARN dotnet build`
  with the NU1903 line for the three projects and «All 3 checks passed, with warnings in: dotnet
  build.», exit 0; with it back, no warning. Checks green: all 10 (1168 .NET tests, 379 web, 204
  panel and 51 contractor screens, 53 stack checks). `npm audit` the same day: none in the packages
  that reach a browser; ten in the development tools, one critical (3.8b). `reviewer` on sonnet
  found no broken rule: the missing report here (written now), the image's runtime claim (read from
  the shipped file, above), the unused reference in Infrastructure (no layering changes; the
  Dockerfile copies that project file and `Directory.Packages.props` before its restore), and
  whether `WARN` was seen working (the run above). Left open: which image the server runs and on
  which runtime, read over ssh (the developer's agent was not running); an image built before
  Microsoft's fix of 2026-12-08 would need a deploy; a routine for .NET
  fixes after the go-live (3.5). ADR 0045's row, found missing from ARCHITECTURE.md's ADR list, was
  added after the commit at the developer's word («اضافه کن»).
- **3.8b The development tools' known flaws (split from 3.8 on its plan, 1405/09/21).** `npm audit`
  in `web` that day: the packages that reach a browser have none; the development tools have ten,
  one critical: `cross-spawn` 7.0.6 under `eslint` 10.14.0 (command injection on Windows;
  GHSA-ghv9-86vm-4v8m, GHSA-m6qr-m48x-3xhh, GHSA-w3gc-668g-rf8f), nine moderate through `minimatch`
  under ESLint and typescript-eslint. They run only on the developer's machine and in CI, on our
  own files, so no data is at risk. Split so that 3.8's diff stays about NuGet, and because the
  upgrade keeps ADR 0014's two-week wait, which needs its own look. To find in it: a fixed version
  published more than two weeks ago, whether an ESLint upgrade changes the lint's rules, and whether
  `npm audit` belongs in the checks as `WARN`, like NuGet's (ADR 0058 point 8), or waits for 14.1.
  *Done when:* `npm audit` in `web` lists no high or critical flaw, with the checks green.
  **Plan approved 1405/09/21** («شروع کن», `reviewer` on sonnet: «با سانت»). It split the critical
  flaw into a 3.8c for the next day, because `cross-spawn` 7.1.1 was published on 2026-11-28 at 23:09
  UTC, a few hours short of two weeks; the build ran past midnight, the wait had passed, and so it was
  fixed here instead, and 3.8c was given the low flaw found while building (below).
  **Done 1405/09/22** (ADR 0059). Found: ESLint runs a program only for `--inspect-config` and
  `--env-info`, with fixed arguments, so `npm run lint` never reaches the critical flaw; `cross-spawn`
  came in a burst of seven releases on three major lines in two days, which is why the wait got no
  exception (ADR 0059 point 2); ESLint 10.16.0, `@eslint/config-array` 0.23.7 and typescript-eslint
  8.74.0 ask for `minimatch` `^11`, whose 11.0.9 has both moderate fixes but a low flaw of its own
  (GHSA-3924-r96c-gp9w, fixed in 11.0.10 of 2026-11-30, inside the wait until 2026-12-15: 3.8c); Windows
  PowerShell cannot read `package-lock.json` (its root key is the empty string). Built: `npm install -D
  --before=2026-11-28 eslint@^10.16.0 typescript-eslint@^8.74.0` (21 packages in the lock, one new:
  `@isaacs/nonrecursive-glob-match` 1.1.0, from `minimatch`'s own author; every new version
  published by 2026-11-27, all of them development tools); `npm update cross-spawn --before=2026-11-29`
  (7.1.1, the lock alone); in `scripts/check.ps1` the step `web audit` (`Get-NpmAuditReport`): one
  line per advisory, the most severe first, with the installed version and «development tools only»
  or «an app depends on it» from `node_modules/.package-lock.json`, `WARN` for a finding and for an
  answer it cannot read, `PASS` only for a readable zero; not in CI (ADR 0059 point 7). Docs: ADR
  0059, ARCHITECTURE.md (the ADR list), CLAUDE.md (the check's `web audit`; moving a flawed npm
  package), `.claude/agents/checker.md`, the roadmap (3.8c). Checked: `eslint --print-config` for a
  `.ts`, a `.tsx` and an `.mjs` file before and after differs only in the plugin's and parser's
  version names; both apps' build output identical file by file by SHA-256 (12 and 12); `npm audit`
  lists one low flaw, development tools only. The parser was run on its own in Windows PowerShell
  5.1 on six answers: today's (the one low line), the ten of before the upgrade (from the old lock:
  cross-spawn's three advisories with their own severities, then minimatch's two), a clean one
  (`PASS`), the registry not reached (`WARN` with npm's own lines), no JSON (`WARN`), and a count
  with no advisory under it (`WARN`, «npm counts 1»). Checks: all 11 passed, with a warning in `web
  audit` (the low flaw): 1168 .NET tests, 379 web, 204 panel and 51 contractor screens, 53 stack
  checks. `reviewer` on sonnet found no broken rule: it checked every new version in the lock
  against its publish time (none on or after 2026-11-29), the «development tools only» mark in the
  unsafe direction (none), and no path to a silent `PASS`. Its three notes were taken: an advisory
  with no `nodes` list threw and was marked development tools only, so nulls are dropped and it reads
  «an app depends on it» (a seventh answer in the parser's run); the two new lines of CLAUDE.md got
  their reasons on the line; ADR 0059 point 8 says when the install is refreshed and that a stale one
  can only mislabel a line, never lose one. After the fix, `check.ps1 -Only web`: all 7 passed, with
  the same warning in `web audit`. Left open: `minimatch`'s low flaw (3.8c, from 1405/09/24).

- **3.8c `minimatch`'s low flaw (split from 3.8b while it was built, 1405/09/22).** 3.8b's ESLint
  upgrade brought `minimatch` 11.0.9 in three places (beneath `eslint`, `@eslint/config-array` and
  `@typescript-eslint/typescript-estree`, development tools only), with a low flaw of its own,
  GHSA-3924-r96c-gp9w. Its fix, 11.0.10, was published on 2026-11-30 at 19:39 UTC (read from npm on
  1405/09/23), so ADR 0014's wait lets it in from 2026-12-14 at 19:39 UTC (23:09 Tehran time,
  1405/09/23), not before. `--before` takes a time as well as a date, so that night it is
  `--before=2026-11-30T19:40:00Z`, and from 2026-12-15 the date alone. All three ask for `^11`, so the
  lock alone moves (ADR 0059 point 1): `npm update minimatch --before=<two weeks ago>` from `web`, then
  see that all three copies moved. Why a task of its own: the wait; and until it is done, `web audit`
  is `WARN` in every task's evidence. *Done when:* `npm audit` in `web` lists nothing and `web audit`
  is `PASS`, with the checks green.
  **Built 1405/09/24** at the developer's word («تسک بعدی رو انجام بده»), the entry's own steps being
  the plan, since they named the command and the check; `reviewer` on sonnet («اره اجرا کن»).
  **Done 1405/09/24** (ADR 0059 point 1). Run at 2026-12-14 20:32 UTC, past the wait (11.0.10 published
  19:39:15 UTC on 2026-11-30): `npm update minimatch --before=2026-11-30T19:40:00Z` from `web`. The
  lock alone changed, three lines each: the copies beneath `eslint`, `@eslint/config-array` and
  `@typescript-eslint/typescript-estree` went from 11.0.9 to 11.0.10, each integrity the registry's;
  no package added, no other version moved (its own dependencies, `brace-expansion` 5.1.0 and
  `@isaacs/nonrecursive-glob-match` 1.1.0, stayed as they were). The fourth copy, 5.1.9 beneath
  `@redocly/openapi-core`, is outside the advisory's range and untouched. Docs: the roadmap, ADR 0059's
  Consequences (done), ADR 0015's old note on `minimatch` (it still read as an accepted flaw). Checks:
  all 11 passed, `web audit` `PASS` for the first time (`npm audit --json`: 0 at every severity): 1168
  .NET tests, 379 web, 204 panel and 51 contractor screens, 54 stack checks. `reviewer` on sonnet found
  no broken rule: it checked the lock's diff, the publish time against the cutoff, the integrity and
  the 5.1.9 copy; its one note was taken (ADR 0059's Consequences still read as if the flaw were open,
  so they say it is done). Nothing open.

- **3.8d `vite`'s critical flaw.** Added 1405/09/27, found by `web audit` in 3.0b's checks, not from
  that task: `vite` 8.3.5, under the panel and the contractors' app, GHSA-p4f5-76q4-ffq7 (a
  development server reachable over the network lets its caller run code). Development tools only
  (ADR 0059): no image ships `vite`, and the development servers listen on this machine only
  (`localhost:5173` and `5174`), so it needs `--host` or a changed config to be reached. In a session
  of its own, by ADR 0059's rule: the smallest step to the fixed release, taken once two weeks have
  passed since it was published. *Done when:* `web audit` is `PASS` again.
  **Built 1405/10/03** at the developer's word («باشه شروع کن»), the entry's own steps being the plan, in a
  worktree of its own (`D:\Yalfan-wt\3.8d`, branch `task/3.8d`) while 11.4l was checked and committed in
  `D:\Yalfan`: the first two tasks run side by side (how, in CLAUDE.md's Workflow).
  **Done 1405/10/03** (ADR 0059 point 1). The advisory covers `>=8.3.0 <8.3.7` (`npm audit --json`); 8.3.7 was
  published 2026-11-09, 8.3.8 2026-11-11, 8.4.0 2026-11-26, 8.4.2 2026-12-08, all past the wait. Both apps ask
  `^8.3.5`, so the lock alone moves: `npm update vite --before=2026-11-12` from `web`, a date before 8.4.0, so
  the patch line's last, 8.3.8, and not the 8.4.2 that `--before=2026-12-10` would have given. Why: a patch
  only fixes, a minor release brings new features with the fix, and the smallest move is ADR 0059's rule.
  The lock: `vite` 8.3.5 to 8.3.8, `rolldown` 1.2.16 to 1.2.19 with its platform bindings (only
  `win32-x64-msvc` installed here; npm: «changed 3 packages»), and new entries for rolldown's `wasm32-wasi`
  binding and its helpers (`@emnapi/core` and `@emnapi/runtime` 2.0.0-beta.2, `@emnapi/wasi-threads` 2.2.0,
  `@napi-rs/wasm-runtime` 1.2.6, `@tybys/wasm-util` 0.10.4), each development and optional, the binding
  `cpu: wasm32`, so installed on no machine we use (Windows here, Linux x64 in CI and the screens' image).
  Checked: both apps' build output, 24 files by SHA-256 before and after, identical (ADR 0059 point 5);
  the lint's rules not compared (point 4), `vite` being no lint plugin; each app's development server
  started from the new `vite` («VITE v8.3.8»), its page and `src/main.tsx` answering 200. Checks:
  `check.ps1 -Only web`, all 8 passed: `web audit` `PASS` (`npm audit`: 0 at every severity), 479 web
  tests, 216 panel, 51 contractor and 126 store screens; .NET and the stack not run, nothing of theirs
  changed and the stack being 11.4l's session's at the same time.
  `reviewer` on sonnet («اجرا کن») found no broken rule: it checked the lock's diff (no other version moved,
  each entry the registry's with its integrity, the new ones development and optional), every version's publish
  date against the cutoff, the advisory's range and `npm audit`, and the docs. Nothing open.

- **3.9 The monthly rebuild (added 1405/09/23, from the routine decided under 3.5).** The commit the
  server runs built again on fresh base images under the tag `<commit>-<yyyymmdd>`
  (`build-images.ps1`) and deployed by `deploy.ps1`, only the changed layers sent, keeping the rule
  that a tag never names a tree other than its own; the server check's `WARN` with the running
  image's age once it is past 40 days; the monthly routine as numbered steps in docs/server.md. How
  each script takes it is for the plan. Why a task of its own: it does not wait for the SMS line, and
  the go-live (3.5) waits for it. *Done when:* the commit the server runs is built again under a dated
  tag, deployed and checked on the server; and the server check says `WARN` with the image's age
  when it is past 40 days.
  **Plan approved 1405/09/23** («شروع کن دیگه», taken before 3.8c, whose wait ran until that night:
  «تسک بعدی رو انجام بده منتظر کار بعدی نباشه»), with 3.9b split from it (old releases' images and
  the disk); `reviewer` on sonnet («اره با سانت اجرا کن»).
  **Done 1405/09/23** (ADR 0008 points 45 to 50). Found while planning: `deploy.ps1` took any tag git
  did not know for a trial build and, with no file for it, built the working tree under its name, so
  a dated tag would have reopened what ADR 0008 point 38 closed (point 46); Docker's own creation
  time stays the first build's when the base images did not change, so a fresh rebuild would look
  old, hence a label (point 47); the server had run `445c46fd71ce` (10.4g) since 1405/09/20, so 10.1
  to 10.5b, 3.8 and 3.8b reached it only with this task's first deploy. Built: `deploy.ps1 -Rebuild`
  (the tag `<commit12>-<yyyymmdd>`, UTC, from a clean tree; not with `-Tag`); a dated tag read as its
  commit, its compose sent with it, and when neither end holds its images refused for an unknown
  hash, another commit than the one checked out, a dirty tree, or another day than today; a deploy
  whose plain tag the server already holds suggests `-Rebuild`; a deploy that ships a file made
  earlier says how old it is (from the review). `build-images.ps1`: the label
  `org.opencontainers.image.created`. `stack-check.ps1`: `Invoke-ReleaseCheck` (the running services'
  images, never `.env`: one tag for all, the API's `ASPNET_VERSION`, the oldest image's age by the
  label or, before 3.9, Docker's time), `WARN` lines (`Add-Warning`) counted as passed and named in
  the last line, `-MaxImageAge` (40); in the local stack, and so in CI, a check that each image
  carries the label. Docs: ADR 0008 points 45 to 50, ADR 0058 point 7, docs/server.md (part 2, the
  monthly rebuild; still to do), CLAUDE.md (the commands), the roadmap (3.9b; 3.8's and 10.5b's
  open points closed by the deploy). Checked: the release check's logic in Windows PowerShell 5.1 on
  eight made-up answers (fresh; past 40 days; `-MaxImageAge 0`; an image from before 3.9, dated by
  Docker's time with nanoseconds; two tags; nothing; a broken line; no runtime); the checks, all 11
  passed with the known warning in `web audit` (3.8c): 1168 .NET tests, 379 web, 204 panel and 51
  contractor screens, 54 stack checks (one new). On the server: `e09c6c4c4e25` deployed over
  `445c46fd71ce`, 23 of 40 blobs lent, 97.9 MiB sent; `-Rebuild` of the same commit as
  `e09c6c4c4e25-20261214`, 34 of 40 lent, the other 6 (the images' configs and indexes) under
  0.1 MiB; back to `e09c6c4c4e25` and forward again with nothing sent, the plain tag suggesting
  `-Rebuild`; a second `-Rebuild` that day found its images and sent nothing; refused before
  anything was sent: a dated unknown hash, another day's tag of HEAD's commit, an older commit's
  dated tag, `-Rebuild` with `-Tag`, `-Rebuild` on a dirty tree. `stack-check.ps1 -Server yalfan`:
  56 of 56, «the server runs e09c6c4c4e25-20261214 (ASP.NET Core 10.0.16), its images built 0 day(s)
  ago», which also answers 3.8's question of the server's runtime; with `-MaxImageAge 0`, eleven
  minutes later (the login burst's block), the same line as `WARN`, 56 of 56 passed «1 with a
  warning», exit 0. `reviewer` on sonnet found no broken rule; its notes: an ordinary deploy that
  reuses an old file is no rebuild, though the docs said every deploy pulls fresh bases (fixed: the
  deploy says the file's age; docs/server.md and point 49 say so); the tag's date is the deploy's
  start, a day early for a build begun before midnight (noted in point 45; the label keeps the exact
  time); an image shown by its ID would fail the one-tag check oddly (left: it fails, never passes).
  Found on the server: `-Rebuild` on a dirty tree offered `-Tag`, which it refuses; its message
  fixed. Left open: the developer's monthly reminder in his phone calendar; 3.9b (done 1405/09/24).

- **3.9b Old releases' images and the disk (split from 3.9 on its plan, 1405/09/23**, approved by
  the developer with the plan: «شروع کن دیگه»). The server keeps every release's images and
  nothing removes them or watches its disk; a monthly rebuild adds most of a release's layers. After
  a deploy that passed, the images of releases older than the last three are removed (a rollback
  reaches back that far), and the server check reads the disk's use, `WARN` past a mark the plan
  names. Why apart: the disk has years of room (58 GB), and 3.9 stays small. *Done when:* a deploy
  leaves three releases' images on the server and the check shows the disk's use.
  **Plan approved 1405/09/24** («بکن»), taken in the session of 3.8c at the developer's word
  («همینجا شروع کن»): a history of releases on the server in the order run, the last three kept,
  the mark at 80% (ADR 0008 points 51 to 55); `reviewer` on sonnet. Built and reviewed; the deploys
  that prove it on the server come after the commit.
  **Done 1405/09/24** (ADR 0008 points 51 to 56). Found while planning: the server (Ubuntu 26.04,
  Docker 29.1.3 on containerd's image store, `tac` and `paste` from uutils) held nine releases'
  images, 1.55 GB, with `/` 12% used and no history of what ran when. Built: in `deploy.ps1`'s start
  script, `keep_releases`: once `docker compose up --wait` passed, the tag goes into
  `/opt/yalfan/releases`, the release replaced first whenever the history does not end with it,
  and the images of every release but its last three tags are removed (`yalfan/api`, `db`, `proxy`
  only, never `-f`), then `docker image prune`; nothing is removed while the history names fewer
  than three; any failure is a `NOTE` and the deploy still passes. In `stack-check.ps1 -Server`,
  `Invoke-DiskCheck`: each filesystem holding `/`, Docker's data and `/opt/yalfan` as `df` counts
  it, with Docker's images and volumes, `WARN` past 80% (`-MaxDiskUse`); then the releases held,
  `WARN` for one older than the history's last three. Docs: ADR 0008 points 51 to 56 and a
  consequence, docs/server.md (deploy, roll back, the disk; "Still to do"), CLAUDE.md, the scripts'
  headers. Checked: `keep_releases` extracted and run against a stand-in for docker on twelve
  histories (no history, two named, three, a rollback, the same tag again, malformed lines, an image
  Docker refuses, `image ls` failing, the history unwritable, a tag not plain, a first deploy, the
  running release missing from the history), all ok in Git Bash (gawk), Ubuntu 24.04 (mawk) and on
  the server (gawk, uutils); `Invoke-DiskCheck` in Windows PowerShell 5.1 on six answers (below the
  mark; past it with an older release held; no history; a line that does not read; ssh failing;
  exactly 80%). Checks: all 11 passed (1168 .NET tests, 379 web, 204 panel and 51 contractor screens,
  54 stack checks); the stack step again after each fix. `reviewer` on sonnet found no broken rule;
  its two notes were taken: the release replaced is written whenever the history does not end with
  it, not only with no history (else a deploy whose line was lost could let the next remove the
  release it left; a twelfth case), and a filesystem's line that does not read fails the check
  rather than leaving one disk unread (`pipefail` in the probe too).
  **Found on the server:** the first deploy (`6162b59054c7`) said «Deployed» and ran nothing: Git's
  `ssh.exe` started from Windows PowerShell cuts a command past about 8191 characters without a word
  (8000 arrived whole, 8300 cut), the start script had grown past it, and the cut
  `echo <base64> | base64 -d | bash` only printed its text. The server ran the release before,
  healthy, with the copy sent and `compose.yml.new` left beside it. Fixed for every script run on the
  server: in base64 on ssh's standard input into a file there (`deploy.ps1`, `stack-check.ps1`,
  `restore.ps1`, `backup-pull.ps1`; point 56); a 20,301-character script with three arguments ran
  whole on the server, its exit code returned, and `backup-pull.ps1` pulled and checked the ten
  backups into a throwaway folder. `reviewer` on sonnet on the fix found no bug; its note on
  `restore.ps1` and `backup-pull.ps1`, still in the old form with short commands, was taken. Then on
  the server: `ddaecbfe84e8`, the history naming two, nothing removed; `-Rebuild`,
  `ddaecbfe84e8-20261214` (6 of 40 blobs sent), the three kept and 24 images of eight older releases
  removed; a rollback to `ddaecbfe84e8` and forward again, both without an upload, the three kept
  and nothing removed. `stack-check.ps1 -Server yalfan`: 58 of 58 passed, the disk 6.4 of 57 GiB
  (12%), Docker's images 1.12 GB, the three releases only. Not a local look: no screen changed.
  Nothing open.
- **3.9c The server check locks out its own machine.** Added 1405/10/02, found at the panel's release:
  `stack-check.ps1 -Server` sends ten wrong codes to `/panel/auth/login` and an eleventh refused, from the
  machine it runs on, so for ten minutes (the sliding window, ADR 0008) a real login from the same IP is
  refused with «برای ورود بیش از اندازه تلاش شد». The developer's own code, sent and delivered, was refused
  two minutes after the check. Today it costs him ten minutes; after the go-live a check run from the
  workshop's connection would shut the office operator out. The proposal, to settle in its plan: the burst
  and the forged `X-Forwarded-For` sent from the server itself, through Caddy on its public name, so only
  the server's own address is counted and no person logs in from it; the check that the API logs this
  machine's address kept with a single wrong code from here, which stays within the limit. *Done when:*
  a login from this machine passes right after `stack-check.ps1 -Server yalfan`, and the burst is still
  refused at the eleventh try.
  **Plan approved 1405/10/03** («بساز»), a third task beside 11.4k and 11.3c at the developer's word («کاری رو
  انجام بده که به اون یکی نشست ارتباطی نداشته باشه»), in a worktree (`D:\Yalfan-wt\3.9c`, branch `task/3.9c`);
  its files are none of theirs.
  **Done 1405/10/03** (ADR 0008 points 57 to 60). One thing decided against the proposal above: the burst goes
  from the proxy's container straight to the API under a made-up client address (198.18.0.0/16, drawn at every
  run), not from the server's own address through Caddy, because that one would be spent for a second run within
  ten minutes, as this machine's was. Built, in `scripts/stack-check.ps1` alone: `Invoke-InsideLogins` (the
  tries from inside, in one command); the burst from inside and the try under another client on both stacks; the
  burst from outside, with the 429's code and `Retry-After`, kept on this machine's stack only; on the server one
  wrong code from here after the burst, with a forged `X-Forwarded-For`, which must get the wrong-code answer and
  be logged with this machine's address. `Get-LoginAddresses` reads the log for both stacks.
  - Found on the way: the server check still looked in the log for «wrong login code was sent from», words that 10.2
    changed (ADR 0046), and passed on the burst's 429 lines alone; one wrong code would never have been found. The
    words are put right, and the stack check here now looks for its own try in the log the same way, so a change
    of them fails on a push rather than going unseen.
  - Found on the way: the check asked for this machine's address to be the only one logged, so with the words put
    right an operator's typing mistake in the ten minutes before would have failed it. The address is now
    looked for among those logged, in the last minute.
  - The image's `wget` prints only the status line of a refusal, so on the server the 429's body and
    `Retry-After` are not seen; the stack check here sees them, on images built from the same source.
  Checked: the server's part in Windows PowerShell 5.1 on eight made-up answers (good; the operator's mistake
  beside it; the burst's lines beside it; the gateway logged; the forged address logged; this connection spent;
  nothing logged; no answer), each as it should be. Checks, on `main` with 11.4k in it: `check.ps1` `dotnet` 3 of 3
  (1312 tests, one skipped, 11.4k's) and `web` 8 of 8 (479 tests, 216 panel, 51 contractor and 126 store screens),
  `stack-check.ps1` 95 of 95, four of them new.
  `stack-check.ps1 -Server yalfan` twice, the second started as the first ended: every login line `ok` both
  times, so neither the machine nor a second run is refused; 64 of 66, the two that failed being the photos'
  backup (11.4e, 11.4l), which waits for the next release and a backup by hand; the same once more after the review.
  `reviewer` on opus («بکن») found no blocker and five things, all taken: each run also spent one of this
  connection's five code requests at both doors, so on the server a renewal with no cookie is asked instead
  (point 58); the images here are not the server's own, and what a monthly rebuild leaves unseen is said (point
  60); a claim about other visitors' wrong codes that the stale words contradicted, put right; the log read whole
  on this machine's stack, whose clock may lag; and its lines picked there with the server's own words.
  Docs: ADR 0008, docs/server.md (the check's step; its warning about the lock gone).
- **3.9d CI's stack check misreads the images' time.** Added 1405/10/03, found after 11.4k's push: every CI run
  since 3.9's push (1405/09/23), seven in a row, failed its `stack` job on one check alone, «each image carries the
  time it was built (org.opencontainers.image.created)» (`scripts/stack-check.ps1`, after the images are built),
  though the labels it printed hold the time (`"org.opencontainers.image.created":"2026-12-24T00:39:45Z"`); the
  `dotnet` and `web` jobs and the stack's other checks passed. Locally the same check passes. The likely cause:
  CI runs the script in PowerShell 7 (`shell: pwsh`), whose `ConvertFrom-Json` turns a string that looks like a
  date into a `DateTime`; passed on to `ConvertFrom-ImageTime([string]$Text)` it becomes `12/24/2026 00:39:45`,
  which its pattern refuses, so no image counts. Windows PowerShell 5.1, which runs `check.ps1` here, keeps the
  string (seen 1405/10/03); PowerShell 7 is not installed here, so its side is not seen yet. Not on the server:
  the server check reads the images' age with Docker's own format, not through JSON. To settle in its plan: the
  cause confirmed under PowerShell 7 (its Docker image, or CI's log), and a reading of the label that both
  PowerShells give alike (the label taken from the JSON's text, or `ConvertFrom-Json -DateKind String` where it
  exists), with the same check run under both. *Done when:* CI's `stack` job is green again, and the check still
  fails an image with no label.
  **Plan approved 1405/10/03** («بله انجام بده»), the review on sonnet with it. **Done 1405/10/03** (ADR 0008 point 47).
  - The cause confirmed: the script's own functions, cut from it, on the four images built here: PowerShell 5.1 saw
    a `String` and counted 4 of 4; PowerShell 7.6.10 (in `mcr.microsoft.com/dotnet/sdk:10.0`, already on this machine)
    saw a `DateTime`, `12/23/2026 17:00:06`, and counted 0 of 4. CI's last log: 95 of 96, this check the one failed.
  - The fix, in `scripts/stack-check.ps1` alone: the label asked of Docker by its name,
    ``{{index .Config.Labels `org.opencontainers.image.created`}}``, one image at a time, as the server check reads
    it. JSON was there only because Windows PowerShell mangles double quotes; the template's own backticks need
    none. Not `ConvertFrom-Json -DateKind String`: 5.1 does not have it, so there would be two paths. A failure now
    names the image and what it had, where it printed every label of every image.
  - Checked: the block itself, cut from the script, in both PowerShells: the four images pass; with `postgres:18`, no
    label, in place of one it fails, `postgres:18 has ''`; an image that is not there fails by its name. In 7 Docker's
    answers were those recorded here, given back by a stand-in, so docker and PowerShell 7 together are CI's to show.
    No other script reads a time out of JSON (`ConvertFrom-Json` is left in `check.ps1`, for npm's audit and the lock
    file, and here for the app manifest's icons). `check.ps1 -Only stack`: 95 of 95, in PowerShell 5.1; .NET and web not
    run, nothing of theirs changed.
  - `reviewer` on sonnet found no blocker and two small things:
    - «The `dotnet` and `web` jobs passed», said above when the task was added, is wrong of one run of the seven: the
      first, 49388105571 (3.9's push), failed its `dotnet` job too, on one test, and nobody saw it behind the red
      `stack`. What it was is 3.9e, added.
    - A label written as a time but with no such date (month 13) makes `ConvertFrom-ImageTime` throw, so the run stops
      red without this check's own line. Left so: `build-images.ps1` writes the label from the clock.
  - CI after the push (run 51578789287, commit `9328d37`): `stack` 96 of 96, this check `ok` in PowerShell 7 with the
    real docker; `dotnet` and `web` green: the first green run since 1405/09/21. Nothing open.
- **3.9e A ledger test red now and then.** Added 1405/10/03, found in 3.9d's review: CI run 49388105571
  (1405/09/23) failed `LedgerTests.Of_two_reversals_of_one_entry_at_the_same_moment_only_one_is_saved`, a refused
  reversal answered `ledger.entry_reversed` where the test expects `ledger.account_changed`. The money was right:
  one reversal saved, the others refused. The cause, read in the code, not made to happen: `ReverseEntry` asks the
  account's revision and then whether the entry is reversed, in two queries, and another reversal saved between
  the two gets the second answer. To settle in its plan: the test taking either code, since both are true, or the
  handler giving one. *Done when:* the test passes whichever moment the other save lands in.
  **Plan approved 1405/10/03** («بله انجام بده»), the review on opus with it, because the code holds money: the handler
  giving one code, not the test taking either. Why: the panel loads the account again only on
  `ledger.account_changed` (`TakeBackDialog.tsx`), so on the other code the manager was told the entry is reversed
  over a page still showing it as standing; a test taking both would have hidden that. **Done 1405/10/03** (ADR 0039
  point 13).
  - The cause made to happen first: a new test,
    `A_reversal_is_told_the_account_changed_whichever_moment_another_is_saved_in`, saves another reversal before each
    database command of the request in turn, from the first to its INSERT, each in an account of its own. On the old
    code one moment of the seven failed, the one before «is it reversed?», with CI's own two codes. The moment is
    chosen by an EF command interceptor (`CommandMoment`, in the tests alone), on a second host whose requests only
    are watched.
  - The fix, in `ReverseEntry.cs` alone: the two questions swapped. A reversal and its number are one row, so a
    reversal seen by the first question has moved the revision the second reads. `ledger.entry_reversed` is left for
    a page that showed the entry reversed already, and for a reversal itself. No rule, guard, route or contract
    changed; the price is one more query for a stale page.
  - The same flaw looked for in the other writes and not found: a payment, a deduction and a credit ask one question
    of the account's entries, a settlement reads its work orders and their revisions in one query, and a delivery's
    correction already answers `ledger.entry_reversed` as its work order changed.
  - Checked: the ledger's tests, 78 of 78; `check.ps1 -Only dotnet`: format, build, 1,313 tests, 1,312 passed and 1
    skipped (11.4k's Linux test). Web and the stack not run, nothing of theirs changed.
  - `reviewer` on opus: no findings. A limit it named: the moment between the INSERT and its COMMIT is reached only by
    the older test, which sends four at once, by luck of timing.
- **3.9f An audit test red now and then.** Added 1405/10/03, seen in 3.10's last run and not in the one after it:
  `AuditTests.Adding_a_user_records_who_did_it_when_and_the_new_values` found an audit row with no trace id. The
  likely cause, read in the code and not made to happen: the tests start many hosts of the API in one process, and
  one that stops closes Serilog's shared logger (`Log.CloseAndFlushAsync`, `Program.cs`), so the others log nothing
  for a moment and ASP.NET Core starts no activity for a request nobody listens to. The server runs one host, so
  its audit is not touched if that is the cause. To settle in its plan: the cause made to happen first, then each
  host's logger its own (`preserveStaticLogger`) or a listener that always wants the trace id. *Done when:* the test
  passes while other hosts stop beside it. In 11.5b one .NET test was red once and green in the seven full runs
  after it; its name was not kept, so whether it was this one is not known.
  **Its plan** (1405/10/03: «اره انجامش بده») came with the cause made to happen. **Done 1405/10/03** (ADR 0011,
  "Logging is Serilog"), in the worktree `D:\Yalfan-wt\3.9f`.
  - The cause, a little worse than was read: a logger is taken from the shared one as it is made, so a host that
    started while another closed it had none for its whole life, not for a moment. Closed after the start, nothing
    happens. Every audit row of that host has no trace id; only this one test looks at it.
  - `Program.cs` with `preserveStaticLogger`, its commands logging through the host's own logger and the app
    disposed at the end, which writes out that logger's last lines; the request lines given the same logger.
  - The test, `An_api_that_starts_while_another_stops_records_the_trace_id_its_log_line_carries`, closes the shared
    logger at that moment and holds ADR 0013's promise too: the audit's trace id is the one on the request's log
    line. Red without either half of the change.
  - `check-photos` prints what it did before, which `restore.ps1` and `stack-check.ps1` need of the commands; a
    failed start now says «The API stopped because of an unexpected error» too, a line lost until now.
  - The checks: .NET 1,367 passed and 1 skipped (the Linux test), web 507, screens 254, 51 and 145, the stack 102.
    Its three parts run at once from three checkouts took under four minutes; the browser tests of 2.12d stayed green.
    Again on top of 11.5d, before the merge: .NET 1,384 passed and 1 skipped, the stack 102; web is 11.5d's own, unchanged.
  - `reviewer` on opus (the audit): no findings; one sentence of the ADR made clearer. A limit it named: were the
    change ever undone, the test could still pass by luck if another host started in that same instant.
- **3.10 The developer's personal site behind Yalfan's proxy.** Added 1405/10/03 by the developer: his personal
  site, another project, goes on this server, not the one it was first planned for, and alone («فقط میخام که
  الان سایت شخصی رو بفرستم بالا»), without Yalfan's unreleased tasks. Yalfan's part is one door (ADR 0078): the
  site's names in `PERSONAL_HOSTS`, handed by Caddy to that project's gateway on a network of their own.
  *Done when:* the stack check, with a stand-in for that gateway, shows a visit reaching it with the visitor's own
  address, nothing of Yalfan's reached from there, and the panel's calls going to Yalfan's API alone.
  **Approved 1405/10/03** (the plan with its order, «بله»; then «شروع کن», the review on opus with it). **Done
  1405/10/03** (ADR 0078), in `D:\Yalfan-wt\3.10`.
  - Built: Caddy's fourth site and the network `personal-front` (`deploy/proxy`, `deploy/compose.yml`,
    `deploy/.env.example`); the proxy's names `yalfan-api` and `yalfan-store`; `Invoke-PersonalSiteChecks`,
    `Test-ProxyNames` and the server check's part in `scripts/stack-check.ps1`; the runbook's section in
    docs/server.md.
  - Agreed directly between the two projects' sessions, at the developer's word, so that he carries no messages:
    the contract (one gateway, its name, port and subnet), and each says before it touches the server.
  - Found while building: **a panel login reached a neighbour's container named `api` while Yalfan's API was
    stopped**, as in every deploy; closed by names of Yalfan's alone, and tried again on the server's release: 502.
    An internal network still reaches the server's own ports (found by the other session): isolated. The check
    written for that was itself wrong at first, taking the proxy, which then holds the first address, for the
    server; put right and seen to fail on a network that is not isolated.
  - `reviewer` on opus: no way through to Yalfan's API, data or login counting; seven findings, all taken (ADR
    0078, Review).
  - Checked: `check.ps1` green, 12 checks, its stack 102 of 102; the same change on `679bf371741f`, the release the
    server runs, 80 of 80 by that release's own check. In the last run on `main`'s newest commit one .NET test failed,
    `AuditTests`' first, and passed in the next run of all 1,313 and alone; nothing of .NET changed here; 3.9f, added.
    Not checked: PowerShell 7, which CI runs, and the server.

- **3.10b The personal site on the server.** Split from 3.10, since each step waits for the developer's yes and
  for the other project's release: 3.10 alone on the release the server runs (`679bf371741f`), deployed; then
  that project's own stack in `/opt/personalsite` (its folder is his sudo step); then `PERSONAL_HOSTS`, once the
  DNS of both domains answers. *Done when:* the site opens at its name with a trusted certificate, and the server
  check passes as before. **Done 1405/10/03**, each step with
  the developer's yes.
  - **The door:** `51bf67484e27` deployed, the commit `51bf674` of the branch `release/personal-site`: 106 MiB sent,
    62 seconds in all, no migration. On the server's Docker 29.1.3 `yalfan_personal-front` holds the proxy and the
    site's gateway alone, and the server has no address on it.
  - **The site:** v0.2.0 of its own project, deployed by its own session; four containers, about 150 MB of memory.
    Its nightly backup runs at 03:45, after Yalfan's 03:00.
  - **The names:** both domains' records set by the developer at ParsPack. For a while Cloudflare got no answer while
    Google did, so `PERSONAL_HOSTS` waited until both answered for all four names, names nobody had asked before
    among them (those come from the domain's own servers, not a cache). Tried with `caddy validate` on the server
    first; the proxy made again in 6 seconds, four certificates at the first try.
  - Checked: `stack-check.ps1 -Server yalfan` 78 of 80, the site's names now among them; the two failures are those
    of before 3.10 (the photos' backup, 11.4e, not released yet). From outside, the panel's and the app's paths on
    the site's name lead nowhere, and the site's pages open in Chrome at desktop and phone width. The other session
    saw its login limit count two visitors apart, a claimed address ignored.
  - Known, of the site's: `curl` on its front page gets a 404, a page for the terminal it has not built yet.
- **3.10c One deploy at a time.** Asked by the developer 1405/10/03 («از هم باخبر باشن که اشتباهی این کار رو
  نکنن»), put after the site itself the same day: a turn that both projects' deploys take on the server, so a
  second one stops and says who is at work, and a log both write there. Until then the two projects' sessions
  tell each other (docs/server.md, part 2). *Done when:* a deploy started while the other runs is refused.
  **Its plan** came on 1405/10/04, when the developer asked for a task that does not overlap with the other session's, 2.12e («بکن شروع کن», with nothing to go to the server for now). **Done 1405/10/04**
  (ADR 0086), Yalfan's half, in the worktree `D:\Yalfan-wt\3.10c`.
  - **The turn** is a lock the kernel holds for the process that changes the server (`deploy/server-turn.sh`, put by
    `deploy.ps1` before what it runs there), so a deploy cut off never leaves the server taken. In the home of
    `yalfan`, so no root step.
  - **The second one** is refused with the first's name and since when, before its upload and again after it; refused
    after it, the file stays, and another is sent only if the release that lends the rest has changed.
  - **The log**, `~/server-turn/log`, has a line for each start and each end; one that was cut off is written by the next.
  - Found in the plan and closed with it: two of Yalfan's own deploys could swap their compose files, since it was
    copied before anything else. It travels inside the start script now, written with the turn held.
  - Changed beside it: a copy left on the server by a deploy given up on is removed once a day old, not at once, so
    a deploy still sending or just refused does not lose its file.
  - **The contract went to the site's session** the same day. It fits its `deploy.sh`; two things it said are in the
    ADR (a child keeps the turn; its half counts only once a release with it runs there). It built its half
    the same day with the developer's yes there, tried against this one; not released.
  - Tested: four new checks in the stack check, so in CI too; seven faults put into copies of the code, each turning at
    least one red; and the whole `deploy.ps1` over real ssh to a throwaway container, refused before the copy, refused
    after 288 MiB, then passed without sending them again.
  - The checks: .NET 1,384 passed and 1 skipped (the Linux test), web 518, screens 260, 51 and 150, the stack 106.
  - `reviewer` on sonnet (named in the plan, the developer agreeing; no money, access or login): two findings, both
    fixed. A deploy ended by a signal was logged as done, since bash runs its last trap with the code of the last
    command; and "not sent again" had an exception it did not say.

- **3.5b The how-to, the day's work.** Split from 3.5 on 1405/10/05, when the developer asked for a new task with no release
  that night: Phase 6 waited for the workshop's answers in another session, and the how-to needs nothing from outside,
  is needed for the go-live, and is what the panel's assistant (3.11) answers from. *Done when:* the jobs of the day's work
  have a short piece each in the panel, in the buttons' own words, and each done step by step from its text works.
  **Its plan** offered the old paper orders' rules (3.4) as the first piece; the developer: «با سفارش های قدیمی کاری نداریم
  تماااام», so nothing in it speaks of them. **Done 1405/10/05** (ADR 0091), in the worktree `D:\Yalfan-wt\3.5b`. No API,
  database, package or server change.
  - **«راهنما», last in the menu**, for every staff role: fourteen jobs under «سفارش», «کار کنتراتی‌ها» and «حساب و پول», each a
    question; a piece has two to five steps, a button to the page they start on, «اگر اشتباه شد», what is good to know, and
    the pieces near it. The three only the owner and the manager may do say whom to ask.
  - **A button's name is read from the screens' words**, so one given another name has it here too; a test refuses a name
    written by hand. A step added to a screen is not seen by any test: docs/design/UI.md and CLAUDE.md ask for it.
  - **The search takes a question as people say it**, in the page, with no request to the API.
  - Found while writing: the first text said the printed statement holds the whole account, when it starts at his last
    settlement; and «پول پیمانکارو چجوری بدم» found the piece on giving work, since the pieces on money never said
    «پیمانکار». Both put right, the second kept by a test.
  - Tried by its own text on a throwaway database, in the running panel: 24 jobs and ways back, the operator's as an operator
    and the managers' as an owner, all as written, a delivery from a closed order and a payment with no IBAN among them.
  - **`reviewer` on sonnet** (ADR 0091, "Review") found one wrong way: a delivery typed wrong was looked for where its counts
    could be recorded, and paid, a second time. The first walk had passed over it, since every piece of its work order was
    back. Put right with five smaller ones, and walked again both ways. Seen and left: the hint in the panel's own
    «برگشت زدن» box says not to take back money really sent, which reads as forbidding the repair of a mistyped amount.
  - `check.ps1`: .NET 1,414 passed, 1 skipped; the frontends' 577; the panel's browser run 284, with six new pictures and 53
    taken again for the one more item in the menu; the contractors' app 51, the store 172; the stack 115.

- **3.11 The panel's assistant: how do I do this?** Asked by the developer and agreed 1405/10/04: a place in the panel
  where the manager or the operator asks «کیف رو چجوری اضافه کنم؟» and gets the steps, with a link that opens the page
  itself. After 3.5's how-to, which it answers from, and near the go-live, because the screens still change. Decided:
  - **First of the three**, because it touches no money and sends none of the workshop's records out.
  - **It answers only from the how-to**, and says it does not know when the answer is not there, because a made-up step
    misleads an operator who is not technical.
  - **A ready answer first, the model second**: the how-to is searched in our own database and a piece that answers is
    shown as it is, because that costs nothing and works with the service down. Only what is left goes to the model.
  - **RAG: the model gets the two or three pieces found, not the whole how-to.** **Changed the same day:** first written
    as "the whole how-to with each question, no RAG", for simplicity and with no monthly cost worked out; the developer
    asked for the cost, and it was several times higher. The search is built for the ready answers anyway, and the store
    (11.8) then takes a part already tried. The price of it: a search can miss the right piece, so the real questions
    below test the search too.
  - **What it costs a month, an estimate** (1405/10/04): 20 questions a day (520 a month), all sent to the model, 2,500
    tokens in and 1,000 out, a dollar at 290,000 Toman: about 77,000 Toman with a cheap model ($0.06 in and $0.36 out per
    million tokens) and about 200,000 with a middle one ($0.29 and $0.59). The whole how-to, taken as 20,000 tokens, would
    be about 235,000 and 960,000. The prices are AvalAI's list, a reseller, and stand for the size of the cost, not for a
    choice of service; they move with the dollar.
  - **A model we can keep using from Iran**, because the server is there (docs/server.md) and Iran is on none of the
    supported lists of Claude, OpenAI and Gemini (looked up 1405/10/04); a reseller of theirs can be cut off any day,
    and the server (4 GB, no graphics card) cannot run a useful model itself. The proposal: an open-weight model on an
    Iranian service.
  - **Behind an interface of our own** (docs/ARCHITECTURE.md, section 11), so the model is changed in one place and the
    store uses the same part.
  - **The panel never waits on it**: with the service down, only the assistant says so.

  To settle in its plan: **first, where a service runs its models**, asked of it before it is chosen, because one that
  passes them on from abroad can be cut off like the resellers above (AvalAI's price page, as far as it was read, does
  not say); its price, with the cost above worked out again, and how good its Persian is, tried on about twenty real
  questions before anything is built; whether the search goes by words, which PostgreSQL does itself, or by meaning, whose
  vectors (embeddings) need a service too; who may use it; whether the questions are kept, to see what the how-to lacks;
  the monthly ceiling (200,000 Toman proposed, not yet agreed; past it the ready answers still work); what the screen
  says about not typing names and amounts. From then on a task that changes a screen changes its piece of the how-to
  too. *Done when:* the operator's real questions get the right steps, one whose
  answer is not in the how-to gets «نمی‌دانم», and the panel works as before with the service off.
  **Done 1405/10/06** (ADR 0092), built before the services were tried, at the developer's word; the trial and the key are 3.11c.
  - **Under the how-to's box, «بپرس»**: the search answers first; what it misses goes to a model by the button alone. The answer
    is the model's sentence, the first piece with its steps from the how-to, and up to two more as links; «نمی‌دانم» when no
    piece answers. An answer is kept on the way back from a piece, so it is paid for once.
  - **The estimate above was wrong**: the how-to is about 6,000 tokens, not 20,000, so all of it goes with each question and
    no search, embeddings or `pgvector` is built. A month at 520 questions: about 46,000 Toman with ParsinX's Gemma, 62,000 with
    its Qwen4, 310,000 with Hibana's gpt-oss-20b.
  - **New**: the module `Assistant`; `GET /panel/assistant` and `POST /panel/assistant/questions`, every staff role; the table
    `assistant_questions`, 90 days without who asked, outside the audit; four optional settings `ASSISTANT_*`; the command
    `try-assistant` with `scripts/assistant-trial.ps1` and its 25 questions; the how-to's copy for the API, written by a test.
  - **Two pieces of the how-to**: a new model with its rates, and a new contractor, since «کیف رو چجوری اضافه کنم؟» had none.
  - Found on the way: `how-to.fa.json` was taken for a translation because of its `.fa.` and left out of the API's assembly, which
    a test caught (`WithCulture="false"`); and the sample question of the pictures named a person under a line that asks for
    no names, so it was changed.
  - Tried in the running panel on a throwaway database with a stand-in service: both pieces step by step from their text, the
    asking, «نمی‌دانم», an empty wallet and a service that is down.
  - `check.ps1`: .NET 1,594 passed, 1 skipped; the frontends' 607; the panel's browser run 318, with four new pictures and two
    taken again for the two more pieces; the contractors' app 51, the store 172; the stack 115. One picture of the
    storeroom, `stock-take-back`, differed by 8 pixels when the .NET tests ran beside it; it does the same on the code before this
    task when many browsers run at once (10 of 20, then 20 of 20), so it is the test's own weakness, left as it is.
  - **`reviewer` on opus** (ADR 0092, "Checked"): no leak, no way in for a contractor, no false sentence in the new pieces. Eight
    findings, all taken; the ones that mattered most: a reply in an odd shape threw after it was paid for and was not counted,
    and the questions stay in the encrypted backups past their 90 days, now said plainly.

## Phase 6 — Stock and materials

- **6.1 Materials and units.** Material, unit, category, minimum level. *Done when:* CRUD and search work.
  **Its plan** (1405/10/05): the phase's smaller shape, approved with «اره توی همین سشن شروعشون کن»; the category left out
  (ADR 0004 point 1).
  **Done 1405/10/05** (ADR 0004). A table of its own, `materials`, a route group and three screens; nothing that was there changed.
  - **«انبار» in the menu**: the list, searched by part of the name from either keyboard; a form for new ones that stays open for the
    next; and a material's page, where the name, the unit, the low level and the switch are changed where they stand.
  - **Six units fixed in the code**, each with how finely it is divided. They come from what he named, not from the
    workshop's paper; the invoices' photos are to put them right.
  - `InlineName` takes `inputMode`, so a phone shows its number keys for the low level.
  - Reviewed by `reviewer` on sonnet (no money, access or login in it): two blockers, a should-fix and five smaller, all
    taken or answered. The two were one mistake, a box that dropped what it did not understand: «1,000» pieces was saved as 1, and
    «بیست» as an empty box, which took the warning off. Nothing is dropped now; what is no number is refused with a sentence.
    «زیپ نمرهٔ 5» and «زیپ نمرهٔ ۵» were two materials, since `PersianText` leaves digits as typed: a material's name keeps them in
    Persian. A unit the level is too fine for says so by name, and its sentence goes when the level is put right.
    Left, with the reason: two people saving one new name in the same moment, where the second gets a general error, as for
    stages and fabrics (the index holds); no list of units in the database, since only the code writes there and a new
    unit would need a migration; and a level typed as a unit is pressed stays in its box to be sent again, nothing wrong saved.
  - Tried by hand on a running copy, with the API's own answers: each of the above, and one name typed from two keyboards.
  - `check.ps1`: .NET 1,458 passed, 1 skipped; the frontends' 586; the panel's browser run 293, with six new pictures and 56
    taken again for the one more item in the menu, compared with the old ones outside it: nothing else moved; the contractors'
    app 51, the store 172; the stack 115.
- **6.2 Stock ledger.** `StockMovement`, warehouses, calculated on-hand, reversal only. ADR 0004.
  *Done when:* stock can never go negative without an explicit, audited override.
  **Its plan** (1405/10/05): «خریدیم» and «شمردیم» and nothing typed for what was used; accepted with «انجام بده», its two proposals
  with it (one storehouse, every staff role takes a mistake back), and split into this, the ledger and its API, and 6.2b, the screens.
  **Done 1405/10/05** (ADR 0004 points 13 to 28).
  - A table of its own, `stock_movements`, never changed or deleted, and the stock worked out from it in one place in the Domain: the
    last count and what was bought since. It cannot go below zero, since no row takes from it, so there is no override.
  - Four routes under a material (`stock`, `purchases`, `counts`, a row's `reversal`) and `/panel/inventory/low`; the list's rows have
    what there is of each. A material's unit is kept while a row stands in it: the one thing that was there and changed.
  - The three cases that would have spoiled the number, each with its test: a purchase written late that a count has in it already; a
    purchase taken back after a count; a unit changed under 50 metres, also at the very moment a row is being saved.
  - The guards were each taken out once and their tests went red: the row's lock on its material, the unit asked of the page, and the
    answers to two saves at one moment.
  - Reviewed by `reviewer` on sonnet (no money, access or login in it): no blocker, five points, all taken or answered. One real:
    a purchase of the count's own day put right after the count raises the stock (ADR 0004 point 17), left to the plan of 6.2b, which
    asks the operator, since no screen writes a row before it. Said in the ADR: a switched-off material still takes rows. The order
    of the rest of Phase 6 is worded as read from his wish, not as his decision; who takes a row back was asked in the plan.
  - `check.ps1`: .NET 1,513 passed, 1 skipped; the frontends' 586; the panel's browser run 293, the contractors' app 51, the store
    172, no picture changed; the stack 115, the new table in its backup and restore.
- **6.2b The stock's screens.** Split from 6.2 in its plan (1405/10/05), so each diff and each review stays small. On a material's
  page «خریدیم» and «شمردیم», what there is with the day it was counted, and the rows, each count with what was used until it and a
  wrong row taken back with why; a purchase's form shows the stock before and after it (ADR 0004 point 17). The amounts in the list.
  **To be settled in its plan:** a purchase of the last count's own day written after it, a corrected one above all, raises a stock
  that has it already; the proposal is one question on that day alone, kept on the row (ADR 0004 point 17).
  «رو به اتمام» on the home page. The codes of ADR 0004 worded, `inventory.unit_in_use` on the page's units too. The how-to's piece on
  the storeroom (ADR 0091), not written with 6.1 because the page gets its main buttons here. *Done when:* the operator counts a
  material, buys more of it and takes a mistake back without help.
  **Its plan** (1405/10/06): the page's two forms, the question on the count's own day, «رو به اتمام» on the home page, three pieces of
  the how-to; accepted with «اره درسته انجام بده», and after it no more of the storeroom for now.
  **Done 1405/10/06** (ADR 0004 points 17 and 29 to 37).
  - A material's page opens on what there is and the day it was counted, with «خریدیم» and «شمردیم» under it. Each form says what
    there is now and what there will be, so a zero too many is seen before it is saved; a count says what was used, or that more
    was found than there should be. Under them every row, a wrong one taken back with why, and the dialog says what that leaves.
  - **The question**: «وقتی می‌شمردید، این خرید روی قفسه بود؟», for a purchase of the last count's own day alone, with nothing chosen
    beforehand. A column, `on_shelf_at_count`, its check and the table's guard changed by the migration `StockPurchaseOnShelf`.
  - The list says what there is of each and when it was counted; «جنس‌های رو به اتمام» stands on the home page, for every staff role.
  - The how-to's storeroom: buying, counting, and putting a mistake right. The same day he told the session of
    11.4n that more pieces are not worth much work; these three were in the approved plan and stay.
  - Reviewed by `reviewer` on sonnet (no money, access or login in it): one blocker, two should-fix, all taken. The blocker: with
    two counts in one day, an answer about the second moved to the first once the second was taken back, and the purchase was lost
    from the stock; the answer is now only ever about the count that stood when it was given. The random test of the reckoning had
    compared the code with itself; it works the stock out on its own now, and it and a test of the very case go red with the old
    rule put back. The others: the row kept saying «در شمارش همان روز هست» after that count was taken back; and 50 typed in metres
    stayed in the box when someone else made the unit rolls, one more press away from 50 rolls, so the box is empty then.
  - Tried on a running copy with a database of its own, in Chrome: 500 typed for 50, counted at 120, taken back and written again stays
    120; a page left open while someone else counts is refused and shows the new number; an empty shelf is zero.
  - `check.ps1`: .NET 1,523 passed, 1 skipped; the frontends' 598; the panel's browser run 308, with eight new pictures and nine
    taken again (the home page, the menu over it, the list, a material, the how-to); the contractors' app 51, the store 172; the
    stack 115. The .NET and stack parts were run again by themselves: the machine had slept during the first, and another
    session's run at the same moment had left a half-made folder in the second's volume.
  - Not checked: the workshop's own operator doing it without help, which is the *done when*'s real test, and comes with the
    release.

## Phase 7 — Cash, cheques, expenses

- **7.1 Cash and bank accounts.** Accounts, transfers between them; every payment names its account. *Done when:* account balances
  are calculated from entries.
  **Its plan** (1405/10/06): chosen by the assistant, asked for a task that does not touch 3.11's files, and accepted with four answers
  (ADR 0093, Context). Split into this, the ledger and its API, and 7.1b, the screens and the contractors' payments, because the
  payment's form has to change with its API and the panel's files were 3.11's at the time.
  **Done 1405/10/06** (ADR 0093), in a worktree beside 3.11.
  - Two tables, `money_accounts` and `money_movements`; what is in an account is its rows added up and is stored nowhere. An
    opening balance, money in, money out, and transfers, each a row in both accounts, written and taken back together.
  - Eleven routes under `/panel/money-accounts`, for the owner and the manager alone, reading too. Nothing that was there changed: the
    contract has only new routes, and a contractor's payment is recorded as before.
  - Decided by the assistant and told to the developer: an account below zero is shown and not refused; no account or card number is
    asked; a row's day is at most 30 days back; a wrong opening balance can be taken back and written again (he kept it: «بمونه»).
  - The lock on both accounts was taken out of its order once, in a copy, and the test of transfers the opposite ways went red with the
    server's 500: the database had broken one off.
  - Reviewed by `reviewer` on opus (it is money): no blocker, four should-fix, five smaller, all taken. The one that mattered: a write
    answered the account's newest number, so a row saved by someone else in that moment was covered by a revision the page had never
    seen, and could be typed once more by hand. It answers its own row's number now, and each row carries its number. The day an account
    was added was kept by the code alone; the database keeps it now. The race, the taking back from either page, and a row landing at
    any moment of another have tests; that answer and the opening balance's rule were each undone in a copy, and their tests went red.
  - Checks, after the review's changes: .NET 1,571 passed, 1 skipped (it runs on Linux only), run in parallel parts; the frontends' 600;
    the panel's browser run 308, the contractors' app 51, the store 172, no picture changed; the stack 115. All of it again on top of 3.11,
    before the merge: .NET 1,637, the frontends' 607, the panel 318, the other two and the stack the same.
  - Not checked: a screen, since there is none yet, and the workshop's real accounts.

- **7.1b The accounts' screens, and every payment names its account.** Split from 7.1 in its plan (1405/10/06): the payment's form and its API
  change together, and the panel's files were 3.11's until it was done, the same day. The accounts' page for the owner and the
  manager; a contractor's payment asks the account it left, by its name alone for the operator, and is a row of it, taken back
  with it. To settle in its plan: whether the workshop's money is apart from the owner's; two payments from one account at one
  moment; which account the payments recorded before it left. *Done when:* a contractor's payment lowers its account by itself, and
  its reversal raises it again. Until then no account is filled, or those payments would be in it twice.
  **Its plan** (1405/10/06): split again into this, the screens over the API that 7.1 made, and 7.1c, the payments, which change the
  database and the form used every week and are a review of their own; its *done when* went with 7.1c. The developer's one answer:
  the contractors are paid from an account apart («از حساب جدا»; ADR 0093, Context).
  **Done 1405/10/06** (ADR 0093 points 16 to 24), the panel alone: no route, no table and no contract changed.
  - «بانک و صندوق» in the menu, for the owner and the manager: every account with what is in it and what is in all of them; a new one,
    whose balance is asked and may be 0; and an account's page: «ثبت پول», which asks first what happened (money came, went, or went to
    another of the workshop's accounts), every row with a wrong one taken back with why, and its kind and opening balance last.
  - An account below zero says so beside its figure and why that usually is; a payment that would take it there is told before it is saved.
  - Found by the browser's tests, run five times over, and put right in the page: after a save whose rows could not be read again, the old
    rows passed for new ones, so the same money would have been typed once more; an older row's dialog, refused, could close without a
    word (one run in three); and the focus after a wrong opening balance fell nowhere, its button being drawn a moment later.
  - No piece of the how-to, by the decision of the same day (3.5c).
  - Walked in Chrome against the real API with a database of its own: an account added, money out, a transfer, the transfer and the
    opening balance taken back and the balance written again, each sum right.
  - Reviewed by `reviewer` on opus (money and access): no blocker, three should-fix, three small, all taken, each with a test that goes
    red with its fix undone in a copy. The ones that mattered: after a save whose rows could not be read, a second, different row was
    refused and its form closed without a word, so it was lost (nothing more is recorded now until the rows are read); a transfer dated
    before one of its accounts was added was said to be counted already, which is true of that account alone (the older one is still
    to be written, and the page says where); with the line down the list and an account showed the figures of their last visit as
    today's. The small ones: no hint about the workshop's own money when the other account is switched off; a page left mid-save had
    the next page's address cleared; an account was read twice as it opened.
  - `check.ps1`: .NET 1,637 passed, 1 skipped (it runs on Linux only), before the review, which changed nothing of it; after it, the
    frontends' 621; the panel's browser run 347, with 14 new pictures and 65 taken again (the menu has one item more); the contractors'
    app 51, the store 172; the stack 115.
  - Not checked: the workshop's real accounts, which wait for 7.1c.

- **7.1c Every payment names its account.** Split from 7.1b in its plan (1405/10/06), because it changes the database and the form the
  payments are recorded with every week, which is a review of its own. A contractor's payment asks the account it left, by its name
  alone for the operator, and is a row of it, of a kind of its own, taken back with it. To settle in its plan, with what the plan of
  7.1b proposed: the payments recorded before it keep no account, since which one they left was never written; only the bank accounts
  are offered, as a contractor is never paid in cash; a payment dated before the account's first day; two payments from one account at
  one moment (the second takes the next number and is not refused); such a row is taken back from the contractor's account alone; and
  neither the contractors' app nor the printed statement says which account it was. *Done when:* a contractor's payment lowers its
  account by itself, and its reversal raises it again. Until then no account is filled, or those payments would be in it twice.
  **Its plan** (1405/10/07): all of that as proposed, and with it, for a payment of the account's first day, a sentence in the new
  account's form; accepted as it was («درسته برنامه»), with the rule that the how-to is never behind the program.
  **Done 1405/10/07** (ADR 0093 points 25 to 31).
  - One migration: `bank_transfers.money_account_id`, `money_movements.bank_transfer_id` and three triggers asked as the save ends, so
    neither account has the payment, or its reversal, without the other. The payments recorded before keep no account.
  - One new route, the bank accounts by name for every staff role; a transfer takes `fromAccountId`; a transfer's details say the account,
    and the workshop's rows say whom a payment went to. The app's contract did not change.
  - The payment's form asks «از کدام حساب کارگاه رفت؟» with the last payment's ticked, asks nothing with one account, and says why and
    whom to ask with none; the summary names it. The ledger, taking back and «بانک و صندوق» follow it.
  - The how-to: paying and taking back changed, and three new pieces for «بانک و صندوق», which 7.1b had left without: an account added,
    money recorded, a mistake put right. The operator, who has no such page, gets the steps without the link to it.
  - Found while building: `IbanCheckTests` used a fixed day and would have gone red on 2027-01-01, thirty days after it; it asks the clock
    now. In the browser's tests, Enter pressed from habit passed the accounts by while they were still being read, so they are read as the
    page opens and not with the form.
  - Walked in Chrome against the real API with a database of its own: the operator paid out of the second account and the next form began
    with it; the workshop's account went from 55,000,000 to 53,000,000 and, taken back by the owner from the contractor's account, to
    55,000,000 again; a payment sent before the account was added left its balance as it was.
  - Reviewed by `reviewer` on opus (money and access): no blocker, four should-fix, five small, all taken. The ones that mattered: after
    a payment taken back for its wrong account, the form ticked that account again (a test now goes that way); and three sentences that
    led to a wrong balance for good: a second bank account's form did not say that only what left *it* is added, the opening balance
    written again did not count the day's payments still to be recorded, and a note of the how-to said "before the account was added"
    where it is "before the day". The small ones: the dialog forbade what the how-to advises for a wrong account; «پول رفت» warns that
    a contractor's payment is not written there; what an older release does on the new schema is in docs/server.md. Its two gaps in
    the tests are filled: two people taking one payment back, at each moment, and a payment out of an account since made the cash.
  - `check.ps1`: .NET 1,653 passed, 1 skipped (it runs on Linux only); the frontends' 632; the panel's browser run 353, with 18 pictures
    taken again; the contractors' app 51, the store 172; the stack 115.
  - Not checked: the workshop's real accounts, and what an operator makes of the question without help.

- **7.1e Old figures never shown as today's.** From 7.1b's review: with the line down, a contractor's account, a work order, receiving and
  the reports showed the figures of their last visit as today's (nothing wrong was saved, since the API refuses a stale revision). *Done
  when:* with the line down either way, no page whose numbers are acted on shows a figure of an earlier visit, and it reads by itself when
  the line is back.
  **Its plan** (1405/10/07), taken while 7.1d waits for the owner's bank («شروع کن»): found in it, by trying TanStack Query itself, that a
  browser which knows it is offline pauses a read and fails nothing, so the pages 7.1b had put right and the contractors' app had the
  same flaw.
  **Done 1405/10/07** (ADR 0094).
  - One setting in each app makes a read with the line down fail and say so, and reads again when the line is back; `useOnlyKept` on the
    thirteen older places. No route, no table, no picture changed.
  - Found while building: `useOnlyKept` judged a second record by the first when one page goes straight to another (a work order to the one
    its pieces moved to), so it is told the record's id; and in issuing work and a material's page «دوباره امتحان کنید» had to be pressed
    once for each thing the page reads, now once for all.
  - Tests: `screens/line.spec.ts` in both apps, the line lost both ways on each page. With the old code 23 of the panel's then 26 and two of
    the app's three go red, and each part of the fix undone alone in a copy turns its own red. Run many times over, which found one red now
    and then, the test's own fault: it went back before the page had been left.
  - Left as it is (ADR 0094): a searched list keeps its last rows under the error.
  - Reviewed by `reviewer` on sonnet (screens alone): no blocker, no should-fix, four small, all taken. The one that mattered: the page that
    says a work order was issued turned into the error when the line dropped right after, so it could have been issued twice; it stays
    now, with a test. The others: a model's rates of an earlier visit stood under the error; a test that could pass without proving its
    point now goes the harder way; and ADR 0094 said of every page what holds for some.
  - Walked in Chrome against the real API with a database of its own, the browser set offline: five of the panel's pages and two of the
    app's said so with no old figure on them, and the page open when the line was back read by itself.
  - `check.ps1`: .NET 1,653 passed, 1 skipped (it runs on Linux only); the frontends' 632; the panel's browser run 386, no picture changed;
    the contractors' app 54, the store 172; the stack 115.

- **7.3 Expenses.** Categories, recurring expenses (rent, power). *Done when:* monthly expense
  totals per category are correct.
  **Its plan** (1405/10/08), accepted as it was («اره همه چی درسته»): taken before the cheques (7.2), which need customers and suppliers, and
  while 7.1d waits for the owner's bank, since a row read from the bank will need the same category. Split in three: this one, the category
  of each expense; 7.3b, what each month cost; 7.3c, the expenses that come again. So "Done when" above is 7.3b's, and this one's is: *money
  that goes out names one category of a list the workshop keeps itself, and nothing is typed twice.*
  **Done 1405/10/08** (ADR 0096).
  - The API: `ExpenseCategory` with a kind that never changes, `/panel/expense-categories` for the owner and the manager, and
    `expenseCategoryId` on money that goes out. The migration `ExpenseCategories` makes the list of nine to begin with; what was typed before
    it keeps its words. The database refuses new money out with no category.
  - The panel: «برای چه رفت؟» as buttons in «ثبت پول», asked before the amount; each row named by its category; «دسته‌های خرج», a tab of
    «بانک و صندوق», where one is added, renamed and switched off.
  - The how-to: recording money changed, a new piece for the categories, a line in taking a row back and in buying a material.
  - Tests: 17 more on the server's side; in the browser `money-category`, `money-words`, `money-category-gone` and `money-categories`, and the
    money pages' pictures taken again. The how-to's search still finds «پول فروش اومد کجا بنویسم» in its own piece: a first wording of the material's piece
    took it, and its test said so.
  - Walked in Chrome against the real API with a database of its own: the operator has no such page; a category added, a second of one name
    refused, an expense recorded with it from the cash and taken back, the balance back where it was. The developer looked at a local copy
    of his own and took it as it was («خوبه»).
  - Reviewed by `reviewer` on opus (money and access): no blocker, no should-fix, seven small, all taken. The one that mattered: «فروش ده کیف»
    typed under «پول آمد» stayed in the rent's optional box once «پول رفت» was pressed, and would have been saved with it; each question now
    keeps its own words. The others: the way to the list hides once anything is typed; a rename's audit and a second of one name in the
    database had no test; and three sentences of the ADRs.
  - Found while checking: the picture of the take-back dialog was red now and then, which since 3.11 had been put down to the machine's load.
    It was Chromium's own saving, drawing again only a part of a tile; switched off in the panel's browser tests (ADR 0028 point 4), eight
    runs of eight are one picture.
  - `check.ps1`, on top of 11.5e: .NET 1,685 passed, 1 skipped (it runs on Linux only); the frontends' 641; the panel's browser run 398; the
    contractors' app 54, the store 173; the stack 115. And on that stack, as the API's own role of the database: money that went out
    recorded with a category, and refused without one.
- **7.3b What each month cost.** Split from 7.3 in its plan (1405/10/08): what was spent on each category in a Jalali month, beside the month
  before it, the contractors' payments a line of their own by themselves, and what the owner took (if he does) apart from the sum. To be
  asked in its plan: whether money that came back from a purchase lowers what its category cost (ADR 0096, "Not decided here"). *Done
  when:* monthly expense totals per category are correct.
  **Its plan** (1405/10/08), accepted as it was («درسته انجام بده»), with the proposal of each of its two questions: an expense is of the month
  its money went in, and money that came back from a purchase lowers nothing.
  **Done 1405/10/08** (ADR 0096 points 12 to 20).
  - The API: `GET /panel/reports/spending?from=&to=` for the owner and the manager, read only and with no migration: each category's sum, the
    contractors' payments from their own accounts, what names no category, the sum without what the owner took, and since when anything
    was written.
  - The panel: «خرج هر ماه», a tab of «بانک و صندوق»: one month at a time with its sum first, the most spent on top, the month before beside
    it, what the owner took under the table; the month in the address. `jalaliMonth.ts` has a month's days, for whatever comes next by the month.
  - The how-to: a new piece, «این ماه چقدر خرج شد و برای چه؟».
  - Tests: a workshop worked out by hand over three stretches of days, its sum also held to what its two accounts say went out; in the browser
    `money-spending`, `money-spending-months`, `money-spending-slow` and `money-spending-none`, and the lost line.
  - Walked in Chrome against the real API with a database of its own, at desktop and phone width: three months whose sums are those worked out
    by hand, back and forth, the back button, a mistyped month in the address, and no month before the first account. The developer was given a local copy
    of his own, and had it committed («کامیت کن»).
  - Reviewed by `reviewer` on opus (money and access): no blocker, two should-fix and one small, all taken. No test would have failed had
    "since when" been the last account's day and not the first's: one more account, added later, now does, seen red with the code broken on
    purpose. The how-to told of taking back and writing again an expense under a wrong category, which after 30 days moves it to another
    month: it now says to leave that one. And money moved to an account before that one was added counts as spent, since it is typed as
    money that went out (ADR 0093 point 21): written in ADR 0096 point 13, and the how-to says how not to meet it.
  - `check.ps1`: .NET 1,688 passed, 1 skipped (it runs on Linux only); the frontends' 654; the panel's browser run 407, the contractors' app
    54, the store 173; the stack 115, run before the review's changes, which were a comment, a test and the how-to's words.
- **7.3c The expenses that come again.** Split from 7.3 in its plan (1405/10/08): the rent and the like, reminded of when a month's is not
  recorded yet, and never recorded by the program itself, since the money may not have gone. Its reminder may be 7.4's. *Done when:* a month
  whose rent is not recorded says so, and one whose rent is does not.
  **Its plan** (1405/10/08), accepted with the proposal of each of its two questions («اره شروع کن با همین پیشنهاداتت»): each expense has a day of
  its own, and one paid in the month after is that month's.
  **Done 1405/10/08** (ADR 0096 points 21 to 29).
  - The API: `PUT /panel/expense-categories/{id}/reminder` for the owner and the manager, and `reminderDay` and `remindedSince` on each category.
    The migration `ExpenseReminders` adds the two columns, empty; the database refuses a day no month has and one of «متفرقه» or «برداشت شخصی».
  - The panel: the day under each name in «دسته‌های خرج»; «خرج‌های ماهانهٔ ثبت‌نشده», the dashboard's last card, there once a day is written;
    and a line under the sum of the month in «خرج هر ماه». The rule is `reminders.ts`, and both places read what 7.3b's page already read.
  - Added while building, not in the plan: since when a category is reminded of, kept by the server. Without it a category made on the 2nd of
    Dey would be missed in Azar at once.
  - The how-to: a new piece, «چطور یادمان بماند که اجاره و خرج‌های هر ماه را ثبت کنیم؟», and a line in the month's. It is at 21,838 letters of
    the 22,000 of ADR 0092.
  - Tests: the rule day by day over the turn of a month and of a year; the refusals, the roles, the audit and the database's own; in the browser
    `money-reminder`, `money-reminder-none`, the lost line on the card (`line-unrecorded-none` too), and that the operator is asked nothing
    of it.
  - Walked in Chrome against the real API with a database of its own, on 8 Dey: no card before a day was written; the rent of the 5th there
    once it was, gone when recorded and back when that was taken back; the wages of 28 Azar still there; three months, each saying what
    it lacks; no scrolling sideways on a phone.
  - Reviewed by `reviewer` on opus (access, a report of money, the audit): no blocker, nothing wrong in access, audit, migration or the
    rule. Fixed: the how-to said the month's sum was short where the rent may only have been paid in another month; the empty card said that
    all was recorded where some was only not asked for; the card vanished without a word when its read failed and none had a day before;
    the card's hint said «in no account» of a rent paid early, which invited a second row, and point 25 and the how-to now speak of
    one paid early; the browser tests' stand-in API kept `remindedSince` otherwise than the server. Left as it is: a request without `day`
    probably takes the reminder off, as `UpdateMaterialRequest.LowLevel` does; the panel always sends it, and the change is audited.
  - Seen by the developer on a local copy before the commit: «فعلا خوبه، لازم باشه تغییرش میدیم».
  - `check.ps1`: .NET 1,697 passed, 1 skipped (it runs on Linux only); the frontends' 668; the panel's browser run 412, the contractors' app
    54, the store 173; the stack 115.

## Phase 10 — Worker and contractor app, and SMS

- **10.2 OTP login.** Phone + code for contractors, rate limits, lock on abuse. *Done when:*
  brute-force and resend-flood tests fail safely. The flow and its limits exist since 0.5
  (ADR 0012); this task adds the contractor role, links a user to a contractor profile and opens
  `/contractor/auth`. The app lives at `app.yalfan.ir` (decided 1405/09/19, docs/ARCHITECTURE.md
  9), so the login SMS's host line (`Sms:PanelHost`, ADR 0044) names that host for a contractor's
  code.
  **Done 1405/09/19** (ADR 0046). The developer accepted the plan («انجام بده») without answering
  its two questions, so its recommendations stand: the app's sessions last 30 days from the last
  renewal, and its routes are `/app/*`, not `/contractor/*` (ADR 0046, Context; a word from him
  changes either). Delivered:
    - The account: the role `Contractor`; `users.contractor_id` (unique, a foreign key, a check
      constraint keeping the role and the link together); no login number of its own, the
      profile's mobile and active flag read at each code, login and renewal. Made with the
      contractor (`ContractorAccounts.Open`), kept in step by his update and activate handlers
      (`FollowAsync`: the name, the active flag, every session ended on a new mobile or when he is
      switched off). The migration `ContractorLogin` makes one for every contractor entered
      before, in SQL. The users screen neither lists nor finds them; the Domain refuses a role or
      number change on one (`identity.contractor_account`, worded in the panel).
    - Two doors (`LoginDoor`), the door taken from the route, never the body: the panel finds a
      staff user holding the number, the app the account of the active contractor whose profile
      carries it. `SessionEndpoints` maps both doors' otp, login, refresh, logout and me;
      `/app/auth/*` with the cookie `yalfan_app_refresh` on `/app/auth`, the policy `contractor`,
      per-IP limits of their own (`app-login-code`, `app-login`), sessions of 30 days.
    - Each session keeps the number it logged in with (`refresh_tokens.mobile_number`), checked at
      each renewal at both doors (from the review, below); the migration ends every older session.
    - The SMS kind `app_login_code`, worded with `Sms:AppHost`, required and checked by Kavenegar
      like the panel's host; `APP_HOST` in `deploy/compose.yml` and `deploy/.env.example`.
    - `RouteAccessTests`: every `/panel` route names a panel policy, every `/app` route the
      contractor policy, only the eight login routes are open, and nothing else is outside both.
    - Docs: ADR 0046; notes in ADR 0012, 0019, 0020, 0026 and 0044; docs/ARCHITECTURE.md (the
      Identity row, 9, 12, 14); the roadmap's 3.0b, 10.3 and 10.4.
  Checked: `scripts/check.ps1`: all 9 steps passed (1008 .NET tests, 298 panel tests, 192 screen
  tests, 35 stack checks). The tests named in ADR 0046, Tested: brute force
  (five wrong tries kill the code, the app's per-IP limit refuses the eleventh try) and floods (a
  second code within two minutes, a sixth in an hour and the sixth from one address in ten minutes
  send nothing, counted apart from the panel's) fail safely at the app's door.
  Found while building: Kavenegar's one-SMS budget leaves 17 characters for the host, so
  `contractors.yalfan.ir` would not fit and `app.yalfan.ir` does (the startup check names the
  limit); the Persian collation sorts «رضا» before «علی», so the migration test orders by time; EF
  writes a migration's files with CRLF, made LF as `.gitattributes` asks; `PanelDocumentTests`
  rewrote `panel.json` with the request records' new names (`LoginCodeRequest`, `LoginRequest`)
  and the role `contractor`, reviewed and committed.
  Review (`reviewer` on opus, approved «بکن»), two findings, both acted on:
    1. Login told numbers apart, since 0.5 and wider with a second door: a stranger got «wrong
       code», a staff user or contractor with no code «expired», so one try per number, with any
       code and below every limit, listed who works for the workshop. A number with no account now
       gets `identity.otp_expired`, and every try refused on its code, of either kind, is logged
       with the door and the IP (ADR 0046 point 8; ADR 0012's same-answer rule noted).
    2. A login in flight while a contractor's mobile is changed, or a staff number switched off,
       was saved just after the sessions were ended and kept its session. Each session now keeps
       its number and each renewal checks it (point 9), which closes ADR 0026's same race for staff;
       tested by changing the number in SQL, with nothing to end the session.
  Left open: `APP_HOST=app.yalfan.ir` in the server's `.env` when Kavenegar's key goes in (3.0b),
  or the API does not start with Kavenegar; everyone logs in again once after the next deploy (the
  migration ends older sessions); nothing reaches `/app/*` on the server until 10.4 adds its site.
- **10.3 Contractor API.** `/app/*` (not `/contractor/*`, ADR 0046 point 11): own work orders,
  deliveries, balance, payments. *Done when:* tests prove one contractor can never read another's
  data. From 10.2: every route needs `Policies.Contractor` (the route test fails otherwise), and
  the contractor is found from the token's user (`users.contractor_id`), checked active on each
  request (ADR 0046, Consequences).
  **Done 1405/09/19** (ADR 0047). The plan was accepted («شروع کن») with its proposals: the reasons
  typed in the office, the work order's rows' too, are shown to the contractor, and the review runs
  on opus. Delivered:
    - Three read-only routes with the policy `contractor`: `GET /app/work-orders` (every work order
      given to him, the newest first), `GET /app/work-orders/{id}` (one, with its rows) and
      `GET /app/account` (balance, every entry, every settlement). Whole lists, no paging.
    - `AppContractor.FindAsync`: the contractor from the token's user, the account and the profile
      both checked active on every request; otherwise 401 `identity.contractor_inactive`. No route
      takes a contractor; another's work order answers as one that does not exist.
    - Answers of their own (`OwnWorkOrder`, `OwnWorkOrderRow`, `OwnAccount`, `OwnLedgerEntry` and
      the rest), mapped field by field from the panel's figures (`LedgerRecords.AccountAsync`, the
      Domain's counts): what his slip, statement and receipt show; never the model's rate, another
      contractor's name or work order, a revision, his profile's IBAN or mobile.
    - `Cache-Control: no-store` on every `/app` answer too (`UseNoStore`), the login's included.
    - `RouteAccessTests`: no app route takes a person from its path, query string or body, or
      hands its use case a request naming one.
    - Docs: ADR 0047; notes in ADR 0025 and 0046; docs/ARCHITECTURE.md (12, 14); the roadmap's 10.4.
  Checked: `scripts/check.ps1`: all 9 steps passed (1021 .NET tests, 298 panel tests, 192 screen
  tests, 35 stack checks); 13 of the .NET tests are this task's (`App/*`, the route test).
  Each guard was taken out once and its test went red: the work order's owner check, each active
  check alone, a `contractorId` added to an app route.
  Found while building: the API escapes Persian as `\uXXXX`, so the tests look for another
  contractor's name in the parsed strings, never in the raw text; the access token carries only the
  user, his name and role, no session, which shaped finding 4 below.
  Review (`reviewer` on opus), no broken rule; four findings, all acted on (ADR 0047, Review):
    1. Each active flag alone had no test, since the office's switch turns both: added, in SQL.
    2. The route test read only the path: it now reads the query string, the body and the use
       case's request.
    3. The work list's top object was not checked for stray fields: it is.
    4. A new mobile is not checked on each request, so the old phone's token reads for up to ten
       minutes after the office changes his number, as a staff token does: accepted and written in
       ADR 0047 point 2, and asked of the developer.
  Left open: the answer to finding 4; whether the panel's reason fields should say the contractor
  reads them (10.4); a summary route if the app's home needs one (10.4).
- **10.4 The two apps' shared base** (split on 1405/09/19 from 10.4, the contractor PWA, into 10.4
  to 10.4d; the reason and the rest under 10.4 in the roadmap). `web/` becomes one npm workspace
  with `web/shared` (ADR 0048): the panel reads the code the app will need from it (money and its
  Toman words, dates, digits, the API's problems, the session and its renewal, the colours), and
  lint, format and the unit tests run once over every frontend. Nothing of the panel changes.
  *Done when:* every check is green, and every picture of the panel is unchanged.
  **Done 1405/09/19** (ADR 0048). The plan and its split were approved («شروع کن»), with the
  pictures asked for at the end; its question on the panel's reason fields was not answered and is
  asked again in 10.4c. Delivered:
    - `web/package.json` with the workspaces `shared` and `panel`, one lock file moved from the
      panel (every one of 271 locked versions unchanged), one `web/node_modules`.
    - `@yalfan/shared`, TypeScript source each app compiles (`exports`: `./*` to `src/*.ts`,
      `./theme.css`): money and the number words, dates and Jalali, digits, the mobile's format; the
      API's problems and `unwrap`; `authFetch`, now given the door's login prefix (`/panel/auth`,
      `/app/auth`); the session store, generic over the door's session; the shared code's own words
      (`i18n/fa.ts`, spread into the panel's messages); `theme.css` (the font, the colours by role,
      the page's ground), which the panel's `index.css` imports, with `@source` for the shared code.
      Moved with `git mv`, with their tests.
    - One set of checks from `web/`: `eslint.config.js`, the Prettier configuration,
      `vitest.config.ts` (projects `panel`, `shared`, `checks`), `tsconfig.json`; the colour check
      moved to `web/checks/colours.test.ts`, per app, with a guard that the app's stylesheet names
      every source outside its folder with `@source`.
    - Tools: `check.ps1` (`web install`, `web lint`, `web format`, `web build`, `web test`,
      `panel screens`; `-Only web`), CI's job `web`, the screenshots mounting `web/`, the proxy's
      image built from the workspace, the stack check's Playwright from `web/node_modules`; Node in
      `web/.nvmrc`.
    - Docs: ADR 0048; notes in ADR 0014, 0015, 0017, 0028, 0029; docs/ARCHITECTURE.md (4, 9, 14),
      docs/design/UI.md, README, CLAUDE.md, the checker agent; the roadmap's split of 10.4.
  Checked: `scripts/check.ps1`: all 9 steps passed (1021 .NET tests, 300 web tests, 192 screen
  tests, 35 stack checks). Every one of the 95 pictures unchanged; the panel's unit tests the same
  298, with the app's door in `authFetch` and the `@source` guard added; the panel built before and
  after compared: the same CSS but eight stray rules, the JS differing only in minified names. The
  guard was seen red with the panel's `@source` line taken out.
  Found while building: the colour check's own sample strings (`bg-[#fff]` and seven more) lived
  in `web/panel`, so Tailwind's scan put eight unused rules into the panel's production CSS; out of
  it they are gone.
  Review (`reviewer` on sonnet, approved «اره»), no broken rule; two points, both acted on (ADR
  0048, Review):
    1. Tailwind did not scan `web/shared` while the colour check did, so a shared class could pass
       the check and make no CSS: `@source` added now (the CSS byte for byte the same) and the
       guard.
    2. The new files had to be committed with the moves: they are.
  Left open: nothing of 10.4; 10.4b is next.
- **10.4b The app's skeleton, its login and its home.** `web/contractor` on the panel's stack;
  the app's API document (`app`, like `panel`) and its committed contract; the Development login
  page showing the app's code (today's route reads only the panel's kind); the login with an SMS
  code; the home with his balance («طلب شما از کارگاه», «بدهی شما به کارگاه», or a settled
  account), in Rial with the Toman words, and the work still with him. The screens read 10.3's
  routes; a summary route for the home is added only if the screen needs one. The app maps
  `identity.contractor_inactive` and `production.work_order_not_found` to its words and, on any
  401, renews and then shows the login; its refresh cookie is `yalfan_app_refresh` on `/app/auth`
  (ADR 0046, 0047, Consequences). The shared UI parts move to `web/shared` as the app needs them.
  *Done when:* a sample contractor logs in on the developer's machine and finds his balance.
  **Done 1405/09/19** (ADR 0049). The plan was approved («شروع کن») without answering its two
  questions, so their defaults stand: «کار و حساب شما» under the name, and the work in the order of
  its return day. Delivered, in two commits:
    - The move (its own commit): `Money`, `Button`, `TextField`, `FieldError`, the Enter keys, `Card`,
      `StatusBadge`, `Notice`, `BagMark`, `sideOf` and `magnitude` to `web/shared`, unchanged, and the
      panel's login page made the shared `LoginForm` of both doors, the words both say alike moved to
      the shared words. Every one of the panel's 95 pictures unchanged.
    - The API: the `app` document (`/app` only), committed as `web/contractor/openapi/app.json`;
      `ApiDocumentTests` (was `PanelDocumentTests`) over both documents; the Development code route
      at both doors (`DevelopmentLoginCodeEndpoint`), each reading its own kind through
      `LoginDoors.LoginCodeKind`, which the login uses too.
    - `web/contractor`: its skeleton (port 5174, Vite forwarding only `^/app/`), the login at
      `/app/auth`, any 401 it cannot renew past showing the login, nothing of his kept in memory once
      signed out, «خروج» at once with a pending note when its request does not reach the API; the
      home: his balance in his statement's words with no minus, in Rial with the Toman words, the debt
      note, and the work still with him, the soonest return day first, «دیر شده» when late; no
      summary route; read again when the app comes back to the front.
    - Tools: `web/scripts/screens.mjs` and `api-types.mjs` for every app; the app in the colour check,
      lint, format, build, tests, `check.ps1` (`contractor screens`) and CI («App screens»); the
      proxy's image copies the app's `package.json` for `npm ci`.
    - Docs: ADR 0049; docs/ARCHITECTURE.md (9, 14), docs/design/UI.md («The contractors' app»),
      README, CLAUDE.md.
  Checked: `scripts/check.ps1`: all 10 steps passed (1030 .NET tests, 309 web tests, 192 panel screen
  tests, 15 app screen tests, 35 stack checks). On the developer's machine, against the real API with
  sample data: three contractors logged in with the code the Development page showed and found their
  balance (owed, in debt, even), a switched-off contractor and a staff number got no code, and no
  request went to `/panel/`. Each new browser guard was seen red once: the memory cleared on signing
  out, and the pending note at start-up.
  Found while building: `@yalfan/shared`'s `exports` knew only `.ts` files, so the moved `.tsx` parts
  did not resolve; TanStack Query listens for the page becoming visible on `window`, where a synthetic
  event that does not bubble never arrives; the database refuses to back-date an issued work order
  (its trigger), so the sample's late work orders were staged with the trigger off for one
  transaction, on the throwaway database only.
  Review (`reviewer` on opus, approved «اجرا کن»), no broken rule; one question and three points, all
  acted on (ADR 0049, Review):
    1. A «خروج» whose request failed left the 30-day cookie alive for the next person on the phone:
       the pending note, the next start ends the session first.
    2. On a line that hangs, «خروج» kept his balance on screen: the tab signs out first.
    3. The Development route's absence from the documents was untested: tested in Development.
    4. The roadmap entry: moved with this report.
  Left open: whether the panel's «خروج» gets the same pending note (an office PC, 7-day sessions).
- **10.4c His work orders** (split from «the other screens» on its plan, 1405/09/19, 10.4e from it:
  his account and his settlements). His work orders (with him, finished) and a work order's page as
  his slip says it, with its rows and the office's reasons. Whatever the office types in a reason,
  the contractor reads: whether the panel's reason fields should say so was asked on 10.4's plan and
  again here (recommended: yes). *Done when:* everything his slip shows is in the app.
  **Done 1405/09/19** (ADR 0050). The plan was approved («بکن»): the split, `reviewer` on sonnet,
  and the line under the reason fields. Delivered, in three commits:
    - The move (its own commit): `payOf` and `payWithCredits` from the panel to
      `web/shared/src/format/money.ts`, `payWithCredits` taking any work order with `accepted` and
      `rate` and any credit with `amount` and `takenBack`; their tests in `web/shared`.
    - The panel: «کنتراتی هم این را در اپ خودش می‌بیند.» after the example under the five fields whose
      reason he reads (a check's correction, a cancellation, a credit, a deduction, taking back an
      account's entry), `reasonHint`; «کنتراتی», the panel's word, not «پیمانکار». Its eight pictures
      with such a field open updated; the other 87 unchanged.
    - `web/contractor`: `/work`, his work orders in two cards (with him, the soonest due first;
      all back, the newest first), each row one link; `/work/:id`, his slip (number and state, what it
      sews, kind of work, order, count with the slip's line, given, return day, his rate), what came
      back with the pay and the credits with their reasons, and every row with the office's reason, a
      move never saying to whom; another's id read as not found and asked for once; the home's work
      rows as links and «همهٔ برگه‌های شما»; «بازگشت» back where he came from; a page opening at its
      top and the one he goes back to where he left it; the reads in `shared/api/own.ts`.
    - Docs: ADR 0050; docs/ARCHITECTURE.md (9, the ADR table), docs/design/UI.md («The contractors'
      app»), CLAUDE.md (the app's `screens/work.spec.ts`), the roadmap's split.
  Checked: `scripts/check.ps1`: all 10 steps passed (1030 .NET tests, 320 web tests, 192 panel screen
  tests, 29 app screen tests, 35 stack checks). The app's pictures were looked at: the list, a work
  order with a corrected check, rework and pieces taken back, a cancelled one, a settled one with
  two credits, and the home with its links, at phone and desktop width. Not checked against the real
  API with sample data, as 10.4b was: the screens read the same three routes, typed by the committed
  `app.json`, and the sample API's answers are typed by it too.
  Review (`reviewer` on sonnet), no broken rule; two questions, answered with no change (ADR 0050,
  Review): a cancelled work order never reads as with him or late, since its cancellation takes
  back all that is out; «بازگشت» going back a step after a reload is the phone's own back.
  Left open: nothing of 10.4c; 10.4e is next.
- **10.4e His account and his settlements** (split from 10.4c on 1405/09/19, approved «بکن»,
  because the account's running balance and the settlements' place among its entries are money
  logic reviewed apart on opus; done before 10.4d). His account's entries as his statement says
  them (each entry's words, the balance after it, what the columns add up to, the balance brought
  forward from his last settlement), and his settlements as their receipts do (the work orders,
  what they sew, pieces, rate and work, his balance at that moment, and that a settlement moves no
  money), opened from the home's balance; a settled work order's page links to its receipt (ADR
  0050, Consequences). *Done when:* everything his statement and his receipts show is in the app.
  **Done 1405/09/19** (ADR 0051). The plan was approved («ادامه بده») with its three proposals: the
  newest entry first, every entry and not only those since the last settlement, no minus on an
  entry's amount. The session proposed `reviewer` on opus; the developer chose sonnet. Delivered, in
  two commits:
    - The move (its own commit): the ledger's figures (`ledgerRows`, `accountSums`, `instantKey`,
      `lastSettlement`, `statementOf`) from the panel to `web/shared/src/format/ledger.ts`, generic
      over the entry and the settlement, with their tests; `ibanLastFour` and `MaskedIban` to
      `web/shared` too. The panel's tests and its 192 pictures unchanged.
    - `web/contractor`: `/account`, opened by «حساب و تسویه‌های شما» under the home's balance: the
      balance, the statement's three figures from his last settlement (or the whole account's two
      sums before the first), and every entry the newest first with its words, its amount without a
      minus and the balance after it, each settlement at its moment among them; an entry naming a work
      order opens it. `/settlements/:number`, the receipt, from his own account only; a settled work
      order's page links to it. `rowLink` shared by the app's rows; `Balance` shared by the home and
      the account.
    - Docs: ADR 0051; docs/ARCHITECTURE.md (9, the ADR table), docs/design/UI.md («The contractors'
      app»), CLAUDE.md (the app's `screens/account.spec.ts`).
  Checked: `scripts/check.ps1`: all 10 steps passed (1030 .NET tests, 335 web tests, 192 panel screen
  tests, 42 app screen tests, 35 stack checks). A first run failed on one import left in the panel's
  `screens/statement.spec.ts` (the panel's `src` had been type-checked, not its screens); fixed in
  the move. The settlement's place was taken out once (`<=` for `<`) and its unit test failed. The
  app's pictures were looked at: the account with two settlements, a newcomer's in debt, settlement
  3's receipt, the home and the settled work order with their new links, at phone and desktop width.
  On this machine against the real API, on a throwaway database seeded through the panel's routes
  (two contractors, real moments): every settlement after the entry recorded just before it and with
  its balance, the other contractor's settlement number not found with only `GET /app/account`
  asked, no error in the page.
  Review (`reviewer` on sonnet), no broken rule and no bug; three questions, answered (ADR 0051,
  Review): a reversed entry stays `faint`, as in the panel and on the work order's page; a moment the
  app cannot read reaches the router's error page; the entries' saved order is now said in
  `accountLines`' comment.
  Left open: the panel's printed statement still says a corrected check's pieces under its reversal
  (ADR 0051 point 5). 10.4d is next.
- **10.4d Installed, and served at `app.yalfan.ir`** (as planned). A manifest and the icons for the
  app and, added 1405/09/19, **for the panel too**, because the panel is the managers' app on the
  phone, with no app of its own (docs/ARCHITECTURE.md 9), and the same steps are learned and done
  once for both; whatever the proxy's security headers need for them. From 10.2 (ADR 0046,
  Consequences): Caddy's second site, `APP_HOST`, forwarding `/app/*` only; the API's
  `AllowedHosts` with both hosts; the proxy's image with both apps; the stack check on both hosts;
  the DNS record and the certificate; deployed and checked on the server. *Done when:* the app
  installs on a real phone and a test contractor finds his balance there.
  **Split on its plan, 1405/09/19, into 10.4d and 10.4f, approved by the developer («شروع کن»)**,
  because the server's half waits for two steps of his (the DNS record, a real phone) and is proven
  only on the server, while the first half is proven whole here and in CI; so each review stays
  small, as 3.1b and 3.1c were split. His two questions were not answered, so their defaults stand:
  no service worker (installed from the browser's menu, the first time by the office or the
  developer), and the icons the bag mark, the panel's reversed. 10.4d became: both apps' manifests and
  icons, made from the theme's colours; Caddy's second site, `APP_HOST`, forwarding `/app/*` only;
  the API's `AllowedHosts` with both hosts and its health check fixed for two; the proxy's image
  with both apps; the restore's stack on `app.localhost`; the stack check on both hosts, with
  Chrome's own verdict on installing. *Done when:* the stack check passes on both hosts here and in
  CI. The rest, on the server, is 10.4f.
  **Done 1405/09/19** (ADR 0052). Shown the icons drawn from the bag mark before the commit, the
  developer chose the workshop's logo instead («نه ایکون برنامه نمیخام این باشه، از این استفاده کن»),
  sending a picture of it. Delivered:
    - Installing: `public/manifest.webmanifest` in each app («یلفان», «پنل یلفان»; Persian,
      right-to-left, `/` as id, start and scope, standalone, the header's and the page's colours),
      linked from each `index.html` with the favicon, the iPhone's icon and name and `theme-color`;
      one set of icons for both apps (`favicon.png` 64, 192 and 512, maskable 512, the iPhone's
      180): the logo's bag and leaves, lifted off the picture's paper onto the theme's cream by
      `web/scripts/icons.mjs` (`npm run icons`) with the installed Chrome, from
      `web/shared/brand/logo.png`, and committed; the old teal `favicon.svg` gone. No service
      worker. `web/checks/manifests.test.ts` holds the manifests, the sizes, the icons' ground to
      the theme and no path under a door.
    - The proxy: one Caddy snippet, `app_site`, for both sites, each forwarding only its own door;
      the image builds both apps (`/srv/app`) and validates the Caddyfile with both hosts.
    - The stack: `APP_HOST` required (`AllowedHosts` `PANEL_HOST;APP_HOST`, the proxy's, the SMS
      host); the API's health check sends the first host; `scripts/deploy.ps1` checks the
      release's compose against the server's `.env` before loading anything (from the review);
      `scripts/restore.ps1` on `app.localhost`. The API's integration test of its hosts uses the
      list as compose passes it.
    - The check: `scripts/stack-check.ps1` runs the same checks on both sites (`Invoke-SiteChecks`,
      `-AppHost`), the served manifest compared with the app's own (from the review), and
      `web/scripts/stack-browser.mjs` (moved from the panel) opens each app in a throwaway Chrome
      profile and reads Chrome's own installability verdict, ignoring a 4xx only under the site's
      own door (from the review); CI keeps `stack-login-*.png`.
    - Docs: ADR 0052, notes on ADR 0008 points 13 and 19, docs/ARCHITECTURE.md (9, 13, the ADR
      table), docs/design/UI.md (the colours a page cannot name), CLAUDE.md (`npm run icons`, the
      stack's two hosts), `deploy/.env.example`, O.12b (the logo's picture received).
  Checked: `scripts/check.ps1`: all 10 steps passed (1030 .NET tests, 347 web tests, 192 panel screen
  tests, 42 app screen tests, 53 stack checks); the screens' pictures unchanged. Two earlier runs
  failed, once on a type error in the new test (strict indexing), once on Prettier's line length in
  the browser script. Chrome's verdict was first only `in-incognito` (Playwright's usual context),
  hence the profile of its own. Seen red: against the app's development server with its manifest
  broken, `display: browser` gave `manifest-display-not-supported` and missing icons
  `no-acceptable-icon`; against the panel's development server with the wrong door given, its
  failed call under `/panel/` failed the check. With only the 192 icon Chrome still installs (its
  minimum is 144 pixels), so the 512 is held by the unit test. The deploy's new check was tried
  with compose and a throwaway `.env` lacking `APP_HOST`: it refuses, naming only the setting.
  Review (`reviewer` on opus, approved «بکن»), no broken rule; four points, all fixed (ADR 0052,
  Review): nothing told which app a site served; a server `.env` without `APP_HOST` left the deploy
  half done and the backups stopped; stale point numbers, the API's summary and ADR 0008; the
  browser profile's removal.
  Left open: 10.4f, the server (the DNS record `app`, `APP_HOST` in its `.env`, the deploy, the
  server check on both hosts, a real phone); until then `stack-check.ps1 -Server` fails on
  `app.yalfan.ir`.
- **10.4f On the server.** The DNS record `app` (the developer's step in ParsPack's panel; it can
  be made before), `APP_HOST=app.yalfan.ir` in the server's `.env` before the deploy (compose
  refuses to start without it since 10.4d, and `deploy.ps1` stops before loading anything, ADR
  0052 point 12), deployed; `stack-check.ps1 -Server` on both hosts (the app's
  certificate); docs/server.md's steps 12, 14 and 16 and its part 3. *Done when:* the app installs
  on a real phone and a test contractor finds his balance there.
  **Done 1405/09/19** (ADR 0052 point 16 and Consequences, ADR 0008 point 30's note):
    - The DNS record `app`, an A record to the server with the CDN off as `panel`'s, made by the
      developer in ParsPack's panel; it answered through Cloudflare within minutes.
    - `APP_HOST=app.yalfan.ir` appended to the server's `.env` from here without reading it
      (`grep -q` printing nothing, then `printf >>`; the file stayed `600 yalfan`).
    - Deployed 9b124f1 over 6632ce8: 5.4 MiB of 283 sent, the rest lent by the running release;
      Caddy got the app's certificate on its first start.
    - A test contractor with a balance made through the panel's API by a scratchpad script, as the
      operator would make one: «کیف آزمایشی» (model 101) with its outside part and a rate of
      450,000 Rial, an order of 100, a work order of 60 to «پیمانکار آزمایشی» on the developer's
      own number (a staff number may also be a contractor's, ADR 0046 point 10), 40 received and
      checked: 18,000,000 Rial owed to him and 20 pieces still with him. The script read the
      number from the local `.env` and the panel's login code from the server's log, printing
      neither.
    - `scripts/stack-check.ps1`: on the server, each site's certificate is checked for trust and
      expiry, not only the panel's, and the bare domain must redirect into neither site (ADR 0052
      point 16). Why: Caddy renews the two apart, and the app's alone fails if its record goes,
      while the site checks pass until the day it expires, under HSTS.
    - docs/server.md: steps 12 (the `app` record), 14 (both certificates), 16 (both sites; a panel
      login from this machine in the ten minutes before takes a try from the burst), part 2 (a
      setting a release adds goes into the server's `.env` before its deploy; reading an app's
      login code; both certificates), part 3 (why `app` is a name of its own).
  Checked: the server check, 53 of 54 after the deploy, the one failure the login burst seeing nine
  tries, since the seed had logged in to the panel from the same address minutes before; after the
  reboot the updates asked for, 55 of 55 with the two new certificate lines (the panel's 88 days
  left, the app's 89) and the bare domain. `scripts/check.ps1` after the script's change: all 10
  steps passed (1030 .NET tests, 347 web tests, 192 panel screen tests, 42 app screen tests, 53
  stack checks); the rest of the diff is documentation. On the developer's Android phone: the
  test contractor logged in at `https://app.yalfan.ir` with the code read from the server's log
  and found his balance and the work still with him. The first install, without a VPN, gave
  Chrome's badged shortcut: Chrome has Google's server build the app (a WebAPK), which does not
  answer from Iran, as the developer's gym app found on 1405/08/03. His VPN at first opened no
  `.ir` site at all; once that was sorted on the phone, Chrome installed the app with no badge.
  Review (`reviewer` on sonnet, approved «بکن»: the only code is the check script): no finding;
  its one doubt, whether the log line ends `@app.yalfan.ir #<code>`, is answered by `SmsTexts`
  and by the seed and the phone, which both read their codes that way.
  Added from the phone: 10.4g, the app offering to install itself the first time it is opened, as
  the gym app does («باید خودش به کاربر پیشنهاد نصب بده»), and what a contractor with no VPN gets
  (the developer: «این باید درست بشه»). Left open: the test contractor and his model stay on the
  server, which holds test data only. 10.4g is next.
- **10.4g The app offers to install itself** (added 1405/09/19, in 10.4f). On his phone the
  developer found the test contractor's balance but did not install, and said the app must offer
  installing the first time it is opened, as his gym app does («برای اینکه برای اولین بار وارد اپ
  میشی باید خودش به کاربر پیشنهاد نصب بده، مثل اپ باشگاه که ساختم»). Why: a contractor will not
  look in Chrome's menu by himself, and the office is not beside him each time one opens the
  link. This is the word ADR 0052 point 2 waited for. Built after the gym app's
  `web/src/site/install` (`D:\GymManagement`): `beforeinstallprompt` caught early in `main.tsx`
  and kept, the app's own card «نصب برنامه» once he is logged in; on an iPhone a short guide to
  Safari's Share → «افزودن به صفحهٔ اصلی»; Samsung Internet sent to Chrome (Play Protect blocks
  its packages); nothing in the installed app or on a computer. Why a task of its own, not inside
  10.4f: a new card with its pictures, tests and review, while 10.4f was the server. Asked in its
  plan: whether Chrome's prompt still needs a service worker with a `fetch` handler (ADR 0052
  says so; read again then, and such a worker keeps nothing, ADR 0049 points 9 and 13), whether
  the panel gets the card too, and when a dismissed card comes back. Also asked, from 10.4f's
  phone: on Android the install is built by Google's server, which does not answer from Iran, so
  without a VPN Chrome makes a shortcut with its own badge on the icon instead of the app (ADR
  0052, Consequences); the developer wants no badge («این باید درست بشه»). The choices for a
  contractor with no VPN: the office installs it on his phone the first time with one (no code;
  the gym's way), or an Android package of our own (a Trusted Web Activity) from an Iranian
  store or a download link, which needs no Google and adds a signing key to keep. *Done when:*
  on a real phone the app's first opening offers to install it, and one tap installs it.
  **Plan approved 1405/09/20** («اره درسته انجام بده»), the three questions left to their
  defaults: (1) **the office installs it the first time with a VPN on** (the gym's way), no
  package of our own for now, because it needs no code and no new secret, while an Android
  package adds a signing key to keep, a store account and its review; how many contractors have
  no VPN is known only once they start (after 3.0b), and the package, if needed then, is a task of
  its own (10.4h) that keeps this card. (2) **The panel gets no card**: three people, installed
  once by the developer from Chrome's menu. (3) **«بعداً» hides the card for 7 days**, not the
  gym's 30, because a contractor opens the app once or twice a week, when he takes or brings
  work. Found before the plan: Chrome 158 here fires `beforeinstallprompt` with no service worker
  (and with an empty or a pass-through `fetch` handler alike), so none is added, against Chrome's
  undated blog; Android is proven by the developer's phone.
  **Built 1405/09/20** (ADR 0053): the card «نصب یلفان روی گوشی» on the login and at the top of the
  home; checks green (all 10), `reviewer` on sonnet found no broken rule and four points, all acted
  on.
  **Done 1405/09/20** (ADR 0053 point 12). Checked on the developer's Android phone, after the
  deploy: the app installed and works («برنامه رو گوشی الان نصب شده و اوکی هستش»). The server's
  app was confirmed to carry the offer from here (its script holds `beforeinstallprompt`).
  Left open: an iPhone, which the developer has not had to hand («به ایفون دسترسی ندارم»); he says
  how the Share menu's steps look on one when he has it, and the steps change then if they need
  to. An Android package of our own (10.4h) only if contractors without a VPN need it, known once
  they start (after 3.0b).
- **10.1 The queue, the words and the delivery status** (split on its plan, 1405/09/20, from 10.1,
  the SMS sending, with 10.1b, the owner's SMS page, and 10.1c, the same words in both apps; the
  whole entry and its answers stay in docs/ROADMAP.md under 10.1). The API only: a business message
  queued in the same save as its event, sent by a background worker, tried again with Kavenegar's
  `localid` so a retry never sends twice; the login code handed over in memory, never stored, and
  answered before it is sent; every message of `docs/design/sms.md` worded in `SmsTexts`; each
  message's delivery fetched onto its row; whether `sent_sms` stays out of the audit. *Done when:*
  a payment notice is queued, sent through the stand-in, delivered and its status recorded.
  **Plan approved 1405/09/20** with every answer as proposed («همه درست هستش میتونی شروع کنی»): the
  split; the queue in our own table, not Hangfire (a notice saved apart from its event, a login
  code readable in a job table, a schema the API's role cannot create); «کم‌پرداخت» and «برگهٔ کار»
  in the apps too (10.1c); a message past 70 characters sent as two parts; one switch per group and
  the list of messages sent (10.1b). Before the plan, the same day: «کم‌پرداخت» confirmed for the
  credit («آره بنویس کم پرداخت») and «برگهٔ کار» for «برگه» in every message («برگه هم بشه برگه کار»),
  recorded in `docs/design/sms.md`.
  **Done 1405/09/20** (ADR 0054). `sent_sms` is the queue: a `Queued` row with its values as JSON
  and a random local id below 2^53 (a wiped database never reuses one), added through
  `IOutgoingSms` before the caller's `SaveChanges`; `SmsQueueDispatcher` runs a round every five
  seconds, never two at once: the due messages oldest first, each saved after its own send, waits
  of 1, 5 and 30 minutes then an hour, given up after a day, a refusal of the message itself (411,
  413, 422) given up at once, a failure worth trying again ending the round's sending; then every
  message on its way asked about every five minutes (`sms/status`, 500 ids a call) until delivered,
  not delivered or unknown, unknown past 48 hours. The login code: `ILoginCodeSender`, a channel
  read by `LoginCodeDispatcher`, the answer given once the code is saved and handed over, the send
  and its row after (`SendLoginCode`), so ADR 0044 point 10's timing gap is closed; the Development
  login page waits up to two seconds for it. The log provider gives ids and reports «delivered»
  with its own code. Every message worded, with Persian digits, «٬» and the Jalali day; a login code
  one part, the rest two at most. `sent_sms` stays out of the audit (ADR 0013 amended). The
  migration fills the old login rows (`queued_at = sent_at`, one attempt). ARCHITECTURE.md 12 no
  longer names Hangfire. Checks green: all 10 (1118 .NET tests, 355 web, 192 panel and 51
  contractor screens, 53 stack checks), and after the review's fixes the .NET checks (1121 tests)
  and the stack (53) again. `reviewer` on sonnet (the developer's choice over the proposed opus)
  found no broken rule and four points, all acted on: a message whose values cannot be worded
  would have held the queue for a day (now given up at once as `error`, the next sent in the same
  round; the test provider words each message as the real ones do); an id repeated in a status
  answer would have stopped the asking (now read once); the held-send test now releases in any case;
  and the ADR's claim on the login's time narrowed to what the test shows. Found while building, a
  task of its own by the developer's choice: NuGet warns of a known flaw in
  `Microsoft.Bcl.Cryptography` 10.0.2 (3.8). Left open, for 3.0b on the real line: `localid` on a
  real send, the statuses 2, 5, 6 and 14 (read from a summary of the documentation, not its
  table), and whether a contractor who replies `11` is blocked from the service line.

- **10.1b The owner's SMS page, the API** (split on its plan, 1405/09/20, from 10.1b, the owner's SMS
  page, with 10.1d, the page; the split and its answers stay in docs/ROADMAP.md under 10.1). For the
  owner only: one switch per group of messages (`docs/design/sms.md`, «کار پیمانکار», «پول پیمانکار»,
  «دیرکرد»), each turn in the audit, the login code in none; a group off queues nothing; and the
  business messages sent, newest first, with their words and whether each was delivered, filtered
  by group, found by a name or part of a number. *Done when:* a switched-off group queues nothing,
  and the list says where each message is and why one did not arrive.
  **Plan approved 1405/09/20** («بقیه درسته»), with the split and a group off stopping only the
  messages after it; changed on the plan: **a login code is never listed** («کد ورود رو نیاز نداریم،
  کسی دسترسی داشته باشه میتونه وارد بشه، پس اصلا نباید بهش دسترسی داشته باشه کسی»), though its code
  was never stored and the row said only when a code went to which number.
  **Done 1405/09/20** (ADR 0055). `SmsGroups` puts every business message in exactly one of three
  groups and a login code in none; `sms_switches` holds one row per group, keyed by its name,
  inserted on by the migration `SmsSwitches` (as the stages were), audited unlike `sent_sms`.
  `IOutgoingSms.Add` became `AddAsync`: it reads the group's switch and queues nothing when it is
  off (a group with no row reads as on); a message already queued still goes. `/panel/sms`, owner
  only on the whole group: `GET /groups` (each group's state, its kinds and its last turn from the
  audit, when and by whom), `POST /groups/{group}/on|off` (a turn to where it is writes nothing; a
  missing row is made), `GET /messages` (the kinds of the groups only, so never a login code; newest
  first, twenty a page, by group, by a contractor's or staff user's name or part of the number;
  each with whose number it is today, its words again from its values through `ISmsWords`, its
  state, tries, next try, reason and delivery code). An index on `sent_sms.queued_at`. Checks green:
  all 10 (1139 .NET tests, 355 web, 192 panel and 51 contractor screens, 53 stack checks), and after
  the review's fixes the .NET checks again (1141 tests). `reviewer` on opus (the developer agreed:
  access and the audit) found no broken rule and five points, all acted on: a staff user stored with
  Arabic letters could not be found by name (now normalized before comparing, in memory; tested);
  "a group with no row reads as on" had no test (now tested); turning such a group answered «not
  found» (now its row is made); `AddAsync` must be awaited one call at a time in 10.5 (said on the
  interface); whether 10.1d shows the Toman line under an amount quoted from a message (left to its
  plan, in the roadmap). Nothing open.

- **10.1d The owner's SMS page** (split on its plan, 1405/09/20, from 10.1b; the split stays in
  docs/ROADMAP.md under 10.1). In the panel, for the owner only, from 10.1b's routes: «پیامک‌ها»
  in the sidebar; the three switches, under each the words of its messages and its last turn
  («خاموش از … به دست …»), saved as they are turned; the messages sent with the groups as a
  filter, a search and pages, each state and reason in workshop words (a wrong number, the SMS
  panel's credit used up, the provider not answering, a day gone by); the words for
  `sms.group_not_found`; its screenshots. *Done when:* the owner finds on the page why a
  contractor got no message. To ask in its plan (from 10.1b's review): a message's words carry its
  Rial figure with no Toman words (the SMS's own exception, `docs/design/sms.md`); does the page
  show the Toman line under an amount quoted from a message (ADR 0002 point 9, ADR 0024)?
  **Plan approved 1405/09/20** («درسته انجام بده»), with both of its answers as proposed: **no Toman
  line under an amount quoted from a message** (the page quotes the message as it went to his phone;
  the Toman words are on his account's page and in the app; ADR 0055 point 18), and **the groups
  named in the panel's word, «کار کنتراتی» and «پول کنتراتی»**, not «پیمانکار» (point 19).
  **Done 1405/09/20** (ADR 0055 points 12 to 19). `/sms`, «پیامک‌ها» in the owner's sidebar above
  «کاربران», «not found» to anyone else (the API's owner policy is the guard). The groups card: each
  group a switch saved as it is tapped, under its name the messages it holds and its last turn
  («خاموش از …، به دست …»), a refusal under its group. The messages card: the groups as chips, a
  search by a name or part of a number, twenty a page, all three in the address (`useListAddress`
  gained `group`; an unknown group sent to all before it is asked for); each message a block, not a
  `DataTable` row, since its words are several lines (UI.md's rule amended): to whom (a number nobody
  has now says so), its kind and when, its state in a badge (`StatusBadge` gained a `danger` tone),
  the reason in the workshop's words (`sms.ts`: Kavenegar's codes grouped by what the owner can do,
  a day of tries told apart from a refusal of the message itself), its words; over a group that is
  off, since when nothing of it was sent. The page already says «برگهٔ کار» and «کم‌پرداخت». Every
  desktop picture of the panel changed with the sidebar's new item, and the phone's menu. Checks
  green: all 10 (1141 .NET tests, 375 web, 204 panel and 51 contractor screens, 53 stack checks).
  `reviewer` on sonnet (the developer agreed: a page, no money or access rule changed) found no
  broken rule and one point, acted on: «تا دو روز» in the unknown state's words follows
  `SentSms.DeliveryKnownFor`, now said in the ADR and beside the code. Seen against the real API on
  a throwaway database with a message in every state: the turns audited with the owner's name, the
  queue sending a message just queued, the notice over a group off, a search by part of a number.
  Nothing open.

- **10.1c The same words in both apps.** «جبران» becomes «کم‌پرداخت» and «برگه» becomes
  «برگهٔ کار» in the panel and the contractors' app, as in the messages, before 10.5 sends the
  first one. *Done when:* neither app says «جبران» or a bare «برگه», and the screenshots show the
  new words.
  **Plan approved 1405/09/20** («انجام بده»), with its table of words as proposed; **no `reviewer`
  run** (the developer: «فقط یه تعویض اسمه، پس بازبینی هم نمیخاد»: only words change, no rule
  of money, access or the audit is touched).
  **Done 1405/09/20.** About ninety messages of the panel and twenty of the app: «برگهٔ کار ۳۱»,
  «برگه‌های کار علی رضایی», «هیچ برگهٔ کاری»; «کم‌پرداخت برگهٔ کار ۳۱», «ثبت کم‌پرداخت», «مزد
  با کم‌پرداخت‌ها», «کارکرد و کم‌پرداخت», «با کسر یا کم‌پرداخت». Where the new words would be said
  twice in a row, the sentence was eased: «انتقال تکه‌های برگهٔ کار ۳۱» (not «انتقال کار برگهٔ
  کار»), «۲ تا از ۴ برگهٔ کار بیرون دیرکرد دارد», «به نرخ خودش», «آن را دوباره باز کنید». The
  printed slip, receipt and statement say it too. The tests' hand-written texts and the sample
  reasons follow («۲ تکهٔ خراب برگهٔ کار ۱۹»), as do the comments that quote a screen, the
  backend's included. A new check, `web/checks/words.test.ts`, reads every string of each app's
  code, the shared code included, and fails on «جبران» or a «برگه» not followed by «کار»; it was
  seen failing on the app's messages as they were. 70 screenshots of both apps retaken and looked
  at (tables, titles and the phone's width: nothing cut or crowded). Docs: UI.md's rules, ADR 0041
  amended, ARCHITECTURE.md, `docs/design/sms.md`. Checks green: all 10 (1141 .NET tests, 379 web
  with the four new ones, 204 panel and 51 contractor screens, 53 stack checks). Nothing open.

- **10.5 The notices of work and money** (split on its plan, 1405/09/21, from 10.5, the notices,
  with 10.5b, the late messages; the split and its answers stay in docs/ROADMAP.md under 10.5).
  Each event of `docs/design/sms.md`'s groups «کار پیمانکار» and «پول پیمانکار» queues its message
  in the save of the event (`IOutgoingSms.AddAsync`), to the mobile on his profile: a work order
  issued or moved to him, a delivery checked, a check corrected, a work order cancelled, a payment,
  an advance, a deduction, a credit, an entry taken back. *Done when:* each event sends exactly one
  message, and a refused one none.
  **Plan approved 1405/09/21** («شروع کن») with every answer as proposed: the split (the notices add
  one line each to use cases that move money and production; the late messages are a job with a
  table, a migration and a timing of their own); pieces moved send the contractor they go to «برگهٔ
  کار … برای شما نوشته شد»; a check corrected to nothing says «تحویل قبلی اشتباه بود و پس گرفته
  شد.»; a deactivated contractor still gets his messages. 10.5b's three questions are written under
  it, to ask in its plan.
  **Done 1405/09/21** (ADR 0056). `ContractorNotices` (Application, Notifications), the module's own
  way in for Production and the Ledger: one method per event, the values in the queue's shape in one
  place, the mobile read from his profile, called after the change and before the save, so a refused
  event queues nothing and a group off nothing. Wired into `IssueWorkOrder`, `MoveWork` (the new
  contractor only), `RecordDelivery` and `CorrectDelivery` (the pay is `WorkOrder.PayFor`, the figure
  of the pay line posted in the same save), `CancelWorkOrder`, `RecordTransfer`, `RecordDeduction`,
  `RecordCredit` (with the work order's number) and `ReverseEntry` (the entry's own kind and amount,
  unsigned). `SmsTexts` says a correction with no count as the check taken back: one SMS up to work
  order 999, two parts past it. No screen and no migration changed. Docs: ADR 0056,
  `docs/design/sms.md` (the move, the words, who receives them), ARCHITECTURE.md (Notifications, the
  ADR list). Checks green: all 10 (1152 .NET tests, 379 web, 204 panel and 51 contractor screens, 53
  stack checks), and after the review's point the .NET checks again. `reviewer` on sonnet (the
  developer's choice over the proposed opus) found no broken rule and two points: only four events
  were tested refused from a stale page (now eight: a move, a cancellation, a delivery, a
  correction, a payment, a deduction, a credit, an entry taken back; an issue sends no revision);
  `SingleAsync` throws for a contractor not found (kept: a contractor is never deleted and each use
  case read or checked him first, so none is a bug, not a business refusal). Nothing open.
- **10.5b The late messages** (split on its plan, 1405/09/21, from 10.5; the split stays in
  docs/ROADMAP.md under 10.5). At 09:00 Tehran time, once per work order, to its contractor on
  the day after its return day while pieces are still with him (ADR 0042), and one summary a day
  to the manager, only when a work order is late; group «دیرکرد». To ask in its plan, proposed on
  10.5's plan: whether the summary goes to the managers only or to the owner too; no message
  after 20:00 (the day's run waits for the next morning), so an SMS never wakes anyone; a work
  order that became late while «دیرکرد» was off gets no message once it is turned on, as a group
  off stops only what comes after (ADR 0055). *Done when:* a late work order sends its
  contractor exactly one message, and the manager gets one summary a day only when one is late.
  **Plan approved 1405/09/21** («بقیه پیشنهاداتت درسته») with one change: the summary goes, for now,
  to the owner's one number only, his 0912 number («فقط فعلا مالک بره، همون شماره 0912 … نیاز بود
  بعدا اضافه میکنیم که به فلانی هم بره»), not the managers. As proposed: nothing from 20:00, the day's
  run waiting for the next morning; a work order found late while «دیرکرد» was off stays untold once
  it is on; `reviewer` on sonnet, since the task moves no money and changes no access or login.
  **Done 1405/09/21** (ADR 0057). `LateNoticeRun` (Application, Notifications) behind
  `ILateNoticeRun`, asked every minute by `LateNoticeDispatcher` (Infrastructure, beside the SMS
  queue's worker): due from 09:00 to 20:00 Tehran time when the day has no run; in one save, each
  work order late today (`WorkOrder.IsLateOn`) and never found before queues its contractor's
  message through `ContractorNotices.WorkOrderLateAsync` (its number and the pieces still out, rework
  included) and gets a `late_notices` row keyed by its id, `told` false when the group is off; one
  summary with the count of every late work order to each number of `LateNotices:SummaryTo` that an
  active staff user logs in with by an active number; the day's row in `late_notice_days`, keyed by
  the day. `IClock.WorkshopNow`, Tehran's wall clock, gives the day and the hour from one instant.
  The setting is `LATE_SUMMARY_TO` in both `.env` files and both compose files, carried by
  `scripts/new-env.ps1` with the owner accounts; a number that is not a mobile stops the start; it
  was put in this machine's `.env` and user-secrets from the owner's second slot without being
  shown. One migration (`LateNotices`), both tables out of the audit as `sent_sms` is. No screen
  changed: the owner's SMS page lists both messages already. The tests leave the worker out of the
  API (`ApiFactory`), so it never queues messages in other test classes, and run the day's run
  themselves. Docs: ADR 0057, `docs/design/sms.md` (the plan's decisions, who receives the summary),
  ARCHITECTURE.md (Jobs, Notifications, the ADR list), docs/server.md (step 13; the setting on the
  server as it is). Checks green: all 10 (1168 .NET tests, 379 web, 204 panel and 51 contractor
  screens, 53 stack checks). `reviewer` on sonnet found no broken rule and three questions, none a
  change: the first run's backlog (none: the system starts with new orders only, 3.4 dropped; written
  in ADR 0057, Consequences), the audit left out for two tables (ADR 0057 point 9, and the comment
  of `ExcludeFromAudit` now names system records), and the day spent while the group is off
  (decided on the plan). No local look: no screen changed, and a late work order cannot be made in
  the running app without moving its clock. Afterwards, at the developer's word («انجامش بده»), the
  line `LATE_SUMMARY_TO` was appended to the server's `.env` from this machine's without being shown
  (docs/server.md, part 2), checked by its first four digits and the file's mode, `600 yalfan`; the
  release on the server does not read it yet, so it takes effect with 10.5b's first deploy.

## Phase 11 — Store: three-language catalog

- **11.0 The store's look: the home and a list of bags.** A page that works offline,
  `docs/design/prototypes/store.html`, the developer's photos beside it, like 2.0's: the home and
  one category's list, in two or three variants of the brief's quiet look in the brand's colours
  (O.12b), on a phone and a computer, Persian with a switch to Arabic and English. Made-up names
  and prices. *Done when:* the owner chooses one variant, recorded in `docs/design/store.md`.
  **Built 1405/09/24**: variants A «گالری», B «کاتالوگ آرام» and C «کارگاه», twenty of the
  developer's photos and the bundle for the owner's phone (`docs/design/store.md`). **The developer
  chose B the same day, for now** («فعلا ارام رو بذار»), and asked for more colour and a better
  page: B was redrawn with its colour in large blocks, in three palettes (olive, pomegranate,
  turquoise); **he chose olive** the same day («زیتونی رو بذار»).
  **Done 1405/09/24.** Drawn in one offline page with the developer's twenty photos (WebP, made
  by `store-photos.mjs`, which drops the camera's metadata) and two self-served typefaces;
  `store-bundle.mjs` puts them into one 3.4 MB file for the owner's phone. The developer chose B «for now» and asked
  for more colour («باید روی رنگ امیزی بیشتر و بهتر شدن سایت کار انجام بدی»): the first look kept
  colour to hairlines, so B was redrawn with the colour in large blocks (a band with the prints as
  circles, two collections among the bags, the workshop on a tint, the footer) in three palettes,
  and he chose olive, the brand's own, so the graphic designer's identity (O.12b) stands. His
  answers with it: the real model names come from him (there are many), the words are written by
  him and the workshop, and the workshop puts everything in itself through the panel (recorded
  under Phase 11, for 11.4b and 11.5). The page then kept only B in olive, 852 lines instead of
  1,228; the last commit with A, C and the other palettes is `c607281`. The photos are not
  committed (`.gitignore`), since the repository is public and they show people. ADR 0002 point 9
  amended the same day: the store shows the Rial figure alone.
  How it was checked: screenshots in the installed Chrome through Playwright (a throwaway script,
  not a project test), at 1440 and 390 pixels wide, in Persian, Arabic and English: the home and
  the list, a pattern and a colour chosen together (one bag), a search with no match, and the
  phone's menu and search sheets; Persian digits in Persian and Arabic-Indic in Arabic; every row
  of the grid full with these fourteen bags at five and four across; the script's syntax with
  `node --check`; no page error (the only console line a missing favicon). `check.ps1` green on
  the built state (11 checks; nothing in it is product code). Not seen: on a real phone, in
  Safari, by the owner.
  No reviewer run, because nothing in it is product code; every price drawn is the Rial figure
  alone, labelled «ریال», as amended.
- **11.0b The store's look: a bag's page.** In the chosen variant: the gallery, a zoom close enough
  for the stitching, the colours and sizes, the price, «به زودی» where the buyer would pay; and the
  pages around it (the workshop's story, contact). *Done when:* the owner accepts it; the drawing is
  then what 11.3 and 11.3b are built to.
  **Choosing a colour brings that colour's photos up in the gallery** (the developer, 1405/09/24,
  after kifeshikk.com, which he asked to be watched for ideas: «وقتی رنگ رو انتخاب میکنی همون عکس رو
  برات بیاره بالا»); its plan looks at that site's bag pages first (`docs/design/store-brief.md`,
  "References").
  **Built 1405/09/24** (`docs/design/store.md`, "A bag's page"), with two design skills pinned for
  the store at the developer's word (`.claude/skills/`; store-brief.md, "Tools"). Waiting for:
  gallery A or B; and four questions, drawn with a default until answered: is a pattern a fabric or
  a colour (default: one row of circles, each a real bag); one card per pattern or per model
  (default: per pattern); how a buyer orders before Phase 12 (default: the contact page); are the
  three groups the workshop's own (default: kept). Then the owner sees it.
  **Done 1405/09/24.** Drawn in the same offline page as 11.0: a bag's page (the gallery and a
  full-screen zoom; the pattern as circles cut from each bag's photo, which bring that bag's photos
  into the gallery; sizes for a model that has them; the Rial price; «به زودی» with the contact
  link, not a disabled button; four folding details; related bags), the workshop's story and the
  contact page, whose phone and address are placeholders, since the repository is public. Drawn
  with two galleries; **the developer chose B** («ب به نظرم بهتره»), one photo with its small photos
  beside it (under it on a phone), and **kept the plan's four defaults** («بقیه همون که گفتی»): a
  pattern is one row of circles, the list has a card per pattern, a buyer orders through the
  contact page until Phase 12, and the three groups stay. A was then removed; the last commit with
  it is `8e4e76c`. With B alone, a rail or row with more photos than fit scrolls on its own and
  keeps the current small photo in sight. With it, at the developer's word, two design skills
  pinned for the store (`.claude/skills/`: Anthropic's frontend-design for the plan and critique of
  each store page, and an audit after Vercel's web-design-guidelines for its built code, from
  11.2), and three marks of a page made by a tool removed from 11.0's drawing (labels above
  headings, a middle dot, arrows after links; store-brief.md, "Tools"). Found: the developer's
  photos are at most 1280 px, a messenger's size, so the zoom cannot show the stitching; O.12 now
  asks for the camera's full size, sent as a file. What follows for 11.1, 11.4b and 11.5 is in
  `docs/design/store.md` ("What it asks of later tasks").
  How it was checked: the installed Chrome through Playwright (throwaway scripts, not a project
  test), at 1440 and 390 pixels: a card opens its bag; a pattern brings its photos, keeps the focus
  on its radio and replaces the address; the arrow keys move between patterns; a size; an open
  detail stays open; the zoom (focus on its close button, the arrow keys, closer by a click, moved
  by the mouse, Esc back to the photo); Back to the home; on the phone a swipe moves the current
  small photo, a tap brings its photo, a tap takes the zoom closer, and the keyboard's focus ring
  shows; eight photos scroll in the rail and the row, never the page; screenshots in Persian,
  Arabic and English; the bundle opened offline from the disk with no network request; the
  script's syntax with `node --check`; no page error (the only console line a missing favicon).
  `check.ps1` green on the built state (11 checks: 1,168 .NET tests, 379 web tests, 204 and 51
  screenshots, 54 stack checks; nothing in it is product code). Not seen: on a real phone, in Safari, by the owner.
  No reviewer run, because nothing in it is product code.
- **11.1 Store API.** Public catalog endpoints with locale and currency, caching. *Done when:* a
  product is returned in the asked locale with a clean fallback to Persian.
  **Plan approved 1405/09/24** («بریم»), with the phase's open questions answered in it: Arabic and
  English visitors see no price, for now («فعلا قیمت رو نذاری برای اون ها تا بعد شاید عوضش کردیم»);
  the retail price to everyone, a wholesale price only after an approved buyer's login (13.1);
  Arabic and English text in optional fields on a model's store page (11.5), Persian until then;
  a new model out of the store until turned on; English the third language.
  **Done 1405/09/24** (ADR 0060). A switch per model, `Product.IsInStore`, off for a new one and
  for every existing model (migration `ProductInStore`), turned by every staff role through
  `POST /panel/catalog/products/{id}/show-in-store` and `…/hide-from-store`, audited, and said in
  the owner's history of the model («مدل در فروشگاه گذاشته شد», «مدل از فروشگاه برداشته شد»;
  `HistoryFieldName.InStore`). The store's door, with no login: `GET /store/{locale}/catalog`, every
  shown model newest first with its patterns and the groups, fabrics and colours they use, in one
  answer for the store's server to keep and filter, and `GET /store/{locale}/bags/{number}`, a bag's
  page with its sizes and each pattern's sizes. What is shown is decided in one place
  (`StoreShelf`): an active model turned on; its active bags whose fabric and colour are active; a
  model with none left out; an inactive group dropped; a hidden model answered as a missing number.
  A pattern is keyed by its lowest bag number, a pattern's size by its bag's number. Every text
  comes as `{ text, lang }`, in the asked language or in Persian, each on its own. Its own API
  document, `store`, committed ahead of the store's code. A found answer is
  `Cache-Control: public, max-age=60`, everything else under `/store` `no-store`, by the path.
  `RouteAccessTests` has a third door: every `/store` route open, read only, with no policy.
  The currency was dropped from the task: there is no price yet (11.5), and only Persian pages
  will show one.
  Found: the two guard tests caught what the first build missed (the store's routes belonged to
  no door; the switch was audited but unnamed in the history's vocabulary). The reviewer (opus)
  found no broken rule; it asked for four more tests (an Arabic description that exists, a size's
  fallback, `no-store` on every refusal, the lists without a hidden model's items), all added; found
  that an address no store route answers had no `Cache-Control`, so the header moved from a filter
  on the routes to the path; and asked about what can be read from the answers: a bag's SKU (the
  model's number and the bag's key), how many models and bags are hidden (gaps in the numbers),
  and when a group, fabric, colour or size was entered (version 7 ids). Accepted and written in
  ADR 0060 point 7, with why: the SKU is the bag's label, a count says neither which nor what, and
  the model's number is what the workshop says on the phone.
  How it was checked: `StoreTests` (21 tests and cases: the switch, inactive data, keys and sizes,
  each language's fallback, the lists, unknown languages, no login, the cache headers, every
  property name sent, who may turn the switch and its audit), the history's line in
  `ChangeHistoryTests` and the panel's `historyLines.test.ts`, the third door in `RouteAccessTests`,
  the contract in `ApiDocumentTests`. `check.ps1` green (11 checks: 1,194 .NET tests, 380 web
  tests, 204 and 51 screenshots, 54 stack checks). Not checked: on the server (the next release),
  and from the store's own code (11.2).
- **11.2 Store shell.** `web/store` on Next.js in the workspace (ADR 0048): locale in the URL, RTL
  and LTR from one stylesheet, message files, the chosen look's colours and fonts served by the
  store itself, `hreflang`, sitemap. *Done when:* the same page renders correctly in fa, ar and en.
  **Plan approved 1405/09/24** («بله انجام بده»), with 11.2c (the store's screenshots and behaviour
  tests) and 11.3c (the story and contact pages, which no task held) split off in it, and these
  left out, each with its reason: search (with the list, 11.3); the groups' lists, story and contact
  answering 404 until their tasks (the store is not public before 11.7); no year in the copyright
  line (it goes stale); no place held for the trust seal or Instagram (an empty box reads as
  unfinished); `/` always to `/fa` (many Iranians' browsers are in English, and English pages show
  no price).
  **Done 1405/09/24** (ADR 0061). Next.js 16.4.6, every page drawn for each visit; the language is
  the address's first part, read anywhere through Next.js's root parameters; `/de` and other
  addresses with no language of the store's answer 404 with the Persian not-found inside the
  store's frame. The header (the line above it, the wordmark, the groups and the story, the
  languages), the phone's menu as a `<dialog>` sheet from the foot of the screen, the footer in the
  store's colour, the language switch as three links keeping the path and query, the first page's
  band with its headline and groups, not-found and error pages, and a last-resort page in all three
  languages. The drawing's theme by role in `src/app/globals.css`, now read by the colour test
  too; Vazirmatn (Arabic and Latin letters apart) and Cormorant Garamond served by the store from
  the Fontsource packages; the icons drawn on the store's cream by `npm run icons`; the browser's
  bar in that cream, held to the theme by a test. `canonical`, `hreflang` with `x-default` to
  Persian, and `/sitemap.xml`. The catalog read on the store's server only, given up after 5
  seconds, kept a minute per language (`shelf.ts`: the old copy answered at once and renewed behind
  it, one request at a time, the last copy kept when the API fails); when there is none, the
  header and footer are drawn without the groups and the page fails inside them. No request to
  another domain: Next.js's usage data and its registry check off, no `X-Powered-By`. The proxy's
  image installs only the panel and the app, so Next.js stays out of it.
  Found while building: Next.js's own not-found page (bare, English) showed for `/de`, since every
  address matches the language's segment and `global-not-found` is never reached; the frame now
  falls back to Persian. A catalog failure in the layout would have skipped the store's error page,
  so the layout draws the frame without the groups instead. The build sent its usage to
  `telemetry.nextjs.org` and asked npm's registry for advisories; both found by logging the
  process's requests, and switched off. The footer's wordmark stretched on a computer, the first
  page's band ran into the footer on a phone, and the error page's button had no underline (a
  button takes none from around it); all three fixed after looking at the pictures. The audit
  (`web-design-guidelines`) found ten points, all fixed: headings balanced; many or long groups
  wrap in the header's row and on the first page instead of running off the screen; the sheet
  keeps its scroll, clears an iPhone's home bar and holds the page under it; the brand's and the
  languages' names kept from the browser's translation; `theme-color`; a hover on the menu's rows;
  the tap's colour, `touch-action` and no bounce with a mouse. Kept as they are, with the reason:
  `/` to Persian, no outline on `main` (the skip link's target only), a tap on the sheet's backdrop
  closing it (Esc and the close button for the keyboard), English words in sentence case as drawn
  (the developer's to change). The reviewer (sonnet) found no broken rule and asked two questions,
  both taken: a failed renewal was tried again on the very next visit, so an API that is down was
  asked once a visit and the log got a line a visit; it now waits ten seconds (ADR 0061 point 16,
  with its test); and the last-resort page drew its own `<html>` without the store's faces, now
  named on it.
  How it was checked: unit tests of the shelf (single flight, a copy per language, the old copy
  renewed once, the last copy kept and the ten seconds' wait, the first failure and the retry) and
  of the languages (addresses, alternates, sitemap, every key of Arabic and English present,
  non-empty and not Persian); the colour test over the store; the built store walked in the
  installed Chrome against the API on a throwaway database with sample groups: each language at
  390 and 1280 px (status, `lang`, `dir`, title, canonical and alternates, no sideways overflow,
  faces loaded), the menu (opens, focus inside, Esc, focus back), the not-found pages, the skip
  link, the sitemap, the API down (500, the frame without groups, the Arabic error page), nine
  groups at 320 to 1280 px; every outgoing request of the store's process logged, the only ones the
  API's catalog, once per language. `check.ps1` green (11 checks: 1,194 .NET tests, 398 web tests,
  204 and 51 screenshots, 54 stack checks with the new proxy image; the web checks run again after
  the review's fixes). Not checked: on the server (11.2b serves it), and the store's own
  screenshots (11.2c). The Arabic words are to be read by a native reader before 11.7.
- **11.2b The store in the stack.** Its image, its site behind the proxy (ADR 0052), checked by
  `stack-check.ps1`. *Done when:* the stack check opens the store's page through the proxy.
  From 11.2 (ADR 0061): the proxy's Content-Security-Policy (`script-src 'self'`) refuses the
  inline scripts Next.js writes into each page, so the store's site needs its own (a nonce or
  hashes); the store's server reads the API at `YALFAN_API_URL` and writes its addresses on
  `YALFAN_STORE_URL`; the image runs `next start` with no request to another domain.
  **Plan approved 1405/09/25** («حالا شروع کن»), split in it into this task and 11.2d (the store on
  the server). Of its two questions, the developer answered that the store waits until 11.7 to go
  on the server, with no release now («فروشگاه تا ۱۱.۷ منتظر بمونه فعلا نیازی به ریلیس نیست»); where
  it is served from, the plan's recommendation, was approved with the plan.
  **Done 1405/09/25** (ADR 0062): the store on the same Iranian server, at `yalfan.ir` from 11.7,
  its speed abroad measured then. `yalfan/store`, Next.js's standalone server (42 MB on
  `node:24-slim`), as uid 10002, read only, no capability; `npm run start` runs the same server
  (`start.mjs`, the built files copied in by `copy-static.mjs`). The store's pages send their own
  Content-Security-Policy, the panel's with a nonce of 128 bits per page (`src/proxy.ts`,
  `src/security/policy.ts`, held to the Caddyfile's by a test). The Caddyfile: the headers in
  `common_headers`, the panel's policy written once (`policy`, set always at the apps, only where
  missing at the store), the third site `STORE_HOST` all to the store's server, `/health` refused,
  compressed by Caddy. Two internal networks, `store-front` and `store-api`; the API answers `api`.
  The API's `/store` door is forwarded at no host, so no request limit on it; none on the pages
  until 11.7. Kept off the server: the compose profile `store`, `STORE_HOST` falling back to
  `store.localhost`, the store's image built and checked but not in the shipped file, so
  `deploy.ps1` is unchanged.
  Found while building: `next start` does not serve a standalone build, hence `start.mjs`; Next.js's
  build type-checks the unit tests against Vitest, which the image's install lacks, so they are
  left out of its context; Next.js's dev server writes an `AGENTS.md` into the app (deleted, not
  committed). A page that does not exist comes from the server as Next.js's bare shell
  (`<html id="__next_error__">`), drawn by its scripts, the same without `proxy.ts`: from 11.2, the
  root layout under the language's segment; its 404 and `noindex` are right, and it is handed to
  11.2c. The reviewer (sonnet, the developer's choice) found no broken rule and raised three points:
  the store's server reaches every API route under `api` (accepted, with the reason, ADR 0062 point
  11); a browser's `Purpose: prefetch` of a page passed without its nonce (fixed, the matcher lets
  only Next.js's own data prefetch through; each prefetch's header checked against the built
  store); the apps' policy now `defer` (no change: Caddy's adapted configuration of the old
  Caddyfile shows the block deferred by its `-Server`).
  How it was checked: the unit tests of the policy and the nonce; the API's hosts as compose passes
  them; 20 new stack checks: the store's headers, the nonce on every script and new each page, the
  three languages and directions, `/` to `/fa` with a 307, a built file cached a year under the
  proxy's policy, a missing one, a missing page with `noindex`, neither `/health` nor `/store/`
  reached from outside, zstd, HTTP redirected, the store's server reading the door, with no route
  out and no database, not root, the proxy and the API still going out by the proxy's network, the
  store's log clean, and Chrome at a phone's width: Persian, right to left, the faces, nothing
  refused, the menu opened by its script. The store's server held about 65 MB after the checks.
  `check.ps1` green (11 checks: 1,194 .NET tests, 402 web tests, 204 and 51 screenshots, 74 stack
  checks; all run again after the review's fix). Not checked: on the server (11.2d).
- **11.2c The store's screenshots and behaviour tests.** The store's pages in the pinned Playwright
  image, as the other apps' (ADR 0028): Next.js built inside the image, a stand-in API for the
  store's server, each language at a phone's and a computer's width, the phone's menu, the
  language switch, the not-found and error pages; run by `check.ps1` and CI. Split from 11.2 in its
  plan (1405/09/24), so each diff stays small. *Done when:* the store's screens run in `check.ps1`
  and CI, and a page changed on purpose needs its pictures updated.
  Found in 11.2b (1405/09/25): the server sends a page that does not exist (`/fa/xyz`, `/de`) as
  Next.js's bare shell, `<html id="__next_error__">` with an empty body, and the store's not-found
  page appears only once its scripts run; the 404 and `noindex` are right. Not caused by 11.2b (the
  same without its `proxy.ts`): the root layout sits under the language's segment, which Next.js's
  own docs name as the case for `global-not-found` (experimental). To be looked at with the
  not-found pages' pictures here.
  **Plan 1405/09/25:** the bare shell looked at first. Next.js 16's own code and a run of the built
  store showed it is how Next.js recovers from any page that throws before its first byte, the
  error page's 500 too, not the root layout under the language's segment. The plan recommended
  leaving it, with the reason, and the developer answered «باشه»; the plan was approved («باشه
  ادامه بده»).
  **Done 1405/09/25** (ADR 0063): `npm run screens` in `web/store`, through the same
  `web/scripts/screens.mjs` and image as the other apps, with the store's `.next` a Docker volume of
  its own (`yalfan-screens-store-next`). `npm run build`, then `screens/serve.ts` (run by Node 26
  itself): two standalone stores from the one build, one reading a stand-in API answering the
  catalog from `screens/sample.ts` (made up, the drawing's three groups, one with no English), one
  reading an API that answers 503; the stand-in's door opens once both answer. 21 pictures
  (`home`, `not-found`, `error` × fa, ar, en × desktop, phone; `menu` × fa, ar, en on the phone,
  852 KB) and 9 behaviour tests: the menu (focus, the keyboard never behind it, Esc, a tap outside,
  its close button, a link; the focus back on its button), the language switch (the page and query
  kept, `lang`, `dir`, `aria-current`; `/` to `/fa`), "not found" (404, `noindex` in the server's
  HTML, `/de` in Persian, the way home), the error page (500, «دوباره امتحان کنید» asking the server
  again). On every page: no error thrown, nothing refused by its Content-Security-Policy, no request
  to another address, no request the stand-in could not answer. The screens are type-checked with
  the store (its `tsconfig.json`) and left out of its image (`Dockerfile.dockerignore`);
  `@playwright/test` 1.65.0 is the store's development package. `check.ps1` has `store screens`, CI
  a step "Store screens".
  Found while building: in Chrome, the Tab after a modal `<dialog>`'s last stop goes to the browser's
  own bar, not round the dialog, so the test holds that the focus never reaches the page behind it.
  The reviewer (sonnet, the developer's choice) found no broken rule and raised three points, all
  taken: Playwright had gone into the store's `dependencies` (fixed, the lock then adding only the
  development package and correcting the store's `typescript` range to its `~5.9.3`); the retry
  test could be passed by a link's prefetch (it now waits for the click's own request, with `rsc`
  and no prefetch header); the checks after a test's steps hid a step's error (now soft).
  How it was checked: the pictures taken twice gave the same pixels; one Persian sentence of the
  first page changed on purpose failed `home-fa` at both widths and the Persian menu (236 pixels
  each) and was put back; the retry test, its click taken out on purpose, failed. `check.ps1` green
  (12 checks: 1,194 .NET tests, 402 web tests, 204, 51 and 30 screenshots and behaviour tests, 74
  stack checks; all run again after the review's fixes). Looked at: every picture, three languages
  and both directions right, the frame without its groups on the error page; nothing in the look to
  change here.
- **11.3 Catalog pages: the home and the lists.** Server-rendered, filters in the URL. Stock state
  waits for finished stock (6.6). *Done when:* pages are server-rendered and pass a basic SEO and
  accessibility check, and match the drawing at both widths (screenshots, ADR 0028).
  **Plan approved 1405/09/28** («خوبه این رو انجام بده»): the pages before the photos, since a bag with
  no photo yet is a state the store always has; what the drawing has and the catalog has not moved to
  the task that brings its data (photos, the prints as circles and the workshop's photo to 11.4; the
  price, its order and the collections to 11.5); the search split off into 11.3d. Asked in it whether a
  buyer should look for a bag by its print too: «میتونه خوب باشه که با طرح هم ببینه مثلا پلنگی مثلا
  گلیم … ولی این ها فقط برای سرچ کردن هستش», recorded under 11.5.
  **Done 1405/09/29** (ADR 0064). The first page: the band with every group, twenty bags, the
  newest models first (every bag when there are no more; every model before any model's second pattern),
  with the way to the rest, the workshop's three steps. The list, `/fa/bags`: one group and any number of colours, chosen by
  links and kept in the address alone, the count read out, no choice offered empty, forty cards a page;
  its title, description, canonical and `hreflang` per group and page, a choice of colours pointing to
  its group's list; `/sitemap.xml` with the list and each group's. A card per pattern, one link and one
  stop of the keyboard, its 4:5 frame with the label sewn on the bags until a photo comes. The header
  marks the list that is open. Numbers and counts in each language's digits and forms (Arabic's six).
  Persian names in English headings now in Vazirmatn, not the system's face (from 11.2, seen here).
  `next dev` run by an agent had written an `AGENTS.md` into the store; switched off.
  Found while looking at it: the phone's list wider than the screen (a grid column sized to its
  chips), a chosen colour out of sight at the end of its row, an English «1» that read as «I», a long
  group's name past a phone's edge on the first page; all fixed, the first two held by tests.
  Checked: `check.ps1` green on the final code, 12 checks (.NET 1213, web 420, the panel's screens 204,
  the contractors' 51, the store's 59, the stack 74), `WARN` for `vite`'s known flaw (development
  tools only, 3.8d). Seen by eye: the first page and the list in the three languages, the list's last
  page, a choice that leaves nothing, and a store with no bags at all (this last one by eye only, no
  test holds it).
  One full check before that had failed on one picture, `list-fa` at the phone's width, and passed when
  run again. Not taken again and passed by: the cause was Chrome redrawing part of a tile over the old
  one, not the store; the store's picture tests now draw every tile whole (ADR 0063 point 8), and two
  pictures taken in the wrong state were replaced.
  Review (`reviewer` on sonnet): no broken rule; three points, all taken: `nofollow` on every link that
  keeps a choice of colours (a search engine would walk every combination), ADR 0064 point 14 said the
  further pages were in the sitemap (they are reached by the page links), and the first page's twenty
  bags described exactly. The change to the picture tests came after the review.
- **11.3d Search.** Split from 11.3 in its plan (1405/09/28), so each diff stays small. The header's
  field on a computer and its sheet on a phone, as drawn (11.0): a bag found by its model, group,
  fabric and colour in any of the store's languages, and by its print once 11.5 has it; Persian and
  Arabic letters, half-spaces and digits taken as the same; the search in the address like the
  filters (ADR 0064 point 1). Before 11.3b, since it finishes the list it searches. *Done when:*
  «کوله» typed with an Arabic ك finds what it finds with a Persian ک, the search and the filters work
  together, and both widths match the drawing.
  **Plan approved 1405/09/29** («شروع کن»), with two changes to the drawing named in it: the search runs
  on Enter and not on each letter, and what was searched for stands under the list's title with the link
  that takes it off.
  **Done 1405/09/29** (ADR 0065). The search (`web/store/src/catalog/search.ts`), run by the store's server
  over its three copies of the catalog, with no change in the API: every word typed must be in the bag's
  model, group, fabric or colour, in any of the three languages, or be the model's number; letters, marks,
  half-spaces, digits and Arabic's «ال» taken as the same; from the start of a word; words true of every
  bag («کیف», «مدل») never stop it. In the address (`?q=`) beside the group and colours, which narrow
  it and offer only what it found; a new search looks among every bag. The header's field, whose form
  works with no script, and the phone's sheet from the top of the screen. `noindex` and no canonical, and
  `nofollow` on every link that keeps a search.
  Found while looking at it: a long word pushed the phone's page wider than the screen; Esc emptied the
  sheet's field before it closed it; the count stood alone in an empty row when a search left one colour
  (now at the end of the last row of chips). All fixed, the first two held by tests. The stack check
  opened the menu as the header's only button with a sheet, and now as the first of two.
  `web-design-guidelines` over the new code: three points, all taken (the sheet's field shows its focus,
  no red underline under a bag's name, the two fields' shared parts in one place).
  Checked: `check.ps1` green on the final code, 12 checks (.NET 1213, web 439, the panel's screens 204,
  the contractors' 51, the store's 81, the stack 74), `WARN` for `vite`'s known flaw (development tools
  only, 3.8d). The store's 33 older pictures compared point by point with the new ones: changed only where
  the field or its sign stands. Measured on a thousand made-up bags: the slowest search 6 ms. Not seen on a
  real phone: an iPhone's keyboard coming up with the sheet. The developer was given a local copy with
  made-up bags before the commit.
  Review (`reviewer` on sonnet): no blocker; two points, both taken, with a test each: half of a word true
  of every bag («پار» of «پارچه», "mo" of "model") found the whole store, so those words now count only
  whole; and the language switch's links kept a search, or a choice of colours, without `nofollow`.
- **11.3b A bag's page.** Its gallery and zoom, colours and sizes, «به زودی» in place of the cart.
  *Done when:* the same checks as 11.3.
  **Plan approved 1405/09/29** («اره»), the page in what the catalog has today, as 11.3, and with it: the
  gallery and zoom split off into 11.4c, after the photos; the bag's code in the «به زودی» block, not in
  the drawing, since the buyer orders by telephone; no care or delivery text until the workshop writes
  them, the drawing's being made up; the review on `sonnet`, as no money or access is touched.
  **Done 1405/09/29** (ADR 0066). `/fa/bags/109?p=8`: the way back, the photo's frame with the sewn label
  beside a column that stays in view, the model's name with its fabric and colour, its group and the
  workshop's words; the patterns and sizes as links, the address the only place they live, a choice
  taking the place of the one before it, another pattern keeping the size when it is made in it; the
  «به زودی» block with the code of the very bag chosen, always written left to right; four bags beside
  it, one per model, the same group first, from the next one round. No change in the API or the panel.
  One canonical address per model, in the sitemap. The store's copies now hold each bag asked for too
  (only for a number the catalog has), renew one older than ten minutes before showing it, and never
  keep "not found".
  Found on the way: checked against the real API, a model taken off the store and put back stayed "not
  found" past its minute, because that answer was kept like any other; now held by a test. The code's
  digits stood apart («۱ ۰ ۹») in the face's equal-width figures. The frame's label, rewritten in relative
  sizes, had moved every older picture by a fraction of a pixel; put back, and the older pictures are
  unchanged.
  `web-design-guidelines` over the new code: one point, taken (no word left alone on a paragraph's last
  line).
  Checked: `check.ps1`, 12 checks green on the final code (.NET 1213, web 456, the panel's screens 204,
  the contractors' 51, the store's 97, the stack 74), `WARN` for `vite`'s known flaw (development tools
  only, 3.8d); the store's screens failed once in it on two pictures taken before the last line's fix,
  were taken again and looked at, and every frontend check run again. Against the real API on a
  throwaway database: models with and without sizes, one not in the store, one taken off and put back, a
  bag switched off. Not seen on a real phone.
  Review (`reviewer` on sonnet): no broken rule; two questions and a note, answered in ADR 0066 (how late
  a change may show on a quiet store, that "not found" is not kept on purpose, a Persian name in an
  English title).
- **11.0c The store's look, second pass.** Added 1405/09/29 from the developer's look at 11.3b: «خوبه
  برای شروع ولی خب طرحت اینقد ساده اس که مثلا یه برنامه نویس خیلی ساده هم میتونه ای فرانت رو بزنه
  امیدوارم در اینده برنامه ای برای تغییرش داشته باشی». The missing photos are only a part of it: the
  look itself is even frames in an even grid, chips and hairlines, with nothing of the workshop's own to
  remember it by, and the prints, the one thing no other shop has, are nowhere but inside the photos.
  Drawn first, with the developer's own photos (`artifacts/photos`), as 11.0 was: the home, the list and
  a bag's page, in at least two directions that differ in layout, type and use of the prints, not in
  palette. To start from, none decided: the print as the page's own material (a close crop of the
  cloth, large, behind or beside the words); the stitch and the sewn label as the store's lines; a
  layout that breaks the grid; a Persian face for headings with a character of its own; motion that
  belongs to a bag (the photo growing from its card, the cloth changing with the pattern chosen).
  Kept: the brand's colours (O.12b), the brief's speed targets, the three languages, the keyboard, and
  how the pages work (ADR 0064 to 0066), so building it changes the look and not the logic. Then split
  into building tasks, page by page. *Proposed before 11.3c*, because the story, the contact page and the
  gallery (11.4c) would otherwise be built twice. *Done when:* the developer has chosen a direction from
  the drawings, recorded in `docs/design/store.md`.
  **Done 1405/09/30** (`docs/design/store.md`, "The second look"; `docs/design/prototypes/store-look.html`).
  Drawn in two steps, since he asked that it cost less: the first page in two directions, with the photos of
  the workshop's Instagram page, which he gave: «چهل‌تکه», patches of photo and cloth sewn edge to edge, and
  «طاقه», cloths hung from a rail. He took the first («همون الف»), the assistant's proposal, and turned it down
  when its list and a bag's page were drawn: «همه چی رفته توی هم دیگه ادم سرگیجه میگیره … برش گردون به همون
  قبلیه یا اینکه از این استفاده کن فقط», with a page of his own. **That page is the look chosen.**
  Changed in it, each for a decision already made or a fact: its photos, which were other brands' bags, are
  the workshop's; Rial, and no price in Arabic and English; «به زودی» with the bag's code in place of the cart
  (until 12.2); fonts from the store itself; no sentence not known to be true (hand sewn, natural cloth, twelve
  made, shipping everywhere); its small golden words darkened, since they could not be read (2.5 to 1).
  What was learned: the prints are busy in themselves, so the page around them must be quiet. The complaint
  about the first look was the missing photos and the plain first screen, not its order and its space.
  Checked in Chrome by script: no error, no request elsewhere, no page wider than its screen, a cloth chosen
  brings its bag's photos and keeps the place on the page, the filters and the phone's menu. Looked at in fa at
  both widths, in ar and en on a sample. Not seen on a real phone.
- **11.3c The story and contact pages.** As drawn in 11.0b (`docs/design/store.md`), linked from
  the header and footer since 11.2. Their real phone, Instagram and address are asked in its plan;
  the footer's Instagram link comes with them. Added in 11.2's plan (1405/09/24): no task held them.
  *Done when:* both pages render in fa, ar and en and match the drawing at both widths.
  Since 11.0c they are built in the second look (what they hold is still 11.0b's), so they come after 11.4d.
  **Planned 1405/10/03** at the developer's word («شروع کن تسک بعدی»), in the session that had built 3.8d, in a
  worktree of its own (`D:\Yalfan-wt\11.3c`, branch `task/11.3c`) beside 11.4k, with `frontend-design`'s plan:
  no new token; the number as the contact page's one bold thing; rows on hairlines, not a kit of identical
  cards; the story's words beside one tall photo, then the workshop's band. Asked: the number, Instagram, the
  address, the hours, wholesale; and three proposals (the assistant drafts the story, the newest bag's photo,
  the details in the store's files). **Answered the same day** («بکن قبول دارم»): the owner's 0912 line, which
  answers on Eitaa, Bale and Rubika too («مهمه که اون باشه»), switched off for login if it is a login number;
  Instagram `yalfan_bag` «فعلا»; the address from a document he sent; 8 to 8 on working days for now, since an
  AI assistant is to answer people later; wholesale buyers call the same number; the three proposals kept.
  **Done 1405/10/03** (ADR 0077).
  - The pages: `/{locale}/story` and `/{locale}/contact` (`web/store/src/app/[locale]/`), each with its title,
    description and other languages, in the sitemap. The contact page: its heading and how to order beside a
    list of hairline rows, the number in large type (a `tel:` link, in a `<bdo>`), its messengers (named on
    the Persian page only) and hours, Instagram, the address; the wholesale buyers' box. The story: its title,
    the first paragraph in the larger face, two more, beside the newest bag's first photo, which opens it, its
    name the caption; the woven ground with no photo or no catalog; the workshop's band under it, its link to
    every bag (`Workshop.tsx` now takes its link). The footer gains Instagram, which waited for its address.
  - The details: `web/store/src/shell/contact.ts` (the number and Instagram once, the number as each language
    reads it, with its test); the address, hours and story in the three message files; `instagram` in the
    shell's words.
  - Found by looking at the pictures: the Arabic number's groups in the opposite order, «+٠٩٥٤ ٤٢٥ ٩١٢ ٩٨»:
    Arabic-Indic digits are right-to-left text to the bidi algorithm and `dir="ltr"` alone does not reorder
    them; a `<bdo>`, as a bag's code has, put them right. Also caught on the way: the message files' test reads
    only strings, so the story's paragraphs are named fields, not a list; and the photo indexed from the card
    is `undefined` to TypeScript until checked.
  - `web-design-guidelines` on the two pages, `contact.ts` and `Workshop.tsx`: nothing to change in the code.
    Answered, not changed: the hours written in each language's words rather than `Intl.DateTimeFormat` (a
    fixed sentence of the workshop's, in its language's digits); «us» in the words, and «Our story» in sentence
    case, the store's own voice (the copy is the workshop's to change).
  - Tests: the store's screens, 14 new pictures (both pages in three languages at both widths, the story with
    the catalog unreadable) and 52 changed by the footer's new link, every one looked at in part (the two
    pages in Persian at both widths, the English contact page, the Arabic number, the story without a photo,
    the footer at both widths); the menu's link opens the story, no longer "not found"; the sitemap and the
    pages' headings and landmarks include both pages.
  - Added on seeing the pictures (1405/10/03: «بگو که تلگرام هم داریم که مشتری های خارجی بتونن پیام بدن با
    تلگرام»), in another session, this one being closed: Telegram, a row under the number on the Arabic and
    English pages, its link opening a chat with the same number (ADR 0077 point 4); four pictures taken again.
    The address and the pictures approved by him the same day («درسته انجام بده»). This addition came after the
    review below and was not reviewed. Checks on `main` with 11.4k and 3.9c in it:
    `check.ps1` `web` 8 of 8 (485 web tests, 216 panel, 51 contractor and 140 store screens) and `dotnet` 3 of 3
    (1312 tests, one skipped, 11.4k's), `stack-check.ps1` 95 of 95.
  - Checks: `check.ps1 -Only web`, all 8 passed (483 web tests, 216 panel, 51 contractor and 140 store
    screens; `web audit` `PASS`); .NET and the stack not run, nothing of theirs changed. The diff holds no phone
    number but the one chosen. `reviewer` on sonnet («اره بکن») found no broken rule: the one number in the diff
    and nothing tying it to login, the docs saying it is switched off before the push; the number's bidi and
    digits; the headings, the photo link's name and the `<dl>`; the story without a catalog, logged; no text in a
    component, no `left`/`right`, no resource from another domain; the routes before the catch-all.

- **11.4 and 11.4b The photos, in the panel.** 11.4 was "upload, resizing, modern formats, alt text per
  locale", 11.4b "the operator adds a bag's photos, orders them and picks the first". Built as one after the
  developer turned down a plan that was the upload's inside alone: «در جریان که هستی ما عکس ها رو آپلود نمیکنیم
  / ما یه محیط درست میکنیم که خودشون بتونن عکس ها رو اپلود کنن و اسم هاشون رو هم بذارن» (1405/09/30). The plan
  approved the same day («شروع کن تا زود تر بخش فروشگاه رو تموم کنیم»): the photos per fabric and colour on the
  model's page, and the store's switch, which 11.5 was to place; the photos in the store moved to 11.4d, their
  backup split off as 11.4e, videos left until after 11.7.
  **Done 1405/09/30** (ADR 0067). The model's page ends with «فروشگاه»: the switch, the sentence that what is in
  the store is seen by everyone, and a strip per fabric and colour. Photos are chosen several at once or
  dropped from the computer, sent one after another, each shown when it is ready, a refused one named by its
  file; dragged by the mouse, by the handle with a finger, or by the arrow keys; the first marked «عکس اصلی»;
  taken off after a question with the photo in it. The history says each. Behind it: six sizes in AVIF and
  JPEG by libvips, files in a volume beside the database, `/photos/*` open and kept for a year, the original
  kept and never served, `check-photos` in the stack's check. A new shared part, `SortableGrid`.
  Found on the way: a JPEG cut in half was taken in with a grey half, since libvips' thumbnail does not notice
  a file that ends early; the file is opened first now, and a test holds it. The screenshots did not wait for
  photos far down the page, which a browser asks for only when near; they do now.
  Checked: .NET 1234, web 464, the panel's screens 212 (seven new behaviour tests, a finger's drag among
  them), the contractors' 51, the store's 97, the stack 78, `WARN` for `vite`'s known flaw (development tools
  only, 3.8d). In Chrome against the real API on a throwaway database, with the workshop's photos: chosen, one
  refused, dragged, taken off, the history read. How long a photo takes, and that nobody else waits for it:
  ADR 0067 point 16. Not seen on a real phone, nor with an iPhone's own photos.
  Review (`reviewer` on sonnet, the developer's choice; opus was proposed for the open route): no broken access,
  money or layer rule. Fixed: the API itself refuses a photo of a fabric and colour no longer made, which only
  the panel did; a photo is held once in memory, not three times. Answered in ADR 0067: two people adding the
  twelfth at once, a photo taken off that a browser has already seen, files left by a server that stops dead
  (11.4e).
- **11.4d The second look, built: the photos in the store, the card and the list.** Split from 11.0c
  (1405/09/30). **Split again 1405/10/01 in its plan** into 11.4d, 11.4f, 11.4g and 11.4h (the developer:
  «شروع کن»), because as written it held three pages, a change to the API, two places in the panel and
  some fifty of the store's pictures made again: more than one session, and costly, since each message
  sends the whole conversation again. The card comes first, since all three pages show it.
  Its colours are today's, its sizes and rounded corners go into `web/store/src/app/globals.css` first. How
  the pages work stays (ADR 0064 to 0066). From 11.4 (ADR 0067): the store's API answers a bag's photos,
  `/photos/*` is forwarded at the store's host too, and each page asks for the size it shows.
  From 11.3 (ADR 0064 point 11): the photos take the place of the label in each card's frame, the second
  one under the pointer; a bag with none shows the drawing's woven ground. The card as drawn: the model, its
  fabric and colour, and the model's other cloths as small circles, three and then a number, each a square
  cut from that bag's own photo until there is a photo of the cloth (11.4g). The list: its title and count,
  the filters in one tinted box, the grid. A bag's page shows its pattern's first photo in place of the
  label (the rest is 11.4f). No `style` attribute written by the server: the store's policy refuses it (ADR
  0062). Left out, with the reason: the price (11.5), the drawing's «جدید» on a card (the workshop has not
  said how long a bag is new), the print's row of the filters (11.5).
  *Done when:* the list and the cards (the first page's row, the four beside a bag) match the drawing in fa,
  ar and en at both widths, with a bag of one photo, of several and of none; the stack's check reads a photo
  at the store's host.
  **Done 1405/10/01** (ADR 0068). The store's API gives each shown pattern's photos (the catalog a card's two,
  a bag's page all), never one of a cloth no longer made or of a model out of the store; the store shows them at
  its own address, Caddy handing `/photos/*` to the API there too, its server forwarding only that pattern where
  nothing stands in front; AVIF and JPEG in the width each page shows; the second photo only where a pointer
  hovers. The card, the list and the theme as drawn, with three differences recorded with their reasons in
  `docs/design/store.md`, "Built so far". A bag's page shows its pattern's photo in place of the label. The
  sample's photos are drawings (`screens/drawings.ts`).
  Found on the way: the API refused every photo at the store's host, which was not among its `AllowedHosts`; the
  stack's new check found it, and the store's host joined them (ADR 0008 point 13). The list's filters were wider
  than a phone, the box's grid sized by its widest row; fixed before the pictures.
  Checked: .NET 1236, web 469, the panel's screens 212, the contractors' 51, the store's 101 (three new: a card's
  photo and its second under the pointer and the keyboard, none asked by a phone, a bag's photo named and in its
  width), the stack 80 (one new), `WARN` for `vite`'s known flaw (development tools only, 3.8d). Audited with
  `web-design-guidelines`: two images without their size, fixed. Looked at in fa and en at both widths against a
  stand-in API; not with the workshop's own photos, nor on a real phone.
  Review (`reviewer` on sonnet, approved by the developer): no broken rule. Its one note, a photo just taken off
  named for a minute by the kept catalog, is answered in ADR 0068's consequences.
  Left open: whether the workshop can photograph each cloth from close up (11.4g), asked again 1405/10/01;
  answered the same day: yes, the developer asks the workshop, and 11.4g is built meanwhile.
- **11.4g The colours guessed from a bag's photo.** Was "the cloth from close up" (split from 11.4d,
  1405/10/01: one photo per fabric and colour, put in where the fabrics are). **Turned in its plan the same
  day by the developer**: no photo of the cloth is taken («عکس پارچه نیازی نیست … میتونیم از هر عکس یه دایره
  کوچیک جدا کنیم»), so a circle stays a cut from each bag's own photo (ADR 0068 point 12), and choosing it
  brings that bag's photos. Decided with it, from the workshop's practice:
  - **Colour does not matter in production at all** («توی تولید رنگ خیلی مهم نیست یا شاید بهتر بگم که اصلا
    مهم نیست»): the workers are given only the model, and a buyer buys the colour he wants, the one in the
    photo («چیزی که توی عکس هستش فروخته میشه»). So the store's bags are to come from the photos, not from the
    model's fabric × colour bags (ADR 0016, ADR 0060): a bag's colour is what its photo shows.
  - **The fabric does not matter in production, but does in the store**: the operator is asked it when he
    puts the photos in, and when he leaves it empty the store says nothing («اگه چیزی توش ننوشت ماهم چیزی
    نمینویسیم»).
  - **Two prints that differ under one name are fine** («ممکنه دو تا نقش گلیم باهم متفاوت باشن ولی اهمیت
    خاصی نداره»): what is sold is the one in the photo.
  - **The colour and the fabric stay for the buyer**, answered the same day: a buyer searches «کیف زرد» on
    Google or «کیف رودوشی زرد» in the store and must find every yellow bag, so the colour filter stays and
    search counts the colour («فیلتر رو ما خراب نمیکنیم و از بین نمیبریم … باید رنگ و جنس پارچه برای مشتری
    وجود داشته باشه»). **The backend guesses the colour from the photo** («رنگ رو میتونیم بسپاریم به سیستم بک
    اندمون که رنگ رو حدس بزنه»), and the circle cut from the bag shows it; **no colour word is written under a
    circle**, which shows it itself, but search counts it («فقط توی سرچ کردن رنگ رو باید در نظر بگیریم»). So a
    colour's list becomes a page for search engines (ADR 0064 said not), in 11.6 or with the store's half.
  **Split in its plan** (approved the same day: «شروع کن»): 11.4g the guess alone, first, as the one unknown
  (whether photos with people, streets and prints of many colours can be read at all); 11.4i the store's
  bags from their photos, with the fabric picked from the fabric list (the plan's proposal) and the operator
  putting a wrong colour right. The developer added that the workshop's photos may be committed («در مورد
  عکس ها سخت نگیر … این عکس ها رو خودشون به من دادن که بذارم توی سایت»).
  **Done 1405/10/01** (ADR 0069). Thirteen fixed names (`ColourFamily`); `PhotoColours` in the domain reads a
  photo's pixels: the ground joined to the top or a side set aside with its colours elsewhere, each pixel named
  by OKLab's lightness, chroma and hue, the middle counting more, up to three colours with 12% each. The
  API guesses as it stores a photo, from a copy 160 pixels long (6.4 ms in the middle, 11.9 at most);
  `SaveAsync` answers the colours, which nothing keeps until 11.4i.
  Found on the way: the nearest of some sample shades read every photo as grey, since a photo is paler and
  darker than any sample, so colours are named by hue; an even 3 × 3 blur let the ground search creep across
  a bag's edge, so the softening weighs the pixel itself most; a cream ground read as brown in the shade of its
  folds, so a barely coloured warm pixel that is not dark is cream.
  Checked: on 43 of the workshop's photos with two sheets for the developer (`artifacts/colour-guess`, not
  committed): right for a bag alone on a plain ground; weak with people and streets; a print's small colour
  sometimes missed (ADR 0069 point 8). .NET 1267 after the review (the domain's 480 with the guess's rules on drawn pictures, two
  of the workshop's photos through the real store of photos), web 469, the panel's screens 212, the
  contractors' 51, the store's 101, the stack 80 (its `check-photos` making a photo with the guess in the
  image), `WARN` for `vite`'s known flaw (development tools only, 3.8d). The developer looked at the sheets and
  accepted the guess («درسته»).
  Review (`reviewer` on sonnet, approved by the developer): no broken rule. Fixed: a guess libvips cannot make
  no longer turns a good photo into an error, the photo kept with no colour, and a test now stores a grey JPEG
  and a sixteen-bit PNG with transparency; each step's image freed at once; «an eighth» in the docs made the
  12% the code uses. Answered: the two real photos hold only the colours a buyer would surely say, so a newer
  libvips that reads them otherwise fails the test on purpose, and the sheets are looked at again; the timing
  was measured on photos kept out of the repository, as ADR 0069 says.
- **11.4i A model's bags in the store, from its photos.** Split from 11.4g in its plan (1405/10/01, the
  developer: «شروع کن»), the guess built first as the one unknown. From the developer's answers that day
  (his words in docs/roadmap-done.md under 11.4g):
  - **The store's bags come from the photos**, not from the model's fabric × colour bags (ADR 0016, ADR
    0060), because colour does not matter in production and a buyer buys the one in the photo: the operator
    makes a bag of a model by putting its photos in. Each in every size of the model, as today. Two prints
    that differ under one name are fine.
  - **The fabric is asked when the photos are put in, and may be left empty**, the store then saying
    nothing; picked from the fabric list, one added there when missing (the plan's proposal, approved with
    it), so its Arabic and English names are typed once and «جیر» is never spelled two ways.
  - **The colours are guessed** (ADR 0069) and shown on the model's page as the thirteen circles, the guessed
    ones ticked; the operator taps one only where the guess is wrong, and a new guess never undoes him.
  - **The store**: a card names the model and its fabric, its circles carry no word; the colour's word goes
    into a page's title, a photo's words for one who cannot see it and what search engines read; the filter
    and the search (in the three languages) use the colours; a colour's list becomes a page for search
    engines (ADR 0064 said not), here or in 11.6.
  **Split 1405/10/01 in its plan** (the developer: «شروع کن»), by what it does, not into the panel's half and
  the store's: one change of the data moves both APIs and both frontends, each frontend's types coming from its
  contract, so a panel's half alone would leave the store's API unable to answer. The colours' correction cuts
  off cleanly. So 11.4i is the bags from their photos, the store's contract changed once to its final shape,
  the colours in it the guess's; 11.4j the operator putting a wrong colour right and the colours in search.
  Settled in the plan, approved with it:
  - **A bag of the store is a row of its own, `ProductPattern`**: its number in the model (1, 2, …, never
    reused), an optional fabric, and its photos; a photo belongs to one bag, no longer to a fabric and colour.
    Production's bags (fabric × colour × size, ADR 0016) are untouched, since work orders point at them; 2.12
    takes the colour out of them.
  - **The first photo makes the bag** («کیف تازه», choosing its photos): a bag never exists with none put in.
    **A bag whose photos are all taken off is gone** from the panel and the store; its row stays for the
    history, and its number is never given again, since a buyer may have been told it.
  - **Each photo keeps its own guess; a bag's colours are its first photo's**, the one usually showing the
    bag alone on a plain ground, where the guess reads right (ADR 0069 point 8).
  - **Every bag in every size of the model**, so the size is chosen apart: `/fa/bags/109?p=2&s=1`.
  - **The code said on the telephone is the model's number and the bag's, «۱۰۹-۲»**, written on that bag's
    strip on the model's page too, so the operator finds it at a glance (the plan's proposal; the developer
    started it without choosing «۱۰۹/۲», the alternative given for the production codes on the same page).
  - **A model with no bag of photos is not in the store**: it showed the woven ground until now, but its bags
    now come from the photos.
  - **The photos already stored**, test data only, become one bag per fabric and colour with that fabric, and
    are not guessed again: a guess made again is code for data that is thrown away.
  - **A colour's list as a page for search engines goes to 11.6**, which makes the titles and the sitemap.
  *Done when:* the operator makes a bag of a model from its photos, with a fabric or none, and the store shows
  it, filtered by its guessed colours, in fa, ar and en.
  **Built with one change of the plan** (decided while building, recorded in ADR 0070): the colours' words in
  the store's search, the pages' titles, the photos' words and the accessible names went into 11.4i, not
  11.4j, since the contract's change opened every one of those places and doing them later would change them
  twice. 11.4j keeps the operator's correction alone.
  **Done 1405/10/01** (ADR 0070).
  - The data: `ProductPattern` (model, number never reused, optional fabric); a photo points at its bag and
    keeps its own guess, a bag's colours its first photo's. A bag is gone when its last photo is taken off, its
    row kept for the history. The migration made one bag per model, fabric and colour of the photos stored,
    numbered by when their first photo came, not guessed again; rolling it back refuses in the database
    while a photo is stored.
  - The panel: under the model's «فروشگاه» card a strip per bag, «کیف ۲» with «کد تلفنی ۱۰۱-۲» (written left
    to right), its fabric as chips (the chosen one tapped again for none, «پارچهٔ تازه» adding one to the fabric
    list in place), its photos dragged into order; «کیف تازه» takes several files, the first making the bag.
    Taking off a bag's last photo says the bag goes too. The history: «کیف ۲ فروشگاه ساخته شد», its fabric
    by name, its photos.
  - The store's API: a bag by its number, its fabric's id or none, its colours as codes; the catalog's
    colours in the thirteen's order; every bag in every size; a model with no bag not shown.
  - The store: the address `/fa/bags/109?p=2&s=2` (the first size with no number); a card with the model and
    its fabric, its link's name with the colours too; a bag's page with a pill per bag, a circle cut from its
    photo and its fabric and colours («طرح»), two alike told by their numbers; the code «۱۰۹-۲» with the size
    under it; the colour filter in the thirteen's words; the search by the colours' words and their other
    names in the three languages (`alsoColours`); lists joined by the store's own words, not
    `Intl.ListFormat`, whose Persian puts a comma before «و».
  Found on the way: the tool's migration renamed `fabric_id` to `pattern_id`, which would have made a fabric's
  id a bag's, so the column is added and filled; a bag's code beside Persian digits read backwards in the
  panel, so it is written left to right as in the store; with the colours off the card, a model's cards had
  the same name for a screen reader, so the link's name keeps them; the four ledger tests that roll back over
  every migration failed on a `Down` that threw, so it refuses in the database only while a photo is stored.
  Checked: .NET 1278, web 468, the panel's screens 214, the contractors' 51, the store's
  101, the stack 80, `WARN` for `vite`'s known flaw (development tools only). The migration on a
  throwaway PostgreSQL 18 with old-shape rows, and by a test; the store's pages looked at in fa, ar and en at
  both widths; the store's audit (`web-design-guidelines`) found nothing to fix.
  Review (`reviewer` on sonnet, the developer's choice over opus): no broken rule. Fixed: the migration's data
  move now has a test over old-shape rows (two models, a photo dragged first, a bag whose only photo was taken
  off); two new bags of one model made in the same moment answer `catalog.pattern_made_meanwhile`, not an
  error 500. Answered: the database does not tie a photo's model to its bag's, since the one writer,
  `ProductPhoto.Add`, takes the model from the bag, and a second key for it would guard that one path only;
  a bag made of several files sends the rest to the model's newest bag, which another user's bag made in
  those seconds could take, a risk with one office operator too small for a change of the contract.
  The developer looked at a local copy with six bags from the workshop's photos (1405/10/01) and approved it
  («کامیت کن خوبه فعلا»); he asked for a «ذخیره» button for the photos, recorded under 11.4j.
- **11.4j A wrong colour put right.** Split from 11.4i in its plan (1405/10/01); narrowed when 11.4i was
  built: the colours' words in the store's search, titles and photos' words went into 11.4i, since its change
  of the contract opened each of those places (ADR 0070, consequences). Left here: on each bag's strip in the
  panel the thirteen circles, the guessed ones ticked; the operator taps one only where the guess is wrong,
  kept apart from the guess, so a new guess (another first photo) never undoes him; the store shows his.
  **Asked by the developer after looking at 11.4i (1405/10/01): a «ذخیره» button for the photos** («باید یه
  دکمه ذخیره تغییرات بذاریم که کاربر عکسی رو اگه اپلود کرد نره و بعدش ریلود رو بزنه، همونجا ذخیره رو بزنه و
  عکس اضافه بشه»): the photos chosen held on the strip and added when «ذخیره» is pressed there, so the operator
  never reloads the page to see them. To settle in the plan, with him: whether a photo put in did not show
  until the page was reloaded (then a bug, fixed first), and how it sits beside the panel's rule of fewer
  buttons (photos now go in as they are chosen, ADR 0067 point 8).
  *Done when:* the operator puts a wrong colour right and the store shows it, filtered and found by it, in
  fa, ar and en.
  **Settled in the plan (1405/10/02, the developer: «پیش فرض ها اوکیه … ولی رنگ ها رو نمیخاد اسم هاشون رو کنارشون
  بیاری»):** a photo did show with no reload in the code and its tests, so no bug; what could look unsaved was the
  photos going one after another, a few seconds each (a reload meanwhile loses those not sent), and the store
  showing a change up to a minute later. So no «ذخیره» button (photos held until it is pressed are lost when it
  is forgotten, and it is one more step): the strip says how many are on their way, the browser asks before the
  page is closed or reloaded meanwhile, and «ذخیره شد» says when they are in; the store's hint says a change
  shows a minute later. The circles have no word beside them, only as their accessible name and tooltip; at
  most three, as the guess names.
  **Done 1405/10/02** (ADR 0071).
  - The data: `product_patterns.chosen_colours`, a text array, null for the first photo's guess, empty for
    none of the thirteen; the guess's own colours chosen again, in any order, set it back to null; more than
    three is `catalog.too_many_colours`, one twice `catalog.colours_repeated`. One route,
    `PUT …/patterns/{patternId}/colours` with the whole list, compared with the guess of the photo first then.
  - The panel: a row «رنگ» under the fabric, the thirteen circles in the store filter's order (the panel's own
    `swatch-*` colours, `web/panel/src/index.css`, and a row in docs/design/UI.md), the bag's ticked, a tap
    shown before the answer so a second reads the first, the others faded at three; a line under them saying
    guessed or chosen. On a phone two rows of six and seven. The history: «کیف ۲ فروشگاه، رنگ‌ها: حدس از عکس ←
    سرمه‌ای، صورتی» (the audit reads a list column as its items joined by commas).
  - The store's API sends his colours where he has put them right, in the same field, so neither its contract
    nor the store's pages changed; its filter, search and titles follow, in fa, ar and en (an integration test
    over the three).
  Checked: .NET 1286, web 472, the panel's screens 216 (two new: the colours, three at most and a refusal; the
  photos on their way, the browser asking, «ذخیره شد»), the contractors' 51, the store's 101, the stack 80,
  `WARN` for `vite`'s known flaw (development tools only). On a local API with the workshop's photos, in the
  installed Chrome: two photos shown with no reload in 1.9 seconds, the browser asking meanwhile; a bag's guess
  «آبی، مشکی، سرمه‌ای», read from a person's jeans, put right with yellow, which the store's API answered at
  once and the store's bag page named.
  Review (`reviewer` on sonnet, the developer's choice): no broken rule. Fixed: the swatches' row in
  docs/design/UI.md. Answered: the same colours sent again make no history line (a test now sends them twice);
  a photo dragged first by another user between the read and the save compares the colours with the old
  guess, the window every bag route has, which only decides «chosen» or «guessed», with one office operator.
  Found on the way: ADR 0070 had no row in docs/ARCHITECTURE.md's list, added; once, on this Windows machine,
  moving a new photo's folder into place was refused («Access to the path … is denied», most likely the
  antivirus reading the new file), a 500 in `A_photo_taken_off_is_gone_from_its_address_and_from_the_disk`,
  which passed again on the next run; the server and CI are Linux, where it was never seen, so left as it is
  and noted here.
  The developer looked at a local copy and approved it (1405/10/02: «اره درسته»).

- **11.4f A bag's page in the second look.** Split from 11.4d (1405/10/01); the zoom split off again in its
  plan (1405/10/02, under 11.4c). As drawn (`docs/design/store.md`, "The second look"): the photo with its
  small photos under it, swiped on a phone; beside it the name, a few words, **the cloths as squares,
  choosing one bringing that bag's photos**, the size, «خرید آنلاین، به زودی» with the bag's code, four other
  bags; the photo growing from the card (View Transitions). Settled in its plan (the developer: «برو بریم»):
  on a phone dots under the photo, not its small photos, so the name and the choices are in the first
  screen; each square the bag's own first photo whole, not a piece of its middle, which on a photo with a
  person may be their coat; no price or measurements, nor their places, until 11.5. *Done when:* a bag
  with one photo and with several (none is no longer a bag, ADR 0070) match the drawing in fa, ar and en at
  both widths, and a bag's page loads fast on a mobile connection.
  **Done 1405/10/02** (ADR 0072).
  - The photos (`web/store/src/catalog/Gallery.tsx`): one strip, CSS's scroll snap, no package; six small photos
    to a row under it on a computer, a dot for each on a phone, the same buttons (a dot a 24 px target, so a
    finger that cannot swipe and the keyboard reach every photo); «عکس ۲ از ۳» for a screen reader. Each photo
    drawn one ahead: the first at once, the second after the page's load, then the one after the photo in
    view, or up to a small photo under the pointer. Found on the way: the browser's lazy loading alone asked a
    phone for every photo of the strip at once (three of 1440 pixels), since it counts them as near the screen.
  - The model's bags as squares of each first photo, the chosen one's words at the other end of «طرح», edged in
    olive (the drawing's gold is 2.5 to 1 on the cream); the sizes as pills; the way to order a box with a
    hairline edge and «تماس با ما» as the page's one main button (`mainLink`), its deeper shadow a layer that
    fades in.
  - A card's photo grows into the page with React's `<ViewTransition>` (React 19.3, no setting), 0.5 s, none
    with less motion asked. Found on the way, each measured in Chrome: under one name, the first page's and the
    list's cards flew from one page to the other between them, so each page names its own and the strip
    answers to both; gated by the navigation's type instead, the photo did not grow when the page came 1.5 s
    late, since React no longer had the type; the cards beside a bag, named too, flew down from the list, so
    they are not named.
  - Measured, the production build on a phone at Lighthouse's slow 4G with its processor four times slower,
    the stand-in API serving one of the workshop's photos at its real weights: LCP about 1.9 s from an empty
    cache (3.2 s on the first of three runs, the store's server cold), CLS 0; the store's server sends nothing
    compressed (Caddy does in the stack), so the stack's is lower.
  - The audit (`web-design-guidelines`): two findings, both fixed: a swipe with no tap or keyboard way on a
    phone (the dots became buttons), and a shadow animated on the main button (a fading layer instead).
  - The review (`reviewer`, on sonnet): no rule of the project broken; four findings, all fixed. After a card's
    click the page had long loaded, so the second photo shared the connection with the first, the LCP: it now
    waits for the first photo itself (a test checks the order of the two requests). The phone's dots and the
    model's squares told the chosen one by colour alone (olive and muted about 1.5 to 1): the dot in view is
    stretched to a short bar, the chosen square's edge is 2 px against a 1 px hairline. Choosing the third photo
    from the first marked the second `aria-current` on the way: it now stays on the chosen one while the strip
    scrolls (a test watches every change of it).
  Found on the way: twice in a row `dotnet test` failed once, a new photo's folder refused on Windows, as once
  in 11.4j, though the antivirus is off here; the third run passed whole. Nothing of this task's (it changes no
  .NET code), so 11.4k is added for it.
  The developer looked at a local copy and the pictures (1405/10/02: «دیدم»).
  Checked: .NET 1286, web 472, the panel's screens 216, the contractors' 51, the store's 111 (`bag-*` redrawn;
  six new, `bag-one-*`, a bag of one photo in fa, ar and en at both widths; `screens/gallery.spec.ts`: the small
  photos by mouse and keyboard, another bag from its first photo, a phone's swipe and dot downloading each photo
  as it comes, the card's photo growing and no other, none between the first page and the list), the stack 80;
  `WARN` for `vite`'s known flaw (development tools only, 3.8d).

- **11.4c A bag's zoom.** Split from 11.3b in its plan (the developer, 1405/09/29: «اره»). Merged into 11.4f
  (1405/10/01, 11.4d's plan), since the gallery is that page's largest part and would otherwise be built
  twice; **split from it again in 11.4f's plan (1405/10/02, the developer: «برو بریم»)**: the gallery is built
  whole in 11.4f, and the zoom only opens from its large photo, so nothing is built twice, while the zoom is
  the riskiest part (a mouse, a finger, a pinch, the keyboard) with tests of its own, and apart each diff
  and each review stays small. What it is: the photo on the whole screen, in the native `<dialog>`, close
  enough to see the stitching (the brief), the bag's other photos reached from it. *Done when:* the zoom
  works by mouse, finger and keyboard, in fa, ar and en, and nothing it loads is asked for before it opens.
  Planned and built in a session of its own after 11.4f.
  **Done 1405/10/03** (ADR 0073).
  - Settled in its plan (the developer: «شروع کن»): the drawing of 11.0b kept (the store's cream, the close button
    with the focus, a bar at the foot with the photo before, «عکس ۲ از ۳», the next and the zoom's button; a click
    or a tap 2.5 times closer; the arrows between the photos, the next to the left in Persian and Arabic), and
    three things added: a finger swipes between the photos, two fingers take one up to four times closer, and a
    phone's large photo carries a small magnifier. No wrap from the last photo to the first, as the drawing had.
  - The zoom (`web/store/src/catalog/Zoom.tsx`): the browser's own modal `<dialog>`, mounted only while it is
    open; opened by a button over the gallery's large photo, only the photo in view a stop of the keyboard. By
    the mouse: a click closer, the photo following it, a trackpad's pinch (Ctrl with the wheel). By a finger: a
    swipe, a tap, a drag, two fingers. By the keyboard: the arrows between photos and, once closer, over the
    photo; the bar's buttons; Esc. Closed on another photo, the gallery is on that one with the focus.
  - Every gesture the script's own, no package: the browser's pinch takes the whole page closer, and its
    scrolling cannot hand a swipe over to a pinch. The geometry apart in `zoomView.ts`, with tests of its own.
  - What it downloads: nothing before it opens; then the file the page already has (the gallery's own `sizes`);
    a photo's largest file only once it is taken closer, faded in over it. Its script, under 4 KB compressed,
    stays in the page's.
  - Found on the way: a key pressed the moment the zoom opened was lost until the screen was measured (a test is
    that fast; the arrows no longer wait for it); the bar touched the photo's foot (80 px kept above and below);
    the zoom asked for the photo again in another width (it now asks with the gallery's own `sizes`).
  - The audit (`web-design-guidelines`): one finding fixed, the layout read on every mouse move (the measured
    size used instead); two answered: the photo's area is a `<div>` because it carries the drag and the pinch,
    the bar's button and the keys being its keyboard way; and nothing is drawn over the photo under the pointer,
    its `zoom-in` cursor saying it opens.
  - The review (`reviewer`, on sonnet): no rule of the project broken; five findings, all fixed. Tests added of a
    swipe in English, of one past the first photo, and of «reduce motion» (closing on another photo from a phone
    was already tested). The strip glided when a phone turned: it now jumps. When one finger of a pinch lifted
    near whole, the other kept the old view; and two fingers that only touched asked for the largest file: it is
    asked for once they have spread. Ctrl with the wheel over the bar zoomed the browser's page: the whole zoom
    listens. The magnifier was by the width alone, so a wide touch tablet had neither it nor a cursor: it is
    also shown where no pointer hovers, not by that alone, since Chromium drops `(hover: none)` while it takes a
    whole page's picture (found by the phone's screenshots, then checked inside the image).
  Not checked by a machine: Android's Back closing it, and an iPhone's Safari; the developer's own phone is the
  check.
  The developer looked at a local copy and the pictures (1405/10/03: «دیدم»).
  Checked: .NET 1286, web 479 (`zoomView.test.ts` new), the panel's screens 216, the contractors' 51, the store's
  126 (`screens/zoom.spec.ts` new, with six pictures `zoom-*`, the zoom open in fa, ar and en at both widths; the
  bag page's phone pictures redrawn with the magnifier), the stack 80; `WARN` for `vite`'s known flaw (development
  tools only, 3.8d).

- **11.4e The photos' backup.** Split from 11.4 (1405/09/30). They are files beside the database, so the
  nightly backup does not hold them (ADR 0067): copied off the server with it, encrypted for the same
  key, only what is new since the last copy, since a photo never changes; the restore brings them back;
  the disk's room counted; files with no row, left by a server that stopped while making them, removed.
  *Done when:* a restore onto an empty stack shows the photos.
  **Before the workshop's own photos are put on the server**; until then it holds test data only. The
  developer has many photos (1405/10/02): he puts them in himself in the panel, on the server once this is
  done, never sent to the assistant, since a photo put in a local copy does not reach the server and one
  sent in a chat only costs tokens.
  **Chosen next 1405/10/03** by the developer, of four offered (the assistant's recommendation, since his own
  photos go on the server only once it is done), and **split in its plan the same day** (ADR 0074 point 1;
  the developer: «بساز»): 11.4e the backup and its copy off the server; 11.4l the photos given back by the
  restore, with the *Done when* above; 11.4m the files with no row. Why: as for 3.3 and 3.3b, each needs its
  own proof, and the three together would be a session as large as 1.6.5's.
  *Done when (11.4e):* the nightly backup holds each photo, encrypted, and the pull copies them off the server,
  each checked against its manifest; proven by the stack check on every push.
  **Done 1405/10/03** (ADR 0074).
  - Settled in its plan (the developer: «بساز»): the same nightly run, after the dump, so the systemd units do
    not change (no sudo); each photo once, the whole folder (a copy to give back, where the original alone would
    mean each copy made again by libvips, 3 to 5 seconds a photo on the server); the same key, since an
    original says where a phone took it; a second copy on the server, the photos then twice on its disk (about
    40 GB to the check's warning: twenty thousand messenger photos, three thousand at a camera's size), because
    a mistake such as `docker compose down --volumes` takes the volume and not the backups' folder; a photo
    taken off kept there while a database backup kept may name it, and in the developer's encrypted copies
    for good, deleted there by hand by its id if a person asks (docs/server.md, part 2).
  - The nightly run (`deploy/db/backup.sh`): the photos' volume mounted read only in the backup's service; each
    folder named by an id alone (one being made, `<id>.making`, left out) in a tar straight into gpg, beside a
    manifest of its own written last (the photo, the key, its files, the encrypted file's size and SHA-256, the
    tar's own SHA-256, taken on its way to gpg through a FIFO, for 11.4l), each value checked and both forced to
    the disk before they are named; made again when its manifest names another key or its file another size; a
    photo taken off while it is read skipped, any other failure failing the run by its name; taken off means the
    folder gone and the row, read from the night's own dump (`pg_restore` of `product_photos`), taken off or not
    there: marked with the run's time (`<id>.gone`) and removed, manifest first, once the oldest database backup
    kept is newer; a folder gone whose row is in use is lost, never let go of; what it found in `photos/status`
    and the night's line `photos: …`.
  - The pull (`scripts/backup-pull.ps1`): the photos this machine lacks a hundred at a time, each `-get`, each
    hundred checked and named before the next; each file checked against its manifest before both are named; a
    photo not copied whole asked about over ssh, left if the server no longer has its manifest, failing the pull
    if it has; counted, not listed, the ones for another key too, in one line; a list that cannot read the
    photos' folder fails; `-Verify` opens the newest photo too.
  - The API: `check-photos --keep` leaves the photo it made, for the stack check to back up one the API itself
    made (its owner and modes); a test for each form.
  - The checks: the stack check backs up the API's photo, three more and one being made written from its
    container, with rows for three; checks: each backed up beside its manifest, the one being made left out, 700
    and 600 on Linux; each opening with the run's key to the files the volume holds; after three folders are
    deleted and one row taken off, keeping two: none made again, the two taken off kept and marked, the one in
    use said lost; the next run keeps them while the oldest backup kept is from before they went; keeping one,
    a run removes them, never the lost one, and makes again a photo for another key; a photo the backup cannot
    read fails the run by its name, after the dump. The server check, two results: the newest backup took the
    photos, every photo made before it has its own, for the expected key, 700 and 600; and no photo in use has
    lost its folder, named; the volume read by the backup's own service.
  - Reviewed by `reviewer` on opus (the developer: «اجرا کن»; opus, since it is the backups, where a missed rule
    loses the workshop's data): one blocker, seven to fix, two questions; each fixed:
    - Blocker: a folder gone was taken for a photo taken off, so an empty volume, mounted by mistake or lost,
      would have let go of every photo's backup fourteen nights later. Fixed: the night's dump decides (ADR
      0074 point 12), and a photo in use without its folder fails the server check by name.
    - A new key pair left every photo for the old key for good, and the server check failing for good: made
      again on the next night; here, the pull counts them and the runbook says to move the folder aside.
    - The keep test ran with one backup kept, which could not tell the oldest from the newest: now with two.
    - The pull took a failed copy for a photo taken off: asked over ssh now. A broken connection lost every
      photo copied in its batch: a hundred at a time now. Deleting by hand here first let the next pull copy
      it again: the server first now (docs/server.md, part 2).
    - Values written to a manifest unchecked, and no `sync` before naming: both now; a file cut short is
      made again. No test that a photo the backup cannot read fails the run: added. The API's own modes
      untested (the stack check wrote its photos with `bash`): `check-photos --keep`. An empty volume passed
      the server check: the lost photos' check answers it.
  - Checked beyond the scripts' own checks: the pull against stand-ins for `ssh` and `sftp` with a throwaway
    key, after the review: 207 photos and a backup in batches of 2, 200, 200 and 14 lines, 205 checked and
    named, one taken off since the list counted as gone after the stand-in server said its manifest was gone,
    one whose file was missing failing the pull by name though its manifest was there, the key's mismatch one
    line; the second run copied nothing new and failed again on that one. Before it: a damaged photo refused
    with nothing left. The server check's probe against a stack kept here, from a folder laid out as
    `/opt/yalfan` (a photo without its backup found; a photo newer than the backup not counted). Not run on
    the server: the ssh agent held no key, and starting it is the developer's step.
  - Found on the way: ADR 0073's row was missing from docs/ARCHITECTURE.md's list of ADRs (11.4c), added with
    0074's; a photo made in the same second as the backup began is not counted by the server check, since a
    backup's time is to the second (harmless: such a photo is backed up all the same); a photo taken off in
    the seconds between the night's dump and its photos is said lost that night, its row in use in the dump,
    and taken off the next (harmless at 03:00; the server check fails for that day, naming it).
  - Caught by the stack check after the review's fixes: the loop that read the manifests (`read -r id key
    bytes`) emptied the public key's path, `$key`, at its end, so gpg had no recipient; read into names of
    their own.
  - Checked: `scripts/check.ps1`, all 12 passed: .NET 1287 tests, web 479, panel screens 216, contractor 51,
    store 126, the stack 86 checks (the photos' among them); web audit WARN, vite 8.3.5, development tools
    only, as before (3.8d).

- **11.4l The photos given back.** Split from 11.4e in its plan (1405/10/03, ADR 0074 point 1), with its *Done
  when*. `restore.ps1` gives back the photos the restored database names, from the copies here: each decrypted
  here, gpg asking for the passphrase, and streamed to the stack, never written as plaintext to a file; put in
  place whole, as the API's own user, never over a photo already there. On the server it counts against the
  2 GB daily upload cap (a messenger's photo is about 1 MB with its copies, a camera's 5 to 8 MB), so the
  photos can be sent again alone, each time only those still missing, until all are there; the database is
  restored first, whatever the photos' size. To settle in its plan: the service that writes them (the database's
  image as the API's user, or the API's image itself); the photos a restore lacks (a gap the store shows), said
  by id; and the photos lost while the database is whole (a folder gone, its row in use), which the night's
  backup names in `photos/status` (ADR 0074 point 13): given back alone, with no database restore. *Done when:* a restore onto an empty stack shows the photos. **Before the workshop's own photos are put
  on the server**, with 11.4e; until then it holds test data only. The developer has many photos (1405/10/02):
  he puts them in himself in the panel, on the server once this is done, never sent to the assistant, since a
  photo put in a local copy does not reach the server and one sent in a chat only costs tokens.
  **Chosen 1405/10/03** as the roadmap's next («تسک بعدی رو انجام بده»); its plan accepted the same day («اره شروع
  کن»). **Done 1405/10/03** (ADR 0075).
  - Settled in its plan: the API's own image writes them (its command `restore-photos`), so the files are the API's
    to delete later and a new volume takes its owner from the API image's `/photos` (the database's image has none:
    a volume first mounted by it would be root's, and the API could write no photo there); only the photos the
    database uses whose folder is missing, never one taken off, never over one in place; on the server after the
    database and the stack's start, at most 1500 MB a run (`-PhotoLimitMB`), since uploads are capped at 2 GB a
    day; a photo still missing named, by id and reason, and the run failed, the database staying restored; `-Photos`
    the photos alone, for a photo lost while the database is whole or the rest of a restore; a release older than
    11.4l said plainly.
  - The API (`src/Yalfan.Infrastructure/Catalog/PhotoRestore.cs`, `Program.cs`): `restore-photos --missing` names
    the photos in use with no folder; `restore-photos` reads `yalfan-photos 1`, then each photo's line (its id,
    files, bytes and tar's SHA-256) and tar, then `end`; each checked by its SHA-256, its tar holding only the
    folder named by the id and in it only regular files named as the API names them, the original once, as many
    as its manifest counted, at most 256 MB; written in `<id>.making` with the tar's times, its row asked again,
    moved into place, never over one there; a refused one named and the next read; a stream that is not one, or
    stops, ending the run with the photos before it kept.
  - `deploy/compose.yml`: the one-shot `restore-photos` (profile `restore`): the API's image and user, the photos'
    volume, the data network alone, `yalfan_app`, read only, no capability.
  - `scripts/restore.ps1`: after the IBANs (on the server after the stack's start), the photos: the stack asked
    which are missing; each copy here checked against its manifest (size, SHA-256), decrypted by gpg into memory,
    its tar checked against `tar.sha256`, sent in one stream that starts once the first is decrypted; progress
    every hundred photos or 50 MB; gpg that decrypts none of the first three stopped; at the end each photo still
    missing named by id under its reason (no backup here, not sent, refused by the stack, left past the limit,
    not tried after gpg failed three times in a row, not sent whole when the stream broke off). `-Photos` and
    `-PhotoLimitMB`; `-Photos` here only into a stack kept by `-Keep`.
  - The checks: `stack-check.ps1`, after the restore of 3.3b, five: the two photos the restored database uses given
    back (the API's own byte for byte with their times, owner and modes; D's as written), and no other;
    then in that stack, R taken off, D lost and a row for X with no backup: past `-PhotoLimitMB` nothing sent; a
    tar not its manifest's refused here, nothing sent; D given back, never R, X named, the run failing; again
    nothing sent, and once X is taken off, the run passing. `PhotoRestoreTests`, 21: a lost photo back as it was
    and shown again by the API; one taken off never back; one in place never written over; eleven kinds of
    tar refused, nothing written, the next one given back; a stream cut off in a photo, or with no last line,
    keeping those before it; four streams that are not one; a folder left half made, made again.
  - Docs: ADR 0075; ADR 0074's consequences; docs/server.md, part 2 (the photos in a restore, a photo lost alone,
    their upload) and part 3; docs/ARCHITECTURE.md; CLAUDE.md's restore line.
  - Reviewed by `reviewer` on opus (named in the plan the developer accepted; opus, since it gives back the
    workshop's data): no blocker; four to fix and two questions, each answered:
    - A tar whose header claimed more than the tar holds was given that much memory before any check: the whole
      run would crash instead of refusing one photo. Refused first now, with a test.
    - A photo whose taking off failed half way (its files deleted, its row not saved) looks lost, and `-Photos`
      would give it back: the runbook now says to ask the office first and, if so, take it off again in the
      panel (ADR 0075 point 1).
    - docs/server.md's check of a backup here did not say it gives back photos now: a backup from a release
      older than 11.4l needs `-Tag`, and the photos are pulled first. Added.
    - The photos left past the limit or after a broken stream were counted, not named: named by id now. The
      report's count of tests corrected.
    - Two stack-check assertions could not fail: A could not come back, its backup gone before the restore (the
      claim left to the `-Photos` check with R); a look that failed read as an empty volume (it must have run now).
    - gpg's agent keeps the passphrase two hours at most, so a long run may ask again mid-stream: gpg is now
      stopped after three failures in a row anywhere, the photos sent kept, and the runbook says so.
  - Found on the way: 11.4k's «access denied» on moving a new `.making` folder into place came in these tests too,
    once in five runs of the class and once three times in a full run, on files .NET wrote itself: libvips is not
    the cause (added under 11.4k).
  - Also found by the review's case: a tar header claiming 4 GB makes .NET's `TarReader` itself throw
    `ArgumentOutOfRangeException` as it seeks past the data, before the size check: caught as a tar that cannot
    be read, so the photo is refused and the next one read.
    Caught by the stack check's first run: in `restore.ps1` the gpg process was put in `$gpg`, which PowerShell,
    whose names ignore case, took for the `[string]` parameter `$Gpg`; renamed.
  - Not run on the server: it comes with the next release, with 11.4e; a restore there with real photos, its
    upload timed, is still to see.
- **11.4k A new photo's folder refused on Windows.** Added 1405/10/02, found in 11.4f's checks: twice in a
  row `dotnet test` failed once, each time a different test storing `kilim.jpg`, the one real photo of the
  tests, with a 500 from `PhotoFiles.Make`: `Directory.Move` of the photo's `.making` folder into place
  refused («Access to the path … is denied»); the third run passed whole. Seen once before, in 11.4j, put down
  then to the antivirus, but Defender's real-time protection is off on this machine (`Get-MpComputerStatus`),
  so that is unlikely. Windows refuses to move a folder while any file in it is open; Linux does not, so the
  server and CI are not touched: it costs a red `check.ps1` now and then, and a photo put in a local copy a
  500. To settle in its plan: what holds the file (the likeliest guess, libvips keeping a saved copy open
  until its object is let go; else the search indexer), then the fix for that cause, not a retry that only
  hides it. **Seen again 1405/10/03 in 11.4l's tests**, often: once in five runs of `PhotoRestoreTests`, and in one
  full run three of its tests and one of the API's own photos (a 500) at once: the same «Access to the path …
  .making is denied» on a folder whose files .NET wrote and closed itself, no libvips in it, so libvips is not the
  cause. That day Defender's real-time protection was off (`AMRunningMode: Not running`) though its
  `MpDefenderCoreService` ran, and so did `SearchIndexer` and `OneDrive.Sync.Service`; the folders are in
  `%TEMP%`. With 11.4l's tests a red `check.ps1` is more likely, so this is worth taking soon.
  **Chosen 1405/10/03** by the developer as the next («شروعش کن»); its plan accepted the same day («بکن»), without
  naming what holds the file (Process Monitor, run as an administrator), since the fix is the same whoever it
  is. **Done 1405/10/03** (ADR 0076).
  - Found in its plan, with a program of thirty lines apart from Yalfan that writes seven files of `kilim.jpg`'s
    size into a new folder with .NET and moves it at once: refused 2 in 2,000, 3 in 5,000 and 33 in 20,000 in
    `%TEMP%` on drive C, 0 in 5,000 on drive D (where `artifacts/dev-photos` is); each refusal gone a millisecond
    later; no antivirus registered but Defender, which is off. Restart Manager at each refusal, and Windows asked
    every few tenths of a millisecond which processes had the new files open (2,000 folders), named none. So not
    our code, not libvips, not the tests: some part of Windows, likely in the kernel, unseen from a user's rights.
    Later the same day 0 in 20,000, the program and the fix's own loop alike: it comes and goes.
  - The code: `PhotoFolder.MoveIntoPlace` (`src/Yalfan.Infrastructure/Catalog/PhotoFolder.cs`), used by
    `PhotoFiles.Make` and `PhotoRestore`'s `GiveBackAsync`: on Windows a move refused with ERROR_ACCESS_DENIED
    is tried again after 1, 2, 5, 10, 20, 50, 100, 200, 300 and 300 ms, then thrown as before; any other refusal
    at once; a warning for each move that waited and one before giving up, with the photo's id alone. Linux
    unchanged.
  - The checks: `PhotoFolderTests`, 4: a file held open 100 ms waited out and logged; one held past the waits
    refused after their sum, the `.making` folder left to its caller, logged; any other refusal (a folder already
    in place) thrown at once on both systems, nothing logged; on Linux (CI) a file held open does not stop the
    move. `check.ps1` whole, 13 of 13, before the review's fixes (.NET 1,310 passed and 1 skipped, the Linux test;
    web 479; screens 216, 51 and 126; the stack 91 checks); after them `-Only dotnet`, 1,311 passed, 1 skipped.
  - Docs: ADR 0076; ADR 0067 point 11 (the `.making` folder said, and its wait on Windows); ADR 0075's
    consequences; docs/ARCHITECTURE.md's table.
  - Reviewed by `reviewer` on sonnet (named before it ran, the developer agreeing; no money, access, login or
    audit): no blocker; three, each taken:
    - ADR 0076 said the caller removes the `.making` folder either way: a file still held past the second stops
      that removal too, its error replacing the refusal (so before this task, and on Windows alone). Said so now:
      the folder left is one 11.4m removes, or the restore's next run makes again.
    - The Linux test could not fail for any helper: kept as what the server does, said so, and a test added that
      any other refusal is thrown at once, which fails a helper that waits on every refusal.
    - The first test let go of the file from the thread pool while the move blocked the test's thread, so a busy
      pool could let go too late: on a thread of its own now.
  - Not seen here: the Linux test, which runs in CI after the push.
- **11.4m The files with no row.** Split from 11.4e in its plan (1405/10/03, ADR 0074 point 1). A server that
  stops dead while a photo is being made may leave a finished folder whose row was never saved, or a
  `<id>.making` one (ADR 0067): no page names them, and the backup keeps them like any photo. Removed when they
  are old enough that no request can still be making them, and a row whose files are missing said in the log
  (the night's backup says it already, ADR 0074 point 13). *Done when:* a folder with no row older than that is
  removed, a newer one is not, and its backup follows by ADR 0074 point 12.
  **Its plan** (1405/10/03: «اره انجام بده») settled the two questions left to it: a worker in the API, as it
  starts and every 24 hours; a day old, by the folder's own time. It added a brake: no finished photo goes when
  the database may not be the one of these photos. **Done 1405/10/03** (ADR 0083), in the worktree
  `D:\Yalfan-wt\11.4m` beside 2.12c. Chosen because the developer asked for a task that does not meet the other
  session's: 11.5c and 11.5d change the same catalog files, 2.12d the same screens' folder.
  - `PhotoSweep` and its worker `PhotoSweeper` (Infrastructure), no migration, no setting, no route.
  - The brake, from asking what happens to an API started on an empty database: every photo there would have been
    a folder with no row. None goes when more there are not in use than are, or more than ten; it
    warns each day, and docs/server.md, part 2, says what a person does then.
  - A photo taken off whose folder came back goes too, since it may show a person who asked for it to be gone.
  - Its backup needed no change: `backup.sh` takes a folder gone with no row for one taken off (ADR 0074 point
    12), which the stack's check already walks.
  - Each protection taken out in turn turned its tests red. The API itself was started over a throwaway database
    and folder: empty, it kept the photos and warned; with one known, it removed the old one alone.
  - Reviewed by `reviewer` on sonnet (no money, access, login or audit; it deletes files, so its brief asked first
    for any way a photo in use could go): no blocker, five, each taken:
    - The brake's first case was «the database knows none of the photos there», so with ten photos or fewer one
      put in on an empty database would have lifted it: now more not in use than in use.
    - The runbook covered only the case that warns: a backup older than some photos, once restored, loses their
      folders as the API starts, and restoring the right one gives them back. Said now in docs/server.md, part 2.
    - The question asked again just before a photo is deleted had no test: one now, its row put back in use
      between the two commands (3.9e's `CommandMoment`).
    - Two docs said none is removed where the ones left half made still are.
    - The runbook's list would have named what is no photo's folder in the photos' directory.
  - The checks, on top of 2.12c: .NET 1,345 passed and 1 skipped (the Linux test), web 501, screens 246, 51 and
    145, the stack 102. A first stack run had its three checks in Chrome red, since the worktree had no `npm ci` in
    `web` yet; its log, kept since it failed, shows the API on Linux looking through the photos' folders as it
    started.
- **11.4n A bag found by its telephone code.** Added and **done 1405/10/06**, in the worktree `D:\Yalfan-wt\11.4n` beside
  6.2b. The developer asked for a new task on the store; none of its own was ready (11.2d and 11.7 at his word, 11.5e waits for
  the workshop's words, 11.8 for 11.7, Phase 12 for eNamad, the gateway, shipping and the finished stock), so the how-to's
  store part (3.5c) was planned, and he set it aside. This was found while planning it. *Done when:* the code a bag's
  page gives finds that bag in the store and its model in the panel.
  - **What was wrong**: a bag's page gives the buyer a code, «کد کیف: ۱۰۹-۲», to say on the telephone (ADR 0070). In the panel's
    «مدل‌ها» it found nothing, as only a number alone was read as a model's; in the store's own search neither, since its second
    number is no word of any bag.
  - **The store** (`search.ts`): the code is one word of the search, any dash and spaces in it, and finds that bag alone;
    copied with its label too, so «کد», «رمز», «كود» and "code" join the words true of every bag. A model numbered 1021 is
    not found by «۱۰۲-۱», and a name with such numbers in it still is.
  - **The panel** (`SearchProducts`): the code finds its model, and half of it, «۱۰۹-», too, so the list does not empty as it
    is typed; a new order's picker asks the same route. The bag's number is not looked at: the model's page lists its bags.
  - No migration, permission, API contract, screen or picture changed.
  - `check.ps1`: .NET 1,518 passed, 1 skipped; the frontends' 588; the screens 293, 51 and 172; the stack 115, on its second
    run: in the first, 6.2b's session started the same stack (`yalfan-check`) at that moment and two of its checks failed.
    Again on top of 6.2b, before the merge: .NET 1,528 and 1 skipped, the frontends' 600, the screens 308, 51 and 172, the stack 115.
  - Not reviewed by `reviewer`, at the developer's word («بدون بازبینی ثبت کن»): a small change to two searches, with no money,
    access, login or audit in it.
- **11.5 Store admin in the panel.** Which products show, order, translations, prices, and a new
  model's place in the store (the workshop does all of it, decided 1405/09/24 under Phase 11).
  *Done when:* the operator publishes a product without the developer.
  The switch that shows a model is on its page since 11.4 (ADR 0067). From 11.1 (ADR 0060): the
  translations are optional Arabic and English fields on the model's store page, never on the
  production screens (point 17); the price is Rial and sent only on Persian pages (point 15).
  From 11.3 (ADR 0064 point 13): the list's order by price; the collections among the bags, their
  photo and words typed here; and **a bag's print** («پلنگی», «گلیم»), asked of the developer in 11.3's
  plan: «میتونه خوب باشه که با طرح هم ببینه مثلا پلنگی مثلا گلیم … ولی این ها فقط برای سرچ کردن هستش»
  (1405/09/28). A word for finding a bag, filtered by in the list and searched (11.3d), never part of
  what a bag is, and never asked by production. To settle in the plan: one print or several for a
  bag, whether from a shared list (the proposal, so «گلیم» is not typed two ways), and whether the
  store calls it «طرح», his word, or the drawing's «نقش».
  From 11.3b (ADR 0066): a model's measurements (per size) and its body's material and colour, for its
  page (that its «توضیح» is public is said beside the store's switch since 11.4); and the store's care and delivery
  texts, written once for every bag, if the workshop is to change them itself.
  **Split 1405/10/03 in its plan** into 11.5 (the price alone), 11.5b, 11.5c and 11.5d, since it held five
  things, each with a screen, a table and a place in the store; the price first, as the store's most missed
  line. The developer: «باشه درسته», and on the one question of the workshop's practice, «همه رنگ های یک مدل یه
  قیمت دارن». **Done 1405/10/03** (ADR 0079), in the worktree `D:\Yalfan-wt\11.5`.
  - The API: `Product.Price` (columns `price`, `price_currency`, the check `ck_products_price`, migration
    `ProductPrice`), `PUT /panel/catalog/products/{id}/price` with the price the page was showing, refused as
    `catalog.price_changed` when it is another now; `StoreShelf.Price` gives it to `fa` alone; the history's
    `HistoryFieldName.Price`.
  - The panel: «قیمت فروش» in the store's part of a model's page, opened by a tap, a mistyped amount warned of,
    emptied to take it off; the history's lines with the old price under the new.
  - The store: the price on a card and on a bag's page, «قیمت را از کارگاه بپرسید» for a model with none, the
    row «ترتیب» (`sort=cheap`, `sort=dear`), which a search engine does not follow.
  - Found on the way, each put right here:
    - The audit wrote an absent optional complex property's amount as 0, EF Core's default for it (ADR 0013's
      update): the history would have said a first price was changed from 0.
    - `ChipRow` brought the chosen chip into sight before the page's font had arrived: on a slow phone it ended
      half out of sight (measured: 45 pixels off), and now and then one pixel off in the store's screenshots.
      It waits for the font now, with a test whose font comes a second late.
    - `SmsPageTests.A_group_with_no_row_…` was red once in a full run: it removed a switch and turned it at one
      moment of the frozen clock, and PostgreSQL gives either of two equal times first, by the plan it takes
      (shown on two rows). The test lets a second pass between them.
  - Reviewed by `reviewer` on opus (money, the audit; the developer had agreed to it in the plan): no blocker;
    five, each taken:
    - A price removed in the same instant as another's save left an amount with no currency, refused by the
      table and answered 500: caught now and answered `catalog.price_changed`; its test removes the price before
      each command of the save in turn (3.9e's `CommandMoment`) and is red without the catch.
    - The price has no revision, against ADR 0034's rule, and nothing said so: the exception and its reason are
      in ADR 0079 point 8 and docs/ARCHITECTURE.md, to be asked again in Phase 12.
    - The language switch's links to an ordered list were not `nofollow`.
    - «ثبت قیمت» closed the form without saving when another's price had come up on the page meanwhile and the
      form still held the old one: sent now, and refused as any stale save.
    - The roadmap's entry was unfinished.
  - The `web-design-guidelines` audit of the store's changed files: one, answered: the prices' figures are not
    of equal width, since no column lines them up and a Persian zero made as wide stands apart (docs/design/store.md).
  - Walked in Chrome against a throwaway database, panel and store: a price typed, a second page's save
    refused, the history, the order in the store, no price in the English page's source.
  - Looked at by the developer on a local copy before the commit: «فعلا اره خوبه», the price and that small and
    large cost the same, for now (ADR 0079 point 1).
  - The checks, on top of 3.10: `check.ps1` in its three parts, all passed: .NET 1,329 passed and 1 skipped (the
    Linux test), web 494, screens 228, 51 and 144, the stack 102. A first stack run was void: another session
    ran its own over it, both under the project `yalfan-check`.
- **11.5b A bag's measurements and its body.** Split from 11.5 (1405/10/03; it held five things, each with a
  screen, a table and a place in the store, too many for one diff). A model's measurements, per size, and its
  body's material and colour, typed on the model's page in the panel and shown on its page in the store (ADR
  0066). To ask in its plan: which measures the workshop gives (width, height, depth, the strap?). One price
  stands for every size, for now (ADR 0079 point 1).
  *Done when:* the operator types them and the store shows them.
  **Its plan** (1405/10/03: «درسته انجام بده») answered what to ask: width, height, depth and the strap, whole
  centimetres, each optional; and dropped the body's material and colour, since each bag has had its own fabric
  and colours from its photo since 11.4i. **Done 1405/10/03** (ADR 0081), in the worktree `D:\Yalfan-wt\11.5b`
  beside 2.12b.
  - The API: `BagMeasures` on `Product` and `ProductSize` (eight nullable columns, two checks, migration
    `BagMeasures`), `PUT /panel/catalog/products/{id}/measures` and `.../sizes/{sizeId}/measures`;
    `catalog.measure_out_of_range` on the field, `catalog.measures_of_each_size` for a model that has sizes; a
    model's measures move to its first size; four names more in the history; `measures` on a bag and its sizes in
    the store's answer.
  - The panel: «ابعاد» under the price, a line for each size, a tap opening four boxes; a fraction refused at its
    box with its mark kept, not read as ten times more; the label column shared with «قیمت فروش».
  - The store: one line under the sizes, the unit once at the end, in each language's digits and its own way of
    joining a list («و» in Arabic); nothing for a bag nobody has measured.
  - The `web-design-guidelines` audit of the store's changed files: no finding.
  - Walked in Chrome against a throwaway database: four measures typed on a model with no size, its first size
    taking them, both in the history; the store's page in fa, ar and en, changing with the size.
  - Found on the way: the sample-data script wrote into the other session's throwaway copy once, its API having
    the port this one failed to take. That session was told and made its database again; the one photo folder
    left in `D:\Yalfan\artifacts\dev-photos` was removed. The script now stops at a database that is not empty.
  - Looked at by the developer on a local copy before the commit: «بکن».
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, three notes, each taken:
    - Two saves in one instant could leave a model its own measures beside its first size's, sent to the store
      (not shown there): the store's answer leaves them out now, with a test, and ADR 0081 point 9 says so.
    - No panel test saved the measures of a model with no sizes: added, with the sample API's answer.
    - The notice that a model had got its sizes stood until the page was left: it goes when a line is opened.
  - The checks, on top of 2.12b: .NET 1,352 passed and 1 skipped (the Linux test), web 515, screens 246, 51 and
    145, the stack 102. Two runs before had one red each, not met again and not explained: a .NET test whose name
    was not kept (3.9f) and `give-keyboard` of 2.12b (2.12d, with what was tried).
- **11.5c Arabic and English names and descriptions.** Split from 11.5. Optional fields on the model's store page,
  never on the production screens, by whoever knows the language, the Persian showing until then (ADR 0060 point
  17); the lists' names too (groups, fabrics, sizes).
  *Done when:* a name typed in English stands in the store's English pages.
  **Its plan** (1405/10/03: «کیف ها فعلا سایز بندیی ندارن ولی اوکی هستش اینی که میگی بسازش») had one question, whether
  a size's name typed once is offered on the next model: yes. **Done 1405/10/03** (ADR 0084), in the worktree
  `D:\Yalfan-wt\11.5c`.
  - The API: `PUT /panel/catalog/products/{id}/translations/{locale}` (the name, the description and the sizes'
    names, saved together or not at all), the same under `fabrics` and `categories` for a name, and `GET
    /panel/catalog/size-translations/{locale}` for the offers; `catalog.text_not_english` on the field, the Arabic
    yeh and kaf put into an Arabic text; `translations` beside each Persian name in the panel's answers; four
    names more in the history. No migration, and nothing changed in the store or its contract.
  - The panel: «زبان‌های دیگر» under «ابعاد» on the store's card, a line for each language, a tap opening its boxes
    with the Persian over each; a line says when a part is still in Persian; a fabric's and a category's two
    names under its own in «فهرست‌ها».
  - `StoreTests` puts its Arabic and English rows in through the API now, not by SQL.
  - Walked in Chrome against a throwaway database: a Persian word refused in the English box, another model's
    name refused, «Large» offered on the next model, the history's line; then the store's page in en, ar and fa,
    its list and its search by the English word, each text still in Persian marked as Persian.
  - Looked at by the developer on a local copy before the commit: «بکن».
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, one thing to put right and two notes,
    all three in ADR 0084's words and none in the code: the word offered for a size is the newest size's and not the
    one typed last (point 10); two saves in one instant may meet the unique index and its general error, or leave
    two sizes of one model the same word (point 6), as the Persian names always could.
  - The checks: .NET 1,366 passed and 1 skipped (the Linux test), web 507, screens 254, 51 and 145, the stack 102.
- **11.5d The prints, the collections, care and delivery.** Split from 11.5. **A bag's print** («پلنگی»,
  «گلیم»), asked of the developer in 11.3's plan: «میتونه خوب باشه که با طرح هم ببینه مثلا پلنگی مثلا گلیم …
  ولی این ها فقط برای سرچ کردن هستش» (1405/09/28). A word for finding a bag, filtered by in the list and
  searched (11.3d), never part of what a bag is, and never asked by production. To settle in the plan: one
  print or several for a bag, whether from a shared list (the proposal, so «گلیم» is not typed two ways), and
  whether the store calls it «طرح», his word, or the drawing's «نقش». The collections among the bags, their
  photo and words typed here (ADR 0064 point 13). The store's care and delivery texts, written once for every
  bag, and the story's and contact page's words (ADR 0077 point 1), if the workshop is to change them itself.
  *Done when:* the operator publishes a product, its print included, without the developer.
  **Its plan** (1405/10/03: «اره خوبه همین روشروع کن») cut it to **the prints** and settled what was open: up to three
  for a bag, from one shared list, the store's row named «طرح پارچه» (his word in the second look; «طرح» alone heads
  the bags of a model on a bag's page). The collections went to 11.4h, since the look he chose has none; the care and
  delivery texts, and the story's and contact page's, to 11.5e, since the workshop has not written them.
  **Done 1405/10/03** (ADR 0085), in `D:\Yalfan` beside 3.9f.
  - The API: `Print` with its three names and its switch, `product_pattern_prints` with foreign keys (migration
    `StoreBagPrints`, three new tables, nothing changed in the others); `/panel/catalog/prints` as the fabrics' routes
    are, and `PUT /panel/catalog/products/{id}/patterns/{patternId}/prints` with the whole choice;
    `catalog.too_many_prints`, `catalog.print_not_found`, `catalog.print_inactive`; each print put on or taken off a
    line of the model's history; `prints` and each bag's `printIds` in the store's catalog, and none in a bag's page.
  - The panel: the row «طرح» on each bag's strip, a tap saved at once, «طرح تازه» at its end, the rest faded at three;
    one line above the bags telling the fabric from the print; the tab «طرح‌ها» in «فهرست‌ها». The dashed button that
    adds a name to a list (`NewListName`) is shared by fabrics and prints.
  - The store: the row «طرح پارچه» between the groups and the colours, any number chosen (`print=`), the colours
    narrowed by it, no choice offered empty; a word of the search in the three languages; its hint names the print.
  - Found on the way: the language switch's links to a list narrowed by a print were followed by a search engine, since
    it reads the address by itself: put right, with a test. With one row more the bags stood lower, and «پاک کردن
    فیلترها» on a line of its own moved them all at the first choice: on a computer it stands at the last row's end now,
    where the drawing has it, with a test that no bag moves.
    A bag that two saves in one instant had left with more than three prints could not be put right, taking one off
    being refused as too many: never refused now, with a test. The migration test of 2.12c read the database at its own
    migration with today's model, which has the prints' table: it goes on to the last migration before it reads.
  - Walked in Chrome against a throwaway database with the workshop's own photos: a print tapped, a new one added from
    the bag, the third fading the rest, kept after a reload, in the history; then the store's filter, and the search in
    English and Arabic.
  - The `frontend-design` critique of the list gave the point about the bags moving; the `web-design-guidelines` audit
    of the store's changed files: no finding.
  - Looked at by the developer on a local copy before the commit: «بکن».
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, one finding, taken. Of three quick taps on
    a slow line the second was lost: the first's answer came back without it, and the third sent the whole list made
    from the page. A tap is now put on what the save before it left; the colours of 11.4j had the same gap and are
    saved the same way. A test for each holds the answers back, red on the code as it was.
  - The checks: .NET 1,383 passed and 1 skipped (the Linux test), web 518, screens 259, 51 and 150, the stack 102.
- **11.5e Care and delivery, and the workshop's own pages.** Split from 11.5d in its plan (1405/10/03), since it
  waits for words and not for code: the store's care and delivery texts, written once for every bag and shown on
  each bag's page (ADR 0066), and the story's and contact page's words (ADR 0077 point 1), if the workshop is to
  change them itself. The words are the workshop's, never made up: asked of them before its plan. *Done when:* the
  care and delivery texts the workshop wrote stand on a bag's page in fa, ar and en, and it can change them without
  the developer.
  **Done 1405/10/08** (ADR 0095), in the worktree `D:\Yalfan-wt\11.5e` beside 7.1e. The words are the developer's of that day; returns, which
  the entry had not named, came with them.
  - The API: `StoreNote`, one row per text and language (migration `StoreNotes`, one new table with the first nine rows, nothing
    changed in the others); `PUT /panel/store-page/notes/{care|delivery|returns}`, a language not sent left as it is; the
    three in the panel's `store-page` and in the store's catalog, the asked language or the Persian; each change in the audit.
  - The panel: the card «نوشته‌های صفحهٔ کیف‌ها» on «فروشگاه», the three texts as they read, a tap opening one in three boxes, a line
    under it naming the languages it lacks. The how-to's piece `store-notes`.
  - The store: three folded lines under the way to order, the browser's own `<details>`, closed at first.
  - Found on the way: the first design sent all three languages on each save, so a page left open would have put a colleague's new
    words back to the old ones: only what was changed is sent now, with a test.
  - The `web-design-guidelines` audit of the store's changed files: no finding but the open line not kept in the address, on purpose (ADR 0095 point 6).
  - Walked in Chrome on a throwaway database with the workshop's own photos: the three texts in fa, ar and en, a line added in the
    panel and seen in the store 20 seconds later, then taken off again.
  - Looked at by the developer on a local copy before the commit: «بکن».
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, two findings, both taken. Two saves of one text in
    the same instant answered 500: refused now as `catalog.store_note_changed`, with a test for each of the three ways, red on the code as it was,
    and the panel says so and reads the page again. And the docs said the texts wait for 11.7, while the next release puts the store on `yalfan.ir` for anyone:
    put right in ADR 0095.
  - Seen while testing it, and left: after a refusal of a whole form the keyboard's focus is on nothing, since the save button that had it was
    off while it saved, so Escape does not close the form until something in it is pressed. Every form of the panel is so (ADR 0031 point 2).
  - After the commit the developer answered what was open: seven working days for a return, the post paid with the bag since it takes no
    «پس‌کرایه», every bag washable. The first texts were put right in the migration itself, which no release had yet; all of .NET
    (1,685 passed on top of 7.3) and the stack (115) run again. In the first of these runs a ledger test was red, having found no connection free: the
    test database's 300 were taken, 298 counted at once in the next run, and it allows 500 now (ADR 0008 point 9). Then the
    post's two amounts, 2,000,000 Rial and free from 60,000,000 on, and a bag taken back for any reason or fault, put in the same way.
  - The checks, on top of 7.1e: .NET 1,668 passed and 1 skipped (the Linux test), web 635, screens 391, 54 and 173, the stack 115. The
    stack's first run failed for want of the port 8480, held by an outgoing connection of the developer's VPN: this Windows gives
    outgoing connections any port from 1024 up, not from 49152. It passed on `-HttpPort 18480`.
- **11.4h The first page in the second look.** Split from 11.4d (1405/10/01), **built last**: the developer
  may change its drawing (1405/09/30), so it is asked about again in its plan, with the photo for each group
  and for the top of the page, chosen in the panel. As drawn today: a headline with two links beside one tall
  photo; the three groups, each a wide photo; the eight newest bags; the workshop's steps on the tint with a
  photo beside them; the prints as squares, each opening its list (ADR 0064 point 12; the
  list by print is there since 11.5d, ADR 0085). **The drawing stays, said 1405/10/04**: built as above, and drawn
  again later only if he asks («اگه بعدا نیاز به باز طراحی بود میگم که عوضش کنی»), so its plan does not ask about it
  again. **The collections** came here from 11.5d (1405/10/03), since the
  look he chose has none and this page is where one would be seen: to ask in its plan whether he wants them at all;
  if so, their photo and words typed in the panel (ADR 0064 point 13). *Done when:* it matches the drawing chosen
  then, in fa, ar and en at both widths.
  **Its plan** (1405/10/04) proposed the store's page first and the panel's screen for the workshop's own photos after
  it; he took it whole and in one task: «آره شروعش کن ولی این رو بدون که همه رو توی یه تسک انجام بده و به دوقسمت تبدیلش
  نکن». The question about the collections he did not answer, so the plan's proposal stands: none for now.
  **Done 1405/10/04** (ADR 0087), in `D:\Yalfan` beside 11.6.
  - The API: `StorePagePhoto`, a photo in a place (the top, a group, cutting, sewing, checking), one in each, a table
    of its own (migration `StorePagePhotos`, nothing changed in the others); `GET /panel/store-page`, `PUT
    /panel/store-page/photos/{place}` and `DELETE /panel/store-page/photos/{photoId}`, for every staff role, each
    change in the audit log; `catalog.page_photo_put_meanwhile` for two in one place in one instant; `page` and each
    group's `photo` in the store's catalog.
  - The photos kept with the bags': the daily look at unused folders, the nightly backup and the restore count both
    tables, and the stack's check holds each of the three to a photo of the first page.
  - The panel: the page «فروشگاه» in the menu; a frame for each place in the shape it has in the store, a photo chosen
    or dropped put in at once, another in its place, the cross asked first; under an empty one what the store shows
    instead. What it shares with a bag's strip is in `PhotoParts.tsx` and `sendPhotos.ts`.
  - The store: the headline beside the newest bag's photo, its sewn label naming the bag and the photo growing into its
    page; the groups as two bags side by side; the eight newest bags, each model once before any twice; the three steps
    on the tint; the prints as close looks at the cloth. The story's page has the same steps.
  - Found on the way: ASP.NET reads an enum in a path by its exact capitals, so `top` was 400 (the route holds the five
    names itself now); a photo on its side in the tall frame was asked for by the frame's width and came soft; the
    headline broke inside «جانِ پارچه»; after a photo was taken off, the focus was lost.
  - The print's crop was chosen by eye on fifteen of the workshop's own photos, laid side by side at several places.
  - The `web-design-guidelines` audit: one finding, taken. A photo came closer under the pointer but not under the
    keyboard's focus wherever the link itself held the group (`group-has-focus-visible` asks for a focus inside it),
    on the first page and, since 11.3c, on the story's. A test for it.
  - Walked in Chrome against a throwaway database with the workshop's own photos, in both apps: a photo put in, changed,
    refused and taken off; the store's page built for production in the three languages at both widths.
  - Looked at by the developer on a local copy before the commit: «اره خوبه».
  - Reviewed by `reviewer` on opus (the developer: «اجرا کن»; opus, since it deletes photos and changes their backup and
    restore, where a mistake loses the workshop's photos): no blocker, six findings, all taken. A photo put in from a
    page read before a colleague's would have deleted that one unseen: the panel now says which photo the new one takes
    the place of, and the API refuses when another is there. One dropped on a photo asks first, since a drop can miss
    its frame and the old one is gone for good. With only one group in the store the panel promised a place the first page
    does not have. The focus after a photo is taken off was given a moment late, and lost with a group switched off, whose
    place goes too. Two sentences of the ADR and a comment said what the code did not.
  - The checks: .NET 1,400 passed and 1 skipped (the Linux test), web 525, screens 270, 51 and 156, the stack 106.
- **11.6 SEO foundation (asked by the developer 1405/08/24).** Structured product data, titles
  and descriptions per locale, clean URLs, sitemap per language, page-speed budget, Google Search
  Console and analytics set up. *Done when:* every product page passes Google's rich-results
  test and the sitemap is accepted.
  **Its plan** (1405/10/04: «اره») kept what needs nobody and split the rest: the pages' speed to 11.6b, after 11.4h
  draws the first page again; short addresses to 11.6c, before the store is public; Search Console and the count of
  visits to 11.7, which has the public site they need. Taken since 11.4h, the next, was with another session.
  **Done 1405/10/04** (ADR 0088), in a worktree beside 11.4h. No API, database or panel change.
  - A model with a price is told to search engines as a product, on Persian pages alone; every bag's page and list
    tells the way to it; the contact page the workshop. Nothing that is not on the page or was not said by the
    workshop: no stock, no rating.
  - A list of one print or one colour is headed by it, «کیف پلنگی», «کیف زرد», and is a page of its own to search engines
    from four bags on, in the sitemap with the rest.
  - A link sent in a messenger opens with that very bag's photo and name; the first page with
    the photo at its top (ADR 0087), and a page with none of its own with the newest bag's.
  - `/robots.txt`; one sitemap for the three languages, as it was.
  - Found on the way: the language switch counted two prints in an address as one (harmless until now), put right with
    a test. Next.js may send a page's title and preview into its body for a robot it does not know, as Eitaa's, Bale's
    and Rubika's are; measured, the store did not, and a setting now promises it.
  - The `web-design-guidelines` audit of the changed files: no finding.
  - Looked at by the developer on a local copy before the commit: «اره ثبتش کن». Google's rich-results test of a sample
    page was handed to him and its result is not known here; on the public site it is part of 11.7.
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, three findings. Two taken, each with a
    test: a print typed small in English opened the browser's title with a capital and the heading without; a leopard
    list's description spoke of Persian patterns. The third answered in ADR 0088 point 15: the test of the page's head
    is green without the setting too. Its notes on older ADRs overtaken by this one are taken as well.
  - The checks, with 11.4h in it: .NET 1,400 passed and 1 skipped (the Linux test), web 542, screens 270, 51 and 167, the
    stack 106.
- **11.6b The pages' weight and speed kept under a budget.** Split from 11.6 in its plan (1405/10/04), after 11.4h,
  which draws the first page again: a budget measured before it would be measured twice. *Done when:* the first page, a
  list and a bag's page each have a limit on what they send and on how soon their photo shows, and a check that goes
  red past it.
  **Its plan** (1405/10/04: «انجام بده خوبه»): the Latin faces of a Persian page cut to the letters it has; 260 KB besides
  photos, 250 KB of photos and 1.5 s to the photo on a slow 4G, checked with the store's screenshots.
  **Done 1405/10/04** (ADR 0089). No API, database or panel change.
  - The faces: «Yalfan» from a 3 KB piece of Cormorant, a Persian or Arabic page's spaces, punctuation and «EN» from a
    5 KB piece of Vazirmatn's Latin file, the whole files for an English page and for a Latin word. From about 305 KB
    besides photos to 243 on the three pages. Every picture of the store passed as it was.
  - The check: `screens/speed.spec.ts`, after every other test and alone, through a door that compresses as Caddy does
    (`screens/door.ts`), the drawings as heavy as the workshop's photos.
  - **The times are not the plan's.** The plan said 1 to 1.35 s on a slow 4G, measured in a browser that had visited
    before; a first visitor's shows the photo after 2.0 s (first page), 1.25 (list) and 2.75 (a bag's). On an ordinary 4G
    all three show it after 0.65. So the limits are a little over today's, 2.4, 1.5 and 3.2 s, and a bag's photos 320 KB,
    since its second comes by itself; what it would take to reach 1.5 is 11.6d.
  - Shown to go red: with the old faces the weight failed on all three, and with the first page's photo asked for as any
    other its time did.
  - Found on the way: the first page's pictures were red now and then since 11.4h (7 of 36 on a busy machine, and once in
    this task's own check), the prints' squares drawn in two ways a part of a pixel apart. Enlarged by size and not by
    `scale` they come out one way (120 of 120); six pictures taken again, looked at beside the old ones.
  - Once `search-fa` was 2 pixels off by 1 of 255, and not again in 50 (ADR 0063 point 8's kind): left as it is.
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, five findings, all taken. A file that did
    not arrive made the page lighter and the check pass: it now fails by the file's name (tried with a script held
    back). The wordmark's fallback had lost its size, measured by letters the piece has not; the marks' piece is
    fetched by English pages for nothing, now said in ADR 0089; a test holds the letters the piece was cut for; a comment
    said more of `check.ps1` than it does.
  - The checks: .NET 1,400 passed and 1 skipped (the Linux test), web 546, screens 270, 51 and 170, the stack 106.
- **11.6c Short addresses for the groups and the prints.** Split from 11.6 in its plan (1405/10/04), before the store is
  public, since an address sent to people or kept by a search engine cannot be changed after. Today a group and a print
  are in the address by a 36-character id (`/fa/bags?group=0b9d5c1e-…`), which also says when the row was made (ADR
  0060 point 7). To settle in its plan: the word in the address, typed in the panel or made from the English name, and
  what an old address does when the word is changed. *Done when:* a group's and a print's list open at a short address a
  person can read, in fa, ar and en, and the ids are in no address of the store.
  **Its plan** (1405/10/04: «بکن»): a word from the English name and a number after it, `handbags-1`, in the address's
  query as before; not the word alone, whose old ones would each have to be kept and no two be alike.
  **Done 1405/10/04** (ADR 0090). No panel change; one migration, `StoreAddressNumbers`.
  - The number: a column of the groups and of the prints, from a sequence of each, given once; those already there
    numbered in the order they were added. The word: `AddressWord`, small letters, digits and hyphens.
  - The API sends the two in place of the id, in the three languages (`store.json` changed so; the panel's contract not).
  - The store: links, filters, sitemap and canonical by `addressOf`; read back by the number, whatever word is before it;
    the header knows the open group by an older word too; the search keeps the groups' and the prints' names apart,
    since a group and a print may have one number.
  - Tried end to end, the real API and store on a throwaway database: each list opens at its short address in fa, ar and
    en, no id in any page looked at; «کیف دستی» named anew in English kept opening at the old address, whose canonical
    was the new word 61 seconds later, the store's copy being kept a minute.
  - Reviewed by `reviewer` on sonnet (no money, access or login): no blocker, four findings, three taken. The migration's
    test had no print stored before it, so a broken half for the prints would have passed here and failed on a database
    that has some; it has two now, and goes red with that half's `setval` taken out. The audit's number is checked for a
    print as for a group, and ADR 0090 says the migration writes no audit entry. Answered: the screens' «an id in no
    link» cannot fail for a group or a print, whose ids its stand-in API no longer has; kept for a fabric's, a size's and
    a photo's, the groups' and prints' being held by `StoreTests`.
  - The checks: .NET 1,414 passed and 1 skipped (the Linux test), web 550, screens 270, 51 and 172 with no picture changed,
    the stack 106.
- **11.6d The photo sooner on a slow line.** Found in 11.6b (1405/10/04), waited for the developer's word. On a slow 4G a
  first visitor sees the first page's photo after about 2 seconds and a bag's after 2.75, on an ordinary one after 0.65:
  the brief's 1.5 s is met on the second alone. The photo shares the line with 160 KB of scripts it does not need. To
  see in its plan: whether the scripts can wait for the photo, and the styles come inside the page. *Done when:* each of
  the three pages shows its photo in 1.5 s on the check's slow line, and the limits in `speed.spec.ts` say so.
  **Its plan** (1405/10/04: «اره شروع کن همین رو»): the two ways tried and measured first, and stopped there if they gained
  little; the photos' quality kept.
  **Closed 1405/10/04 with no code changed** (the developer, on the numbers: «بکن بکن بکن»; ADR 0089 points 16 to 20).
  - *Done when* is met on a real slow line and not on the check's: the photo shows after 1.27 s (first page), 1.22 (list)
    and 1.38 (a bag's), 0.34 of connecting included; the check, whose slow line is an imitation inside Chrome, says 1.98,
    1.25 and 2.76 of the same build. So its limits stay 2.4, 1.5 and 3.2 s, for one change against the next.
  - The scripts: with none downloaded at all, 1.27, 1.22 and 1.37 s, so nothing to gain by holding them back.
  - The styles inside the page (`inlineCss`): 1.98, 2.10 and 2.10 s, later; and refused by the store's policy, since
    Next.js puts no nonce on them.
  - Tried as well: a shorter send queue at Caddy, later by 0.2 to 0.3 s; an older Caddy (2.10, before Go served streams by
    the browser's priorities), the same times.
  - Not measured: a phone's slower processor, and the workshop's own photos (the drawings weigh the mean of fourteen).
  - Documents alone, so neither `check.ps1` nor `reviewer` was run; the trial's two edits were undone before the commit.
- **11.2d The store on the server.** Before 11.7, at the developer's word (split from 11.2b in its plan, 1405/09/25, because
  he keeps the store off the server until it goes public). Taken 1405/10/02 before 11.4f («میخام کم کم سایت رو بفرستم روی سرور
  که بتونم ایراد های واقعیش رو ببینم و چنتا عکس رو روش اپلود کنم و اسم ها رو درست کنم»), set aside the same day after the
  panel's release («فعلا نیازی نیستش که سایت اصلی رو بفرستیم روی سرور … میتونی کار های بعدی رو انجام بدی»), taken again
  1405/10/04, with none of those tasks left. *Done when:* `stack-check.ps1 -Server yalfan` passes with the store's site at
  `yalfan.ir` and its Let's Encrypt certificate.
  **Its plan** (1405/10/04: «تایید میکنم هر دو رو شروع کن»): the profile taken out rather than switched on; the fourth image
  shipped; hidden from search engines, not behind a password; 512 MB of memory at most; the check on the server; what is
  entered from then on kept.
  **Built 1405/10/04** (ADR 0062 points 17 to 23). No change to the store's, the panel's or the API's code, no migration.
  - The way in the roadmap before was `COMPOSE_PROFILES=store` in the server's `.env`. Left, because then a rollback to
    any release from before this one would ask for a store's image that never was, and not start.
  - `deploy.ps1` held "the three images" in six places. It asks the release's compose now, on the server, which also names
    a setting `.env` lacks before the upload, where it was after it.
  - **Tried whole on a throwaway server** (Docker in Docker, reached over ssh), from the release the real one runs: with no
    `STORE_HOST` refused before anything was sent; with it, deployed in 40 s, all five services well; back to the release without
    a store and forward again. After the way back the store's container of the newer release still ran, which Docker
    leaves alone; since the review the deploy stops it (below).
  - The server check, run there over ssh and through the proxy: every line of the store's passed but the public
    certificate, which such a server cannot have; on the release without a store it says so in a note.
  - Told wrong in the plan: "about 90 MB more to send". The store's image is 93 MB, but when the base images are newer than
    the running release's, their layers travel too: 348 of 372 MiB in the trial.
  - The whole stack held about 320 MB of memory when quiet, the store's server 67 to 79 of it.
  - Reviewed by `reviewer` on opus (access, secrets and the server's scripts): no blocker, seven findings and a question, all taken.
    The four that mattered: the local check passed, with a note, when `compose.yml` started no store at all (it fails now, seen: 21
    lines red with the profile put back); 512 MB was 512 more in swap, on the database's disk (no swap now; a throwaway
    container past it was stopped and started again five times in 12 s); a rollback left the store running behind a proxy that sends no
    `noindex` (the deploy stops it, tried on the real stack with the compose of `51bf67484e27`); and a `.env` line compose
    cannot read came back whole, a key on it too (tried with made-up values; only a missing setting's name comes back now).
    The rest: the made-up host must be refused by the proxy, not merely fail; a page asked for during a deploy no longer fails
    the check for a day; Caddy's own 502 is checked; and the documents that still said three images or test data only.
    The question, no limit on requests: accepted until 11.7, with its reason (ADR 0062 point 8).
  - The checks: .NET 1,414 passed and 1 skipped (the Linux test), web 550, screens 270, 51 and 172 with no picture changed,
    the stack 115 (111 from the shipped file, before the review's five more).
  - Not checked: on the real server (the release, below); a phone's own line; how long a photo takes to make there; the removal of
    an old release's store image, which comes with the third release from this one.
  **The release**, which finishes it, in a session the developer is at, since he opens his ssh key:
  1. He pushes, and CI is green. 2. He starts the agent (CLAUDE.md, "The server"). 3. `stack-check.ps1 -Server yalfan`,
  which names the memory available before. 4. A backup by hand (docs/server.md, part 2) and `backup-pull.ps1`: of the seven migrations
  that go, one drops the colours' tables, so the release running now comes back only with a restore. 5. `STORE_HOST=yalfan.ir`
  into `.env` (docs/server.md, "Change a setting"). 6. `deploy.ps1`. 7. A backup by hand again, the first with the photos (11.4e).
  8. The check: every line, the memory, and how long a photo put in the panel takes. 9. He looks at `yalfan.ir` on his phone.
  **Released 1405/10/08**, `6d7bddfcf275` (from `51bf67484e27`, so 11.4e to 11.7b with it), after a backup by hand and a green CI, and
  a second backup by hand after it, both copied here and checked. All five services came up well. The server check: 106 of 107. The one that
  failed, a name no site has over plain HTTP, is this network's: asked from the server itself, that name is led to its own HTTPS address and refused
  there, as the check wants. The memory: 2,663 of 3,910 MiB still available with the store running (72 MB of its 512) beside the personal site; the
  disk 17% used. The pages answered this machine in about 0.1 s, in all three languages, with `noindex`. There was no photo in the
  database, so the backup's first with photos, and how long one takes to make on the server, wait for the workshop's first bag.
- **11.7 The store ready for eNamad.** Was the showcase release whole: the catalog live on `yalfan.ir` without online payment, with what
  11.2d, 11.6 and 11.5e had left to it (the `noindex`, `www`, a limit on requests, a CDN, Search Console, the count of visits, the terms and
  the privacy page). Taken 1405/10/08 at the developer's word («کار فروشگاه رو انجام بده»).
  **Its plan** split it into 11.7 (what needs neither the server nor content), 11.7b (an order without payment) and 11.7c (public); he took
  it: «همه رو میدونم با این قضیه اشنا هستم کار رو انجام بده فقط تا بتونیم درخاست رو بذاریم». Of what it asked, he gave the landline, the
  postal code, the email and the owner's name; how an order is paid stays unsaid on the page (ADR 0097 point 3).
  **Done 1405/10/08** (ADR 0097), in a worktree beside 7.3b. No change in the API, the panel or the database.
  - The store: `/terms` and `/privacy` in fa, ar and en, one shape for both (`TextPage`); the delivery and returns in the terms are the
    panel's own texts; the footer and the contact page with the address, the postal code and both numbers, the contact page the email.
  - The limit: 240 pages at once and 4 a second for each address, answered 429 in the page's language. Measured first: a page costs 3
    to 11 ms of one core here, Next.js's prefetch of a link 1 ms, a dozen of them to a page, so they are not counted.
  - Found on the way: a request with one of the prefetch's two headers was drawn as a whole page without its nonce, and would have
    passed the limit; both are asked for now.
  - Caddy: `www.` before the store's name leads to it. The stack's check holds that and the limit, and that an `X-Forwarded-For` of the
    visitor's own is replaced.
  - Search engines: `noindex`, and no place in the sitemap, for a page whose bag, group or print has no name in its language.
  - Kept, on purpose: the proxy's `noindex` over the whole store, until 11.7c, since the next release puts it on the server empty.
  - Caught by the check of 11.6b: with the email on the footer and the new texts, the first page, the list and a bag's sent 283 to 286 KB
    besides their photos, past the limit of 260. The email went to the contact page (34 KB of Latin letters), and the error pages' words to
    a file of their own, since they had brought every message in three languages to the browser: 230 to 234 KB now, less than before the task (242 to 244).
  - Reviewed by `reviewer` on sonnet (no money, access or login in it): no blocker, four to fix and a question, all taken. The one that
    mattered: the limit was passed, and the page came without its nonce, by writing `0` in both of the prefetch's headers, since only their
    being there was asked; seen here before it was fixed, and refused after it, through Caddy too. The stack's try of a forged
    address could not fail, since the address had a page back by the time it was asked; it asks in the same moment now, and was seen red
    with the header let through. The store's icons are no longer counted. The rest: a wrong share of a core in the ADR, and "11.7" where
    11.7c is meant. The question, who said what the two pages promise: nobody did, they were written here; they are named in ADR 0097 point 5.
  - The checks, on the tree joined with 7.3b: .NET 1,688 passed and 1 skipped (the Linux test), web 662, screens 407, 54 and 193, the stack 118
    (115 before: `www` twice and the limit). Every page's picture is new, since the footer is; compared by a script with the ones before,
    nothing above the footer changed but on the contact page (and the see-through header's shade by 2 of 255, which differs from run to run).
  - Not checked: on the real server; `www` with a real certificate; eNamad's own list, whose pages came empty; the Arabic, by a native reader.
- **11.7b The cart, and a bag that is sold out.** Was «an order without payment», split from 11.7 because Zarinpal's and Zoomit's
  guides say eNamad wants at least one thing that can be ordered online, and the store says «به زودی». Its plan (1405/10/08) turned it into
  a whole way of buying (under Phase 12), of which this is the first part: bags put in a cart by anyone, with no number asked; and in the
  panel a switch on each bag, «تمام شد», which leaves it in the store but out of the cart, since the store does not know what is in stock
  until finished bags are counted (6.6). Persian pages alone. Until 12.2 the cart ends in «تماس با ما». *Done when:* two bags are put in the
  cart on a phone, their total is right, and one switched «تمام شد» cannot be.
  **Done 1405/10/08** (ADR 0098), in a worktree. One column in the database, `is_sold_out`; no table, no route of the store's to write.
  - The store: `/cart` on the Persian pages, its sign last in the header, «افزودن به سبد» on a bag's page where «به زودی» was, staying at the
    foot of the screen. Bags, counts and the total work with no script. Arabic and English keep the way to the workshop, now with its own words.
  - The panel: «تمام شد» beside each bag's name on the model's page, in its history, with a piece of its own in «راهنما».
  - The how-to had 162 letters left; its limit is 24,000 now, at 4,000 to 6,000 Toman more a month at most (ADR 0092 point 6).
  - The privacy page says what the cart keeps, in fa, ar and en, and the terms that a cart is no order.
  - Seen in the pictures and changed: on a phone the box lay over the price as the page opened, so the price is in it there; with the workshop's
    real photos, a photo passing behind showed at its round corners, so it stands on the page's own ground.
  - Tried on a running copy with the workshop's photos: two bags of 21,000,000 and 18,500,000 Rial came to 39,500,000; one switched «تمام شد» in the
    panel left the total within the minute the store keeps its catalog, and its page had no button to add it.
  - On seeing it the developer asked why the cart ends in «تماس با ما»; it stays until the gateway is there, then «تکمیل خرید» takes its place (ADR 0098 point 14).
  - The stack's check takes a bag out of a cart in Chrome, through Caddy, since Next.js refuses a form whose address the proxy does not hand on. Its
    first form failed one time in two on what an open menu reads ahead; in a tab of its own it passed twelve times of twelve.
  - Reviewed by `reviewer` on sonnet (no ledger, access or login in it): one blocker and two to fix, all taken. **Behind Caddy the cart's forms failed
    with no script**, since `Referrer-Policy: no-referrer` makes a browser send them with `Origin: null`: seen here, a 500, then fixed with `same-origin` at
    the store's sites, and the stack's check does it with the scripts off as well. The bag's code was no longer read out when another bag or size was
    chosen, since the box was made anew. A call made by hand that is no form ended in an error in the log.
  - The checks: .NET 1,701 passed and 1 skipped (the Linux test), web 693, screens 413, 54 and 210, the stack 118.
  - Found and left: the picture `list-print-fa` differed twice in some fifty takes by one pixel, one of 255 in one colour, inside a card's small circle of a
    cloth; nothing of this task is near it. If CI goes red on it, ADR 0063 point 8 is where it belongs.
  - Not checked: on the real server; a screen reader itself.

## Phase 12 — Store: retail orders

- **12.1 A customer's login.** A mobile and a code in the store, on the page «تکمیل خرید» will open; no page asks for it before. A number of the
  staff's or a contractor's is a customer's too, each door its own (ADR 0046). The privacy page says what the browser then keeps. *Done
  when:* a code sent to a phone opens the next step, and a session of the store reaches nothing of the panel's or the app's.
  **Done 1405/10/08** (ADR 0099). Two tables, `customers` and `customer_sessions`; `otp_codes.user_id` may be empty.
  - The API: a third door, `/customer`, with a code, a login, a logout and «who am I», an authentication of its own, reached only by the store's
    server. A customer is his mobile alone and no user of the panel; his number is kept out of the audit's copies.
  - The codes' ceiling: ten a day to a number, 100 an hour and 500 a day over all (two settings), and for each visitor's address ten at once and
    then twenty an hour. Asked for by twenty at the same moment, a store that may send four sends four.
  - The store: `/fa/checkout`, the number and then the code beside the cart's label with the bags' photos; it works with no script. After it, that an
    order on the site opens soon, with the way to the workshop, until 12.2. Nothing leads to it: the cart keeps «تماس با ما» (ADR 0098 point 14).
  - The privacy page, in fa, ar and en: the login's cookie, that the number and the times of the SMS, the login and the logout are
    recorded, and that the SMS company is given the number.
  - Seen in the pictures and changed: the bags' photos were put in the label, since the page showed only a figure of what is bought; the number
    is shown in groups, to be looked over.
  - Tried on a running copy with the workshop's photos: a bag of 18,500,000 and one of 21,000,000 Rial came to 39,500,000 beside the login; the code of
    the running API logged in; that session's secret was refused (401) at the panel's and the app's doors, and at its own once logged out.
  - Found in the tests, not in the store: Playwright's click scrolled the page now and then to reach a button rising under its pointer, so a
    picture differed; with a real mouse and the keyboard it did not in 32 tries. The page's tests then passed eight times over.
  - Reviewed by `reviewer` on opus: nothing that blocks, and twelve findings, each fixed or answered. A flood at the store would have held the workshop's own login
    codes behind it in the one line there was (now two); wrong tries sent at the same moment were counted as one, and the right code among them answered with
    an error of its own (now each is judged again, at the three doors); the limit of an address was too small for a mobile operator's buyers and counted
    mistyped numbers; a refused row could write a number in PostgreSQL's log; the privacy page left out the login's times; and ADR 0099 said less than
    is so of what a flood can do. The tests of the first two were seen to fail without their fixes. Answered in ADR 0099: a flood from several
    addresses, one process, and a customer's removal, which is 12.2's.
  - The checks: .NET 1,737 passed and 1 skipped (the Linux test), web 710, screens 413, 54 and 224, the stack 121 (118 before: the customers'
    door shut from outside at each site and answering inside).
  - Not checked: on the real server; a real SMS from the store, and whether a phone offers its code; the Arabic, by a native reader.
- **12.2 The order.** Where it goes, for whom, a gift, the shipping, then the order: each price and the shipping copied onto it, a number, and
  in the panel «سفارش‌های فروشگاه», apart from production's orders, with «تازه», «قطعی», «فرستاده شد» and «لغو شد». The first small form of the one
  `SalesOrder` (docs/ARCHITECTURE.md 7.4), which 8.2 grows. Shipping as decided 1405/10/08 (ADR 0095): the post 2,000,000 Rial, paid with
  the bag, and free from a purchase of 60,000,000 Rial on; Tipax and the freight company Vatan paid by the buyer on receipt. The delivery text
  says the same two amounts, so the plan asks where they are kept, that the two never differ. To settle as well: how a buyer's name and
  number are taken off, as the privacy page promises, kept out of the audit's copies. The terms' «سفارش» and the privacy page change with it.
  *Done when:* an order left on a phone is seen in the panel with its address, and a customer reads only his own.
  **Split in its plan into 12.2 (this), 12.2e (the panel) and 12.2f (a buyer's details taken off), and done 1405/10/09** (ADR 0100). So an order is
  left and read at the store, and is not yet seen in the panel; no button leads to it until then.
  - The API: `POST` and `GET /customer/orders`, the customer's own alone. An order copies each bag's name, code and price, what the post cost and the address,
    adds its total up, is numbered from 1001, and the database refuses to change what it was left with. Refused: a total the buyer was not shown, a bag not sold at
    that moment, the eleventh in a day. One form is one order, however often it is sent.
  - The audit names the customer who left it, by his id, and has none of his name, number, address or card.
  - The store: `/fa/checkout` goes on after the code with for whom, where, by what and the total; `/fa/orders/1024` says what happens next. Both work with no script.
    The privacy page says, in fa, ar and en, what an order keeps. **The terms' «سفارش» was planned here and left to 12.2e**: it says an order is left by phone, which is
    so until a button leads to the form.
  - The panel: «هزینهٔ پست» on «فروشگاه», two amounts, from which the store writes its own sentence under every bag and in the terms. The how-to has a piece for it.
  - Tried on a running copy with the workshop's photos: a gift of 48,500,000 Rial and the post came to 50,500,000 and was order 1001; the post then raised in the panel to
    2,500,000 was in the store's catalog at once, and the order kept its 2,000,000.
  - Audited with `web-design-guidelines`: a long address with no space would have pushed the page wide, and two number fields were spell-checked; both fixed. Not done:
    a warning on leaving the form half filled, since four fields are soon typed again.
  - Reviewed by `reviewer` on opus: nothing that blocks, five findings. Fixed: a form put right after its answer was lost opened the first order and said nothing of the change; a
    card's line ends were counted twice, so one the field took could be refused. Answered in ADR 0100: a number that went to another person opens the old orders (12.2f,
    before the store is public), a bag added to an order by hand in the database, and a post that is free for all.
  - The checks: .NET 1,796 passed and 1 skipped (the Linux test), web 744, screens 417, 54 and 240, the stack 121.
  - Not checked: on the real server; by a real phone; the Arabic, by a native reader.
