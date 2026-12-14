# ADR 0059 — npm packages with a known flaw: the smallest move to the fix, the two-week wait kept, `npm audit` a warning in the checks

- Status: accepted
- Date: 2026-12-13 (1405/09/22)
- Written in: roadmap task 3.8b (the development tools' known flaws, split from 3.8)
- Builds on: ADR 0014 (npm packages installed with `--before=<two weeks ago>`), ADR 0015 (ESLint,
  warnings fail it), ADR 0017 (`check.ps1`: one line per step), ADR 0048 (the frontends as one npm
  workspace, one lock file), ADR 0058 (a package with a known flaw in .NET; a passing build with
  audit warnings is `WARN`)

## Context

On 1405/09/21, while task 3.8 looked at NuGet, `npm audit` in `web` listed ten known flaws, all in
the development tools; none in a package that reaches a browser (ADR 0058 point 9):

- **critical**: `cross-spawn` 7.0.6, which ESLint 10.14.0 asks for as `^7.0.6`: command injection on
  Windows (GHSA-ghv9-86vm-4v8m, GHSA-m6qr-m48x-3xhh, GHSA-w3gc-668g-rf8f), fixed in 7.1.1;
- **moderate, nine**: `minimatch` 10.2.6 beneath ESLint, `@eslint/config-array` and
  `@typescript-eslint/typescript-estree` (GHSA-g3hv-75wg-m249, GHSA-c859-jr93-m5j4), fixed in 11.0.8,
  and the eight packages listed only because they depend on it.

What was found:

- **ESLint runs a program only for `--inspect-config` and `--env-info`**, with fixed arguments
  (`npx @eslint/config-inspector`, `npm -v`). `npm run lint` uses neither, so the critical flaw is
  not reached by anything we run.
- **The fix of the critical flaw was inside the two-week wait.** `cross-spawn` 7.1.1 was published on
  2026-11-28 at 23:09 UTC, and the task was planned on 2026-12-12, so ADR 0014 did not let it in until
  the next day. It came in a burst: seven releases on three major lines (6.0.8 to 6.0.10, 7.1.0 to
  7.1.2, 8.0.0) in two days.
- **The moderate ones needed a newer parent.** ESLint 10.16.0 (2026-11-27), `@eslint/config-array`
  0.23.7 and typescript-eslint 8.74.0 (2026-11-23) ask for `minimatch` `^11`, and 11.0.9
  (2026-11-16) has both fixes.
- **The upgrade brought a lower one.** `minimatch` 11.0.6 to 11.0.9 has a low flaw of its own,
  GHSA-3924-r96c-gp9w (a crafted pattern escapes the size limit of its shared cache), fixed in 11.0.10,
  published 2026-11-30 and so inside the wait until 2026-12-15. Every 11.x before 11.0.8 still has the
  moderate ones, so 11.0.9 was the best version the wait allowed.
- **Windows PowerShell 5.1 cannot read `package-lock.json`**: its root package's key is the empty
  string, which `ConvertFrom-Json` refuses there. npm's record of what is installed,
  `node_modules/.package-lock.json`, has no such key.

The plan was approved by the developer on 1405/09/21 («شروع کن», with `reviewer` on sonnet). It
split the critical flaw into a task for the next day; the task was built across midnight, so the
wait had passed and the critical flaw was fixed here (point 2).

## Decision

### Moving a flawed package

1. **The smallest move that reaches the fix, in this order:**
   1. the package above already accepts the fixed version: `npm update <package>
      --before=<two weeks ago>` from `web`, which changes only the lock (`cross-spawn` 7.1.1, within
      ESLint's `^7.0.6`);
   2. a newer version of the package above asks for it: that package is upgraded with `npm install
      -D --before=<two weeks ago> <package>@^<version>`, raising its lowest version in
      `package.json` too, so a lock made anew never picks the flawed one (ESLint `^10.16.0`,
      typescript-eslint `^8.74.0`);
   3. neither: `overrides` in `web/package.json`, with the advisory named beside it in the ADR or
      task that adds it, removed once the package above asks for the fix itself; the npm form of
      ADR 0058's pin.

   Why this order: each step changes fewer packages than the next, and an override forces a
   version onto a package that was never tested with it.
2. **The two-week wait holds for a fix as well; npm has no exception.** A burst of releases like
   `cross-spawn`'s is the same pattern a hijacked maintainer's release shows, and the wait is what
   guards against it. ADR 0058's exception rested on a release Microsoft signed together with the
   runtime the server already ran; npm packages offer no such sign. Its cost here was one day, for a
   flaw nothing we run reaches. A flaw that something we run does reach, with no fix outside the
   wait, is weighed when it happens, not given a standing exception now.
3. **A lower flaw for higher ones is taken.** The ESLint upgrade traded nine moderate flaws for one
   low one; the low one is taken out when its fix is out of the wait (task 3.8c).

### Checking an upgrade of a development tool

4. **The lint's rules are compared, not assumed.** `npx eslint --print-config <file>` for a `.ts`, a
   `.tsx` and an `.mjs` file, before and after: here only the plugin's and parser's version names
   changed. ESLint and typescript-eslint change their recommended rules only in a major version; a
   minor one may still report more through a rule's fix, which `npm run lint` shows. A major upgrade
   gets the same comparison and its release notes read.
5. **What reaches the browser is compared too.** Both apps' build output, file by file by SHA-256,
   before and after: all 24 files identical, so the upgrade changed nothing a user downloads.

### Never hidden

6. **`check.ps1` has a step `web audit`**: `npm audit --json` from `web`, every severity, one line
   per advisory, the most severe first, with the package's installed version and either «development
   tools only» (npm's `dev` mark on every copy of it) or «an app depends on it». Findings are `WARN`
   and the run still passes, as NuGet's are (ADR 0058 point 8). An answer that cannot be read (the
   registry not reached, no JSON, a count with no advisory under it) is `WARN` as well, never `PASS`:
   no answer is not a clean one.
   - Why now and not in 14.1: these ten were seen only because 3.8 went looking; until 14.1, the
     next one would wait for someone to look again. The step costs about two seconds.
   - Why every severity: the same as NuGet's (NU1901, low, included), so the two read alike. The
     cost is a `WARN` that stays while a fix waits out the two weeks, as `minimatch`'s does now; that
     is the truth about the tree. A flaw with no fix at all is decided when one appears; no list of
     accepted flaws is built before it is needed.
7. **Not in CI.** CI's `npm ci` prints the count already, and a step of its own would either fail a
   run that passed yesterday or pass unread. The evidence each task ends with is `check.ps1`'s
   summary, so that is where it is read; it is the one step of `check.ps1` that CI lacks, and the
   script's header says so.
8. **The installed version and the `dev` mark come from `node_modules/.package-lock.json`**, because
   Windows PowerShell cannot read `package-lock.json` (Context) and `check.ps1` runs on both
   PowerShell 5.1 and 7. That record is what is installed, which `check.ps1` installs again from the
   lock before the step whenever the lock is newer. Should the two still differ (a `node_modules`
   newer than a changed lock), only a line's version or mark can be wrong: the findings themselves
   come from `npm audit`, so none is lost; and a package with no record reads «an app depends on
   it», the safe side.

## Consequences

- `npm audit` in `web` lists one flaw, low, in the development tools (`minimatch` 11.0.9); none
  high or critical. `web audit` is `WARN` until task 3.8c takes `minimatch` 11.0.10, from
  2026-12-15. Done on 1405/09/24 (2026-12-14, 20:32 UTC, once the wait had passed): the lock alone
  moved, and `npm audit` in `web` lists nothing.
- The next advisory against a frontend package shows as `WARN` in the evidence of whichever task
  first runs the checks after it, with whether it can reach an app.
- No override exists yet. ESLint 10.17.0 (2026-12-11) and typescript-eslint 8.75.0 (2026-12-07)
  are newer, inside the wait; nothing here needs them.
- The full dependency audit remains task 14.1 (ADR 0001).
