# Yalfan

Management panel and online store for the Yalfan bag workshop (Hamedan): about 20 in-house workers
and about 40 outside contractors paid by the piece. Three front doors:
- The panel: Owner, workshop manager, one office operator. Persian only.
- The contractor panel: each contractor sees only his own work and account, on a phone. Persian only.
- The store: retail, wholesale and foreign buyers. Persian, Arabic, English.

Status: Phase 1 (master data) in progress; see docs/ROADMAP.md for the next task. The developer
works alone; the workshop owner is his brother and is treated as a client.

## Where things are
- Roadmap, task status, the owner's to-do list, open questions: docs/ROADMAP.md (one status line
  per finished task)
- What each finished task delivered, how it was checked, what was found: docs/roadmap-done.md
  (search it for the task number; do not read it whole)
- Layers, modules, core models, attendance, languages: docs/ARCHITECTURE.md
- Architecture decisions, once written: docs/adr/
- How panel screens are built (colours, sizes, shared parts): docs/design/UI.md
- The panel's how-to, «راهنما», one piece per job: web/panel/src/shared/i18n/help.fa.ts (ADR 0091). A task that
  changes a screen's steps changes its piece too, and a new job gets one (1405/10/07); `npm test` then rewrites the assistant's copy of it,
  `src/Yalfan.Application/Assistant/how-to.fa.json`, and fails once: review it and commit it (ADR 0092)
- The store's look: docs/design/store-brief.md (read before any store work) and
  docs/design/store.md. Two skills for the store only, pinned in `.claude/skills/` (1405/09/24):
  `frontend-design` in the plan and the critique of every store page, and `web-design-guidelines`,
  an audit of the store's built code from 11.2 on. Not for the panel, whose look is settled
  (docs/design/UI.md). Why: store-brief.md, "Tools"
- CI (GitHub Actions; build and every test on each push): .github/workflows/ci.yml
- The production server as set up, and its runbook: docs/server.md (no address or secrets in it)

## How to answer the developer
- Reply in Persian.
- IMPORTANT: the very first word of every reply must be Persian, and so must the first word of
  every paragraph, heading, list item and table cell. The developer's screen picks the text
  direction from the first character; a line that opens with English, a path, code or a number
  renders left-to-right and the text gets mixed up. Rephrase so it opens in Persian
  («فایل `Foo.cs` …», not «`Foo.cs` …»). Code blocks are exempt.
- IMPORTANT: every decision, recommendation, fix or chosen option comes with its reason, in a
  short clause or line («X، چون Y»). That includes the cause of an error before its fix. When the
  developer asks "why", answer with the trade-off, not just the rule.
- IMPORTANT: a picture, a page or a file he should look at is given as a markdown link he clicks, never as a path to
  copy (the developer, 1405/10/08: «بهم آدرس عکس نده، بهم لینک بده بزنم روش»): `[سبد روی گوشی](web/store/screens/__screenshots__/cart-fa-phone.png)`,
  relative to `D:\Yalfan`; one in a worktree or outside it by its whole address with forward slashes. Why: he has no time to
  go and find a file.
- When a decision is made in a chat, record it with its reason where it belongs (an ADR, the
  roadmap, or docs/ARCHITECTURE.md), so the "why" is not lost when the chat ends.

## Language and UI
- Panels are Persian and right-to-left. Only the store is multilingual (fa, ar, en).
- Code, identifiers, comments, commits, logs and docs are English.
- The API returns stable error codes; each frontend maps codes to its own language.
- No user-facing text inside components: message files per locale.
- Product names and descriptions live in translation rows, never in a single Persian column.
- Use logical CSS utilities (`ms-`, `me-`, `ps-`, `pe-`, `start-`, `end-`), never `left`/`right`
  ones, because fa and ar are right-to-left and en is left-to-right.
- Panel colours only by their role names in `web/shared/src/theme.css` (`text-muted`,
  `bg-danger-soft`; docs/design/UI.md, ADR 0029, ADR 0048), never a Tailwind colour or a
  written-out one; a raw colour fails the tests.
- The backend stores Gregorian UTC only. Jalali, Hijri or Gregorian is a display choice.
- Money is Rial: stored, in the API, typed and shown (ADR 0002), and every amount shown is
  labelled «ریال». Under every Rial amount shown, a quieter line says it in words, in Toman,
  with no Toman figure («دوازده هزار تومان»; ADR 0002 point 9, ADR 0024); the store shows the
  Rial figure alone (ADR 0002 point 9, 1405/09/24). Toman is never stored, sent by the API or
  typed.
