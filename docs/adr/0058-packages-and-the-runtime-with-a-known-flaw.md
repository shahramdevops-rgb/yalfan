# ADR 0058 — A package or the runtime with a known flaw: a pin in the lowest project, the runtime in the image, an audit warning never hidden

- Status: accepted
- Date: 2026-12-12 (1405/09/21)
- Written in: roadmap task 3.8 (a package with a known flaw, before the go-live)
- Builds on: ADR 0001 (central package versions; NuGet audit warnings stay warnings; Microsoft
  packages on `10.0.x`), ADR 0008 (the API's image on `mcr.microsoft.com/dotnet/aspnet:10.0`, its
  base images pulled fresh by `build-images.ps1 -Save`, point 18), ADR 0014 (npm packages installed
  with `--before=<two weeks ago>`), ADR 0017 (`check.ps1`: one line per step)

## Context

While task 10.1 was built, a build printed NuGet's audit warning NU1903: `Microsoft.Bcl.Cryptography`
10.0.2 has a known high-severity flaw, GHSA-jhxf-6qff-p2jg (CVE-2026-128145, published by Microsoft
on 2026-12-08). Validating crafted JSON or CBOR can take excessive CPU, so a caller with no login can
stop the API (denial of service). Fixed in 10.0.16. The same advisory lists the .NET runtime itself,
`Microsoft.NETCore.App` 10.0.0 to 10.0.15, and the standalone `System.Text.Json`.

No project references the package. `dotnet nuget why` shows it under `Microsoft.IdentityModel.Tokens`
8.23.0, which the login's tokens use: in `Yalfan.Infrastructure` through
`Microsoft.IdentityModel.JsonWebTokens`, in `Yalfan.Api` and the integration tests also through
`Microsoft.AspNetCore.Authentication.JwtBearer`. Its newest version, 8.25.0 (2026-12-02), still asks
for 10.0.2 or later, so upgrading it fixes nothing.

The warning was seen by chance. `check.ps1` printed `PASS dotnet build` over it, since audit
warnings are not errors (ADR 0001) and the summary showed a passing step's output not at all. The
summary is the evidence every task ends with, so a known flaw could pass through any number of tasks
unseen.

The plan was approved by the developer on 1405/09/21 («شروع کن»).

## Decision

### The pin

1. **A package with a known flaw that we do not reference ourselves is pinned to its fixed
   version:** its version in `Directory.Packages.props`, in the group «Security pins» with the
   advisory named, and a `PackageReference` with no code behind it in **the lowest project whose
   graph holds it**, with a comment saying so. Here: `Microsoft.Bcl.Cryptography` 10.0.16, referenced
   by `Yalfan.Infrastructure`. Why the lowest: NuGet audits each project on its own, and a project
   above gets the version through its project reference, because the nearest dependency wins; the
   Api and both test projects resolve 10.0.16 with no line of their own.
2. **Not `CentralPackageTransitivePinningEnabled`.** It would pin every package of
   `Directory.Packages.props` wherever it appears beneath another, so a package that one day asks for
   a newer `Microsoft.Extensions.*` than ours would fail the restore (NU1109): a solution-wide change
   for one flaw. The direct reference moves this one package only.
3. **A pin is removed** when the package above asks for a fixed version itself, or is gone:
   `dotnet nuget why <project> <package>` shows who asks for what. It is looked at whenever that
   package is upgraded; until then the pin costs nothing, since a newer patch on the same line
   changes no code we call.
4. **The fixed version was taken four days after it was published.** ADR 0014's two-week wait is for
   npm, where a version published in the last days is the usual window of a hijacked maintainer's
   release. This one is the fix itself, published and signed by Microsoft in the same release as the
   runtime the server's image already runs (point 6), and waiting would keep a known flaw for two
   weeks to guard against a risk this release does not carry. This ADR sets no waiting rule for other
   NuGet packages.

### Where the flaw reaches the API

5. **The package's own code is not called.** On `net10.0` it holds only
   `X509CertificateKeyAccessors`, the post-quantum keys (ML-DSA, ML-KEM, SLH-DSA) of a certificate;
   the rest is the runtime's. The API's tokens are signed with HMAC-SHA256 (`JwtOptions`,
   `AuthenticationSetup`) and touch no certificate.
6. **The runtime is where it reaches us, and NuGet audit does not see it.** The same flaw is in the
   runtime's `System.Text.Json`, which reads every JSON body the API receives, the login's included,
   and every bearer token before its signature is checked: with no login. The API is published
   framework-dependent, so the runtime it runs on is the one in its image, from the base image
   (ADR 0008), not a package any audit can list. The image shipped last, `yalfan/api:445c46fd71ce`
   (task 10.4g, built 1405/09/19), runs **10.0.16**, the fixed runtime: read from that image's own
   config in the shipped file (`DOTNET_VERSION`, `ASPNET_VERSION`), because `build-images.ps1 -Save`
   pulled the base image fresh. Which image the server runs, and so its runtime, is read over ssh
   with the developer's agent (roadmap, 3.8's line); one built before the fix (2026-12-08) would
   need a deploy.
7. **So a .NET security fix reaches the server only with a deploy** of an image built after it.
   While the system is built, deploys come every few days; after the go-live they may not come for
   months. A routine for it is an open point of the go-live (roadmap, 3.5), not built here.
   **Decided 1405/09/23 and built in 3.9:** the monthly rebuild, ADR 0008 points 45 to 50.

### Never hidden

8. **`check.ps1` marks a passing build with NuGet audit warnings `WARN`** (NU1900 to NU1904: a known
   flaw, or the advisories not reachable), printing each warning once with the projects it is in.
   The run still passes and exits 0, because a new advisory comes from outside and must not fail what
   passed yesterday (ADR 0001); but its last line names the steps with warnings, and the `checker`
   agent copies them into its report (`.claude/agents/checker.md`). Why not fail: the reason of
   ADR 0001 still holds. Why not a note under a green `PASS`: a line that looks like every other day's
   is the one that was missed.
9. **The frontends** were looked at with `npm audit` the same day: the packages that reach a browser
   have no known flaw; the development tools (ESLint and the packages beneath it) have ten, one of
   them critical (`cross-spawn`, command injection on Windows). They run only on the developer's
   machine and in CI, on our own files, and reach no data; their upgrade, under ADR 0014's two-week
   wait, is task 3.8b, so this one's diff stays about NuGet.

## Consequences

- `dotnet list Yalfan.slnx package --vulnerable --include-transitive` lists no package in any
  project; the build prints no audit warning.
- The next advisory against a package of ours shows as `WARN` in the evidence of whichever task
  first builds after it, instead of waiting for someone to read a log.
- One pin to remove one day (point 3). Should IdentityModel ask for 10.0.16 or later, the group
  «Security pins» and the reference in `Yalfan.Infrastructure` go.
- The full dependency audit remains task 14.1 (ADR 0001): an audit of the npm packages in the checks,
  and the server's runtime compared with the newest patch, are for it to weigh.
