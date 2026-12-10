# Yalfan

Management panel and online store for the Yalfan bag workshop (Hamedan, Iran): about 20 in-house
workers and about 40 outside contractors.

**Status:** Phase 0 (foundation) in progress. The solution skeleton, the database wiring, the
common building blocks, the request pipeline, staff login, the audit and the integration test
base with CI, and the Persian panel's shell with login exist (tasks 0.1 to 0.8); there are no
business features yet.

- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — layers, modules, core models, attendance, languages
- [docs/ROADMAP.md](docs/ROADMAP.md) — phases 0–15, tasks, the owner's own to-do list, open questions
- [docs/roadmap-done.md](docs/roadmap-done.md) — what each finished task delivered, how it was checked

In one line: a .NET modular monolith (Clean Architecture, PostgreSQL) behind three web apps: a
Persian staff panel, a phone panel for contractors, and a three-language store.

Build and test (needs the .NET 10 SDK, and Docker running: the integration tests start their
own PostgreSQL with Testcontainers):

```
dotnet build Yalfan.slnx
dotnet test --solution Yalfan.slnx
```

Or run every check CI runs, for .NET and the frontends, with one line per step and only the errors
of a failed step (full logs in `artifacts/check/`; ADR 0017):

```
./scripts/check.ps1             # -Only dotnet, -Only web or -Only stack for one part
```

CI (GitHub Actions, [.github/workflows/ci.yml](.github/workflows/ci.yml)) runs the same build and
tests on every push.

Run the whole stack in Docker (PostgreSQL, the API and Seq):

```
copy .env.example .env          # once; then set POSTGRES_PASSWORD, JWT_SIGNING_KEY, IBAN_ENCRYPTION_KEY and the first owner in .env
docker compose up --build --wait
curl http://localhost:8080/health
```

Logs: the console, and in Development also Seq at http://localhost:5342 (no login; bound to this
machine only).

The production stack (ADR 0008) runs from images, never from source: `deploy/compose.yml` with
its `deploy/.env.example`, the database, a one-shot migrate step, the API, and Caddy with the
panel's files.

```
./scripts/build-images.ps1 -Save   # yalfan/api, yalfan/db, yalfan/proxy tagged with the commit, and the file to ship
./scripts/stack-check.ps1 -Keep    # runs the stack from them on https://panel.localhost:8443 and checks it
docker compose --project-name yalfan-check down --volumes
```

Log in (there are no passwords; ADR 0012). In Development no SMS is sent: the code is written to
the API log and Seq as `SMS not sent (development log provider) … {"code": "123456"}`.

```
POST /panel/auth/otp     { "mobileNumber": "09121234567" }
POST /panel/auth/login   { "mobileNumber": "09121234567", "code": "123456" }
```

Run the API from the host against the database in Docker (the user-secrets lines once):

```
docker compose up db seq --wait
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5433;Database=yalfan;Username=yalfan;Password=<the password in .env>" --project src/Yalfan.Api
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>" --project src/Yalfan.Api
dotnet user-secrets set "Encryption:IbanKey" "<32 random bytes in base64, as in .env.example>" --project src/Yalfan.Api
dotnet user-secrets set "Identity:Owners:0:FullName" "<owner's name>" --project src/Yalfan.Api
dotnet user-secrets set "Identity:Owners:0:MobileNumbers:0" "<owner's first mobile>" --project src/Yalfan.Api
dotnet user-secrets set "Identity:Owners:0:MobileNumbers:1" "<owner's second mobile>" --project src/Yalfan.Api
dotnet user-secrets set "Identity:Owners:1:FullName" "<developer's name>" --project src/Yalfan.Api
dotnet user-secrets set "Identity:Owners:1:MobileNumbers:0" "<developer's mobile>" --project src/Yalfan.Api
dotnet run --project src/Yalfan.Api          # http://localhost:5080/health
```

Run the panel or the contractors' app (needs Node 24, see `web/.nvmrc`; the API runs from the
host as above). The frontends are one npm workspace in `web/` (ADR 0048): the panel, the
contractors' app (`web/contractor`, ADR 0049), and `web/shared`, the code the apps share. Vite cannot run from a path that contains `#`, so keep the checkout out of folders like
`c#project` (ADR 0014):

```
cd web
npm ci                          # once, and after package-lock.json changes
npm test                        # every frontend's unit tests
npm run build
npm run lint                    # ESLint; any warning fails it
npm run format                  # Prettier; CI checks it with npm run format:check
cd panel
npm run dev                     # http://localhost:5173, /panel/* is forwarded to the API on :5080
cd ../contractor
npm run dev                     # http://localhost:5174, /app/* is forwarded to the API on :5080
```

Set `YALFAN_API_URL` to reach an API elsewhere, e.g. `http://localhost:8080` for the API in
Docker. Each app's API types come from its committed contract, `web/panel/openapi/panel.json` and
`web/contractor/openapi/app.json`; when an API change under `/panel` or `/app` makes
`ApiDocumentTests` fail, the test has rewritten that file: review the diff, commit it, and the app
picks the new types up on its next run.

Add a migration after changing the model:

```
dotnet tool restore             # once
dotnet ef migrations add <Name> --project src/Yalfan.Infrastructure --startup-project src/Yalfan.Api --output-dir Persistence/Migrations
```

Next step: see the status at the top of [docs/ROADMAP.md](docs/ROADMAP.md).
