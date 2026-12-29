# ADR 0046 — Contractors log in to the app: an account linked to the profile, two doors that never open for each other

- Status: accepted
- Date: 2026-12-10 (1405/09/19)
- Written in: roadmap task 10.2 (the contractor's login)
- Builds on: ADR 0012 (login with an SMS code, the sessions, closed by default), ADR 0026 (codes,
  waits and limits per number; what ends a session), ADR 0019 (the contractor's unique mobile, "his
  login in Phase 10"), ADR 0020 (numbers not unique across staff, contractors and workers), ADR
  0044 (the login code's words and host line), docs/ARCHITECTURE.md 9 (the app at `app.yalfan.ir`)

## Context

On 1405/09/19 the developer brought the contractors' half of Phase 10 forward: one part of the
workshop is to start on the system as soon as the SMS line is active. 10.2 is the contractor's
login; 10.3 his API, 10.4 the app. The login itself exists since 0.5 (ADR 0012): six-digit codes,
two minutes, five tries, a two-minute wait and five codes an hour per number, rotating refresh
tokens, the same answer for every number, and per-IP limits (ADR 0008).

What was missing: a contractor role, the link between a login and a contractor's profile, and the
app's routes. Two earlier decisions shaped the link. ADR 0019 made the contractor's mobile unique
among contractors because it would be his login. ADR 0020 said numbers are **not** unique across
staff, contractors and workers: a manager on the payroll also logs in to the panel, a worker may
take piecework home. And the audit's configuration already assumed that "a later actor
(contractor, customer) is still a user".

The plan was approved on 1405/09/19 («انجام بده») without answering its two questions, so its two
recommendations stand as given: sessions of 30 days for the app (point 14), and `/app/*` rather
than `/contractor/*` for the app's routes (point 11). Either is changed by a word from the
developer; nothing else depends on them.

## Decision

### The account

1. **A contractor logs in with a user account linked to his profile**: a `users` row with the role
   `Contractor` and `contractor_id` (unique, a foreign key to `contractors`). Why a user: login
   codes, refresh tokens and the audit's actor already point at users, so the tested flow is used
   again unchanged instead of being taught a second kind of person.
2. **The account has no number of its own.** The app reads the profile's mobile at every login
   and every code request. Why: a copy in `user_login_numbers`, unique among all users, would
   refuse a number held by a staff user and a contractor at once, which ADR 0020 allows; and a copy
   can be left behind, so a contractor's old number, perhaps another person's SIM by now, would
   still open his account. `User.Create` refuses the contractor role for the same reason.
3. **Made with the contractor, in the same save** (`CreateContractor`); **the migration makes one
   for every contractor already entered**, with his name, his active flag and the time he was
   added, in SQL and so with no audit entry, as ADR 0026's migration did: each contractor is in the
   audit already, and the account is derived from him. The ids are `uuidv7()`, time-ordered like
   the application's.
4. **The account follows the profile** (`ContractorAccounts.FollowAsync`, called by the
   contractor's update and activate handlers in their save): his name, for the token and the
   change history, and his active flag. A check constraint keeps the role and the link together:
   a `Contractor` row always has a contractor, a staff row never does.
5. **A new mobile, or switching him off, ends every session of his on every device**, as a staff
   user's number change does (ADR 0026): the old phone may be lost or sold, and the SIM given to
   someone else. A profile saved with the same mobile keeps his sessions.
6. **The users screen does not list contractors' accounts, and its routes find none**
   (`identity.user_not_found`). Why: the account is managed from the contractor's page; the owner
   must not be able to make a contractor's account a manager. In the Domain, a contractor's account
   refuses a role or number change (`identity.contractor_account`), and a staff user never becomes
   a contractor.

### Two doors

7. **Two doors, the panel and the app (`LoginDoor`), that never open for each other's people.**
   The panel finds a staff user (owner, manager, operator) holding the number, switched on; the app
   finds the account of the active contractor whose profile carries it. The door comes from the
   route the request reached, never from its body: the API binds `LoginCodeRequest` and
   `LoginRequest` and puts the door on the command.
8. **The same answer at both doors for every number.** Asking for a code, a stranger, a
   switched-off contractor and a number of the other door get the countdown and no SMS. Logging
   in, a number with no account at this door gets `identity.otp_expired`, what an account with no
   usable code gets; a wrong code for a code still usable gets `identity.otp_invalid`. Why not
   «wrong code» for both, as since 0.5 (ADR 0012): a list of numbers each tried once with any code
   then told staff and contractors (`otp_expired`, holding no code) from strangers (`otp_invalid`),
   silently and below every limit. Now a try tells apart only a number that was just sent a code,
   and its holder has the SMS. Every try refused on its code, of either kind, is logged with the
   door and the IP. Found by the review of 10.2.
9. **A session renews only at its own door, while its user is still one of that door's people and
   still holds the number it logged in with.** Each session keeps that number
   (`refresh_tokens.mobile_number`, copied to every token of the session), and each renewal checks
   it: at the panel it must still be one of the user's numbers, switched on; at the app it must
   still be the mobile on the contractor's profile, and the contractor active. Why: a login in
   flight while the number is changed or switched off is saved just after that change ended the
   sessions, and its session would otherwise outlive the number; the profile decides, so a step
   missed in keeping the account in step never leaves the door open either. The same race was open
   for staff since ADR 0026 and is closed in the same step. Found by the review of 10.2. A token
   sent to the other door is refused and revoked; whoever sends it holds it already.
10. **One number of a staff user and a contractor opens each door to its own account**, with its
    own codes, waits and limits, since these count per account and number (ADR 0026).

### The routes

11. **`/app/auth/otp`, `/login`, `/refresh`, `/logout` and `/me`**, mapped by the same code as the
    panel's (`SessionEndpoints`), with the app's own cookie, `yalfan_app_refresh`, HttpOnly,
    Secure, SameSite=Strict, on the path `/app/auth`. Why `/app/*` and not `/contractor/*`, as
    docs/ARCHITECTURE.md 9 first said: in-house workers use the same app (10.6), and one prefix per
    frontend, like `/panel/*`, is one rule in the proxy and one API document. Why a cookie name of
    its own though the path already keeps it apart: on localhost both apps share cookies across
    ports, and a mix-up then shows.
12. **The policy `contractor`**: `/app/auth/me` needs it, and every app route behind the login will
    (10.3). The panel's routes keep their staff policies, so a contractor's token reaches none of
    them and a staff token none of the app's.
13. **A test checks every route's door** (`RouteAccessTests`): a `/panel` route must name a panel
    policy and no app policy, an `/app` route the contractor policy, only the eight login routes
    let anyone in, and a route outside both doors must be one of the known few (`/health`, the API
    documents, the tests' sample). Why: the fallback policy asks only for a login, and since this
    task a contractor's token is one; a panel route that forgot its policy would open to him.

### The session

14. **The app's sessions last 30 days from the last renewal** (the panel's stay 7). Why: a
    contractor may open the app once a week or less and would otherwise need a new code nearly
    every time; what he sees is his own work and account; a new number or switching him off still
    ends his sessions at once. The access token stays ten minutes.

### The SMS and the limits

15. **A kind of its own, `app_login_code`**, in the same words as the panel's code, its last line
    naming the app's host from **`Sms:AppHost`**, so the phone offers the code only on the app's
    site (ADR 0044 point 3); the kind also tells the two doors apart in `sent_sms`. Kavenegar
    refuses to start without the app's host, checked as the panel's is (a host name with no scheme
    or port, short enough for one SMS: 17 characters at most). The log provider writes `localhost`
    when it is not set. The production stack passes `APP_HOST` (`deploy/.env.example`:
    `app.yalfan.ir`).
16. **The per-IP limits are the same at the app, counted apart** (`app-login-code`, `app-login`),
    so a flood at one door never keeps the other's people out. Iranian mobile networks put many
    phones behind one address; five codes per address in ten minutes is still a lot for about 40
    contractors, and is watched once they use the app.

## Tested

The login: a contractor's code is the app's kind, logs him in as `contractor` with his name, the
cookie locked down on `/app/auth`, `/app/auth/me` answering; a stranger, a staff number and a
switched-off contractor get the same answer and no SMS, and at login what a contractor sent no code
gets, as a stranger at the panel gets what a user sent no code gets; a contractor's number gets
nothing at the panel; one number of a manager and a contractor opens each door to its own account,
and a code works only at its own door. Brute force and floods: five wrong tries kill the code, a
used or two-minute-old code is dead, a second request within two minutes and a sixth in an hour send
nothing, the app's per-IP limits refuse the sixth code and the eleventh try, counted apart from the
panel's. Sessions: a contractor's token opens no panel route and a staff token no app route; a
session renews only at its own door; rotation and a replayed token; 30 days from the last renewal;
logout; a session whose number was switched off, or whose mobile left the profile, with nothing to
end it (changed in SQL, as a login in flight would find it) does not renew, while a session of the
same account opened with its other number does. The account: made with the contractor, with no
number; a new name reaches the next token; a new mobile ends his sessions and only it gets a code,
to the same account; the same mobile keeps them; switched off he cannot renew or get a code,
switched on he can; not on the users screen, its routes find nothing; the database refuses a second
account for a contractor and a role without its link; the migration makes the accounts of
contractors entered before and ends the sessions opened before it. The words: the app's code fits
one SMS, ends with «لغو11» and names the app's host, at Kavenegar too; Kavenegar without the app's
host, or with a scheme, a port or a long one, does not start. Every route names its door.

## Consequences

- **The panel's API document changes in names only:** `LoginCodeRequest` and `LoginRequest`
  replace `RequestLoginCodeCommand` and `LoginCommand`, with the same fields, and the `Role` enum
  gains `contractor` (the panel names it «پیمانکار»).
- **Everyone logs in again once after this deploy.** A session opened before it has no number to
  check (point 9), so the migration deletes every refresh token; sessions are not audited, so
  nothing is lost but one login with a code.
- **ADR 0012's same answer changes at login** (point 8): a number with no account gets
  `identity.otp_expired`, no longer `identity.otp_invalid`. The panel's login page only shows the
  message («زمان این کد تمام شده است. کد تازه بگیرید.»); nothing else reads either code.
- **Every contractor has an account.** A contractor saved without one is a bug and fails loudly
  (`SingleAsync`); only the contractor's handlers and the migration make them.
- **10.3** finds the contractor from the token's user (`users.contractor_id`), checked active on
  each request; the token carries no contractor id, so a contractor switched off is cut at once,
  not ten minutes later. **Done in 10.3** (ADR 0047): refused with 401 `identity.contractor_inactive`.
- **10.4** serves the app at `app.yalfan.ir`: Caddy's second site forwarding `/app/*`, the API's
  `AllowedHosts` with both hosts, the DNS record and its certificate, the app's API document, and
  the Development page showing the app's code. Until then nothing reaches `/app/*` on the server:
  the panel's host forwards only `/panel/*`.
- **3.0b**, when Kavenegar's key comes: the server's `.env` needs `APP_HOST=app.yalfan.ir`, or the
  API does not start with Kavenegar (point 15); new servers get it from `deploy/.env.example`.
- **12.1** adds the store's door for customers, who are no users of either (ADR 0099).
- **10.6** decides how one login shows a person who is both a worker and a contractor (ADR 0020).
