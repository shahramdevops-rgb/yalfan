# ADR 0044 — SMS through Kavenegar: the application's own words, every send recorded, the key kept out of the logs

- Status: accepted
- Date: 2026-12-08 (1405/09/17)
- Written in: roadmap task 3.0 (the adapter against a stand-in for Kavenegar's API); the real
  send is task 3.0b, which adds point 17 (no site named until Kavenegar allows links); 3.1c adds
  point 16 (the log provider on the server until the key comes)
- Builds on: ADR 0012 (staff log in with an SMS code; the log provider; the same answer for every
  number), ADR 0026 (codes, waits and limits per number), ADR 0008 point 2 (3.0 no longer waits
  for the service line)

## Context

Staff log in only with an SMS code (ADR 0012), so the panel cannot go live without a real SMS
provider. Until now the only provider was the log provider, refused outside Development and
Testing. The service line (O.11) takes about 20 days to be activated, and the API key comes with
it, so on 1405/09/17 the developer chose to build the adapter against a mock of the provider's API
and to test a real send at the end (ADR 0008 point 2). The provider is Kavenegar, the likely one in
O.11: the developer used it on another project and knows its API. Kavenegar's REST documentation
(`kavenegar.com/rest.html`, read 1405/09/17) gave the shape of the requests and answers used here.

The plan was answered on 1405/09/17: no key yet, as the line is not active («الان کلید رو
ندارم»); the code only on the last line of the login text («کد ورود یلفان اون عدد جلوش رو پاک
کن و همون پایینیه کافیه»); and «لغو11» at the end of every message, which the rules require («لغو
۱۱ هم یه چیزی که واجبه باید در انتهای تمام پیام ها نوشته بشه»).

## Decision

### The task

1. **Split before building: 3.0 is everything a stand-in proves, 3.0b the real send.** Why: the
   key exists only once the line is active, in about 20 days; 3.1b and 3.1c should not wait for
   it, and a finished, tested adapter should not stay uncommitted that long.

### The words

2. **The text lives in the application, never as a template in Kavenegar's panel**
   (`SmsTexts`, Infrastructure). Why: changing it then needs no one's approval (O.11). Persian
   only, since messages go to staff and contractors. A message is a kind plus values
   (`SmsMessage`); every provider adapter words it there, and the log provider writes the same
   words, so Development shows the real text. `SmsTemplates` became `SmsKinds`, because there is
   no template any more.
3. **The login code's words** (the developer, 1405/09/17):

   ```
   کد ورود یلفان
   این کد را به کسی ندهید.
   @panel.yalfan.ir #123456
   لغو11
   ```

   The code appears once, on the `@host #code` line, the form phones read a code from; the host
   is `Sms:PanelHost`, so Development and production name their own. Why the host line: the
   phone offers the code only on that site, so a fake site cannot get it filled in (the login
   page already asks for `one-time-code`; Android's automatic reading needs a panel change, not
   in this task). **Open, for 3.0b:** that form expects the host line to be the message's last;
   with «لغو11» after it a phone may still offer the code, but perhaps not only on that site.
   The rules come first, so «لغو11» stays last; 3.0b checks on a real phone what is offered.
4. **«لغو11» is added after every kind's own words, in one place**, so no message can leave it
   out; a test checks every kind ends with it. Written `لغو11`, Latin digits and no space, as it
   is usually written, because the reply that cancels is `11`.
5. **Every message fits in one SMS: 70 Persian characters** (Kavenegar's documentation: longer
   goes as parts of 67, each paid for). A test checks every kind with the real host; the login
   code is 68. **Since 10.1 (ADR 0054 point 14), a login code only**: a business message may take
   two parts with its largest numbers.

### Sending

6. **`sms/send` by POST, with a form body**, to `https://api.kavenegar.com/v1/{key}/sms/send.json`:
   `receptor`, `message`, and `sender` when `Sms:Kavenegar:Sender` is set (empty: the account's
   default line). Why POST: the text, and so the code, stays out of the address and any access
   log. The documentation accepts GET or POST without showing a form POST for `send`; 3.0b
   confirms it on the real API.
7. **The API key is part of every address, so the client factory's own HTTP logging is removed
   for this client** (`RemoveAllLoggers`), and the adapter never logs the address, the text or the
   answer's body, which repeats the text. Why: the default logging writes each request's address,
   and the key in a log would let anyone who reads it send SMS at the workshop's cost. A test
   captures every log line of every category at every level and finds neither the key nor the
   code.
8. **Ten seconds to answer, and no retry.** Why: a stuck provider must not hold a login request;
   a code lives two minutes, and a retry could bring two codes. The person asks again after the
   two-minute wait (ADR 0012).
9. **A refusal, a timeout or an unreachable provider comes back in the receipt, not as an
   exception** (`SmsReceipt`: accepted with Kavenegar's message id, or failed with a reason:
   Kavenegar's status code, `timeout`, `network`, or `http_<status>` for an answer that is not
   Kavenegar's). Only a bug throws. Why: the caller must always record what happened and keep its
   own answer (point 10). Each refusal is logged with what it most likely means (403 the key, 418
   the credit, 501 a trial account that sends only to its owner's number, 412 the line).
10. **A login code that is not sent gets the same answer as one that is** (the answer a stranger
    gets), with an error in the log and the failure recorded. Why: only staff numbers get an SMS,
    so only they could fail, and a different answer would show which numbers belong to staff
    (ADR 0012). Until now a failure would have been a 500, which did show it. The likely cause is
    credit running out (418); the developer finds it in the log or the table. A body Kavenegar did
    not send (a character set that cannot be read, not JSON) is read as such a failure, never a
    500 (found in the review).
    **The time still differs** (found in the review): a stranger's answer comes after one query,
    a staff number's after the round trip to Kavenegar, up to the ten seconds of point 8, so a
    script timing its requests can tell the two apart. Accepted until 10.1, which answers before
    sending: its queue carries the login code too. Why accepted: the person whose number is tried
    gets a code and notices; the tries are limited to five codes per IP in ten minutes (ADR 0008)
    and five per number in an hour (ADR 0026); and the owner's number is on his business card. A
    delay added to every answer instead would slow every login and only blur the gap.
    **Closed in 10.1 (ADR 0054 point 5):** the code goes through memory and the answer comes
    before it is sent.

### What is recorded

11. **Every send is a row in `sent_sms`** (Notifications): the number, the kind, when, the
    provider, accepted or failed, Kavenegar's message id or the reason. The send and its record are
    not cancelled with the request (found in the review): once Kavenegar has the message it is
    sent and paid for, so a phone that drops the connection must not lose its row; the ten seconds
    of point 8 bound the wait. **Never the text**,
    because the login code is in it, the same reason login codes are kept only as hashes. Why a
    table and not only the log: production has no Seq and the console log goes with each
    redeploy; with the message id a code that did not arrive is found in Kavenegar's panel. A
    check constraint keeps an accepted row without a reason and a failed row without an id. Not
    in the audit, like `otp_codes`: it is a record of its own, written on every code (ADR 0013
    amended; 10.1 decides again once business notices are in it).
12. **Whether a message was delivered is not fetched yet; it comes with 10.1's queue**, whose
    "done when" already asks for it. Why: for a login code the person is at the screen and asks
    again; fetching the status needs a background job, which 10.1 brings anyway (Hangfire,
    ARCHITECTURE.md 12). Recommended in the plan on 1405/09/17; not objected to. **Built in 10.1
    (ADR 0054 point 9)**, by a background service of our own instead of Hangfire.

### Settings and the start

13. **`Sms:Provider` is `Log` or `Kavenegar`.** Kavenegar needs `Sms:Kavenegar:ApiKey` and
    `Sms:PanelHost` (a host name, no scheme or port, short enough for the login code to stay one
    SMS: 17 characters at most with today's words, checked by wording a code with it; found in the
    review); `Sms:Kavenegar:Sender` is Latin digits or empty. Without them the API does not start, because no login code could go out and nobody
    could log in to fix it. The log provider stays refused outside Development and Testing, except
    on the server until a set date (point 16).
    Kavenegar is allowed in Development too, for 3.0b's send from the developer's machine
    (user-secrets). On the server they are `Sms__Provider`, `Sms__PanelHost`,
    `Sms__Kavenegar__ApiKey` and `Sms__Kavenegar__Sender`, which 3.1b's production `.env` template
    names.
14. **The provider is chosen when it is first asked for, from the validated options**, not when
    the services are registered. Why: tests set `Sms:Provider` after registration, and reading the
    options validates them, so an unknown provider never falls through to the log provider. With
    Kavenegar the outbox is empty, so the Development login page shows nothing.

### On and off switches

15. **No switch is built now.** The login code is the only message and always on (ADR 0008 point
    2: switched off, nobody could log in to switch it back), so a switch screen would have nothing
    to switch. The design is kept for 10.1, the first message that can be switched off: a row per
    kind of message, changed only by the people allowed, in the audit; the login code has no row
    and the code refuses one. **Who may turn them is asked again in 10.1's plan**; the 3.0 plan
    proposed the owner only, and it was not answered. **Answered 1405/09/20**
    (`docs/design/sms.md`): the owner only, one switch per group of messages rather than per kind,
    built in 10.1b.

### The log provider on the server, until the key comes (3.1c)

16. **On the server the login code may go to the API's log instead of a phone, until a set date at
    most 30 days ahead.** `Sms:Provider` `Log` is allowed outside Development and Testing only with
    `Sms:LogUntil`, a time that must lie in the future and at most 30 days ahead when the API
    starts; without it, or past it, or further, the API does not start. From that instant the
    provider also writes no code and fails every send, so the door closes while the API keeps
    running too: the login answers as for a code not sent (point 10), with a failed row in
    `sent_sms` whose reason is `closed`, and an error in the log naming the setting. Every reader of
    the settings takes the copy checked at start (`IOptionsMonitor`): `IOptions` keeps its own,
    checked again on its first read, so a first code asked for after the date would have thrown
    a 500 instead (found by the review of 3.1c). The code is
    read with `docker compose logs api` on the server. The number is written as its last four
    digits only, there and in Development (ADR 0011: the number is personal data), and the outbox
    the Development page reads stays empty outside Development and Testing, so even a route mapped
    by mistake shows nothing; the route itself exists only in Development (ADR 0012).
    Why: 3.1c deploys before the key exists (Consequences), and the developer wanted to log in on
    the server and test before Kavenegar answers («نمیشه یه رمز بذاریم که فعلا خودمون وارد بشیم
    و بخایم تست هایی رو انجام بدیم تا کاوه نگار جواب بده»). A password was proposed by him and
    not taken: it would be a second way in beside the SMS code, new code built only to be removed,
    and left open in production if forgotten. The code in the log opens nothing new, because
    whoever can read the server's Docker logs already holds root there (docs/server.md), and the
    login tested is the real one but for the send: the codes, the waits and limits per number, the
    limit per IP, the tokens. Why the date: a stopgap that is not removed by itself is a door
    left open the day real data goes on; 30 days covers the expected wait for the line (about 20
    days, O.11) and can be renewed only by someone editing the server's `.env` on purpose.
    Accepted by the developer on 1405/09/18 («اره همونجور که گفتی روی لاگ سرور باشه»).

### The real send (3.0b)

17. **No message names a site until Kavenegar allows the account links: `Sms:Links`, off by
    default.** The first real login code, sent from the developer's machine on 1405/09/27, was
    refused with status 420, «استفاده از لینک در متن پیام برای شما محدود شده است» (Kavenegar's REST
    documentation): it reads `@panel.yalfan.ir #code` as a link. The same code without that line
    was taken and reached his phone. With the switch off, the login code's last line is the code
    alone, and the three business messages that end with a site (a work order cancelled, a
    deduction, the late summary) leave that line out; with it on, every message is as approved
    (points 3 and 4, `docs/design/sms.md`). On the server it is `SMS_LINKS` in `.env`. Why a switch
    and not the words changed back later: the developer asked Kavenegar's support the same day to
    allow the links («نشانی لازم نیست برداشته بشه، ولی برای شروع فعلا برش میداریم»), and on its
    answer the server gets them back with one line in `.env` and a restart, no new code or release.
    The hosts stay required with Kavenegar, and the length check of point 13 still words the code
    with its host, so turning the switch on can never stop the start. Little is lost meanwhile: a
    phone ties a code to a site only when `@host #code` is the message's last line, which
    «لغو11» after it (point 4) may already prevent (the open point of point 3), and «این کد را به کسی
    ندهید.» stays. The owner's list words each message as the switch is now (ADR 0055).
    Also found on the real API: `sms/send` takes the form POST of point 6, and a delivery's status
    comes back through the queue's round (ADR 0054; 5, with the operator, a few minutes after the
    phone already had it).

### Tested

Against a stand-in for Kavenegar's API registered as the API registers the real one: the request
(POST, the key in the path, the number, the line, the whole text; no line when none is set); the
message id from an approved answer; 403, 418, 501 and 409 with their meanings in the log; an
answer that is not Kavenegar's; an unreachable host; a provider that never answers; neither the key
nor the code in any log line; the outbox empty with Kavenegar. The words: every kind fits one SMS
and ends with «لغو11»; the login text exactly, with the code on one line. The start: Kavenegar
with its settings allowed in Production and Development; without its key, with a key with spaces,
without the host, with a scheme or a port in it, or with a line in Persian digits, refused; an
unknown provider refused. The login: a sent code recorded with the provider's id and no text; a
provider that does not take the code gives the stranger's answer and a failed row; a number with
no account gets no SMS and no row.

## Consequences

- 3.0b, once the line is active: the key in user-secrets, a real code to a real phone, what the
  phone offers with «لغو11» last (point 3), the form POST (point 6), and the key limited to the
  server's IP in Kavenegar's panel if it allows it, after the test from the developer's machine,
  so a leaked key cannot spend the credit from elsewhere. Kavenegar's debug mode sends nothing and
  charges nothing, for a first try against the real API; a trial account sends only to its
  owner's own number (501). **Done 1405/09/27** but for the server and the phone's offer (point 17):
  the debug mode was not needed, the developer's own `curl` having proved the key and the line;
  what the phone offers with «لغو11» last waits for `Sms:Links` on. The key also passed through a
  chat, so limiting it to the server's IP matters more.
- Also for 3.0b: whether a person who replies `11` to a login code stops getting codes from the
  line; if so, staff are told not to reply.
- If another provider is chosen, it is a second adapter behind `ISmsSender`; the words, the
  records and the answer stay.
- 10.1 adds the queue, the delivery status on the same rows (Kavenegar keeps it 48 hours by
  message id), and the switches.
- 10.2 (ADR 0046 point 15) adds the app's login code, `app_login_code`, in the same words naming
  `Sms:AppHost`, which Kavenegar needs as it needs `Sms:PanelHost`; always sent, with no switch.
- Microsoft.Extensions.Http joins Infrastructure, for the client factory.
- No tracing is exported today. If OpenTelemetry is added, the HTTP client's `url.full` tag
  carries the key in its path and must be redacted (found in the review).
- 3.1c deploys before the key exists: its plan chooses between waiting for 3.0b and running the
  server with a key that cannot send, under which nobody can log in there (found in the review).
  Answered in 3.1c by neither: point 16. When the key comes (3.0b), the server's `.env` loses
  `SMS_PROVIDER` and `SMS_LOG_UNTIL` and gains the key; nothing else changes.