- The office operator is not technical: few fields per screen, workshop words, safe defaults.

## Architecture rules (non-negotiable)
- Clean Architecture: Api → Application → Domain. Infrastructure implements Application
  interfaces. Domain references no other project and no EF Core.
- Organize by feature (module), not by technical type.
- Business failures return `Result`/`Error`. Exceptions are only for unexpected failures.
- Money and stock are ledgers. Entries are never edited or hard-deleted; a mistake is fixed by a
  reversing entry. Balances and stock on hand are calculated, never typed.
- Rates and prices are copied onto the document when it is issued. Changing a rate card or a price
  list never changes an existing work order, payslip or sales order.
- Raw attendance punches are never edited; corrections are separate, audited records.
- A contractor can reach only his own rows. A customer can reach only his own orders.
- Never call `DateTime.Now` or `DateTime.UtcNow`; inject the clock.
- Money is never float or double.

## Workflow
- Small phases. Before a phase starts, ask its open questions (docs/ROADMAP.md) and wait for the
  answers. Never invent a business rule; the workshop's real practice decides.
- One roadmap task per session, and a new session for each task: when a task is committed, the
  session ends and the next task starts in a fresh one. Why: a long session sends its whole
  context again with every message (1.6.5 reached 360k tokens). Do not start the next task.
