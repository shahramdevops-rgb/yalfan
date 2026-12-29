# The contractors' SMS: their words, their groups and who turns them off

Written 1405/09/20, before task 10.1, from the developer's answers in chat. Tasks 10.1 (the
queue and the words), 10.1b (the switches and the list of messages sent), 10.1c (the same words in
both apps), 10.5 (sending each message of work and money on its event; ADR 0056) and 10.5b (the
late messages; ADR 0057) build from it. Once
10.1 is built, the words live in `SmsTexts` (ADR 0044) and its ADR; this page keeps why.

## The rules every message follows

- **One SMS where it can**: 70 Persian characters, «لغو11» included (ADR 0044 point 5). Each
  draft below was counted with the largest numbers it can carry. The developer said on 1405/09/19
  that the SMS cost does not matter, so a message that only goes past 70 with very large numbers
  (the delivery and its correction with their pay, a very large credit) is left whole and goes as
  two parts then, rather than losing the pay, which is the figure a contractor cares about most.
  **1405/09/20:** with «برگهٔ کار» (below) five messages run past 70 even with everyday numbers
  (72 to 76 characters). **They go as two parts** (the developer, 1405/09/20, on 10.1's plan: the
  phone shows them as one message and only the cost doubles, which does not matter), rather than
  cutting other words; a login code stays one part, since it is the message sent most.
- **An amount is its Rial figure only, with no Toman words under it**: an exception to ADR 0002
  point 9, approved by the developer on 1405/09/20 («بقیه همه درست هستند»). Why: the words can
  take 40 characters on their own («یک میلیون و هشتصد و چهل و پنج هزار تومان») and push a message
  into a second part, the bank's own deposit SMS shows a figure too, and the app shows the words.
- **Persian digits with «٬» between thousands**, as the app shows figures; «لغو11» keeps its Latin
  digits (ADR 0044 point 4), and so does a login code.
- **No name**: the message goes to his own phone, and a long name pushes it past one SMS.
- **A reason is never in the message**: the office's reason can be any length; the message links
  to the app, where it is.
- **Until Kavenegar allows the account links, no message names a site** (1405/09/27, task 3.0b;
  ADR 0044 point 17): Kavenegar refuses a message with one (status 420). The lines below that are
  a site alone (`app.yalfan.ir`, `دلیلش: app.yalfan.ir`, `panel.yalfan.ir`) are left out, and the
  login code's last line is the code alone; with `SMS_LINKS=true` on the server every message goes
  as written here.
