# ADR 0099 — A customer's login: a mobile and a code on «تکمیل خرید» alone; a customer is no user; one secret for thirty days, kept by the store's server in a cookie and asked of the database on every request; a door of his own, `/customer`, reached only from inside; a ceiling on the codes the store sends

- Status: accepted
- Date: 2026-12-29 (1405/10/08)
- Written in: roadmap task 12.1
- Builds on: ADR 0012 (the code), ADR 0046 (a door for each kind of person), ADR 0054 (the SMS), ADR 0060 and 0062 (the store's door and its server),
  ADR 0097 (the privacy page), ADR 0098 (the cart)

## Context

How a bag is bought was settled with the developer in 11.7b's plan (docs/ROADMAP.md, Phase 12): the cart open to anyone, then a mobile and
an SMS code only when the buyer goes on to pay, and nothing else is a sign-up. This is that step. It differs from the two logins there are in
two ways. **Anyone may ask for a code, to any number**, where the panel and the app send one only to people the workshop knows. And **the
browser never talks to the API**: the store's own server does, for every visitor, from one address inside the stack.

## Decision

### Who a customer is

1. **A row of his own, `customers`, not a `User`.** It has his mobile and nothing else. Why not a user with another role, as docs/ARCHITECTURE.md had
   planned: whatever lists or checks users (the panel's users, the late messages, the audit's names) would have to leave customers out, and
   the one place that forgot would let a stranger in. A customer cannot be given a role because he has none to change.
2. **Made by the first right code**, not when a code is asked for: until then the number was only typed, perhaps by somebody else.
3. **A number of the staff's or a contractor's is a customer's too**, each door its own (ADR 0046): the store's codes are rows of `otp_codes` with no
   user, hashed with a word of the store's in the user's place, so no door finds or takes another's code. The other rules of a code are ADR
   0012's: six digits, two minutes, five tries, once.
4. **His number is kept out of the audit's copies** (`IsAuditRedacted`), which nothing is ever taken out of: the privacy page promises he can have it
   deleted. That he was made is recorded, by nobody of the workshop.

### His session

5. **One secret of 256 bits, for thirty days from the login**, of which the database holds only the SHA-256 (`customer_sessions`), **asked of the
   database on every request**. Not the ten-minute token and the rotating one of the other doors: a page being drawn by the store's server cannot
   put a new cookie in the browser, so a rotating one would be lost on the first page drawn after ten minutes. And with one asked for each time, logging out
   ends it at once. It costs one indexed read, on one page of the store.
6. **Thirty days fixed, not longer by a visit**: numbers change hands in Iran, and a phone is lent. The same as the cart's cookie, so the privacy page
   says one number.
7. **The store's server keeps it in the cookie `customer`**: `HttpOnly`, `Secure` wherever the visitor came by https, `SameSite=Lax`. Lax and not Strict,
   because a buyer coming back from the bank's page (12.3) would come back logged out. A form is refused from any other address than the store's own by
   Next.js itself (ADR 0098 point 5), so Lax opens nothing.
8. **«خروج» ends the session in the database and takes the cookie away**, the cookie even when the API does not answer. It ends this browser's login
   alone.

### His door

9. **`/customer/…`, a third door of the API and a fourth prefix**, not under `/store`: that one is open to all, only reads, and may be kept a
   minute (ADR 0060); this one is one person's, writes, and is `no-store`. Four routes: `POST auth/otp`, `POST auth/login`, `POST auth/logout`, `GET me`. In
   the store's API document, and a test holds that every route of it but the two that open a login needs the customer's policy, and that none takes a customer from the
   request.
10. **An authentication scheme of its own**, `Authorization: Customer {secret}`, named by the customer's policy alone. So the panel's and the app's
    routes do not even read a customer's secret, nor his a token of theirs; tests try each at the other's doors. His id is in a claim of its own, never
    `sub`, or the audit would name him as a user of the panel.
11. **No proxy forwards it at any host.** Only the store's server reaches it, inside the stack; the stack's check asks for it from outside at every site.

### How many codes

12. **Each code is a paid SMS, and anyone can ask for one to any number**, so there are four limits:
    - a number: one in two minutes while the last is unused, five an hour, **ten a day**, so nobody's phone is filled in the workshop's name;
    - everyone together: **100 an hour and 500 a day** (`StoreLogin:CodesPerHour`, `StoreLogin:CodesPerDay`, in the server's `.env` as
      `STORE_CODES_PER_HOUR` and `STORE_CODES_PER_DAY`), the ceiling on the bill whatever is tried. A setting, since a day that sells well must not wait for a
      release. Reaching it is an error in the log;
    - a visitor's address, in the store's own server, which alone sees it (the API sees every visitor as that one server): **ten codes at once, then twenty an
      hour; twenty tries of a code, then two a minute.** Not fewer, because a mobile operator puts many buyers behind one address; and not more,
      so that one address alone (at most 490 in a day) does not use up the day's 500. A number mistyped, which sends nothing, is not counted. The same
      few lines as the pages' limit (ADR 0097), in memory; the log says that a visitor was told to wait, never his address.
    The API takes requests for a code one at a time, so a thousand in the same moment cannot each find the limit not reached: a test asks for twenty at once
    and four are sent. Tries of one code sent at the same moment each count as well (`TryCodeAsync`, shared by the three doors): the code's row
    version lets one be saved, and the rest are judged again on the row it left.
13. **The answer is honest**: how long until another code, or that none can be sent now. At the other doors the answer never tells whether a number is known (ADR
    0012); here every number gets a code, so there is nothing to tell.
14. **What these limits do not stop**: a few addresses together can use the day's codes up, and then no customer new to his browser logs in until those codes
    are a day old, up to 24 hours; and whoever asks ten times for somebody's number keeps that number from a code for as long. Accepted: the bill
    is safe, nobody already logged in is put out, the page says to call, the log says it as an error, and the ceiling can be raised on the server in a minute. **The
    workshop's own logins are not touched**: they are counted apart, and the store's codes wait in a line of their own
    (`LoginCodeSender`), or a hundred of them before a slow SMS service would hold back the one code the office waits for (both tested). A picture to solve was refused: those in use are other companies' (ADR
    0097 point 4), and every buyer would pay for it.

