# ADR 0054 — The SMS queue: our own table, not Hangfire; the login code in memory, answered first; tried again without a second send; each delivery fetched

- Status: accepted
- Date: 2026-12-11 (1405/09/20)
- Written in: roadmap task 10.1 (the queue, the words and the delivery status; split on its plan
  into 10.1, 10.1b and 10.1c)
- Builds on: ADR 0044 (SMS through Kavenegar: the words in the application, «لغو11» last, every
  send a `sent_sms` row without its text; points 10, 12 and 15 waited for this task), ADR 0013
  (the audit), ADR 0008 (the API's database role cannot change the schema),
  `docs/design/sms.md` (the contractors' messages and their words, approved 1405/09/20)
- Changes: ARCHITECTURE.md 12, "Jobs: Hangfire on PostgreSQL" (point 2)

## Context

Until now the only SMS was the login code, sent inside the login request and recorded after it.
Task 10.5 will send a contractor a message on each event of his work and his money
(`docs/design/sms.md`), so this task builds what they go through: a queue, so a slow provider
never holds a request; the words of every message; and whether each message reached the phone,
which Kavenegar keeps for 48 hours by its message id (ADR 0044 point 12). The review of 3.0 also
left a gap open until now: a staff number's login answer came after Kavenegar's round trip and a
stranger's at once, so a script timing the answers could tell staff numbers apart (ADR 0044 point
10).

The plan was approved by the developer on 1405/09/20 with every answer as proposed («همه درست
هستش میتونی شروع کنی»): the split, the queue in our own table, «برگهٔ کار» and «کم‌پرداخت» in the
apps too (10.1c), a message past 70 characters sent as two parts, and one switch per group with
the list of messages sent (10.1b). Kavenegar's REST documentation (`kavenegar.com/rest.html`, read
1405/09/20) gave `localid` on `sms/send`, `sms/status` and its statuses.

## Decision

### The task

1. **Split before building into three**: 10.1, the queue, the words and the delivery status (the
   API only); 10.1b, the owner's page with the switches and the messages sent; 10.1c, the same
   words in both apps. Why: three diffs, each reviewed on its own; the queue has no screen.

### The queue

2. **The queue is our own table, `sent_sms`, with a background worker in the API, not Hangfire**,
   which ARCHITECTURE.md 12 named in the first plan. Why:
   - a notice must be stored by the same save as its event, so a payment and its message are
     saved together or not at all; a row in our own DbContext does that, and Hangfire enqueues on
     a connection of its own;
   - Hangfire keeps each job's arguments as text in its own tables, where a login code would be
     readable (ADR 0044 point 11 keeps it out of every column);
   - the API's database role cannot create Hangfire's schema (ADR 0008), so it would need a
     migration step of its own;
   - one outside package fewer. The cost, the retries and 10.5's daily timer written here, is
     small; Hangfire's dashboard is not needed, since 10.1b lists the messages for the owner.