- **Every message starts with «یلفان»** so he knows who sent it, and ends with «لغو11».
- **The app's own words**: «تکه» for a piece, «سالم», «تعمیر», «خراب», «شبا», as the app says
  them (`web/contractor/src/shared/i18n/fa.ts`). **A work order is «برگهٔ کار»**, not the app's
  «برگه» (the developer, 1405/09/20: «برگه هم بشه برگه کار»). Why: an SMS is read alone among his
  other messages, where «برگه» says nothing, and «برگه کار» is the workshop's word in the first
  description of the system (`docs/client/yalfan-vision-fa.html`). The panel and the app say
  it too since task 10.1c (approved on 10.1's plan; `web/checks/words.test.ts` keeps it), so a contractor reads the same words in a
  message and in the app.

## The messages

Approved by the developer on 1405/09/20 («بقیه همه درست هستند»); the credit's words, changed
after his question, were confirmed the same day (below), and «برگه» became «برگهٔ کار» in every
message. The numbers are examples.

### Work: to the contractor

**A new work order** (an addition to the roadmap's list, approved): when a work order is issued
to him. Why: he has the count he took and the return day in writing the same day, so a
disagreement over the count comes up then, not at the settlement. **Pieces moved to him** on a new
work order (ADR 0036) send him the same message, with the pieces moved (decided on 10.5's plan,
1405/09/21): to him it is a new work order with its own count and return day.

```
یلفان: برگهٔ کار ۱۲۳ برای شما نوشته شد.
۶۰ تکه، برگشت تا ۲۵ آذر
لغو11
```

**A delivery checked**: when pieces come back and are checked (ADR 0035). A count of zero is left
out. The pay is the check's pay line: its good pieces × the work order's rate (ADR 0038).

```
یلفان، تحویل برگهٔ کار ۱۲۳:
۳۸ سالم، ۲ تعمیر
مزد ۱۷٬۱۰۰٬۰۰۰ ریال
لغو11
```

**A check corrected** (an addition, approved): the right counts and their pay. Why: otherwise the
message he kept says counts that are no longer true.

```
یلفان، اصلاح برگهٔ کار ۱۲۳:
۳۷ سالم، ۳ تعمیر
مزد ۱۶٬۶۵۰٬۰۰۰ ریال
لغو11
```

A check typed on the wrong work order is taken back with no right counts (ADR 0035); then the
counts line says so instead (decided on 10.5's plan, 1405/09/21, in the words of an entry taken
back), one SMS up to work order 999:

```
یلفان، اصلاح برگهٔ کار ۱۲۳:
تحویل قبلی اشتباه بود و پس گرفته شد.
لغو11
```

**A work order cancelled** (an addition, approved; ADR 0036). Why: he was told it was written
for him, so he must be told it no longer is.

```
یلفان: برگهٔ کار ۱۲۳ باطل شد.
app.yalfan.ir
لغو11
```

### Money: to the contractor

**A payment** (ADR 0039):

```
یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.
لغو11
```

**An advance** (ADR 0039):

```
یلفان: ۵٬۰۰۰٬۰۰۰ ریال مساعده به شبای شما واریز شد.
لغو11
```

**A deduction** (ADR 0039); the reason is in the app:

```
یلفان: ۵۰۰٬۰۰۰ ریال از حساب شما کسر شد.
دلیلش: app.yalfan.ir
لغو11
```

**A credit** («جبران», ADR 0041): an amount added to what he is owed for a work order that paid
him too little, when the work order can no longer be corrected (it is settled, or its rate was
wrong, and a rate is never changed). The mirror of a deduction; it moves no money, the next
payment does. The developer did not understand the word «جبران» (1405/09/20, «من اصلا نفهمیدم
که جبران چیه»), so the message says what happened instead of naming the kind, in «کم‌پرداخت»
(underpaid); one SMS unless the amount runs to hundreds of millions of Rial. **Confirmed by
the developer on 1405/09/20** («آره بنویس کم پرداخت»). The panel and the app say
«کم‌پرداخت» instead of «جبران» too since task 10.1c (approved on 10.1's plan), since if the
developer did not know the word, the operator may not either.

```
یلفان: ۴۵۰٬۰۰۰ ریال کم‌پرداخت برگهٔ کار ۱۲۳ به حساب شما اضافه شد.
لغو11
```

**An entry taken back** (an addition, approved): when the owner or the manager takes back a
payment, an advance, a deduction or a credit typed by mistake (ADR 0039, ADR 0041). The first
word is the entry's kind («واریز», «مساعدهٔ», «کسر», «کم‌پرداخت»). Why: otherwise he believes
he was paid, or charged, what he was not.

```
یلفان: واریز ۱۸٬۰۰۰٬۰۰۰ ریال اشتباه بود و پس گرفته شد.
لغو11
```

### Late work

**To the contractor**: once per work order, at 09:00 Tehran time on the day after its return day,
while pieces are still with him (late as ADR 0042 defines it). Once, because the roadmap says each
event sends exactly one message (10.5).

```
یلفان: روز برگشت برگهٔ کار ۱۲۳ گذشته است.
۲۰ تکه هنوز پیش شماست.
لغو11
```

**To the workshop manager** (to the owner's number for now, below): one summary a day at 09:00,
only when there is a late work order.
Why one summary: ten late work orders would be ten messages, and the panel's home already lists
them (2.11b).

```
یلفان: ۳ برگهٔ کار از روز برگشت گذشته است.
panel.yalfan.ir
لغو11
```

**Decided on 10.5b's plan (1405/09/21; ADR 0057):**

- **The summary goes, for now, to the owner's one number only** (the developer: «فقط فعلا مالک
  بره، همون شماره 0912 … نیاز بود بعدا اضافه میکنیم که به فلانی هم بره»), not to the managers as
  first proposed, and not to every owner account, which would send it to his other phone and to the
  developer's account too. The number is a setting (`LATE_SUMMARY_TO` in the server's `.env`), never
  in the repository; a second reader is one more number there. A number gets it only while an
  active user of the panel logs in with it, so one of someone who has left gets nothing.
- **No late message from 20:00 on**, so an SMS never wakes anyone: a day the server was down from
  09:00 until 20:00 tells its late work orders the next morning and sends no summary that day.
- **A work order found late while «دیرکرد» was off is not told once the group is on again**, as a
  group off stops only what comes after (ADR 0055); the summaries count it while it is late.
- The summary counts **every** work order late that day, as the home page lists them, not only the
  ones found that day; a work order is told once ever, even if it is late again later.

### No message

- **A settlement**: its payment has a message of its own, and its receipt is in the app.
- **Pieces moved to another contractor** (ADR 0036), to the one who hands them back: he is in the
  workshop and hands them back himself at that moment. The one they go to is told (above).

## Who receives them

**Decided on 10.5's plan (1405/09/21; ADR 0056)**: a contractor's messages go to the mobile on his
profile at the moment of the event, **whether he is active or not**: a payment or a deduction is
true for him either way, and the last payment for his work is what a contractor who stopped
working waits for.

## Groups and their switches

**Decided 1405/09/20: only the owner turns messages on and off** («صاحب کارگاه بتونه که همه
دسترسی ها رو داشته باشه»). Giving other staff their own permissions, one by one, is a task of its
own (Q.16), not part of 10.1.

**Decided 1405/09/20 on 10.1's plan: one switch per group, never one per message** (built in
10.1b).
The developer asked how so many messages are kept in order, since many more will come, without a
long list that confuses whoever reads it («نمیخام یه لیست خیلی بلند از پیامک رو داشته باشم که
مدیر گیج بشه»). So messages are grouped by what they are about, and the owner turns a group on or
off; under each group's name a quiet line says which messages it holds, so nothing is guessed.

| Group | Its messages | Who receives them |
|---|---|---|
| «کار پیمانکار» | a new work order, a delivery checked, a check corrected, a work order cancelled | the contractor |
| «پول پیمانکار» | a payment, an advance, a deduction, a credit, an entry taken back | the contractor |
| «دیرکرد» | a late work order; the day's summary | the contractor; the owner's number for now (10.5b) |

- **The store's login code** (12.1, ADR 0099) has the same words, its last line naming the store's host, `@yalfan.ir`.
- **The login code is in no group and never off**: without it nobody logs in (ADR 0044).
- **A new message joins a group**; a new group is added only for a new kind of reader. The
  in-house workers (10.6: attendance, payslips) and the store's customers (Phases 12 and 13) each
  add one or two groups when they come, so the list stays a few lines long.
- **Decided on 10.1's plan (1405/09/20), built in 10.1b**: the messages sent, newest first, each with whether it
  was delivered (Kavenegar's status, 10.1), filtered by the same groups, so when a contractor says
  he got nothing the office can see what happened.
- **Decided on 10.1b's plan (1405/09/20; ADR 0055)**: the list holds only the business messages,
  **never a login code** (the developer: «کد ورود رو نیاز نداریم، کسی دسترسی داشته باشه میتونه
  وارد بشه، پس اصلا نباید بهش دسترسی داشته باشه کسی»); it is found by a name or part of a number;
  and **a group turned off stops only what comes after**: a message already queued still goes,
  since its event happened while the group was on. Under each switch the page says when it was last
  turned and by whom (from the audit), which answers "why did he get nothing" for a group that is
  off.
- **Decided on 10.1d's plan (1405/09/20; ADR 0055 points 18 and 19)**: the panel names the groups
  in its own word, **«کار کنتراتی», «پول کنتراتی»** and «دیرکرد», not «پیمانکار» as in the table
  above, because the owner reads «کنتراتی» in the sidebar and on every other page; and the page
  quotes each message as it went to the phone, **with no Toman line under its Rial figure**, since
  the Toman words of the same amount are on his account's page and in the app.
