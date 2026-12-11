# ADR 0057 — The late messages: once a day from 09:00 Tehran time, once per work order ever, the summary to the numbers in the settings

- Status: accepted
- Date: 2026-12-12 (1405/09/21)
- Written in: roadmap task 10.5b (the late messages; split from 10.5 on its plan)
- Builds on: ADR 0054 (the SMS queue: `IOutgoingSms`, a message saved with its event, the words in
  `SmsTexts`, jobs as background services in our own tables), ADR 0055 (one switch per group; a
  group off stops only what comes after), ADR 0056 (`ContractorNotices`; a contractor's messages to
  the mobile on his profile, active or not), ADR 0042 and ADR 0043 (late: `WorkOrder.IsLateOn`),
  ADR 0026 (owner accounts and their numbers), ADR 0005 (the clock), `docs/design/sms.md` (the two
  late messages and their words, approved 1405/09/20)

## Context

Task 10.1 worded both late messages: to the contractor, «روز برگشت برگهٔ کار ۱۲۳ گذشته است. ۲۰
تکه هنوز پیش شماست.», and the day's summary, «۳ برگهٔ کار از روز برگشت گذشته است.» with the panel's
address. Task 10.5 queued the messages of work and money from the use case of each event. A work
order becoming late is no one's action, though: it happens at midnight, when its return day ends
with pieces still out. So the late messages need a job of their own, with a timing and a record of
what was told.

The plan was approved by the developer on 1405/09/21 («بقیه پیشنهاداتت درسته»), with one change:
the summary goes, for now, to the owner's one number only («فقط فعلا مالک بره، همون شماره 0912 …
نیاز بود بعدا اضافه میکنیم که به فلانی هم بره»), not to the managers (point 6).

## Decision

### When

1. **Once a workshop day, from 09:00 Tehran time, never from 20:00 on.** A background worker in the
   API asks every minute whether the day's run is due (`LateNoticeDispatcher`, `ILateNoticeRun`): it
   is due between 09:00 and 20:00 if the day has no run yet. Why 09:00: the workshop's morning, as
   `docs/design/sms.md` set it. Why not from 20:00 (decided on the plan): so an SMS never wakes
   anyone; a day the API was down from 09:00 until 20:00 has no run, its late work orders are told
   the next morning, and that day's summary is not sent, since the next one counts them. Why ask
   every minute rather than sleep until 09:00: what is due is read from the clock and the day's row,
   so a restart, a clock that moved or a day missed needs no sum of its own, and an hour outside the
   run costs no query.
2. **The day's run is one save**: the contractors' messages, the work orders found late, the
   summaries and the day's row (`late_notice_days`, keyed by the day) are saved together. If the save
   fails nothing was queued and the next minute tries again; once saved, the day's key keeps a second
   run out, so the API started again at 10:00 sends nothing twice. The day is `IClock.WorkshopNow`'s,
   read once with its hour, so the day and the hour come from one instant (`WorkshopNow` added to the
   clock for this; nothing reads the machine's time).
3. **A message queued is sent by the queue's next round** (ADR 0054), a few seconds later; its
   tries after a failure follow the queue's own rule, not the hours above.

### The contractor's message

4. **Every work order late today and never found late before tells its contractor once, ever**: its
   number and the pieces still with him, rework included, as the work not returned lists them (ADR
   0043). Late is `WorkOrder.IsLateOn`, the rule of the order's progress, the report and the home
   page, so a message and the panel never disagree: due today is not late, all back or cancelled is
   never late, a settled one has nothing out. **Once per work order is the database's**:
   `late_notices` is keyed by the work order's id. A work order late again later (a check taken back
   after it came back) is not told again; one that was not late at 09:00 and becomes late during the
   day (a check taken back at 10:00) is told the next morning.
5. **To the mobile on his profile, whether he is active or not**, through `ContractorNotices`, as
   every other message of his (ADR 0056 point 5).

### The summary

