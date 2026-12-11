# ADR 0053 — The app offers to install itself: Chrome's offer, the iPhone's steps, still no service worker

- Status: accepted
- Date: 2026-12-11 (1405/09/20)
- Written in: roadmap task 10.4g (the app offers to install itself)
- Builds on: ADR 0052 (both apps installable from a manifest, no service worker; point 2 waited
  for this word), ADR 0049 (the app, its login and home; nothing of his left on a shared phone,
  point 9), ADR 0029 (the colours by role). After the gym app's install card (`D:\GymManagement`,
  `web/src/site/install`, its roadmap 15.3b).

## Context

On 1405/09/19, in 10.4f, the developer opened the app on his phone, found the test contractor's
balance and did not install it, then said the app must offer installing the first time it is
opened, as his gym app does («برای اینکه برای اولین بار وارد اپ میشی باید خودش به کاربر پیشنهاد نصب
بده، مثل اپ باشگاه که ساختم»). A contractor will not look in Chrome's menu by himself, and the office
is not beside him each time one opens the link.

The plan asked three questions; the developer approved it as it stood on 1405/09/20 («اره درسته
انجام بده»), so their defaults were built (points 6, 9 and 10).

## Decision

### The offer

1. **Chrome's offer is caught before the app is drawn and kept** (`features/install/install.ts`,
   called from `main.tsx`). Chrome announces once, early, with `beforeinstallprompt`, often before
   React has drawn anything; the app stops Chrome's own bar at the bottom (`preventDefault`) and
   asks in its own card, in its own words, instead. Pressing «نصب برنامه» shows Chrome's own
   install question; an offer is good for one question, so the card goes whatever he answers, and
   `appinstalled` drops it too.
2. **No service worker, still** (ADR 0052 point 2 stands). Chrome's undated blog ("Revisiting
   Chrome's installability criteria") says its prompt still needs a `fetch` handler, so it was
   tried before the plan, on this machine's Chrome 158 with a throwaway profile: a page with a
   manifest and no worker got `beforeinstallprompt`, as did one with an empty handler and one with
   a handler that only passes the request on. Android is proven by the developer's phone (point
   12). If it is found not to offer there, the worker ADR 0052 point 2 names, one that passes every
   request on and keeps nothing, is the fix, decided with him then.
3. **Chrome offers only after he has spent 30 seconds on the app and touched it once** (web.dev's
   install criteria). So on Android the card comes in while he logs in, under the form, or on his
   home; it never shows before Chrome offers.

### The card

4. **«نصب یلفان روی گوشی», a card of its own, only on a phone** (`InstallCard.tsx`), by what the
   browser says it is (`installWay`):
   - Android: «نصب برنامه», only while Chrome has made its offer; with none (another browser, an
     app's own web view, or the app already installed) there is no card.
   - An iPhone or an iPad (one that says it is a Mac is told apart by its touch screen): no browser
     there makes an offer, so three steps, each with the picture he looks for: the browser's Share
     button (first «⋯» where it is hidden), «افزودن به صفحهٔ اصلی» with Safari's English name beside
     it for a phone set to English, then the app's icon, opened and logged in there. The steps name
     no browser: since iOS 16.4 Chrome and Firefox on an iPhone add to the home screen from their
     Share menu too (found by the review: the first words sent a Chrome user to Safari unasked). An
     app's own view of a link (a messenger's) may lack the item; that is not told apart. The
     pictures are drawn in the card, no package added.
   - Samsung Internet: «باز کردن در Chrome», a link Android opens in Chrome, since Play Protect
     blocks the package Samsung Internet makes as «Unsafe app» (seen on the developer's phone with
     the gym app, 1405/08/12). The link carries the app's host and nothing of the page's address.
   - A computer: nothing. Chrome on Windows offers too (seen with the gym app), but nobody needs the
     app there; the offer is still caught, so Chrome's own bar stays away.
