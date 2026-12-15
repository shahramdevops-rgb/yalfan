---
name: web-design-guidelines
description: Audit the store's built UI code (web/store, from task 11.2) against Vercel's Web Interface Guidelines, pinned in references/command.md. Use when a store page is built and its checks are green, before the reviewer runs, or when asked to audit the store's UI, accessibility or UX. Not for the drawings in docs/design/prototypes.
---

# Web Interface Guidelines, Yalfan's copy

Audits built UI code against the rules in [references/command.md](references/command.md):
accessibility, focus, forms, motion, typography, content, images, performance, navigation, touch,
layout, theming, locale, hydration and copy.

## How to run it

1. Read [references/command.md](references/command.md). Never fetch the rules from the network.
2. Read the files asked for (or the files of the store task's diff).
3. Check them against every rule, with the changes for Yalfan below.
4. Report in the rules file's `file:line` format, then fix or answer each finding in the task.

The audit is a list to act on, not proof: the store's screenshots and behaviour tests (ADR 0028)
and the `reviewer` agent still run.

## Changed for Yalfan

- **Title Case** applies to English only; Persian and Arabic have no letter case.
- **Language from `Accept-Language`, not the IP:** the store's language is in its address (11.2);
  `Accept-Language` may only choose the first redirect.
- **`preconnect` to a CDN:** none; the store serves its own fonts and photos (the brief, "Changed
  for Yalfan"). Flag any request to another domain instead.
- **Numerals and `Intl.NumberFormat`:** digits follow the locale (Persian, Arabic-Indic, Latin), and
  every price is Rial alone (ADR 0002 point 9).
- **Copy rules** (voice, person): the words are the developer's and the workshop's (1405/09/24);
  report a finding, never rewrite their text.
- **Also flag**, from the project's own rules: a `left`/`right` property or utility instead of a
  logical one, a colour written out instead of a role name, user-facing text inside a component
  instead of the locale's message file.

## Where the rules come from

`references/command.md` is copied unchanged from
[vercel-labs/web-interface-guidelines](https://github.com/vercel-labs/web-interface-guidelines/blob/434b7f91364665f2f733b310ec54809bf8f37937/command.md)
at commit `434b7f91364665f2f733b310ec54809bf8f37937` (2026-10-05), under the MIT License (`LICENSE`
beside it). SHA-256: `d246b026f4f29b5823a9cc857f9edf3d2507002e055e32040cadeaf3b38e0234`.

This `SKILL.md` is written here, not copied: the wrapper in vercel-labs/agent-skills carries no
licence. Installed 1405/09/24 at the developer's word (task 11.0b); why, in
`docs/design/store-brief.md`, "Tools".

To update the rules: read the upstream diff first, as for a package (ADR 0059), then replace
`references/command.md` and change the commit and the hash here.