6. **One summary a day, only when a work order is late, with the count of every work order late
   today**, as the home page's card lists them, not only the ones found today. **It goes to the
   numbers of `LateNotices:SummaryTo`**, separated by commas, in the server's `.env` as
   `LATE_SUMMARY_TO` and in user-secrets, never in the repository (real numbers stay off GitHub,
   ADR 0026). **The developer chose the owner's one number for now** (his 0912 number), rather than
   the managers, as proposed, or every owner account, which would send it to his other phone and to
   the developer's account too; another reader is added to that line later, with no change to the
   code. Why a setting and not "the owner account's second number": the owner's numbers change
   slots when a SIM is replaced (`.env.example`), and the summary must not follow a slot.
7. **A number in the setting gets the summary only while an active staff user logs in with it**
   (an owner, a manager or an operator, by an active login number). Why: a number typed wrong, or
   one of someone who has left and was switched off in «کاربران», never receives the workshop's
   figures even if it stays in the setting. A number that is not an Iranian mobile stops the start,
   since it would otherwise never get a summary and nobody would notice; an empty setting sends it
   to nobody, and the run logs a warning each day something is late.

### The switch

8. **While «دیرکرد» is off nothing of it is queued** (ADR 0055), **but the work orders found late are
   still recorded**, `told` false. So a work order found late while the group was off is not told
   once the group is on again (decided on the plan): a group off stops only what comes after. The
   next days' summaries count it, since it is still late.

### The record

9. **`late_notices` and `late_notice_days` stay out of the audit**, as `sent_sms` does (ADR 0054
   point 11): the system writes them and no person changes them, and each row is itself the record
   (when a work order was found late and whether its contractor was told; when a day ran and how
   many were late).

### Tested

The clock: `WorkshopNow` is Tehran's wall clock, 09:00 at 05:30 UTC, the old summer's +04:30
included, and its day is `Today`. The rows: a late notice names its work order, its day and whether
it was told; a day's run keeps its day, its count and when it ran, never below zero. The contractor
(against the real API): a late work order tells nothing at 08:59 and tells its number and its pieces
still out, rework included, at 09:00, sent by the queue's next round; asked again the same day, and
the next day while still late, nothing more; a work order due today, one all back and one cancelled
tell nothing; at 20:00 nothing, the next morning the message; a check taken back at 10:00 tells
nothing that day and the message the next morning; with «دیرکرد» off nothing is queued and the work
order is recorded untold, and once it is on that one stays untold while one late since is told; the
API's own worker runs the day's run as soon as it starts within the day's hours. The summary (on a
database of its own): none on a day with nothing late; with two late, one summary each to the
owner's number and an active manager's in the setting, with both counted, none to a number nobody
has nor to a manager not in the setting, and none on a second run; a manager switched off gets none
while the owner gets it every day; once both are put right, none; each sent once by the queue. The
setting: read by commas, empty is nobody, a number that is not a mobile stops the start.

## Consequences

- The owner's SMS page lists both messages as they come, the summary under the owner's name; it
  needed no change.
- **The server's `.env` needs `LATE_SUMMARY_TO` before the go-live** (3.5): a line with no secret,
  appended without reading the file (docs/server.md, part 2), or carried by `scripts/new-env.ps1`
  for a new server. Until then the summary goes to nobody, and the API logs it each day. **Added to
  the server's `.env` on 1405/09/21**, read by its first deploy of this release.
- **The first run has no backlog to send** (asked by the review of 10.5b): the system starts with
  new production orders only (3.4 dropped), so at the go-live no work order is late yet, and the
  first runs tell only those late since. On the server's test data a test work order already late
  is told the first morning after the deploy; with the log provider there, nothing reaches a phone.
- A second reader of the summary (a manager) is one more number in that line. A page where the owner
  chooses the readers himself, if he asks for one, would replace the setting with a table.
- Later jobs (cheque reminders, the nightly attendance close) follow the same shape: a worker that
  asks every minute, the run and its record in one save, a key that keeps a second run out.