5. **On the login, under the form, and at the top of his home**, until he installs it or puts it
   off. Why the login too: the first time he opens the link he lands there, and an installed iPhone
   app keeps its own login apart from Safari's, so installing first saves him a second code. Why
   the home's top: that is the first page after the login, and the offer is meant for the first
   opening; it goes once installed, so the balance is first from then on. The shared `LoginForm`
   takes what goes under it (`after`), hidden while that draws nothing, so the panel's login and
   the app's own pictures are unchanged.
6. **«بعداً» hides it for 7 days on that phone and browser** (the developer's default, 1405/09/20):
   a contractor opens the app once or twice a week, when he takes or brings work, so the gym's 30
   days would show it to him a few times a year. Only the moment is kept (`localStorage`), nothing
   of his, since a phone may be shared (ADR 0049 point 9); a moment after now, from a clock put
   back, hides nothing; storage refused (some private windows) shows the card, and «بعداً» hides it
   on that page only (the login's and the home's cards are apart; found by the review).
7. **Nothing in the installed app**: opened from its icon (`display-mode: standalone`, or Safari's
   own `navigator.standalone`), there is nothing to offer. A Safari tab cannot know that the app was
   added to the home screen (an iPhone has no `appinstalled`), so there the steps stay until
   «بعداً»; on Android `appinstalled` takes the card away.
8. **The Content-Security-Policy is unchanged**: the card loads only the app's own icon, and the
   link to Chrome is a navigation.

### What it does not do

9. **On Android with no VPN, Chrome still makes a shortcut with its own badge** (ADR 0052,
   Consequences): Google's server, which builds the installed app, does not answer from Iran. The
   developer's choice (1405/09/20): **the office installs it the first time with a VPN on**, the
   gym's way, with no code and no new secret. An Android package of our own (a Trusted Web Activity)
   in Cafe Bazaar or Myket would need no Google, but adds a signing key to keep, a store account
   and its review; how many contractors have no VPN is known only once they start (after 3.0b).
   If it is needed then, it is a task of its own (10.4h), and keeps this card for the iPhone. The
   app says nothing about a VPN.
10. **The panel gets no card** (the developer's default, 1405/09/20): three people, installed once
    by the developer from Chrome's menu. The card stays in `web/contractor`; it moves to
    `web/shared` if the panel ever wants it, as the ledger's figures moved (ADR 0051).

### The check

11. **The unit tests** (`install.test.ts`): each browser's way from real user agents, an iPad as a
    Mac and a Windows touch screen; the link to Chrome; «بعداً» for seven days and not one minute
    more, unreadable, refused or from a clock put back; an offer asked once, Chrome's bar stopped,
    dropped once installed. **The pictures and behaviour** (`screens/install.spec.ts`, phone width,
    each browser's user agent, Chrome's offer made by the test as Chrome makes it, as soon as the
    page is read): `install-android` on the home, the offer come before the card was there and
    still shown (so it was caught and kept: moving the catch into the card fails it; found by the
    review), and the one question it asks, the offer under the login
    form, no card with no offer, in the installed app or on a computer, «بعداً» kept across a reload
    and back after seven days; `install-iphone` on the login with the Share menu's steps and no button but
    «بعداً»; `install-samsung` with the link to Chrome. The earlier pictures are unchanged.
12. **Done when, on a real phone**: the app's first opening offers to install it, and one tap
    installs it. **Checked 1405/09/20** on the developer's Android phone, after the deploy: the app
    installed and works. The iPhone's steps are not yet seen on a real iPhone; the developer says
    how they look when he has one.

## Review

`reviewer` on sonnet (approved by the developer, «اره انجام بده»: no money, access, login or audit
touched) found no broken rule: only a moment is kept on a shared phone, the link to Chrome carries
the host alone, the panel's login is unchanged, every word is in `fa.ts`, the colours are by role.
Four points, all acted on: the iPhone's steps named Safari to a Chrome user (point 4); the test of
the early catch would have passed with the catch moved into the card (point 11); «بعداً» with
storage refused hid the card on that page only, not until a reload (point 6); a Safari tab keeps
the steps after the app is added (point 7).

## Consequences

- The card's words for Safari follow Safari: when an iOS version moves «Add to Home Screen»
  again, the steps change with it.
- ADR 0052 point 2 still holds, with this card on top of it: the first install is no longer only
  from the browser's menu.