### The page

15. **`/fa/checkout`, «تکمیل خرید»**: the number, then the code, on the page's wide side; the workshop's label with the total, the bags' photos and the way back to
    the cart on the other. A step at a time, one field and one button, because it is filled on a phone. After the code, until 12.2: who is logged in, «خروج», and
    that an order on the site opens soon, with the way to the workshop. *Since 12.2 the order's form (ADR 0100).*
16. **Nothing leads to it yet** (ADR 0098 point 14): the cart's button changes with the payment. It is reached by its address, so that it can be tried on the
    server, is `noindex`, and in Arabic and English leads to the contact page. With nothing to buy it goes to the cart, unless someone is logged in, who may have come to log out.
17. **It works with no script**, as the cart does: the two steps are one form's answers (`useActionState`). With one, the field asked for next has the focus, the phone
    offers the code from the SMS (`one-time-code`, and the SMS ends in the store's host as ADR 0012 has it), and the time until another code counts down.
18. **The privacy page says it in the same task**: that the number, the time of the SMS and of the login and the logout are recorded, that the SMS company is given the number, and the cookie with its
    thirty days, in all three languages.

## Consequences

- Two tables, `customers` and `customer_sessions`; `otp_codes.user_id` may be empty. The migration changes no row there is.
- The API with Kavenegar does not start without `Sms:StoreHost`, which `deploy/compose.yml` fills from `STORE_HOST`: nothing new to write on the server.
- `scripts/stack-check.ps1` holds the door shut from outside and answering inside.
- The ceilings hold because the API is one process, which takes the requests in turn in its memory. A second one would need the turn taken in the database.
- A code is used up in a save of its own, before the customer and the session are made. So of two requests with it one goes on, and the database never refuses
  a second row of a number, a refusal it would write in its log with the number in it. Should the API stop between the two saves, the person asks for another code.
- The cost: at most 500 SMS a day, by the ceiling; in use, one for each buyer who goes on to pay, once in thirty days on a phone.

## Not decided here

- What the audit names as the doer when a customer leaves an order: 12.2, the first thing of his worth asking about. *The customer, by his id (ADR 0100 point 14).*
- **Taking a customer's details away when he asks**, which the privacy page promises: 12.2f, split off in 12.2's plan. Until 12.2e no page of the store leads here, so
  the only numbers are those of whoever tries it by its address.
- How long a number that asked for a code and never logged in is kept in `otp_codes` and `sent_sms`: with the removal of a buyer's details, 12.2f.
- A number that went to another person, whose addresses the new owner would then see: 12.2f, since an order keeps one from 12.2 on (ADR 0100).
