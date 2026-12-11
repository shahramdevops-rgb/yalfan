# ADR 0055 — The owner's SMS switches and the messages sent: one switch per group, checked when a message is queued; the business messages listed, never a login code

- Status: accepted
- Date: 2026-12-11 (1405/09/20)
- Written in: roadmap task 10.1b (the API of the owner's SMS page; split on its plan into 10.1b
  and 10.1d, the page)
- Builds on: ADR 0054 (the SMS queue: `sent_sms`, `IOutgoingSms`, the delivery status), ADR 0044
  (the words in the application), ADR 0013 (the audit), ADR 0026 (owner accounts),
  `docs/design/sms.md` (the groups, decided 1405/09/20)

## Context

Task 10.5 will send a contractor a message on each event of his work and his money. Before the
first one goes, the owner needs two things in the panel (decided on 10.1's plan, 1405/09/20):
a way to stop a kind of message, and a way to see what was sent, so that when a contractor says
he got nothing the office can see why. The developer decided that only the owner turns messages
on and off («صاحب کارگاه بتونه که همه دسترسی ها رو داشته باشه»), and one switch per group, never
one per message, so the list stays short as more messages come («نمیخام یه لیست خیلی بلند از
پیامک رو داشته باشم که مدیر گیج بشه»).

The plan was approved by the developer on 1405/09/20 («بقیه درسته»), with one change: the login
codes are not listed at all (point 9).

## Decision

### The task

1. **Split before building into two**: 10.1b, the API (the switches, the check when a message is
   queued, the list); 10.1d, the owner's page. Why: two diffs, each reviewed on its own, as 2.11 and
   2.11b were.

### The switches

2. **Three groups, in the code**: «کار پیمانکار» (`contractor_work`: a new work order, a delivery
   checked, a check corrected, a work order cancelled), «پول پیمانکار» (`contractor_money`: a
   payment, an advance, a deduction, a credit, an entry taken back) and «دیرکرد» (`late`: a late
   work order, the day's summary to the manager), as `docs/design/sms.md` has them
   (`SmsGroups`). Every business message is in exactly one group; a login code is in none and is
   always sent, since without it nobody logs in (a test checks both). A new message joins a group;
   a new group comes only with a new kind of reader (10.6, Phases 12 and 13).
3. **One row per group in `sms_switches`, keyed by the group's own name**, inserted on by the
   migration that adds the group, as the stages were (ADR 0018), not created on the first turn.
   Why a row from the start: turning a group is then always an update, so two owners turning the
   same group at the same moment can never collide on an insert; and the key is the name, so the
   audit names the row by it and the page reads its last turn without looking an id up. A test
   checks that every group in the code has its row.
4. **A switch is in the audit** (ADR 0013), unlike `sent_sms` (ADR 0054 point 11): a person turns
   it. The page shows each group's last turn, read from the audit: when, and the name of the user
   who turned it, so the owner sees since when a group is off and who turned it, which answers
   "why did he get nothing" for a group that is off. Turning a group to where it already is changes
   nothing and writes nothing, so a second tap, or a second owner doing the same, is harmless; no
   revision is asked for, since the command says where to turn it, not to flip it.
5. **Off means nothing of the group is queued** (`IOutgoingSms.AddAsync`, now asynchronous to
   read the switch, answering whether it queued the message). A message queued while its group
   was on still goes if the group is turned off before it is sent: its event happened while the
   group was on, so what it says is true and was allowed; it normally leaves within five seconds,
   and only a provider that keeps failing holds one longer (the developer agreed, 1405/09/20). A
   message not queued leaves no row: the list shows what was sent, and the switch with its last
   turn shows why something was not. A group with no row reads as on, both in the queue and on the
   page, so a migration forgotten for a new group never silently stops its messages; and the
   owner's turn of such a group makes its row (audited as created) rather than answering that a
   group he sees does not exist (both found by the review of 10.1b). `AddAsync` reads the switch on
   the caller's DbContext, so 10.5 adds the messages of one save one after another, each awaited.
6. **Only the owner**: every route is on `/panel/sms` behind the owner's policy, on the whole
   group, so a route added later cannot be left open by forgetting it. The manager and the operator
   are refused (403). Other staff's own permissions are Q.16, not this task.

### The messages sent

7. **The business messages, the newest first, twenty a page**, narrowed to one group, and found
   by part of the name of whoever got them (a contractor, or a staff user for the manager's summary)
   or part of the number, as the contractors' list searches (`GET /panel/sms/messages`). Why a
   search: the list grows by every event of forty contractors, and the question it answers is about
   one of them. A contractor's name is stored normalized, as the search term is, so the database
   compares them; a staff user's is stored only trimmed, so it is normalized before it is compared,
   in memory, since the panel has a handful of users (found by the review of 10.1b: a manager saved
   as «علي» could not be found).
8. **Each message says**: when it was queued, the number it went to and whose that number is today
   (a contractor's, else a staff user's; null for a number no one has now), its kind and group, its
   words as the phone shows them, where it is (queued, trying again, on its way, delivered, not
   delivered, unknown, failed), how many tries, the next try, when the provider took it, the last
   reason it was not taken and the provider's own delivery code. The reason and the code are the
   provider's (its status code, `timeout`, `network`, `expired`, `error`), stable strings each
   frontend says in its own words (10.1d), as the API's error codes are.
9. **A login code is never listed**, by the developer's decision (1405/09/20: «کد ورود رو نیاز
   نداریم، کسی دسترسی داشته باشه میتونه وارد بشه، پس اصلا نباید بهش دسترسی داشته باشه کسی»). Its
   code was never stored (ADR 0044 point 11) and its row says only when a code went to which number;
   the developer chose that nobody reaches even that. The list reads only the kinds that are in a
   group, so a login code, and any kind added without a group, is left out by construction, and the
   filter refuses a group that does not exist (`sms.group_not_found`).
10. **The words are worded again from the message's values** with `SmsTexts`, the words the
    providers send (`ISmsWords`), so the list and the phone never say two things. Why not stored:
    the text is never kept (ADR 0054 point 3); the values are, as they were at the event. The cost:
    a message whose words have changed since it was sent reads in today's words. A message whose
    values cannot be worded (one given up as `error`, ADR 0054 point 4) is listed without words,
    rather than failing the page.
11. **An index on `sent_sms.queued_at`** for the newest first, a page at a time.

### Tested

The groups: every business message in exactly one group, a login code in none, the three groups
in the approved order. The switch (domain): on at first, turned off and on, a key that fits. The
API: every group has its row and starts on; the manager and the operator refused on every route,
and a request with no login too; a group switched off queues none of its messages while the
others still go, and on again queues them; a message queued before its group is turned off still
goes; a group with no row read as on, its messages queued, and the owner's turn making its row; a turn in the audit with the owner's id and the old and new value, the page saying when and
by whom, a second turn to the same place writing nothing; an unknown group not found, and refused
as the list's filter; the messages newest first with their words, the contractor's name, their
group and state, then delivered with the provider's code; failed with its reason, not delivered
with its code, trying again with its next try, queued before its first; one group's messages, a
search by a name, by part of a number and by a staff user's number, a name no one has, a staff
user stored with Arabic letters found by Persian and by Arabic ones; a login
code never listed; the page, its size and the search checked.

## Consequences

- 10.1d builds the page from these routes: the three switches with the words of each group's
  messages and its last turn, the list with its filter, search and pages, each state and reason in
  Persian, and the words for `sms.group_not_found`. Asked in its plan (raised by the review of
  10.1b): a message's words carry its Rial figure without the Toman words, an exception made for
  the SMS's length (`docs/design/sms.md`); whether the page shows the Toman line under an amount
  quoted from a message (ADR 0002 point 9, ADR 0024) is not decided yet.
- 10.5 calls `await IOutgoingSms.AddAsync(...)` before its `SaveChanges`; a message of a group that
  is off is not queued and needs nothing more from the caller.
- A later group (the in-house workers' in 10.6, the customers' in Phases 12 and 13) comes with a
  migration that inserts its switch, on, and its kinds in `SmsGroups`.
- `sent_sms` grows by every message and is never pruned; at this workshop's size that is small.