- Two tasks may run side by side, each in its own session (the developer, 1405/10/03: «کارمون هم موازی
  پیش بره»), only when their files do not overlap. The second works in a git worktree,
  `D:\Yalfan-wt\<task>` on the branch `task/<task>`, by absolute path, and its session merges it into
  `main` (rebased, the roadmap's status paragraph joined by hand) once `main` is clean; each reserves its
  ADR number at the start. Shared on this machine: the screens' Docker volumes (`yalfan-screens-*`), so
  `check.ps1` (all or `-Only web`) waits until `docker ps --filter volume=yalfan-screens-node-modules -q`
  is empty; the stack's project `yalfan-check` and port 8443, run by one session only; the dev
  servers' ports. Why: a second checkout keeps each session's files apart, and two runs in one volume
  break each other's packages.
- For any non-trivial task, present a plan first and wait for approval.
- When a task grows while it is planned (as 1.6.5 did with the owner's numbers), split it before
  building into lettered tasks in the roadmap (1.6.5, 1.6.5b), so each diff and each review stays
  small.
- When a task is finished, move its whole roadmap entry with its «Done» report to
  docs/roadmap-done.md and leave one status line in docs/ROADMAP.md (with anything still open),
  because every session and every review reads the roadmap.
- Commit when a task is finished and its tests are green (allowed by the developer on
  1405/08/28). IMPORTANT: never push; the developer pushes from his own terminal, so tell him
  when there is something to push.
- IMPORTANT: no `Co-Authored-By`, `Claude-Session` or any other Claude or Anthropic line in a
  commit message or a pull request. The developer does not want Claude listed as a contributor on
  his GitHub repositories.
- Commit messages follow Conventional Commits, e.g. `feat(production): add work order issue`.
- Never commit secrets.
- Every task ends with passing tests, shown as evidence (the summary of `scripts/check.ps1`).
- Two project agents (`.claude/agents/`, added 1405/09/04): `checker` runs `scripts/check.ps1`
  on a cheaper model and returns only the summary and failures; `reviewer` reads the task's
  changes with a fresh context and reports broken rules (money, access, audit, architecture,
  UI). When a task's checks are green, run `reviewer` before committing and fix or answer each
  finding. Why: the session that wrote the code shares its own assumptions, and in a money
  system one broken rule costs more than many visible bugs. Its report is not proof.
- Before running `reviewer`, ask the developer, naming the model chosen and why: `sonnet` for an
  ordinary task, `opus` for one that touches money, access, login or the audit, where a missed
  rule costs most. The session chooses; the developer only says yes or no. Pass the model with
  the call (`model`); `reviewer.md` keeps `inherit`, so a forgotten model falls back to the
  session's own, never a weaker one. Hand it a brief: the task number, the risky files, and the
  ADR and docs/ARCHITECTURE.md sections to read (added 1405/09/05, task 1.6.5b: the review of
  1.6.5 alone took about 158k tokens).

## Commands
Run from the repository root. Keep this section up to date when commands change.
- Check everything CI checks: `./scripts/check.ps1` (`-Only dotnet`, `-Only web` or
  `-Only stack`; web is every frontend with the panel's screenshots, the stack is the production
  images run and checked from outside). One line per step with the test counts, and for a failure only its errors, grouped; full logs in
  `artifacts/check/` (ADR 0017). A build with NuGet audit warnings (a package with a known flaw)
  is `WARN` with them under it, and the run still passes: report them, never pass them by (ADR 0058).
  So is `web audit`, the frontends' known flaws from `npm audit`, development tools included, each
  marked «development tools only» or «an app depends on it» (ADR 0059; not in CI, whose `npm ci`
  prints the count already, and where a step would fail yesterday's pass or go unread). Use it instead of the separate build, test, lint and format
  checks below, so long output stays out of the conversation; read a log only when the summary
  is not enough. It sets up a `subst` drive itself only when the path contains `#` (ADR 0014);
  Docker must be running
- Build: `dotnet build Yalfan.slnx` (warnings are errors; the analyzers and code style rules
  run in it, so it is also the .NET lint; exceptions live in `.editorconfig`, ADR 0015)
- Format C#: `dotnet format whitespace Yalfan.slnx` fixes; CI runs it with
  `--verify-no-changes`. Run it before every commit
- Test: `dotnet test --solution Yalfan.slnx` (Microsoft.Testing.Platform; the old
  `dotnet test Yalfan.slnx` form fails). Docker must be running: the integration tests start
  PostgreSQL with Testcontainers
- Login in Development: no SMS is sent; the code is shown at the top of the login page, and
  is also in the API log and Seq (ADR 0012).
  `.env` needs `JWT_SIGNING_KEY` and `IBAN_ENCRYPTION_KEY`; from the host, `Jwt:SigningKey` and
  `Encryption:IbanKey` come from user-secrets (the API does not start without either; ADR 0019)
- Run the stack in Docker: `docker compose up --build --wait` (needs `.env`, copied from
  `.env.example`); health at `http://localhost:8080/health`; stop with `docker compose down`
- Production images (ADR 0008): `./scripts/build-images.ps1` builds `yalfan/api`, `yalfan/db`,
  `yalfan/proxy` (Caddy with both apps' sites, ADR 0052) and `yalfan/store` (the store's server, ADR
  0062) tagged with the commit, and refuses uncommitted changes;
  `-Save` writes the file to ship, `artifacts/images/yalfan-<tag>.tar.gz`, the four in it. The stack is
  `deploy/compose.yml` with `deploy/.env.example`. `./scripts/stack-check.ps1` runs it from the
  images on `https://panel.localhost:8443`, `https://app.localhost:8443` and `https://store.localhost:8443`
  and checks the three sites (Chrome's install verdict on each app included, ADR 0052; the store's
  policy with its nonce, and that search engines are told not to keep it until 11.7c, ADR 0062) (check.ps1 and CI run it); `-Keep`
  leaves it running, stopped with `docker compose --project-name yalfan-check down --volumes`
- The server (ADR 0008 points 24 to 39; docs/server.md): `./scripts/deploy.ps1` ships the commit's
  images and starts them (`-Tag <previous>` rolls back), sending only the layers the server lacks
  (`-Full` sends the whole file; uploads are capped at 2 GB a day), resuming a copy that breaks off;
  `-Rebuild` builds the same commit again on fresh base images under `<commit>-<yyyymmdd>`, the
  monthly rebuild for their security fixes (ADR 0008 points 45 to 50; docs/server.md, part 2);
  one deploy at a time (ADR 0086): what changes the server holds its turn, `deploy/server-turn.sh`, shared with
  the developer's personal site, so a second deploy is refused with the first's name (exit 75), and
  `~/server-turn/log` there says who deployed what;
  a deploy that passed keeps the images of the last three releases run and removes the rest
  (history in `/opt/yalfan/releases`; ADR 0008 points 51 to 53), so a rollback reaches two back;
  what a release runs is read from its own compose (the store since 11.2d, always on, at `STORE_HOST=yalfan.ir` in
  the server's `.env`; ADR 0062 points 17 to 23), and what is entered on the server from that release on is kept:
  never wipe it, and pull the backups after a day of entering content;
  `./scripts/stack-check.ps1 -Server yalfan` checks it from outside and, over ssh, from inside,
  the machine's own setup included (docs/server.md is the runbook, numbered steps, 3.2), and names
  the release it runs, its runtime and its images' age, `WARN` past 40 days, the disk's use,
  `WARN` past 80% (ADR 0008 point 54), and the memory left, `WARN` below 1 GB (ADR 0062 point 21);
  `./scripts/new-env.ps1` makes a new server's `.env` once, its keys made there (never replaces one).
  Backups (ADR 0045; docs/server.md, step 15 and part 2): made on the server each night at 03:00 by
  the systemd timer `yalfan-backup`, encrypted for a key only the developer holds, the bags' photos
  with them, each photo once (ADR 0074);
  `./scripts/backup-pull.ps1` copies the new ones to `~/yalfan-backups` (the photos' into its `photos`)
  and checks them (`-Verify`
  decrypts the newest, so gpg asks the developer for the key's passphrase: his step, not yours).
  Restore (ADR 0045 points 24 to 37; docs/server.md, part 2): `./scripts/restore.ps1` into a
  throwaway local stack (it asks for the IBAN key unseen, so the developer runs it from a
  PowerShell window), or `-Server yalfan -Backup <name>` into the server's stack, whose database
  must be empty; emptying it is a person's step. It gives back the bags' photos too, from the copies
  `backup-pull.ps1` put in `photos`, each the database uses whose folder is missing (ADR 0075; on the
  server at most 1500 MB a run, `-PhotoLimitMB`); `-Photos` gives back only those, the database as it
  is (`-Server yalfan -Photos`, for a photo lost alone or the rest of a restore). gpg's passphrase is
  typed in its own window, by him. Never print or read `IBAN_ENCRYPTION_KEY` (no `grep` of the server's `.env`): copying it
  into his password manager is his step, not yours, since a key in a session is in its transcript.
  Afterwards
  the API's `check-ibans` (`docker compose --profile restore run --rm -T check-ibans`) prints how
  many stored IBANs the key reads.
  The server is the host `yalfan` in `~/.ssh/config`, never its address in the repository; its key
  has a passphrase, so both need an ssh agent: the developer starts one in Git Bash with
  `ssh-agent -a ~/.ssh/yalfan-agent.sock -t 4h` and
  `SSH_AUTH_SOCK=~/.ssh/yalfan-agent.sock ssh-add ~/.ssh/id_ed25519_yalfan`, and commands here
  run with `SSH_AUTH_SOCK=~/.ssh/yalfan-agent.sock`, the scripts from Git Bash as
  `powershell -NoProfile -File scripts/<name>.ps1` (Windows' own ssh cannot reach that agent).
  Never start the agent yourself: one started from this shell answered it alone (1405/09/18).
  Root steps are his (sudo asks his password)
- CI on GitHub, after the developer pushes: `gh run list --limit 5`, and
  `gh run view <id> --log-failed` for a red run's errors (`gh` installed 1405/09/06; if the shell
  does not find it, `C:\Program Files\GitHub CLI\gh.exe`). Read only: never push, open a pull
  request or change the repository with `gh`
- The bags' photos (ADR 0067): files in `artifacts/dev-photos` in Development (git-ignored), in the
  volume `photos` in both stacks; `check-photos`, the API's own command, makes one and removes it (`--keep` leaves it, for the
  backup's check, ADR 0074)
  (`stack-check.ps1` runs it). As it starts and once a day the API removes the folders no photo in use has, a day
  old (ADR 0083), so run it over a throwaway database only with a `Photos__Directory` of its own
- The how-to's assistant (ADR 0092): off without `Assistant:Url`, `Assistant:ApiKey` and `Assistant:Model` (user-secrets, or
  `ASSISTANT_*` in `.env`). `./scripts/assistant-trial.ps1 -Service parsinx` (or `hibana`) asks each model the questions of
  `scripts/assistant-questions.json` through the API's `try-assistant` and writes the answers to `artifacts/assistant/`: the
  developer runs it from a PowerShell window, since it asks for the key unseen; never ask him for the key
- Logs: console; in Development also Seq at `http://localhost:5342` (compose service `seq`)
- Run the API from the host: `docker compose up db seq --wait`, then
  `dotnet run --project src/Yalfan.Api` (`http://localhost:5080`; the connection string comes
  from `dotnet user-secrets`, see README)
- Add a migration: `dotnet ef migrations add <Name> --project src/Yalfan.Infrastructure
  --startup-project src/Yalfan.Api --output-dir Persistence/Migrations` (`dotnet tool restore`
  once). Development applies pending migrations when the API starts; elsewhere they are a step of
  their own, `dotnet Yalfan.Api.dll migrate` with the table owner's connection string, and the
  running API connects as `yalfan_app` (ADR 0008). A new table needs no grant: the migration
  `GrantApplicationRole` set default privileges
- Database: PostgreSQL on `127.0.0.1:5433`, database and user `yalfan`
- Add a package: `dotnet add <project> package <name>`, then check `Directory.Packages.props`:
  Microsoft packages must stay on `10.0.x` (the command offers 11.x by default). The command
  also strips the blank lines from that file; restore them. A package with a known flaw that
  comes beneath another is pinned in the group «Security pins» there and referenced in the lowest
  project that holds it (`dotnet nuget why <project> <package>`; ADR 0058); on each upgrade, see
  whether a pin can go
- Frontends (from `web`, Node 24; one npm workspace, ADR 0048: `shared`, `panel`, `contractor`, `store`): `npm ci`,
  `npm test`, `npm run build`, `npm run lint` (ESLint, warnings fail it), `npm run format`
  (Prettier; CI runs `npm run format:check`), each once over every package. Run format and lint
  before every commit (ADR 0015). The code both apps use is `web/shared` (`@yalfan/shared/...`,
  TypeScript source with no build of its own); an app's own code stays in its folder.
  `npm run icons` draws both apps' icons from the logo (`web/shared/brand/logo.png`) on the theme's
  cream, and the store's on its own cream (ADR 0061), with the installed Chrome (ADR 0052): run it
  when the logo or a cream changes, look at the pictures and commit them.
- Panel (from `web/panel`): `npm run dev` (`http://localhost:5173`, forwards `/panel/*` to the
  API on 5080; `YALFAN_API_URL` overrides). The contractors' app (from `web/contractor`; ADR 0049):
  `npm run dev` (`http://localhost:5174`, forwards `/app/*`); its Development login shows the
  app's code, for a contractor's mobile. The store's, `/fa/checkout` with a bag in the cart (ADR 0099), shows its own under the field, for any number. The store (from `web/store`; ADR 0061): `npm run dev`
  (`http://localhost:5175/fa`; Next.js, its server reads the API at `YALFAN_API_URL`, by default
  `http://localhost:5080`, and writes its addresses for search engines on `YALFAN_STORE_URL`, by
  default `https://yalfan.ir`); `npm run build` then `npm run start` for the built one, Next.js's standalone server, the
  one its image runs (ADR 0062).
  Vite cannot run from a path containing `#` (ADR 0014); the checkout lives in `D:\Yalfan`
  since 1405/09/06, so `npm run dev` runs as it is. Never move it under a folder with `#`
- Panel screenshots (from `web/panel`; ADR 0028): `npm run screens` compares the main pages at
  desktop and phone width with the pictures in `screens/__screenshots__`, inside Playwright's
  pinned Docker image (Docker must be running; `check.ps1` runs it too). A failure leaves the
  expected, actual and diff pictures in `artifacts/check/screens/panel`. The contractors' app has
  its own, the same way from `web/contractor` (its pages, its login in `screens/login.spec.ts`, going
  between its pages in `screens/work.spec.ts` and `screens/account.spec.ts`, and its offer to install
  it in `screens/install.spec.ts`, each phone's browser by its user agent; ADR 0049, ADR 0053). The
  store has its own from `web/store` (ADR 0063): built and run by its standalone server inside the
  image, its `.next` a volume of its own, with a stand-in API for its server in `screens/serve.ts`
  (a new API route the store reads needs its answer there; the bags' photos are drawings, `screens/drawings.ts`, ADR 0068) and a second store whose API is down,
  for the error page; each page in fa, ar and en, its menu, language switch, "not found" and error
  page, and a bag's photos and the card's photo growing into them (`screens/gallery.spec.ts`, ADR 0072), and the cart and a bag sold out (`screens/cart.spec.ts`, ADR 0098), and a customer's login (`screens/checkout.spec.ts`, its API's answers in `screens/customers.ts`, ADR 0099), and leaving an order and its page (`screens/order.spec.ts`, its API's answers in `screens/orders.ts`, ADR 0100), and the first page, filled from the bags or with the workshop's own photos (`screens/home.spec.ts`, ADR 0087), and what search engines and messengers read of a page (`screens/seo.spec.ts`, ADR 0088), and the terms and the privacy page, that what they say is so, and the limit on one address's pages (`screens/terms.spec.ts`, ADR 0097), and, after all of them, what the first page, a list and a bag's page weigh and how soon their photo shows on a slow line, each under a limit written there (`screens/speed.spec.ts`, ADR 0089; its log prints the numbers). All three run `web/scripts/screens.mjs`, where the image's digest is written once. When a page changes on
  purpose, `npm run screens:update`, look at the new pictures and commit them with the change.
  A page that calls a new API route needs its answer in `screens/api.ts`. The same run holds the
  panel's behaviour tests (focus, keyboard, overlays, the data table; `screens/overlays.spec.ts`,
  ADR 0030; `screens/keyboard.spec.ts`, ADR 0031; `screens/table.spec.ts`, ADR 0032;
  `screens/orders.spec.ts`, the searchable picker and the orders, ADR 0034 and 0080;
  `screens/issue.spec.ts`, issuing work, in five steps or from an order's page, ADR 0003;
  `screens/receive.spec.ts`, receiving it and a work order's page, ADR 0035;
  `screens/work-order.spec.ts`, moving, cancelling and credits on that page, ADR 0036 and 0041;
  `screens/slip.spec.ts`, the printed slip, ADR 0003;
  `screens/account.spec.ts`, a contractor's account and settling, ADR 0039 and 0040;
  `screens/statement.spec.ts`, the printed statement and a settlement's receipt, ADR 0040;
  `screens/reports.spec.ts`, the reports' tabs and the late work orders on the home page, ADR 0043;
  `screens/sms.spec.ts`, the owner's SMS switches and the messages sent, ADR 0055;
  `screens/photos.spec.ts`, a model's store switch, its store bags with their photos, prints and «تمام شد», ADR 0067, 0070, 0085 and 0098;
  `screens/price.spec.ts`, its price in the store, ADR 0079; `screens/measures.spec.ts`, how large its bags are, ADR 0081;
  `screens/translations.spec.ts`, its texts in Arabic and English and a fabric's, ADR 0084;
  `screens/help.spec.ts`, the how-to, ADR 0091, and asking its assistant, ADR 0092;
  `screens/materials.spec.ts`, a new material and its own page, and `screens/stock.spec.ts`, what was bought and counted of it, ADR 0004;
  `screens/money.spec.ts`, the workshop's own bank accounts and cash, ADR 0093, what its money goes on, what each month cost and what of every month is not recorded, ADR 0096 (which of them a payment left is in `account.spec.ts`);
  `screens/line.spec.ts`, a lost line, no figure of an earlier visit shown as today's, ADR 0094, in the contractors' app as well;
  `screens/store-notes.spec.ts`, the care, delivery and returns texts under every bag, ADR 0095;
  `screens/post-charge.spec.ts`, what the post costs a buyer of the store, ADR 0100;
  `screens/store-page.spec.ts`, the workshop's own photos on the store's first page, ADR 0087; the sample's photos are
  drawings, which show a page's layout as well; the workshop's own photos may be committed since 1405/10/01,
  ADR 0069 point 11)
- API types: each app's from its committed contract, `web/panel/openapi/panel.json` and
  `web/contractor/openapi/app.json` (ADR 0049), before every dev, build and test run, and the store's from
  `web/store/openapi/store.json` (ADR 0060) the same way; `npm run lint` also writes the store's
  route types (`next typegen`, ADR 0061). When
  `ApiDocumentTests` fails, it has rewritten that file from the API: review and commit it
- Add a package (from `web`): `npm install --before=<date two weeks ago> <name> --workspace
  panel` (ADR 0014), never a version published in the last days, a fix included (a burst of fixes
  looks the same as a hijacked release, ADR 0059); one lock file,
  `web/package-lock.json`, for every frontend. A package with a known flaw beneath another moves by
  the smallest step: `npm update <name> --before=...` when the one above accepts the fix, else that
  one upgraded, else `overrides` (ADR 0059)