3. **A business message is a `Queued` row added through `IOutgoingSms.Add`**, in the caller's unit
   of work, with the values it is worded from (a work order's number, an amount) as a JSON object
   and a local id; never its text. The worker words it when it sends it, from the values as they
   were at the event, as rates are copied onto a work order (ADR 0003). `IOutgoingSms` refuses a
   login code and a kind with no words, both bugs.
4. **A round every five seconds** (`SmsQueueDispatcher`): the due messages, oldest first, at most
   50, each saved right after its own send; then the deliveries (point 9). A failure worth trying
   again (point 7) ends the round's sending: it is the provider's or our settings', so the next
   message would only wait out the same ten-second timeout; the rest go in the next rounds. A
   message that cannot be handed to the provider at all (the adapter throws, a bug, such as values
   its words cannot read) is given up at once as `error` and logged, so it never holds the
   messages behind it; and an id the provider repeats in a status answer keeps its last report
   (both found by the review of 10.1). Rounds never overlap
   (one at a time, whether the timer or a test starts it), and an error in a round is logged and
   the next round tries again, since an exception left out of a background service stops the
   whole API. The wait between rounds is real time; what is due is read from `IClock`.

### The login code

5. **The login code goes through memory, never the database, and the person gets the answer
   before it is sent** (`ILoginCodeSender`, a channel read by `LoginCodeDispatcher`). The code is
   handed over once it is saved, so a code that is sent always logs in; the send and its row
   (`SendLoginCode`) follow a moment later, never cancelled, as before (ADR 0044 point 11). Why:
   a staff number's answer now takes a database write longer than a stranger's, not Kavenegar's
   round trip, which closes ADR 0044 point 10's gap; and a slow provider holds no request. The
   cost: if the API stops in that moment the code is lost, and the person asks again after the
   two-minute wait, as after a timeout. A login code is still never tried again: it lives two
   minutes, and a second send could bring two codes. Codes are sent one at a time; the limits on
   asking (ADR 0008, ADR 0026) keep the line short. The store's codes, which anyone may ask for, wait in
   a line of their own (ADR 0099 point 14).
6. **The Development login page waits, two seconds at most, for the codes handed over to be
   sent** before it shows one (ADR 0012), so it needs no change of its own; the tests wait the
   same way before they read a code.

### Trying again

7. **A failed try waits 1, 5 and 30 minutes, then an hour each, and is given up a day after the
   message was queued, with the last reason**; one not tried within the day (the API stopped) is
   given up without a send, `expired`. Why a day: a notice a day late is still true, and by then
   the office has seen the failure in 10.1b's list and told him itself. **A refusal of the message
   itself is final at once**: Kavenegar's 411 (the number), 413 and 422 (the text); everything
   else (unreachable, a timeout, 409 busy, 418 out of credit, the key, the line, the log provider
   closed) is the provider's or our settings' and may be put right within the day.
8. **Each queued message carries a local id, sent as Kavenegar's `localid`**, with which it does
   not send a message twice and gives back the first send's record (its documentation), so a try
   after an answer that never came back (a timeout, the API stopped between the send and its
   save) never brings him a second SMS. **Random below 2^53, not a sequence**: a database wiped or
   restored would start a sequence again, and Kavenegar would drop a new message for an old one
   with the same id; below 2^53 any JSON reader keeps it exact. A unique index keeps two rows
   from sharing one.

### Whether it arrived

9. **Every message the provider took, login codes included, is asked about every five minutes**
   (Kavenegar asks the operator every five minutes), up to 500 ids a call (its limit), until a
   final answer: delivered (10), not delivered (6 failed at the operator, 11, 13 cancelled, 14
   blocked by the phone's owner), or unknown (100, an id it does not know or no longer keeps). A
   status not listed is still on its way (1, 2, 4, 5). Past the 48 hours it keeps a status, a
   message still on its way is recorded as unknown. A message the provider said nothing about is
   marked as asked, so an unreachable provider is asked again in five minutes, not every round.
   Only the current provider's messages are asked about; another's ids mean nothing to it. The
   row keeps our reading (`delivery`) and Kavenegar's own code (`delivery_code`), to look up.
10. **The log provider gives each message an id and reports it delivered**, with the code `log`,
    never a Kavenegar code, so Development shows a queued message's whole path.

### The record

11. **`sent_sms` stays out of the audit** (ADR 0013, as ADR 0044 had it; decided again as that
    ADR asked). Why: no person writes or changes it; it is itself the record of each message (to
    whom, of which kind, when, the provider's answers, the delivery), and auditing it would copy
    every message and every status. The switches of 10.1b, which people change, will be audited.
12. **The table's check constraints**: a queued row is not sent, has no id and waits for a next
    try; an accepted row has its provider and no failure; a failed row has a reason, no id and no
    delivery; and a row has values exactly when it has a local id, so a login code has neither.

### The words

13. **Every message of `docs/design/sms.md` is worded in `SmsTexts`**, with «برگهٔ کار» for a work
    order and «کم‌پرداخت» for a credit (the developer, 1405/09/20), an amount as its Rial figure
    with «٬» between thousands and Persian digits, and a return day as the Jalali day and month
    («۲۵ آذر»). A count of zero is left out, and so is a pay of zero (nothing came back good).
14. **A login code fits in one SMS; a business message may take two parts** with its largest
    numbers. With «برگهٔ کار» five messages pass 70 characters even with everyday numbers; the
    developer chose two parts over cutting other words (1405/09/20): the phone shows them as one
    message and only the cost doubles, which does not matter (1405/09/19). The login code, sent
    most, stays one part.

### Tested

The row (domain): queued with a copy of its values and a positive local id; accepted with its id;
the waits 1, 5, 30 and 60 minutes with the last reason kept; a final refusal given up at once; a
next try past the day given up; a row not tried for a day given up without a send; only a queued
row sent or given up; a delivery only for a message taken, a final one ending the asking, asked
without an answer still on its way, unknown after 48 hours, a delivered one left so. The queue
(against the test's provider): a payment notice queued, sent once with its local id and its
values, delivered and its status and code recorded; a notice whose save fails leaves no row and
no send; a failing provider tried again after its waits with the same local id, then sent; a
refusal given up at once and never sent again; a day of failures given up with the last reason
and no further send; a message the provider says nothing about asked once in five minutes and
unknown after 48 hours; a failure worth trying again ending the round's sending, the next message sent
in the next round; a message that cannot be worded given up at once as `error`, the next one sent
in the same round; an id repeated in the provider's answer read once; a message not delivered
recorded and not asked about again; a login
code's delivery fetched onto its row; another provider's message not asked about and unknown
after 48 hours; a login code and a kind with no words refused by the queue. The login: the answer
comes before the provider answers, with the body a stranger gets (it does not wait on the provider;
the time is not measured), and the send is recorded after and logs in; a code not sent still answered as one sent, and recorded. Kavenegar's adapter: the local
id sent for a queued message and not for a login code; 411, 413 and 422 not tried again, 403,
409, 412 and 418 tried again, and so are a timeout and an unreachable host; `sms/status` posted
with the ids by commas and each status read, every status mapped, a refused status and an
unreachable host giving nothing, no request for no ids, the key in no log line. The log provider:
an id per message, each reported delivered with its own code, «closed» tried again. The words:
every message exactly as approved, an entry taken back by each of its four names, the zeros left
out, the Jalali day at the year's ends, a login code in one part and every message in two with its
largest numbers, each starting with «یلفان» and ending with «لغو11».

## Consequences

- 10.5 adds each message to the queue from the handler of its event (`IOutgoingSms.Add` before
  its `SaveChanges`), and the daily late messages at 09:00 Tehran time on a timer of its own,
  beside this worker.
- 10.1b reads `sent_sms` for the owner's list: the text of a business message can be worded again
  from its kind and values; a login code's cannot, by design. **Built in 10.1b (ADR 0055)**: the
  list words each message again and leaves the login codes out altogether (the developer's
  decision); `IOutgoingSms.Add` became `AddAsync`, which queues nothing for a group switched off.
- 3.0b, with the real line: Kavenegar's `localid` on a real send (a second send with the same id
  sends nothing), the statuses 2, 5, 6 and 14, which were read from a summary of the documentation
  and not its table, and whether a contractor who replies `11` is blocked from the service line
  (status 14).
- ARCHITECTURE.md 12 no longer names Hangfire; a later job (cheque reminders, the nightly
  attendance close) is a background service of the same kind, unless one needs more than a timer.
