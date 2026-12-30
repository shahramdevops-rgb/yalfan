# Yalfan — Roadmap

Status: **Phase 1 finished** on 1405/09/06; the check of 1.6 was done by the developer on his
own machine on 1405/09/08. Planned on 1405/08/24 (2026-11-15). Phase 2's open questions were
answered on 1405/09/06 and 1405/09/08. **2.0 done 1405/09/08**: the owner chose the three flows
(`docs/design/flows.md`). **2.0b done 1405/09/08** (each model's parts, ADR 0033). **2.0c done
1405/09/08** (rates per part, ADR 0033). **2.1 done 1405/09/08** (production orders' API, ADR
0034). **2.1b done 1405/09/08** (the orders' screens and the shared searchable picker). **2.2
done 1405/09/08** (issuing work orders' API, the rate copied onto them, ADR 0003). **2.3 done
1405/09/08** (deliveries checked as they arrive, a wrong check reversed, ADR 0035). **2.3b done
1405/09/08** (moving work and cancelling a work order, ADR 0036). **2.4 done 1405/09/09** (the
ledger core, ADR 0037). **2.5 done 1405/09/09** (pay lines, ADR 0038). **2.6 done 1405/09/09**
(advances, payments and deductions, ADR 0039). **2.7 done 1405/09/09** (settlements, ADR 0040;
2.7b split from it). **2.7b done 1405/09/11** (credits, ADR 0041). **2.8 done 1405/09/11** (production
progress, the API, ADR 0042; 2.8b split from it). **2.8b done 1405/09/11** (the progress card on the
order's page, ADR 0042 points 10 to 14). **2.9 done 1405/09/11** (issuing work, ADR 0003 points 13 to
22; 2.9b, 2.9c and 2.9d split from it). **2.9b done 1405/09/12** (receiving work and the work order's
page, ADR 0035 points 13 to 22). **2.9c done 1405/09/12** (moving, cancelling and credits on the work
order's page, ADR 0036 points 17 to 24, ADR 0041 points 11 to 16). **2.9d done 1405/09/12** (printing
the slip, ADR 0003 points 23 to 27). **2.10 done 1405/09/13** (a contractor's account, ADR 0039 points 19
to 30; 2.10b split from it). **2.10b done 1405/09/13** (settling, ADR 0040 points 21 to 30; 2.10c split
from it). **2.10c done 1405/09/14** (the settlement's receipt and the printed statement, ADR 0040 points 31
to 38). **2.11 done 1405/09/15** (the contractors' reports, the API, ADR 0043; 2.11b split from it).
**2.11b done 1405/09/15** (the reports' screens and the late work orders on the home page, ADR 0043
points 11 to 19). Phase 2's tasks are all done. **3.1 done 1405/09/17** (the API behind the proxy,
two database roles, ADR 0008; 3.1b and 3.1c split from it). **3.0 done 1405/09/17** (the SMS adapter
against a stand-in for Kavenegar, ADR 0044; 3.0b split from it: the real send, once the service line
is active). **3.1b done 1405/09/17** (the images, the stack and the proxy, ADR 0008 points 16 to
23). **3.1c done 1405/09/18** (on the server, ADR 0008 points 24 to 31, ADR 0044 point 16; 3.1d
split from it). **3.1d done 1405/09/18** (only the layers the server lacks shipped, ADR 0008 points
32 to 39). **3.2 done 1405/09/18** (the server's runbook, ADR 0008 points 40 to 44). **3.3 done
1405/09/18** (the nightly backup on the server, encrypted, pulled off it; ADR 0045; 3.3b and 3.3c
split from it). **3.3b done 1405/09/19** (the restore, here or on the server, the IBANs read back;
ADR 0045 points 24 to 37). **3.3c postponed 1405/09/19** to the days before real data goes on the
server, on the workshop's computer (the developer's decision; reason under 3.3c). **3.4 dropped
1405/09/19**: no opening balances; the system takes new production orders and the old ones finish on
paper (the developer's decision; reason under 3.4). 3.5, the go-live, waits for real login codes
(3.0b), the office computer and its operator (O.4), and 3.3c, done just before it. **Order changed
1405/09/19: the contractors' half of Phase 10 comes next** (reason under Phase 10). **10.2 done
1405/09/19** (a contractor logs in to the app at `/app/auth` with his profile's mobile; ADR 0046).
**10.3 done 1405/09/19** (the contractor's own work orders and account, found from the token; ADR
0047). **10.4 split 1405/09/19** into 10.4 to 10.4d (reason under 10.4). **10.4 done 1405/09/19**
(the frontends as one npm workspace with `web/shared`, ADR 0048). **10.4b done 1405/09/19** (the
contractors' app: its skeleton, its login and its home, ADR 0049). **10.4c split 1405/09/19** into
10.4c and 10.4e (reason under 10.4e). **10.4c done 1405/09/19** (his work orders and a work order's
page, ADR 0050). **10.4e done 1405/09/19** (his account and his settlements' receipts, ADR 0051). **10.4d split
1405/09/19** into 10.4d and 10.4f (reason under 10.4d). **10.4d done 1405/09/19** (both apps
installable, the app's site in the stack; ADR 0052). **10.4f done 1405/09/19** (the app's site on
the server, each site's certificate checked; ADR 0052 point 16). **10.4g added 1405/09/19** from
10.4f's phone (reason under 10.4g). **10.4g done 1405/09/20** (the app offers to install itself, ADR
0053; checked on the developer's Android phone, an iPhone still to see). **10.1 split 1405/09/20**
into 10.1, 10.1b and 10.1c (reason under 10.1). **10.1 done 1405/09/20** (the SMS queue in our own table,
every message's words, each delivery fetched; ADR 0054). **3.8 added 1405/09/20** (a package with a
known flaw, in a session of its own, before the go-live). **10.1b split 1405/09/20** into 10.1b and 10.1d
(reason under 10.1). **10.1b done 1405/09/20** (the owner's SMS switches and the messages sent, the
API; ADR 0055). **10.1d done 1405/09/20** (the owner's SMS page, ADR 0055 points 12 to 19). **10.1c
done 1405/09/20** («برگهٔ کار» and «کم‌پرداخت» in both apps, kept by a check). **10.5 split
1405/09/21** into 10.5 and 10.5b (reason under 10.5). **10.5 done 1405/09/21** (each event of a
contractor's work and money queues his one message in its own save; ADR 0056). **10.5b done
1405/09/21** (the late messages once a day from 09:00, the summary to the owner's number for now;
ADR 0057); the contractors' half of Phase 10 is all done. **3.8 done 1405/09/21** (a package with a
known flaw pinned to its fix, the runtime's part already fixed in the image; ADR 0058; 3.8b split
from it). **3.8b done 1405/09/22** (npm's known flaws: none high or critical left, `web audit` in the
checks; ADR 0059; 3.8c split from it). **3.9 added and done 1405/09/23**, taken before 3.8c while
3.8c waited (the monthly rebuild on fresh base images, ADR 0008 points 45 to 50; 3.9b split from
it). **3.8c done 1405/09/24** (`minimatch` 11.0.10, the lock alone; `npm audit` in `web` lists
nothing, `web audit` is `PASS`). **3.9b done 1405/09/24**, in the same session at the developer's word
(the last three releases' images kept, the disk in the server check, every script sent to the
server on ssh's input; ADR 0008 points 51 to 56). **Next: none is ready without a word from
outside**: 3.0b waits for Kavenegar's key (documents sent 1405/09/23, the line expected that week;
O.11), 3.5 for 3.0b, O.4 and 3.3c, and Phase 4 for its device (4.0); the developer chooses what,
if anything, comes before them. **Phase 6 comes next, decided 1405/09/24**: the developer set
attendance aside until its device comes («حضور و غیاب رو بذاریم کنار تا بیاد دستگاهش») and left
the choice to the assistant. Why Phase 6: Phase 5 waits with Phase 4, because an in-house worker's
day wage is counted from his attendance (Q.5); Phase 6 needs nothing from outside but the answers
to its open questions; Phase 7's payments and cheques need Phase 6's suppliers and Phase 8's
customers; and sales (Phase 8) and the cost per bag (9.1) are built on stock. Its open questions
were asked the same day (under Phase 6). **Phase 6 set aside the same day by the developer**
(«این رو هم بذار کنار»), its questions unanswered and kept under it; he asked for the store's look
instead («میتونی ظاهر سایت یا فروشگاه رو درست کنی؟»). **Phase 11 comes next** (reason under
Phase 11), split the same day; **11.0 built 1405/09/24**, the store's look in three variants with
the developer's photos (`docs/design/store.md`); the developer chose B for now and asked for more
colour, so B was drawn in three palettes, and he chose olive the same day. **11.0 done 1405/09/24**;
**11.0b done 1405/09/24**, a bag's page, the story and contact in that look, with gallery B, the
developer's choice; **11.1 done 1405/09/24**, the store's API (ADR 0060), with the phase's open
questions answered in its plan; **11.2 done 1405/09/24**, the store's shell (ADR 0061), with 11.2c
(its screenshots) and 11.3c (the story and contact pages) split off in its plan; **11.2b done
1405/09/25**, the store in the stack, served from the same server at `yalfan.ir` (ADR 0062), kept off
the server until it goes public at the developer's word, with 11.2d (the store on the server, before
11.7) split from it in its plan; **11.2c done 1405/09/25**, the store's screenshots and behaviour
tests (ADR 0063), its "not found" and error pages left drawn by their scripts at the developer's
word. **3.0b done 1405/09/27**, taken before 11.3 when
Kavenegar's key came (a real login code reached the developer's phone from his machine; no message
names a site until Kavenegar allows links, `SMS_LINKS`, ADR 0044 point 17; on the server: with the
next release). **2.12 added 1405/09/27** from the developer's own try of the panel (the production
order without colours; reason under 2.12). **3.8d added 1405/09/27**: `vite`'s critical
flaw, development tools only, found by 3.0b's checks (reason under 3.8d), not started.
**11.3 done 1405/09/29**, the store's home and lists (ADR 0064), its search split off in its plan
into 11.3d; **11.3d done 1405/09/29**, the store's search (ADR 0065); **11.3b done 1405/09/29**, a
bag's page (ADR 0066), its gallery and zoom split off in its plan into 11.4c, after the photos.
**11.0c added 1405/09/29**, the store's look drawn again, since the developer found it too plain
(reason under 11.0c); **11.0c done 1405/09/30**, the developer's own page chosen. **11.4
and 11.4b done 1405/09/30**, as one task at the developer's word: the workshop puts in its own photos on
the model's page, under the store's switch (ADR 0067); 11.4e (their backup) split from it. **11.4d split
1405/10/01** into 11.4d (the photos in the store, the card and the list), 11.4f (a bag's page, with
11.4c), 11.4g (the cloth from close up, if the workshop can take them) and 11.4h (the first page, last);
reason in docs/roadmap-done.md under 11.4d. **11.4d done 1405/10/01** (the bags' photos in the store at its own
address, in the width each page shows them; the second look's card, list and theme; ADR 0068); still open:
whether the workshop can photograph each cloth (11.4g), **answered the same day: yes** (the developer asks the
workshop to take them), so 11.4g is to be built. **11.4g turned in its plan the same day**: no photo of the
cloth; the store's bags are to come from what their photos show, the fabric asked when they are put in
(the developer's reasons and the questions still open under 11.4g). **Kavenegar allows links, 1405/10/01**
(under 3.0b). **11.4g done 1405/10/01** (the colours guessed from a bag's photo, ADR 0069; 11.4i split
from it: the store's bags from their photos, the fabric asked, a wrong colour put right). **11.4i split
1405/10/01 in its plan** into 11.4i (the bags from their photos, with a fabric or none, the store moved to them)
and 11.4j (a wrong colour put right, colours in search), the developer: «شروع کن» (reason under 11.4i).
**11.4i done 1405/10/01** (the store's bags from their photos, with a fabric or none, ADR 0070;
the colours' words in search and titles done in it, so 11.4j is the panel's correction alone). **11.4j done
1405/10/02** (a wrong colour put right on the bag's strip, kept apart from the guess; no «ذخیره» button for the
photos, the strip saying they are on their way and saved; ADR 0071). **Order changed 1405/10/02: 11.2d comes
next, then 11.4f** (reason under 11.2d), after a release of the panel with 11.4 to 11.4j, in a session of its
own. **The panel's release done 1405/10/02**: `679bf371741f` on the server (11.4 to 11.4j and 3.0b's code, four
migrations, the photos' volume), the server check 63 of 63 before and after, and Kavenegar switched on there
with the links (3.0b); found by it: the server check's burst of logins locks the panel's login from the
machine it runs on for ten minutes (3.9c, added). **11.2d set aside the same day** at the developer's word
(«فعلا نیازی نیستش که سایت اصلی رو بفرستیم روی سرور»), so 11.4f comes next; **11.4f split in its plan the same
day**: the zoom (11.4c) after it, in a session of its own (reason under 11.4c). **11.4f done 1405/10/02** (a bag's page in
the second look, ADR 0072); found in its checks: a new photo's folder now and then refused on Windows (11.4k,
added). **11.4c done 1405/10/03** (a bag's zoom, ADR 0073). **11.4e chosen next the same day** by the developer, and
split in its plan into 11.4e, 11.4l and 11.4m (reason under 11.4e in docs/roadmap-done.md); **11.4e done 1405/10/03**
(the photos in the nightly backup, each once, encrypted, and in the pull; ADR 0074), on the server with the next
release. **11.4l done 1405/10/03**, the next of the roadmap at the developer's word («تسک بعدی رو انجام بده»): the
restore gives back the photos the database uses, and `-Photos` a photo lost alone (ADR 0075); on the server with the
next release, with 11.4e, after which the workshop's own photos may go on it. **3.8d done 1405/10/03**, beside 11.4l
in a worktree of its own, the first two tasks run side by side at the developer's word («کارمون هم موازی پیش بره»;
how, in CLAUDE.md's Workflow): `vite` 8.3.8, its critical flaw closed, development tools only; `web audit` `PASS`
again. **11.4k done 1405/10/03** at the developer's word («شروعش کن»; its plan «بکن»): a photo's folder moved into
place waits out, on Windows alone, another program's moment on a new file, each wait logged (ADR 0076).
**3.9c done 1405/10/03**, in a worktree of its own beside 11.4k and 11.3c at the developer's word («کاری رو انجام بده
که به اون یکی نشست ارتباطی نداشته باشه»): the server check no longer shuts its own machine out of the panel's
login (ADR 0008 points 57 to 60).
**3.9d added the same day**, found after 11.4k's push: CI's `stack` job red since 3.9 on one check, the images'
time misread under PowerShell 7; **3.9d done 1405/10/03**, the check put right, CI green again after the push
(found in its review: a ledger test red now and then, 3.9e, added). **3.9e done the same day**: the reversal's two
questions put in the order that always tells a stale page the account changed (ADR 0039 point 13).
**11.3c done 1405/10/03**, built in a worktree beside them: the story and contact pages (ADR 0077); before its push,
the number shown is switched off for login (under 11.3c).
**3.10 added and done 1405/10/03**, in a worktree beside other tasks: a door in Yalfan's proxy for the developer's
personal site, another project coming to this server (ADR 0078). **3.10b done the same day**: that door alone,
not Yalfan's unreleased tasks, on the server as `51bf67484e27`, and the site open to the public behind it.
**11.5 split 1405/10/03 in its plan** into 11.5 (the price), 11.5b (measurements and the body), 11.5c (Arabic
and English texts) and 11.5d (the prints, the collections, care and delivery), too many for one diff; **11.5 done
the same day** in a worktree beside 3.10: a model's price, from the panel to the store (ADR 0079).
**2.12 split 1405/10/03 in its plan** into 2.12 (the order), 2.12b (giving work out from its page) and 2.12c (a
model without fabrics and colours), reason under 2.12b and 2.12c; **2.12 done the same day** in a worktree beside
them: an order is a model and a count, per size when it has sizes (ADR 0080). **2.12b done the same day**: work given out
from the order's page, beside the part it is for (ADR 0003 points 28 to 34).
**11.5b done 1405/10/03** in a worktree beside 2.12b: how large a bag is, from the panel to the store (ADR 0081).
**2.12c done the same day**: a model without fabrics and colours, the colour list deleted (ADR 0082), so 2.12's three
parts are all built.
**11.4m done the same day** in a worktree beside 2.12c, chosen since the two share no code: the photos' folders no
photo uses, removed by the API once a day (ADR 0083).
**11.5c done the same day** in a worktree beside the server's work: the bags', fabrics' and categories' names in
Arabic and English, typed in the panel (ADR 0084).
**11.5d cut in its plan to the prints** (the collections to 11.4h, the care and delivery texts to 11.5e) and **done
the same day** beside 3.9f: the words a buyer finds a bag by, «پلنگی», «گلیم», from the panel to the store's filters
and search (ADR 0085).
**3.9f done the same day** in a worktree beside 11.5c, chosen since the two share no code: the audit test red now
and then, each host given a logger of its own (ADR 0011).
**2.12d done 1405/10/04**: why two browser tests were red now and then, a focus that came late on the panel's steps and
a store test that scrolled too early (ADR 0031, ADR 0063); 2.12e split from it. **2.12e done the same day**: the
count's step no longer seen again for a moment after a work order is issued (ADR 0003 point 21).
**3.10c done the same day** in a worktree beside 2.12e, chosen since the two share no code: one deploy at a time on the
server Yalfan shares with the personal site (ADR 0086); that site's half is its own project's.
**11.4h done the same day** beside 11.6: the store's first page in the second look, its photos the bags' own until the
workshop puts its own in from the panel (ADR 0087); with it the second look is built on every page.
**11.6 split 1405/10/04 in its plan** into 11.6 (what search engines and messengers read), 11.6b (the pages' speed, after
11.4h) and 11.6c (short addresses, before the store is public), and **11.6 done the same day** in a worktree beside
11.4h (ADR 0088).
**An AI assistant planned 1405/10/04**, the panel's first and then the store's («اول از پنل شروع میکنیم بعد هم به سایت
فروشگاهی منتقلش میکنیم»): 3.11, 3.11b and 11.8, none before the how-to of 3.5; what comes next is unchanged.
**11.6b done the same day**: a check that goes red when the first page, a list or a bag's page grows heavier or its photo
comes later on a phone's slow line, and 60 KB less on every Persian page (ADR 0089); 11.6d split from it.
**11.6c done the same day**: a group's and a print's list at an address a person can read, `handbags-1`, that a changed
name never breaks (ADR 0090).
**11.6d closed the same day with no code changed**, at the developer's word: on a line really slowed the photo already
shows in 1.2 to 1.4 seconds, and neither way of bringing it sooner helped (ADR 0089 points 16 to 20).
**11.2d taken at the developer's word and built the same day** (the assistant's proposal, his «تایید میکنم هر دو رو»): the
store ready for the server, kept from search engines (ADR 0062 points 17 to 23); the release itself waits for him, since
his ssh key opens it.
**That release postponed the same day by the developer** («ریلیس اگه لازم نیست برا بعدا بذار»), until the workshop is ready to
put its photos, names and prices in, or he asks for it. Why: nothing waits on it, filling the store is its main gain, and what
is entered on the server from then on is kept (ADR 0062 point 23). It finishes 11.2d and takes everything since 1405/10/02 to the
server; until it goes, do not offer it as the next task.
**3.5b done 1405/10/05** in a worktree beside Phase 6's questions, chosen since it needs nothing from outside: the panel's
how-to, «راهنما», the day's work first (ADR 0091); 3.5c, the rest of it, split from it.
**3.5c set aside 1405/10/06** by the developer, its store part planned that day: two or three people work with the panel and soon
know it, and the pieces already there are enough to learn on for the assistant (reason under 3.5c). **11.4n done the same day** in
its place, in a worktree beside 6.2b: a bag's telephone code finds it, in the store's search and in the panel's.
**Phase 6** (stock and materials) was taken up again 1405/10/04 at his word, its questions answered 1405/10/05 and its smaller
shape approved the same day (under Phase 6): 6.1 done, and **6.2 done the same day** (what was bought and counted of each material,
the API; ADR 0004), its screens split off as 6.2b.
**6.2b done 1405/10/06**: its screens, a material bought, counted and taken back on its own page, and what is running out on the home
page (ADR 0004 points 17 and 29 to 37).
**No more of the storeroom for now**, the developer's own words the same day («دیگه فعلا در مورد انبار کاری انجام نمیدیم … کارهای مهم تری
داریم»): offer none of 6.3 to 6.8 as the next task; they stay last, after the other phases. What needs one of them asks in its own plan:
Phase 7's cheques the suppliers (6.3), Phase 8's sales the finished bags (6.6). **Then his choice: 3.11**, the panel's
assistant, since a professional chat bot is what he wants the how-to for; **built the same day** (ADR 0092), off until he has a
key and the trial has chosen its model (3.11c).
**7.1 done the same day** in a worktree beside 3.11, chosen since the two share no code: the workshop's own bank accounts and its
cash, the API alone (ADR 0093); 7.1b, their screens and the contractors' payments, split from it and free to start now that 3.11 is in.
**7.1b done the same day**, the screens alone, «بانک و صندوق»; 7.1c, the contractors' payments, split from it in its plan.
**7.1c done 1405/10/07**: a contractor's payment names the bank account it left and lowers it by itself, so the accounts can be filled,
and after the release that brings it **no payment is recorded until the workshop's bank account is added**. The same day, the
developer's rule for the how-to: never behind the program, so each new screen brings its piece (docs/design/UI.md). **Then his question,
whether the money is read from the bank or typed**: typed, and he finds that of little use. 7.1d added for it, proposed by the
assistant to come before 7.2; of his three answers one came the same day (a person's account), and the bank and its Excel are to be asked
of the owner. **7.1e done meanwhile, the same day**, since it waits for nobody: with the line down no figure of an earlier visit is shown as
today's (ADR 0094).
**11.5e done 1405/10/08** in a worktree beside 7.1e: care, delivery and returns, folded under every bag and written in the panel (ADR 0095).
**7.3 done 1405/10/08**, taken before 7.2 because the cheques need the customers and the suppliers that later phases bring: money that goes
out says what for with one press, from a list the workshop keeps (ADR 0096). In its plan each month's spending (7.3b) and the expenses that
come again (7.3c) were split from it.
**7.3b done the same day**: what each month cost and on what, beside the month before it, a tab of «بانک و صندوق» (ADR 0096 points 12 to
20).
**7.3c done the same day**: the rent and whatever else comes every month is reminded of from its own day on, on the dashboard and in the
month itself (ADR 0096 points 21 to 29). **Phase 7 then has nothing free to start**: 7.1d waits for the owner's bank, 7.2 for the customers
and the suppliers, and 7.4 and 7.5 for the cheques. **The how-to's room** was opened to 24,000 letters
in 11.7b (ADR 0092 point 6), with some 900 left after 12.2.
**11.7 taken at the developer's word the same day** («کار رو انجام بده فقط تا بتونیم درخاست رو بذاریم») in a worktree beside 7.3b, split in
its plan and **done the same day**: what the store needs for eNamad that waits for neither the server nor content (ADR 0097). Then, for the
application: a bag that can be ordered (11.7b, 12.1 and 12.2), the release that finishes 11.2d, the store filled by the workshop, and 11.7c
(public), which comes before eNamad: «برای گرفتن اینماد سایت باید بره بالا» (the developer, 1405/10/08); and the domain in the owner's name (O.1).
**How a bag is bought, settled the same day in 11.7b's plan** (under Phase 12): the cart first and open to anyone, then a mobile and a code, then
where it goes, then the payment. **11.7b, the cart, is done** (ADR 0098), and the rest is Phase 12's 12.1 and 12.2, brought forward. **The release of 11.2d taken up
again the same day**, at his word, so that he can work on eNamad beside the code («سایت رو ببریم روی سرور که بتونم من روی این نمادش کار کنم»),
and **done the same day: the store is on the server at `yalfan.ir`** (release `6d7bddfcf275`), hidden from search engines until 11.7c.
**The order from here, the developer's, 1405/10/08:** the store up, eNamad, the payment gateway, and the panel's own use last, at the time he
names («فقط الان میخوایم این نماد بگیریم، درب پرداخت بگیریم، سایت فروشگاه رو بالا بیاریم و در آخر بریم سراغ پنل مدیریت»). So 12.1 and 12.2 come
next, beside the workshop filling the store from its 183 photos, sorted by model that day.
**12.1 done the same day**: a customer logs in on «تکمیل خرید» with his mobile and an SMS code (ADR 0099); nothing leads there until the payment is
there. **12.2 done 1405/10/09**, split in its plan: an order is left and read at the store (ADR 0100). **12.2e, the orders in the panel, is next**, and
with it the cart's button leads to buying; then 12.2f and 12.2b before the store is public.
Read `docs/ARCHITECTURE.md` first.

How to use this file:
- Each task (for example `2.3`) is sized for one working session, and each runs in a new one.
- A task is finished only when its "Done when" check passes and its tests are green.
- A finished task keeps one status line here, with anything still open; its whole entry and its
  «Done» report move to `docs/roadmap-done.md` (since 1405/09/05, task 1.6.5b), because every
  session and every review reads this file.
- Before each phase starts, its open questions (listed under the phase) are answered by the
  developer and the workshop owner. A phase does not start on guesses.
- From Phase 1 on, every phase ends with its panel screens, so each feature is usable in the
  Persian panel as soon as its API is done.
- Nothing is pushed or released without the developer asking for it.
- Releases are batched (the developer, 1405/09/24: «نیازی نیست بعد از هر تغییر سریع ریلیس کنیم …
  چنتا رو باهم دیگه انجام بدیم»): a task is finished and committed here, and several go to the
  server together, when he asks. A task whose "Done when" needs the server is done here first; its
  status line says what waits for the next release, and that release finishes it. Why: until the
  go-live the workshop does not run on the server, so nothing waits on a release, and one release with its
  server check covers several tasks. A critical security fix is the exception, asked for on its own.
  **From the release that brings the store on (11.2d), what is entered there is kept: never wipe it**
  (ADR 0062 point 23).

## Milestones

| Milestone | Phases | What the workshop gets |
|---|---|---|
| **Go-live 1** | 0–3 | Contractor work orders and accounts leave paper. The biggest pain first |
| **Go-live 2** | 4–5 | Live attendance board and payroll for in-house workers |
| **Go-live 3** | 6–9 | Stock, cash and cheques, sales entered in the panel, real profit per model |
| **Go-live 4** | 10 | Workers and contractors see their own account on their phone |
| **Store** | 11–13 | Three-language catalog, retail orders, wholesale and custom orders |
| **Complete** | 14 | Hardening, performance, security review |
| **Payouts** | 15 | Workers and contractors are paid through the bank with one approval, no hand transfers |

Order rule: management before selling. The store is the easy part and is built last; its
infrastructure needs (translations, currency, one catalog) are laid down from Phase 0 and 1 so it
does not force a rewrite.

## The owner's track (no code, can start today)

Decided 1405/08/24: **the developer does all of these himself**, the same way as for the gym
project, because the owner is not technical (he does not know what IRNIC is). The owner only
supplies what is needed: identity documents, decisions, information from the paper books, money
for purchases. Ownership: the **domains and the SMS panel are in the owner's name**, because they
are the brand's assets and must stay his; the **server is in the developer's name**, because the
developer runs and maintains it. Phases wait for these.
**Exception, for now (1405/09/17):** both domains are in the developer's name: `yalfan.ir` under
his IRNIC handle, and `yalfan.com` too. The developer and the owner move both to the owner's name
together the next time they meet, and before eNamad is applied for (O.13). Why: the domains are the
brand's assets, as above, and eNamad is applied for in the owner's name, so the holder of the
store's domain must be him by then («که برای کار های اینماد هم مشکلی پیش نیاد»). Why together: the
owner is not technical and needs his own IRNIC handle first. `yalfan.com` is not an IRNIC domain;
its holder is changed where it was bought.

| # | Task | Needed by |
|---|---|---|
| O.1 | Register `yalfan.ir` (IRNIC handle in the owner's name) and `yalfan.com`. **Bought 1405/09/16:** `yalfan.com` is active; `yalfan.ir` was bought through ParsPack. **`yalfan.ir` active 1405/09/17.** Both are for now in the developer's name; still open: moving both to the owner's name when they meet, before O.13 (the exception above). The panel and the API live only under `yalfan.ir`, at `panel.yalfan.ir` (decided 1405/09/17); `yalfan.com` holds the brand for now (docs/ARCHITECTURE.md 13, with the reason) | Now |
| O.2 | Write down the real production stages and which contractors do which stage. **Stages answered 1405/09/01** (cutting, sewing, packing; ADR 0018). Which contractor does which stage is ticked per contractor by the operator (1.3, ADR 0019); the owner gives the list when the contractors are entered | Phase 1 |
| O.3 | Decide how contractors are paid (per bag, per stage, mixed) and list today's rates. **How, answered 1405/09/02:** by the piece (کنترات), per model and stage (ADR 0021). Today's rates are still to be listed; the operator enters them in the 1.6 screens | Phase 2 |
| O.4 | Buy a simple laptop or PC for the office operator; hire or name the operator. **1405/09/04:** until then the developer does the operator's work himself, including the check of 1.6. **Added 1405/09/06 (ADR 0032):** and a printer for the office: which one, and which paper, A4, A5 or an 80 mm receipt roll; needed before 2.9, whose work order slip is laid out for that paper. **Answered 1405/09/11:** the printer takes A4 and A5, no 80 mm roll; the slip uses A5 (2.9d) | Phase 3 |
| O.5 | Collect from the paper books: each contractor's balance, work still out with contractors. **Answered 1405/09/19: not needed.** The system starts gradually, old work finishing on paper, and the balance from before the system is added by hand (3.4, dropped) | Phase 3 |
| O.6 | Buy a server (ParsPack or another provider) in the developer's name: Iranian VPS, 2 cores, 4 GB, ~80 GB SSD, upgradable to 4 cores and 8 GB for Phase 11. Criteria in docs/ARCHITECTURE.md 13.1; confirmed in task 3.1. **Provider decided 1405/09/16: ParsPack**, because the developer already has an account there and has bought from it before; prices were not compared, by his choice. **Done 1405/09/16:** bought and hardened by the developer (2 vCPU, 3.8 GiB, 58 GB, Ubuntu 26.04 LTS; docs/server.md). The disk is under the planned 80 GB, enough until Phase 11 raises the plan. Paid for one year (renews about 1406/09/16): a fixed plan, not pay-per-use, so an empty wallet cannot stop it, and 13.1 favoured a yearly prepayment against inflation. ParsPack's support says its cloud servers and VPSs run on the same hardware and differ only in billing. **1405/09/18:** support also said the plan bought is a cloud server, by mistake, and its one difference from a VPS is a traffic cap of 2 GB a day, counting only the uploads to it, not what leaves it (docs/server.md); hence 3.1d | Phase 3 |
| O.7 | Buy the attendance device **only after** task 4.0 names the model | Phase 4 |
| O.8 | Decide shift hours, allowed lateness, overtime and leave rules | Phase 4 |
| O.9 | Decide how each in-house worker is paid (fixed, piecework, mixed). **Answered 1405/09/02: a day wage** (روزمزد) | Phase 5 |
| O.9b | Open a separate bank account used only for payouts; documents for a bank or provider contract if 15.0 says go | Phase 15 |
| O.10 | List materials and count the stock on hand; write the material recipe of each model | Phase 6 |
| O.11 | An SMS provider account and a **service line** (خط خدماتی), in the owner's name. Moved earlier on 1405/08/27: staff log in with SMS codes (ADR 0012), so the panel cannot go live without it. The developer gets the service line early instead of waiting for the store. **1405/09/17:** a service line that sends the application's own text, with no provider template (pattern). The provider is Kavenegar or another, not final yet; Kavenegar is the likely one, because the developer used it on another project and knows its API and the service line's process. There the service line took about two weeks to be activated; this one takes about 20 days, so it is started now. **Answered 1405/09/17:** any text can be sent, within the provider's content rules, which the developer brings before 3.0; once the line is a service line it reaches every number, the blacklist included. **1405/09/17:** every message ends with «لغو11», which the rules require; the adapter is built (3.0, ADR 0044) and the real send waits for the line and its API key (3.0b). **1405/09/23: Kavenegar it is;** the developer has sent it the documents on paper, and expects the line active this week (by about 1405/09/28), its API key with it; 3.0b starts then. The server's login codes go to its log until 2027-01-07 (1405/10/17, `SMS_LOG_UNTIL`), so the line arrives before that stopgap ends. **Done 1405/09/27:** the service line 9982000226 is active and its key sends (3.0b); links in a message wait for Kavenegar's answer to the developer's ticket (ADR 0044 point 17) | Phase 3 (task 3.0b) |
| O.12 | Photograph the products properly. **Sent at the camera's full size, as a file** (found in 11.0b, 1405/09/24): the photos sent so far are at most 1280 px, the size a messenger cuts them to, so a bag's zoom gets only about 1.5 to 1.8 times their own size and cannot show the stitching | Phase 11 |
| O.12b | Brand identity for the store: logo, colours and typeface by a graphic designer, not by the developer (added 1405/09/04). Why: the store is the brand's face, and code cannot make up for a weak visual identity. Start well before Phase 11, alongside the photography. **Received 1405/09/06:** the logo, the business card and the hang tag (olive green, cream, a thin gold line, a serif Latin wordmark); the panel took the olive and the cream (1.7b, ADR 0029). **Received 1405/09/19:** a clean picture of the logo (PNG, 772 × 701, on its paper), now both apps' icons and the browser's (10.4d, ADR 0052; `web/shared/brand/logo.png`). Still needed: the logo's own files (SVG, or PNG with a transparent background) for the store and, if wanted, the panel's mark beside its name, since that picture is a render whose handle touches its top edge. The hang tag reads «یافان» for «یلفان» twice, told to the developer | Phase 11 |
| O.13 | Apply for eNamad and a payment gateway in the owner's name (slow; start early in Phase 11). First: both domains moved to the owner's name (O.1), because the application is in his name; and the store public (11.7c), because the site itself is looked at (the developer, 1405/10/08) | Phase 12 |
| O.14 | Choose shipping: post or courier for retail, freight for wholesale, and who pays | Phase 12 |
| O.15 | Give the developer the SIM of his owner account, and keep the owner's own two numbers on two separate phones (ADR 0026). The numbers go only into the server's `.env`, never into the repository | Phase 3 |

---

## Phase 0 — Foundation

Goal: an empty but real system: solution, database, login, an empty Persian panel, tests, CI.

- **0.1 Solution skeleton.** Done 1405/08/24 (ADR 0001).
- **0.2 Database and Docker.** Done 1405/08/24.
- **0.3 Common building blocks.** Done 1405/08/24 (ADR 0002, ADR 0005).
- **0.4 Request pipeline.** Done 1405/08/27 (ADR 0011).
- **0.5 Staff auth.** Done 1405/08/27 (ADR 0012).
- **0.6 Audit.** Done 1405/08/28 (ADR 0013).
- **0.7 Integration test base.** Done 1405/08/28.
- **0.8 Panel shell.** Done 1405/08/28 (ADR 0014).
- **0.9 CI.** Done 1405/09/06 (ADR 0015); proven on GitHub, green on `main` and red where
  expected on `ci/prove-red`. Phase 0 is closed.

## Phase 1 — Master data

Goal: everything the later phases point at exists and can be edited by the operator.

Open questions: O.2; how many models and colours; do colours change the material recipe.

Answered by the developer on 1405/09/01, for 1.1 (the stages, O.2 and Q.1, are answered further
down, for 1.2):
- **No codes today.** The workshop has no model codes and no SKUs, so the system numbers each
  model itself (a short sequential number shown next to the name), because a number is short to
  write on a work order and to say on the phone, and similar names cannot be mixed up.
- **Many models** (Q.10, no exact count), so product lists are searched and paged, not one list.
- **A bag is model + fabric + colour + optional size.** One model is sewn in several fabrics;
  colours are one shared list, any colour with any fabric. So a variant is fabric × colour ×
  size. Why it is decided now: work orders and stock point at variants, so changing what a
  variant is later would mean moving every one of those rows. *No longer so:* production asks for a model
  and a count (2.12, ADR 0080), and the variants and the colour list are gone (2.12c, ADR 0082).
- **Sizes belong to each model, not to a shared list.** A model either has sizes or not. When it
  has, the operator ticks "has sizes", says how many, and types each size's name; every variant
  of that model then names one of them. A model without sizes has none, and its variants none.
- **No translation in the panel.** Everything on the panel is Persian; the operator never sees a
  language. Catalog text is still stored in translation rows with only Persian filled, because
  the store shows it in three languages and moving single Persian columns into rows later would
  touch every product. Where Arabic and English are entered is asked in Phase 11.
- **Accepted proposals (1405/09/01):** the SKU is model number + variant number (`101-1`),
  because it is short, made by the system and needs no codes invented for fabrics and colours;
  model numbers start at 101, because a one-digit number on a work order reads like a quantity;
  no two models, categories, fabrics or colours share a Persian name, because entering the same
  model twice is the likely mistake with many models; categories are one level, at most one per
  model and optional for now, because the store is the first to need them and a parent level is
  one column later; models and variants are never deleted, only deactivated, because work
  orders and stock will point at them.

Answered by the developer on 1405/09/01, for 1.2 (O.2 and Q.1, ADR 0018):
- **Three stages: cutting, sewing, packing**, more added when needed. Cutting is done in the
  workshop, never by a contractor; sewing by contractors (per piece) or by in-house workers on a
  day wage; anything but cutting may be given out, including part of a job ("only the handles").
- **No route per model**, the developer's call: the steps differ from model to model and could
  become many, so an ordered route for each of many models would make the system complicated.
  "Build the base, add the details as the phases need them." Whether leather adds a step is not
  known, and with no routes it does not need to be.

Answered by the developer on 1405/09/02, for 1.3 (all the proposals accepted; ADR 0019):
- **A contractor does one or more stages**, ticked from the shared list, and at least one,
  because in Phase 2 the work-order screen lists contractors by stage and one with no stage
  would appear in no list. Whether giving a contractor a stage he has not ticked is refused or
  only warned, and whether cutting can be ticked at all, is decided in 2.2, the only place it
  has an effect (as ADR 0018 left cutting).
- **Profile: full name, mobile, stages, optional IBAN, optional notes**, because the operator is
  not technical and wants few fields; a rare detail (address, workshop name) goes into the
  notes instead of a column nobody fills. **No national ID** for now: nothing uses it, and
  personal data that is not needed is not kept; if 15.0 finds an IBAN-to-national-ID check, it
  is one column. A contractor with his own helpers is one record: the person who takes the work
  and is paid, because the account is with him.
- **Mobile is required, an Iranian mobile, and one contractor per number**, because in Phase 10
  he logs into his own panel with it and an SMS code, and one number cannot open two accounts;
  it also catches the likely mistake of entering one contractor twice. **Two contractors may
  share a name**: people's names repeat, and the mobile tells them apart.
- **Every staff role may enter or change the IBAN**, because the operator types the
  contractors from the paper book and nothing is paid to it by the system before Phase 15; each
  change is audited as "changed" without the number, and the real guard (holder name verified,
  a holding period after a change) is 15.1. **Screens show only the last four digits; only the
  owner can see the whole number**, on a separate request, because until Phase 15 he pays by
  hand and needs it, while a leaked or swapped IBAN is the usual payout fraud and nobody else
  needs it once it is typed. Only Iranian IBANs (IR + 24 digits), because payouts are domestic.
- **No delete; deactivate and reactivate**, because work orders and accounts (Phase 2) will
  point at contractors. An inactive contractor is left out of pickers; his history stays.

Answered by the developer on 1405/09/02, for 1.4 (ADR 0020; the proposals he did not change were
accepted as written):
- **Every worker has a mobile**, so it is required, an Iranian mobile and one worker per number,
  because in Phase 10 it is the worker's login and it catches the same worker entered twice.
  **But some workers may not manage the app**, for example a woman who cannot read well enough;
  for them the office handles the account by hand (see 10.6). The same number may also be a
  contractor's or a staff user's, because one person may be in two lists (a manager on the
  payroll, a worker who also takes piecework home); Phase 10 decides how one login shows both.
- **The IBAN is optional for now**; when payouts start it must be verified against the holder's
  national ID (15.1). Otherwise as in 1.3: every staff role may set it, screens show the last
  four digits, only the owner sees the whole number.
- **Profile: full name, mobile, stages, start date, optional IBAN, optional notes.** No national
  ID or insurance number yet, because nothing uses them before Phase 5 and 15.
- **The job is the stages** from the shared list, **none or more**, because in-house work is
  recorded by stage with the contractors' screens (5.2), and someone like a storekeeper does no
  stage (the notes say what that person does).
- **The start date is required and not after today**, because payroll and the length of service
  count from it and a future date is almost always a mistyped year; an approximate day is typed
  when the exact one is not known.
- **No leaving date and no delete**: a worker who leaves is deactivated, because the rules of a
  final settlement are not known yet (5.5 adds the date if it needs it) and attendance and
  payslips will point at the worker. Names may repeat. The device number comes with 4.1 and pay
  terms with 5.1.

Answered by the developer on 1405/09/02, for 1.5 (ADR 0021; the proposals he did not change were
accepted as written):
- **In-house workers are paid a day wage; outside contractors are paid by the piece** (کنترات,
  by the number of pieces). So the rate card holds the contractors' piece rates only, and each
  worker's day wage belongs to 5.1 (O.9 answered).
- **A rate is per model and stage**, the same for every fabric, colour and size, because the
  operator then types a few numbers per model, not dozens; if a size is ever paid differently,
  an optional size column whose empty value means "all sizes" leaves the existing rates as they
  are.
- **One rate for every contractor**, for the same reason; a contractor-specific rate would be the
  same kind of optional column.
- **The start date may be in the past or the future**: future, because a raise announced for
  next month is entered now and starts on its day; past, because a rate taken over from the
  paper book is entered with its real date. Work orders already issued keep their own copy.
- **A mistyped rate is corrected by entering the right one with the same start date**; the later
  entry wins and the wrong one stays in the history as replaced, because nothing is overwritten
  and it stays visible who changed what.
- **Per piece, in Rial, a whole number above zero**; a stage that is not paid has no rate,
  because work orders count pieces and a zero is almost always a forgotten amount.
- **Every staff role may enter rates**, because 1.6 expects the operator to enter a model with
  its rates; every entry is audited.
- **Money display (changes ADR 0002):** wherever an amount is written, its Toman equivalent and
  its words in Toman go under it, so nobody confuses Rial and Toman (ADR 0002 point 9, built in
  1.6).

Decided with the developer on 1405/09/03, before 1.6: **1.6 is split into five tasks**
(1.6.1 to 1.6.5 below), because nearly every screen also needs something new in the API
(deactivating the lists, editing a model, the users, reading the audit) and the whole is far
more than one session. Models and rates come before contractors and workers, so the check of
1.6 ("the operator enters a real model with its rates without help") can be made after three
of them. Each task's questions are asked when it starts. **Changed 1405/09/05: six tasks**, 1.6.5
split into the users (1.6.5) and the change history (1.6.6), because giving the owner several
numbers changed the login code, the most sensitive code there is, which deserves its own review
and commit; the history does not depend on it.

Accepted by the developer on 1405/09/05, for 1.6.6 (ADR 0027): the plan as written, so **an
IBAN in the history reads «ثبت شد», «عوض شد» or «پاک شد»**: the audit now records whether there
was one before and after, never the number, because replacing an IBAN that was there is the usual
payout fraud and «عوض شد» alone hid it. The review ran on Sonnet, at his choice.

Answered by the developer on 1405/09/05, for 1.6.5 (ADR 0026; the proposals he did not change
were accepted as written):
- **The owner logs in with two numbers on two separate phones**, and **the developer has an owner
  account of his own** with one number, so that when the owner's phone is stolen the developer,
  or the owner from his other phone, switches the stolen number off at once and the owner keeps
  working. The developer's number was not put on the owner's account, because the audit would
  record his changes as the owner's and a thief holding the stolen phone could switch it off.
- **Owner accounts and their numbers come only from the server's configuration**, only added at
  start, never switched back on; the panel only switches them off and on, and an account always
  keeps one number on. Switching one off ends every session of the account. A number of one's
  own account is switched back on only by another owner account (added after the review, so a
  thief's still-open page cannot switch the stolen number on).
- **The access token lives ten minutes** (was fifteen), with no database check on each request,
  to keep that load off the future store.
- **A user's name and role can be corrected**, the role only between manager and operator; only
  the owner manages users (the manager adds no operators).

Answered by the developer on 1405/09/03, for 1.6.1 (ADR 0022; the proposals he did not change
were accepted as written):
- **The stages are shown in the order of the work**, never «دوخت» and «برش» after
  «بسته‌بندی», and **the operator drags a stage up or down** to change it. A new stage goes to
  the end.
- **No needless buttons** when a simpler action does the job: the name is edited by tapping it,
  a switch turns an item on and off, a stage is dragged by its handle.
- **Deactivating** a category, fabric, colour or stage leaves it out of the pickers for new
  work; whatever already points at it keeps it and shows it marked inactive. The API itself
  refuses a new link to an inactive item; a stage ticked on a contractor or worker before it was
  deactivated stays ticked. The rate card leaves inactive stages out; their history stays.
- **Fabrics, colours and categories on one page with a tab each**, the stages on their own page,
  because the three catalog lists work alike and the sidebar stays short.
- **Before and after building, three questions** are asked and answered in the report: is
  security complete, is this the best that could be done, and is nothing else broken.

Answered by the developer on 1405/09/03, for 1.6.2 (ADR 0023; every proposal of the plan was
accepted as written; what it says of fabrics, colours and bags is gone since 2.12c, ADR 0082):
- **Each fabric of a model has its own colours**: the operator ticks, under each fabric, the
  colours sewn in it, so nothing that is not sewn gets a code.
- **A model with sizes makes each fabric and colour in every size**; a bag not made in one size
  is switched off on the model's page, because asking size by size multiplies the taps for a
  rare exception.
- **A size added later** is made in every fabric and colour the model still makes; added to a
  model that had none, the bags it already has become that size and keep their codes, because
  the codes are written on paper.
- **The sizes of a new model are typed one by one**, with no separate count; the description is
  on the model's page, not on the new-model form; inactive models stay in the list, greyed, with
  no filter. In the screens a variant is a «کیف» and its SKU its «کد».

Answered by the developer on 1405/09/04, for 1.6.4 (ADR 0025; the proposals he did not change
were accepted as written):
- **The in-house workers are «کارگران ثابت»**, not «کارگران», because «کارگران» means every
  worker, contractors included; the contractors are «کنتراتی‌ها», as on the rate card.
- **The lists show only the active people** unless a switch asks for the inactive ones too; a new
  worker's **start date starts empty** and must be picked; a contractor's page saves each change
  at once and keeps his last stage; the IBAN shows its last four digits, and only the owner sees
  the whole number, with a copy button; every `/panel` answer carries `Cache-Control: no-store`.

Answered by the developer on 1405/09/04, for 1.6.3 (ADR 0024; the proposals he did not change
were accepted as written):
- **The developer does the operator's work for now**, so the check of 1.6 ("the operator enters
  a real model with its rates without help") is his to make.
- **A Rial amount that is not a multiple of ten is not rounded** on the line under it: 12,345
  Rial reads «هزار و دویست و سی و چهار تومان و پنج ریال».
- **Changed while building (ADR 0002 point 9):** under a Rial amount only the words in Toman
  stay; the Toman figure is dropped («دوازده هزار تومان», not «۱۲٬۰۰۰ تومان · دوازده هزار
  تومان»), so the screen shows one figure.

Answered by the developer on 1405/09/06, for 1.7c (ADR 0030; every proposal of the plan was
accepted as written):
- **1.7c is split in three** (1.7c overlays, 1.7d the keyboard and data entry, 1.7e the data
  table and print, which was 1.7d), because each part needs its own small diff and review.
- **The dialog and the phone drawer are built on the browser's own `<dialog>`**, with no
  package: the browser makes the page behind it inert, closes it on Escape and gives the focus
  back, which is what a hand-made overlay gets wrong; Radix's dialog alone brings 15 direct
  dependencies, its toast 12.
- **The searchable picker waits for 2.1**, the first screen that picks a model: no Phase 1 screen
  picks a model or a contractor, a part nothing uses is seen by no picture and no test, and the
  prototypes of 2.0 may show that the five to fifteen contractors of one stage are better as
  buttons than behind a search box.
- **The panel's behaviour tests (focus, Escape, the keyboard) run in Playwright, in the
  screenshots' pinned image**, against the same sample API, not in Vitest with jsdom: no new
  package, and a real Chromium, where jsdom does not fully model the dialog or the focus. This
  closes the question of component tests, open since 1.6.4.

Answered by the developer on 1405/09/06, for 1.7d (ADR 0031; every proposal of the plan was
accepted as written):
- **Enter goes forward** in the panel's forms: from a field to the next one, from the last to the
  form's main button, and on a button it presses it; a row of chips is one field (Enter leaves
  it, Space ticks), the notes keep Enter for a new line, and the forms that add one name at a
  time keep Enter for adding. Why: the "Enter for Tab" of Iranian office software and the
  numpad's Enter, and no form is sent half filled by an Enter pressed from habit.
- **No summary dialog before saving a rate**: a rate is corrected from the same card by the
  operator himself (ADR 0024), and a question before a step that can be taken back trains
  pressing through it (ADR 0030). Instead the form warns when the new rate is five times the one
  it is measured against or more, or a fifth or less, the size of a zero too many or of Toman
  typed into a Rial field. The summary dialog comes with the first payment (2.6; its screen is
  2.10, so the dialog is built there, decided on the plan of 2.6).
- **A worker's start date still starts empty** (ADR 0025); the rule is written: a date starts on
  today, except one that is almost always in the past, where a forgotten today costs.
- **Only the start date of a new rate is remembered**, while the model's page is open, for a
  raise entered stage after stage on one date; the rest (the last contractor, stage, date of a
  work order) comes with 2.2, where the repetition is.

Accepted by the developer on 1405/09/06, for 1.7e (ADR 0032): the plan as written. **The data
table is built on the three lists** (models, contractors, workers); a model's bags stay a list,
since each row is edited where it stands. **The totals row waits for the first screen that adds
up a column** (2.9 or 2.10) and **printing for 2.9**, because nothing in Phase 1 sums or prints,
and the slip's layout depends on the paper, now asked of the owner (O.4).

- **1.1 Catalog core.** Done 1405/09/01 (ADR 0006, ADR 0016).
- **1.2 Stages.** Done 1405/09/01 (ADR 0018).
- **1.3 Contractors.** Done 1405/09/02 (ADR 0019).
- **1.4 Workers.** Done 1405/09/02 (ADR 0020).
- **1.5 Rate cards.** Done 1405/09/02 (ADR 0021).
- **1.6 Panel screens.** Products, stages, contractors, workers, rates; and the owner's users
  screen (list, add, deactivate, change a user's mobile when a phone is lost; added 1405/08/27
  with ADR 0012); and, for the owner, the change history of a record from the audit (added
  1405/08/28 with ADR 0013). *Done when:* the operator can enter a real model with its rates
  without help. The stage list is shown in its stored order (the order of the work), not sorted
  by name (ADR 0018). Added 1405/09/02 (ADR 0002 point 9): the first amounts on screen are the
  rates, so this task builds the money display used everywhere after it: the Rial figure, and
  under it a quieter line with the amount in words, in Toman («دوازده هزار تومان»; the Toman
  figure was dropped on 1405/09/04, ADR 0024), following the typing under an amount field.
  Split on 1405/09/03 into:
  - **1.6.1 Lists and stages.** Done 1405/09/03 (ADR 0022); the drag by finger waits for a
    real phone.
  - **1.6.2 Models.** Done 1405/09/03 (ADR 0023); the drag by finger waits for a real phone.
  - **1.6.3 Rates and the money display.** Done 1405/09/04 (ADR 0024). The check of 1.6 (a real
    model entered with its rates without help) was done by the developer on his own machine on
    1405/09/08. The rates moved from model × stage to the model's outside parts in 2.0c.
  - **1.6.4 Contractors and workers.** Done 1405/09/04 (ADR 0025); left open for the
    developer: Q.13. (Component tests: answered for 1.7c, behaviour tests in Playwright, ADR 0030.)
  - **1.6.5 Users and login numbers.** Done 1405/09/05 (ADR 0026).
  - **1.6.5b Housekeeping.** Done 1405/09/05 (rules in CLAUDE.md and `.claude/agents/reviewer.md`).
  - **1.6.6 Change history.** Done 1405/09/05 (ADR 0027); an IBAN now reads set, replaced or
    removed (ADR 0013 updated).
- **1.7 Design system.** Done 1405/09/06 in five tasks (ADR 0028 to ADR 0032,
  `docs/design/UI.md`). Moved to their first use: the searchable picker (2.1), the totals row (the
  first screen that adds up a column, 2.9 or 2.10), printing (2.9).
  - **1.7 Screenshots.** Done 1405/09/06 (ADR 0028); 28 pictures, one changed pixel fails.
  - **1.7b Tokens and the simple parts.** Done 1405/09/06 (ADR 0029, `docs/design/UI.md`);
    the panel took the olive green and cream of the workshop's logo. Left open: the logo's own
    file (O.12b); the pointer and focus states were not seen by eye.
  - **1.7c Overlays.** Done 1405/09/06 (ADR 0030). Left open: the Android back gesture, not
    tried.
  - **1.7d The keyboard and data entry.** Done 1405/09/06 (ADR 0031). Left open: not tried by
    hand on an iPhone, nor Enter in an open list of Chrome on Windows; Escape in a date list
    still does not close its small form.
  - **1.7e The data table.** Done 1405/09/06 (ADR 0032). Left open: Safari, and an iPhone held
    sideways (where the table shows), not tried.

## Phase 2 — Contractor work and accounts

Goal: the paper notebook for contractors is replaced. This is the heart of the system.

Open questions: O.3; is material handed over tracked from the start or only in Phase 6; are
rejected pieces deducted or only recorded; who approves QC. Added 1405/09/01 with ADR 0018:
is the number of cut pieces recorded (cutting is in-house); are bags sewn by in-house day-wage
workers counted, so that progress (2.8) shows all sewing and not only the contractors'; does
the system refuse to issue cutting to a contractor (decided in 2.2).

Answered by the developer on 1405/09/06, first round (the rest is asked again below it):
- **A contractor receives cut pieces and the hardware (یراق‌آلات)**, sews the parts given to him
  at their set rate and brings the work back (Q.4). The materials and hardware handed over are
  tracked with stock in Phase 6, not here; a Phase 2 work order holds the number of pieces,
  because a stock built half now would be rebuilt in Phase 6. **Changed 1405/10/05:** the cut cloth alone, no
  hardware, and not tracked apart from the work order (Phase 6, 6.5 dropped).
- **A person checks the work brought back and marks it checked on a phone**; only checked work
  is credited to the contractor's account and can then be paid. So receiving and QC (2.3, 2.9)
  are designed for a phone first. **Changed 1405/09/08:** the work is done mostly on a computer
  and the phone is for checking, so receiving and QC are designed for the desktop first, like
  every panel screen (`docs/design/UI.md`, "Who it is for").
- **Advances are at the owner's discretion, and the settlement comes after the work is brought
  back and checked** (Q.12). **No cash**: every payment, advances included, goes to the IBAN the
  contractor gave, because the workshop wants every payout to go through the system.

Answered by the developer on 1405/09/06, second round (at his word, what he left unanswered takes
the proposal as written, marked "proposal"):
- **A bad piece goes back to the contractor to be fixed, and only pieces done right are paid**
  (Q.2): a piece sent back for rework is paid once, when it comes back right. **While a
  contractor still has pieces out for rework, every payment to him warns** («فلانی ۵ تکه‌ی ناقص
  دارد که هنوز تحویل نداده») **and lets the owner pay anyway**, because holding money back is
  the owner's call, not the system's. A piece that cannot be fixed is not paid; a deduction for
  it, if any, is a separate entry the operator types with its reason (proposal), because the
  loss differs each time and a separate entry can be reversed.
- **The person who checks** is a staff user; if he is neither the manager nor the operator, he
  gets a login that sees only receiving and checking (proposal), because his mark puts money
  into a contractor's account, so he must not reach rates, accounts or IBANs.
- **Payments stay by hand until Phase 15, which stays where it is**: the owner transfers from his
  bank to the IBAN on file and the operator records it with the bank's reference; no cash is
  recorded. **A payment cannot be recorded for a contractor with no IBAN** (proposal), while the
  IBAN stays optional on the profile, because the operator types contractors from the paper book
  before every IBAN is known.
- **Work can move to another contractor, all of it or part** (it happens when someone cannot sew
  it). The work order itself is not moved: the unfinished pieces are taken back from the first
  contractor, unpaid, and a new work order is issued to the second (proposal), so it stays clear
  where each piece was and at which rate, and the second one's work never reaches the first
  one's account. The screen may offer it as one step; 2.0 decides.
- **The cut count is recorded** on the production order, with no worker's name (proposal),
  because the owner wants to know how many were cut, and cutting is day-wage work whose pay does
  not depend on the count.
- **A work order may come back in several deliveries**, everything at the end being the simple
  case (proposal). **An advance larger than the checked work** leaves the rest as the
  contractor's debt, taken from his next work (proposal), because an advance is paid ahead, not
  given.
- **Two users saving the same record** (Q.13): a record that holds counts or money refuses a save
  from a stale page («کس دیگری این را عوض کرده، دوباره باز کنید»); the Phase 1 lists keep "the
  last save wins", because a change lost in silence costs most where money is counted, while the
  audit shows a changed name.
- **In-house workers**, left open in this round: answered in the third round below.

Answered by the developer on 1405/09/08, third round, with the owner's choice of 2.0 (details and
reasons in `docs/design/flows.md`):
- **Each model has its own parts** (قسمت): a model's sewing may be split into parts, each with
  its own rate, and part names are not shared between models (a handle is in many, a back pocket
  in some). Each part is done outside or inside the workshop; ironing (اتوکاری), the hardware and
  its fitting, and packing are inside, have no rate and get no work order. Different parts of one
  bag may go to different contractors; their work does not overlap. This replaces ADR 0018's
  "a part of a job is one more stage" and its "no route per model" (task 2.0b).
- **An outside part with no rate refuses the work order** and points to the model's page.
  Cutting and every inside part get no work order at all, which settles ADR 0018's question
  whether cutting may be issued to a contractor.
- **Contractors are not all paid the same**: when a contractor is chosen, the manager is asked
  for the model's rate or another one, **for this work order only** for now; better rules may
  come once the workshop is known better. The rates given before for that part, to him and to
  the others, are shown, read from the work orders. This replaces ADR 0021's "the same for every
  contractor".
- **One count per work order, not per colour**: 100 pieces of mixed colours must come back as 100.
- **The expected return is a number of days** the operator types; a late work order tells the
  manager (in the panel first, by SMS once the service line exists).
- **Work is checked the moment it arrives**, by the manager or the operator; no checker login.
- **A piece that cannot be fixed** is not paid; the manager may also deduct for it, or not.
- **In-house workers get no work orders for now**; they are paid a day wage, from attendance. The
  developer says when this changes. So progress (2.8) counts the contractors' work only.
- Said about attendance, kept for Phase 4 and 5: each worker may take a number of days of leave
  (the number is not given yet), each minute late takes three minutes off the pay, and the pay
  comes out of the system by itself from the attendance and these rules (Q.5).

- **2.0 Prototypes of the three daily flows.** Done 1405/09/08 (`docs/design/flows.md`): issuing
  step by step, receiving with three counters, the account with the summary first, all on the
  desktop first.
  Left open: the owner has not yet seen the page as changed by the answers (parts, the rate step,
  the days box).
- **2.0b Each model's parts.** Done 1405/09/08 (ADR 0033): every model has its parts, outside
  (with its kind of work) or inside, never moved between the two; a new model starts with three
  inside parts. Left open: not tried on a real phone; the owner has not seen the parts card.
- **2.0c Rates per part.** Done 1405/09/08 (ADR 0033, "The rates per part"): a rate names one
  outside part and stands on its row on the model's page; an inside or switched-off part takes
  none; the rates per stage (test data) were dropped by the migration. Left open: not tried on a
  real phone; the owner has not seen the rates on the parts' rows. The developer's own database
  loses its test rates when his API next starts (Development applies the migration).
- **2.1 Production orders: the API.** Done 1405/09/08 (ADR 0034): an order is one model, a line
  per bag with its pieces, an optional due date, open or closed, numbered from 1; a save from a
  stale page is refused by the order's revision (Q.13). Split before building into 2.1 and 2.1b.
  Answered by the developer on the plan: the due date is optional and typed as days (in 2.1b).
  Taken as proposed, not answered: any staff role closes and reopens, no «لغو»; the cut count
  goes to 2.8; after the start only the due date changes (2.2). Left open: the owner has not
  seen it; the order's change history for the owner is not built.
- **2.1b Production orders: the panel's screens.** Done 1405/09/08 (ADR 0034, "The screens"):
  «سفارش‌ها» in the sidebar; the list with closed orders greyed and late ones marked; a new order
  from the keyboard alone through the shared `SearchPicker`; the order's page with its form, a
  switch to close and reopen, and a stale save that says so and loads the order again. Decided on
  the plan (all five proposals): the focus goes to the first bag after a pick; a row per bag under
  each fabric; a switch, not a button, closes; «دیرکرد» on an open order past its due date; 1 to
  365 days. Left open: not tried on a real phone nor by the owner; the order's change history.
- **2.2 Work orders: issue.** Done 1405/09/08 (ADR 0003): the API only; a work order copies the
  model's rate for the part, or another one, and the model's rate beside it; what was issued never
  changes (a database trigger too); a model's rate changed while the page was open is refused; no
  more pieces of a part than the order has; issuing raises the order's revision; a started order
  keeps its bags. Decided on the plan (all five proposals as written; ADR 0003, Context): rework
  pieces moved lose their mark, the first paid nothing; a mistaken work order is cancelled, never
  edited (2.3b); a contractor without the part's kind of work is refused; a deactivated model or
  kind of work does not stop an open order; every staff role may give another rate. Split before
  building: moving work went to 2.3b, the screens and their lists stay in 2.9. Left open: the
  owner has not seen it.
- **2.3 Work orders: delivery and QC.** Done 1405/09/08 (ADR 0035): the API only; each delivery
  is one row of three counts (good, rework, rejected), checked as it arrives; what came back is
  counted, never stored, and never more than is still with him; a wrong check is corrected in one
  step by a reversal with its reason and the right counts, both kept; append-only by a trigger;
  the work order's revision refuses a stale page and the second of two saves. Decided on the plan
  (all four proposals): the manager and the owner correct (policy `owner-or-manager`); a reason
  is required; the pieces brought back count against the rework first; a closed order or a
  switched-off contractor does not refuse. Left open: the owner has not seen it; the Persian
  messages of the new codes come with the screens (2.9); a correction after a settlement (2.7).
- **2.3b Work orders: moving work and cancelling.** Done 1405/09/08 (ADR 0036): the API only;
  pieces still with a contractor taken back, unpaid, as a row of the deliveries, and given to
  another on a new work order in the same save, with the rate asked again; a mistaken work order
  cancelled with its reason while no check stands; neither the first work order's count nor its
  rate changes; the order gives the pieces taken back out again. Decided on the plan (all five
  proposals): the untouched pieces are taken back first; a cancellation says why; every staff
  role moves and cancels; a closed order refuses a move, not a cancellation; an order whose every
  work order is cancelled is not started. Left open: the owner has not seen it; the screens and
  the Persian messages of the new codes come with 2.9.
- **2.4 Ledger core.** Done 1405/09/09 (ADR 0037): a contractor's account as append-only entries
  (work, advance, payment, deduction) in Rial, signed by their kind and typed positive; a mistake
  taken back by a reversal of the same kind with its reason, once (a unique index), a reversal
  never; the balance always added up; read by every staff role at `GET
  /panel/ledger/contractors/{id}`; nothing in the API writes an entry yet. Decided on the plan (all
  four proposals): every staff role reads an account; the four kinds defined now; the unique index;
  the route under `/panel/ledger`. Left open: who reverses an entry typed in the account and a
  revision of the account against a stale payment page (2.6); the owner has not seen it.
- **2.5 Pay lines.** Done 1405/09/09 (ADR 0038): the API only; each check posts its good pieces ×
  the work order's copied rate to the account in the same save, naming its row (one entry per
  row); a correction takes the wrong check's pay back with its reason and posts the right counts;
  rework is paid when it comes back good, rejected pieces and pieces taken back never; a trigger
  refuses a pay line that is not its row's pieces × rate; the account says what each work entry
  pays. Decided on the plan (all three proposals): the migration posts the checks saved before;
  work is never typed; the account names the work order, delivery, pieces and rate. Left open: the
  owner has not seen it; a worker's purchases charged to his account (Q.14, Phase 8).
- **2.6 Advances and payments.** Done 1405/09/09 (ADR 0039): the API only; an advance or a
  payment is a bank transfer to the IBAN on file (the IBAN copied, the day sent, today or within
  30 days, the bank's optional reference), refused with no IBAN; a deduction says what for; any
  staff role records, the owner or the manager takes a typed entry back, a work entry refused;
  every typed entry carries the account's revision (its typed entries' last number), a stale page
  refused and two saves at once kept apart by a unique index; the account gives the masked IBAN
  and the pieces out for rework. Decided on the plan (all eight proposals, «درسته»); the review
  on sonnet (the developer's choice). Left open: the owner has not seen it; its screens
  came with 2.10.
- **2.7 Settlement.** Done 1405/09/09 (ADR 0040): the API only; a contractor's work orders that
  are not cancelled, have nothing out (rework included) and had a piece back, closed under one
  number by any staff role; nothing written to the account, the work and the balance at its moment
  added up from the entries; a settled work order takes no change (the Domain and triggers); the
  page sends each work order's revision. Decided on the plan (all six proposals, «تاییده»); the
  review on sonnet (the developer's choice). Left open: the owner has not seen it; the screens, the
  receipt and the Persian messages of the new codes come with 2.10b; a `null` line in
  a production order's request answers a server error (found here, to be fixed on its own).
- **2.7b A credit for an underpaid work order.** Done 1405/09/11 (ADR 0041): the API only; «جبران»
  (`Credit`), a typed entry adding to what he is owed with its reason, naming his work order (not
  cancelled, with a piece back, settled or not), recorded and taken back by the owner or the
  manager only; nothing on the work order or a settlement before it changes; the trigger refuses
  one naming another contractor's work order. Decided on the plan (all three proposals, «درسته
  شروع کن»). Left open: the owner has not seen it; its screens
  came with 2.9c and 2.10, and a deduction names no work order (decided in 2.10).
- **2.8 Production progress.** Done 1405/09/11 (ADR 0042): the API only; the order's answer carries
  its progress: the order's pieces, the pieces cut and the bags ready typed on it, "sewn" (the
  fewest good pieces over the outside parts switched on) and each outside part's pieces given,
  left, out (rework, late), good and rejected, added up from its work orders; the two counts by
  their own route with the order's revision, not capped, refused on a closed order. Decided on the
  plan: started without an answer («شروعه»), so the ready count typed on the order (option a, the
  recommendation) and the five proposals as written; split before building, the screen to 2.8b.
  Left open: the owner has not seen it; whether the order list shows progress; what 6.6 makes of
  the typed ready count.
- **2.8b Panel screen: production progress.** Done 1405/09/11 (ADR 0042 points 10 to 14): on the
  order's page, under its head, «۳۰۰ سفارش · ۳۰۰ بریده · ۲۲۰ دوخته · ۱۸۰ آماده» and each outside
  part's numbers in a `DataTable` (each count with its word on a phone); the cut and ready counts
  typed by tapping them, read only on a closed order; the page's saves (counts, bags, the switch)
  in one line, each from its own revision moved on by the page's own saves, so a count saved keeps
  the bag numbers and due days typed and a change by someone else is still refused. Decided on the
  plan (all five proposals, «درسته شروع کن»). Left open: the owner has not seen it nor tried it on
  a real phone; a started order's bags are still offered and refused by the server
  (`production.order_started`) until 2.9 shows them read only; whether the order list shows
  progress.
- **2.9 Panel screens: work orders.** Issue, receive, QC in as few clicks as possible; printable
  work order slip. *Done when:* the operator issues and receives a work order in under a minute.
  Split on 1405/09/11, before building, into four tasks (accepted by the developer with the plan),
  because the task held seven pieces of work and the Persian messages of more than twenty codes:
  - **2.9 Issuing work.** Done 1405/09/11 (ADR 0003 points 13 to 22): the five steps at
    `/work-orders/new` («صدور کار» in the sidebar), the choices in the address, the jobs and the
    open work orders read by `…/contractors/{id}/jobs` and `…/open-work-orders`; a refusal goes back
    to its step with its reads loaded again; a started order's bags read only, its due date still
    saved. Decided on the plan (all eight proposals); the review not run (the developer's no). Left
    open: the owner has not seen it nor tried it on a real phone.
  - **2.9b The work order's page and receiving.** Done 1405/09/12 (ADR 0035 points 13 to 22):
    «تحویل و بررسی» in three steps (who, or the slip's number; which work order; three counts, each
    typed), the page that says what was recorded; the work order's page at `/work-orders/{id}` with
    its rows, and «اصلاح» on a standing check for the owner and the manager; a stale page shows the
    last delivery recorded; the reads `open-work`, `finished` and `isLate`. Decided on the plan (all
    nine proposals, «انجام بده»). Left open: the owner has not seen it nor tried it on a real phone;
    issuing and receiving by a person, timed (the walk took 17 seconds, 26 keys); a correction entered
    after later checks of the same work order may lose the rework mark of a few pieces (only a
    warning on a payment), because the right counts are the last row.
  - **2.9c Moving, cancelling and credits on the work order's page.** Done 1405/09/12 (ADR 0036 points
    17 to 24, ADR 0041 points 11 to 16, ADR 0035 point 20): «انتقال به دیگری» as one inset and «باطل
    کردن» with its reason, for every staff role; the credits listed under the pay for every role, with
    «جبران» for the owner and the manager; one form open at a time; the contractors' search by kind
    of work (`stageId`) and whether the order is closed (`isClosed`). Decided on the plan (all nine
    proposals, «اوکی شروع کن»); the review not run. Left open: the owner has not seen it nor tried it
    on a real phone; taking a credit back: 2.10.
  - **2.9d Printing the slip.** Done 1405/09/12 (ADR 0003 points 23 to 27): «چاپ برگه» on the page that
    says a work order was issued and on its own page, while pieces are out; an A5 through the browser's
    print dialog (`PrintSheet`), without the model's rate. Decided on the plan: no signed copy is kept
    and the workshop may never print one, so it is optional, never takes the focus and has no place to
    sign; the other proposals unanswered, so as written. Left open: the owner has not seen it; tried on
    no real printer; the phone and the logo on it (O.12b), if wanted.
- **2.10 Panel screens: contractor account.** Done 1405/09/13 (ADR 0039 points 19 to 30, ADR 0032 point 7);
  2.10b split from it on its plan («به نظرم به دو تا تسک تقسیمش کن»). The account's page with its
  balance, warnings and folded ledger; a payment, an advance or a deduction recorded after a summary;
  an entry taken back by the owner or the manager; the data table's totals row. Panel only. Decided on
  the plan (all ten proposals): a deduction names no work order; the amount starts empty with «همهٔ
  طلب»; the summary is a dialog. Left open: the owner has not seen it nor tried it on a real phone.
  - **2.10b Settling.** Done 1405/09/13 (ADR 0040 points 21 to 30); 2.10c split from it on its plan. The
    finished work orders ticked on the account's page, each named by what it sews (the model and the
    part added to the account's read), settled after a question; the settlements' card; the payment's
    form offered after a settlement when he is owed and no entry came meanwhile. Decided on the plan
    (all eight proposals, «انجام بده همش درسته»). Left open: the owner has not seen it nor tried it on a
    real phone.
  - **2.10c The settlement's receipt and the printed statement.** Done 1405/09/14 (ADR 0040 points 31 to
    38). «چاپ صورت‌حساب» beside the account's title (A4: from his last settlement, its balance brought
    forward, the oldest entry first) and «چاپ رسید» under each settlement (A5), one paper in the page at
    a time; panel only. Decided on the plan («بریم»); measured, one A4 holds about ten entries since the
    settlement, not the eighteen planned, and the developer kept the five columns and the Toman words
    («همه‌چیز مثل تصمیم»), a longer statement going on to a second page with its heads repeated. Left
    open: the developer's own look at the papers, after the commit at his word («بعدا نگاه میکنم کامیت
    کن»); the owner has not seen either paper; printed on no real printer; the logo (O.12b).
- **2.11 Contractor reports.** Owed per contractor, work not returned and overdue, reject and
  rework rate. *Done when:* each report matches hand-calculated test data. Split on 1405/09/15,
  before building, into two tasks (the plan's nine proposals accepted, «همه درسته شروع کن»), so
  each diff and each review stays small, as 2.8 and 2.8b did; the notes left by 2.7, 2.7b and 2.8
  are in ADR 0043.
  - **2.11 The reports' API.** Done 1405/09/15 (ADR 0043): `/panel/reports/contractors/balances`
    (the accounts not square, what the workshop owes and is owed apart, never netted),
    `…/work-out` (each work order with pieces out, the late ones first, its days late by the order
    progress's rule) and `…/quality` (good, rework and rejected over all time, the shares taken of
    the pieces finished, the worst first), for every staff role. Decided on the plan (all nine
    proposals); the review on sonnet. Left open: the owner has not seen it.
  - **2.11b Panel screens: the reports and the late work orders.** Done 1405/09/15 (ADR 0043 points 11
    to 19): «گزارش‌ها» with three tabs in the address, and every late work order in a card on the home
    page. Decided on the plan (all nine proposals); two more while building (a switched-off contractor
    marked, not greyed; a report drawn only from a read made on opening it); the review on sonnet.
    Left open: the owner has not seen the reports.
- **2.12 The production order as the workshop gives it.** Done 1405/10/03 (ADR 0080): an order is a model and
  a count, per size when the model has sizes; no fabric, no colour, and no due date or «دیرکرد» of its own,
  which a work order keeps. The orders already entered keep their totals, their lines of one size added
  together. Answered on the plan (accepted as written, «موافقم شروع کن»): a work order still says one number,
  not one per size; colours are deleted, not hidden (2.12c). Split there into three, each reviewed on its own.
  Left open: the owner has not seen it. Whole entry and report in docs/roadmap-done.md.
- **2.12b Giving work out from the order's page.** Done 1405/10/03 (ADR 0003 points 28 to 34): beside each
  outside part with pieces left, «دادن به کنتراتی» opens the steps of «صدور کار» with the job known, four of
  them, offering only those who do the part's kind of work, and comes back to the order; a part with no rate
  shows «نوشتن نرخ», and pieces typed and not saved are asked to be saved first, since the first work order
  freezes them. No API change. Accepted as written («شروع کن»). Left open: the owner has not seen it. Whole
  entry and report in docs/roadmap-done.md.
- **2.12c A model without fabrics and colours.** Done 1405/10/03 (ADR 0082): a new model is its name, its category
  and its sizes; its bags of each fabric, colour and size, their codes and the colour list are deleted, code and
  rows. The fabric list stays for the store's bags. The count's note names the sizes too, on the slip and in the
  contractors' app, and a model's history no longer tells of its old bags (the audit keeps them). Accepted as
  written («شروع کن»). Left open: the owner has not seen it. Whole entry and report in docs/roadmap-done.md.
- **2.12d Two browser tests red now and then.** Done 1405/10/04 (ADR 0031 point 2, ADR 0063 point 9): both causes
  found and made to happen. In the panel, the focus a step gives came some milliseconds after its drawing and could
  take itself back from a fast Tab, so the Enter after it issued nothing; it comes with the drawing now, on every
  page that gives one. The store's was the test alone, which scrolled before the page had gone to its top. Whole entry
  and report in docs/roadmap-done.md.
- **2.12e A step seen again for a moment after issuing.** Done 1405/10/04 (ADR 0003 point 21): after the issue
  button the next thing drawn is the page that says it was issued, no longer the count's step, empty, before it.
  Whole entry and report in docs/roadmap-done.md.

## Phase 3 — First release

Goal: the workshop really uses Phases 1–2.

Open questions: O.4, O.5, O.11. Settled 1405/09/16 and 1405/09/17: the server (O.6, ParsPack,
docs/server.md) and the panel's address, `panel.yalfan.ir`.

**Order changed 1405/09/17: 3.1, 3.2 and 3.3 come before 3.0**, and 3.0 is taken as soon as the
service line is active. Why: the line takes about 20 days to be activated (O.11), 3.0 cannot be
finished without it, and the other three do not need it. Go-live (3.5) still waits for 3.0.
For 3.1's plan: the API refuses to start outside Development and Testing without a real SMS
provider (`SmsOptions`, ADR 0012), so the plan must say how the stack runs in Production on the
server before 3.0, without weakening that refusal.

**Changed again 1405/09/17, when 3.1 was planned (ADR 0008 points 1 to 3): 3.1, 3.0, 3.1b, 3.1c,
then 3.2 and 3.3.** 3.0 no longer waits for the line: the adapter is built against a mock of the
provider's API, and at the end the developer gives the API key and a real send is tested
(«میتونیم با Mock درست کنیم … در نهایت یه api از من میگیری»). So the refusal above stays as it
is: 3.1 needs no SMS change, and only 3.1c runs Production, by then with 3.0's adapter.
**Until the developer says real data goes on the server, it holds test data only** (**ended 1405/10/04** for what is entered
from the release that brings the store on: kept, never wiped, the backups pulled here after a day of entering content;
ADR 0062 point 23. The unattended copy, 3.3c, still comes before the workshop's work orders and money go on) («فعلا هیچ داده
واقعی روی سرور نمیبریم»): it is wiped and redeployed freely, and no step waits for a backup. Why:
anything put there now is a trial and is entered again. 3.3 must be finished before real data goes
on, on the day the developer names.

- **3.0 SMS provider.** Done 1405/09/17 (ADR 0044; report in docs/roadmap-done.md): the
  Kavenegar adapter against a stand-in for its API, the words in the application with «لغو11»
  last and one SMS each, every send recorded in `sent_sms` without its text, a code not sent
  answered as one sent, the key kept out of the logs. Moved to 10.1: the delivery status and the
  on/off switches (who may turn them is asked there).
  - **3.0b The real send.** Done 1405/09/27 (ADR 0044 point 17; report in docs/roadmap-done.md):
    a real login code reached the developer's phone from his machine, on the service line
    9982000226; Kavenegar refused the code while it named the panel's site (420, links not
    allowed), so no message names a site while `Sms:Links` is off (`SMS_LINKS` on the server), the
    default. **On the server since 1405/10/02**, with the panel's release (`679bf371741f`): the key
    copied unseen from this machine's user-secrets into the server's `.env` at the developer's word
    («کلید رو هم که بهت دادم»; docs/server.md, part 2), `SMS_PROVIDER=Kavenegar`, the line,
    `SMS_LOG_UNTIL` emptied, `SMS_LINKS=true`; the first real code on `panel.yalfan.ir` accepted
    and delivered (`sent_sms`), and the developer logged in with a real code («وارد شدم و اوکی همه چی»). Planned before it, kept for the record: the release, then the key typed into the server's `.env` by the developer,
    `SMS_PROVIDER=Kavenegar`, `KAVENEGAR_SENDER`, `SMS_LOG_UNTIL` emptied (docs/server.md, part 2),
    a real code on `panel.yalfan.ir` and one on `app.yalfan.ir`; the log stopgap ends 2027-01-07
    (1405/10/17), so that release comes before it. **Kavenegar allows the links, 1405/10/01** (the
    developer: «قرار دادن لینک توی پیام هامون هم اوکی شده»): `SMS_LINKS=true` in the server's `.env`
    with that release, no code (ADR 0044 point 17). Still open: what the phone offers with «لغو11»
    after the site's line, seen on the first real code with it; a contractor's code on `app.yalfan.ir`
    from the server; the key limited to the server's IP in Kavenegar's panel, now that the server
    sends (it passed through a chat; the developer's step); whether replying `11` stops the codes (not tried).
- **3.1 Production images.** Split on 1405/09/17, before building, into three tasks (ADR 0008
  point 1), so each diff and each review stays small and the inactive domain (`yalfan.ir` had no
  name servers yet) holds back only the last one.
  - **3.1 The API behind the proxy.** Done 1405/09/17 (ADR 0008): the `migrate` command, two
    database roles (`yalfan_app` granted by a migration; every integration test runs as it), the API
    refusing to start as an owner or a member of one, with migrations on start, without a proxy network or with
    `AllowedHosts: *` outside Development; forwarded headers only from the proxy; five codes and ten
    tries per IP in ten minutes (the developer's numbers), 429 `request.too_many`; a wrong code
    logged with the IP. Left open: the `migrate` command itself runs first in 3.1b's stack.
  - **3.1b Images and the stack.** Done 1405/09/17 (ADR 0008 points 16 to 23; report in
    docs/roadmap-done.md): three images tagged with the commit and one shipped file,
    `deploy/compose.yml` and its `.env.example`, the Caddyfile with the security headers, and
    `scripts/stack-check.ps1`, run by `check.ps1` and by CI's `stack` job from the shipped file.
    Moved to 3.1c: copying the file to the server and starting it there.
  - **3.1c On the server.** Done 1405/09/18 (ADR 0008 points 24 to 31, ADR 0044 point 16; report in
    docs/roadmap-done.md): `panel.yalfan.ir` runs from `/opt/yalfan` with a Let's Encrypt
    certificate, deployed by `scripts/deploy.ps1` and checked by `scripts/stack-check.ps1 -Server
    yalfan`; login codes go to the API's log there until 2027-01-07 (Kavenegar's key, 3.0b).
    Still open: a copy of `IBAN_ENCRYPTION_KEY` off the server before real data goes on; the DNS
    TTL raised to an hour once the server is settled (docs/server.md).
  - **3.1d Ship only the layers the server lacks.** Done 1405/09/18 (ADR 0008 points 32 to 39;
    report in docs/roadmap-done.md): the server lends the blobs of the release it runs and only the
    rest travel (4 MB for a change to the API, where the whole file is 281 MiB); it rebuilds the
    whole file and checks every blob against its SHA-256 before `docker load`; `-Full` sends the
    whole file; a rollback no longer builds today's tree under an old tag.
- **3.2 Server setup.** Done 1405/09/18 (ADR 0008 points 40 to 44; report in
  docs/roadmap-done.md): docs/server.md is a runbook of fifteen numbered steps, each with a check;
  the server's `.env` made by `deploy/new-env.sh` (the stack check proves it every push); the
  server check reads the machine's own setup; root's key and password removed. No snapshot, by
  the developer's choice (cost), asked again after go-live. Still open: the steps have not been
  run from nothing (first on the next server); the DNS TTL raised to an hour once the server is
  settled.
- **3.3 Backups.** Split on 1405/09/18, before building, into three tasks (ADR 0045), so each diff
  and each review stays small: taking the backup, giving it back, and copying it off the server
  unattended. All three must be finished before real data goes on the server (decided
  1405/09/17, above). The backups are encrypted with a key whose private half only the developer
  holds (his choice, 1405/09/18): copies go to his machine, later the office laptop and a flash
  drive, and a lost flash drive must not give away sixty people's names, numbers and pay.
  - **3.3 The nightly backup on the server.** Done 1405/09/18 (ADR 0045; report in
    docs/roadmap-done.md): the `backup` service from the database image, encrypted for the
    developer's key (fingerprint in `deploy/db/backup-key.fingerprint`), fourteen kept with their
    manifests; the systemd timer at 03:00, installed on the server; `scripts/backup-pull.ps1`
    (`-Verify` opened the server's backup with the developer's key); five backup checks in the
    stack check and five in the server check. Still open: the first 03:00 run, seen by the next
    server check; the copy is by hand until 3.3c.
  - **3.3b The restore.** Done 1405/09/19 (ADR 0045 points 24 to 37; report in
    docs/roadmap-done.md): `scripts/restore.ps1` into an empty database only, here (a throwaway
    stack, the IBAN key typed unseen) or on the server (`-Backup` named), decrypted here and
    streamed to the stack's `restore` service without touching a file, checked against the
    manifest, restored in one transaction, migrated, and proven by the API's `check-ibans` before
    the server's stack starts; the round trip in the stack check. The developer restored a copy
    pulled off the server here in 81.7 s (the restore itself 1.4 s), 3 of 3 IBANs read; the server's
    own restore took 50.5 s, then 36 of 36 server checks. Still open: the IBAN key's copy in the
    password manager, confirmed by the developer (the restore took the key from the server).
  - **3.3c The copy off the server, unattended.** A key allowed only to read the backups (a forced
    command on the server), a daily scheduled pull on the office laptop (O.4) or the developer's
    machine, and the flash drive routine of docs/ARCHITECTURE.md 13. Which machine is asked then.
    *Done when:* a day's backup reaches the pulling machine with nobody touching it.
    **Postponed 1405/09/19, by the developer, until real data is about to go on the server, and
    then built on the workshop's computer** («هر بار رفتیم روی داده های واقعی اونوقت میتونیم که بک
    اپ های شبانه رو راه اندازی کنیم … وقتت رو تلف نکن»). Why: the server holds test data only, so
    an unattended copy protects nothing yet, and set up now on the developer's machine it would be
    done again on the workshop's computer. It still comes before real data goes on (3.3, above).
    A plan was drafted that day, kept here so it is not drawn again: a pull key without a
    passphrase, held on the server by `restrict,command=` to a root-owned script that only lists
    finished backups, sends one by its exact name, and logs a confirmed copy (sftp read-only was
    left out: it reads every file yalfan can, `.env` included); `backup-pull.ps1` speaking only
    that script; Windows Task Scheduler daily with `StartWhenAvailable`; the server check failing
    when no copy was confirmed for 48 hours; the flash drive as its own task beside it.
- **3.4 Opening balances.** ~~Screen and import for each contractor's balance and work still out,
  dated on go-live day.~~ **Dropped 1405/09/19 by the developer, before planning: no opening
  balances and no program to bring the paper over** («هیچ برنامه ای نمینویسیم که وقت مون رو بگیره
  که الکی بریم یه دفه ای روی سیستم»). The system starts gradually: new work goes into it, old work
  stays on paper until it is done («کار های جدید رو بدیم روی سیستم و قبلی ها همینجور روی کاغذ
  باشند … بعد از چند ماه همه به سیستم ملحق میشن»). A contractor's paper account is not always
  settled to zero: the workshop works out his balance from before the system and adds it to what the
  system shows by hand, outside the system («مانده قبل از سیستم براش مشخص میکنیم و با این مانده در
  سیستم خودمون جمع میکنیم»). Why: no day on which every balance and every piece out must be typed
  and agree with the paper to the Rial, no code for a one-off, and the operator starts with a few
  rows. The cost: for some months the system's balance of a contractor is not his whole balance.
  The working rules, proposed by the assistant the same day and not objected to (confirmed with the
  operator's training, 3.5): (1) **the line is the production order**: an order begun on paper
  finishes on paper, all its stages; a new order lives in the system from its first work order,
  because the system follows an order's pieces from stage to stage, and half an order there would
  show wrong progress and pay; (2) **money follows the same line**: anything tied to an order on
  paper (its pay, a deduction for its pieces) stays on paper; everything else new (work, advances,
  payments, deductions) goes into the system from the first day, so the operator asks one question,
  «این مال سفارش قدیمی است؟». Consequences: while a contractor's paper is open, the contractors'
  reports (2.11), his statement and a settlement show only the system's part. Phase 10's app shows
  the system's part too, with no word about the paper (decided the same day, under Phase 10).
  **1405/10/05:** asked in 3.5b's plan whether the how-to should say these rules, the developer answered «با سفارش های
  قدیمی کاری نداریم تماااام»: it says nothing of the old orders, and they are not raised again.
- **3.5 Go-live.** Real models, contractors and rates entered; operator trained; a short Persian
  how-to. *Done when:* one full week of real work orders is in the system and paper is kept only
  as a safety copy. **Changed 1405/09/19 with 3.4:** the week's work orders are those of new
  production orders; the old orders finish on paper, which is kept for them until they are done.
  **Added 1405/10/04:** the how-to is written as text in the repository, one short piece per job («افزودن
  مدل», «دادن کار»), with the buttons' own words, because the panel's assistant (3.11) answers from it.
  **Built apart 1405/10/05**, as 3.5b and 3.5c.
  **Open point added 1405/09/21 (3.8, ADR 0058 point 7):** a .NET security fix reaches the server
  only with a deploy of an image built after it (`build-images.ps1 -Save` pulls the base images
  fresh). While the system is built, deploys come every few days; after the go-live they may not
  come for months. Before the go-live, decide a routine (for example a deploy each month after
  Microsoft's monthly fixes, the second Tuesday) and how the same commit is built again on a newer
  base image, since an image's tag is its commit.
  **Decided 1405/09/23** (the assistant's proposal, approved by the developer: «انجام بده»):
  (1) **once a month**, in the week after the second Tuesday of the Gregorian month, the server's
  release is built again on fresh base images and deployed, because Microsoft ships .NET's fixes
  that day; a month with an ordinary deploy counts, since every build for the server pulls its bases
  fresh; a critical flaw in anything the images run does not wait for the month. (2) **A commit
  built again is tagged with the commit and the build's date** (`<commit>-<yyyymmdd>`), because
  `deploy.ps1` sends nothing when the server already holds the tag, so under its old tag a fresh
  image would never reach it; the tag still says exactly which code runs, and rolling back still
  names the previous tag. (3) **A monthly reminder in the developer's phone calendar starts it**
  (his step), **and the server check says `WARN` when the image running there was built more than
  40 days ago**, because he works alone and a routine kept in memory is forgotten after the go-live;
  the warning is seen only when the check is run, hence the calendar. Built in 3.9 (done 1405/09/23).
- **3.5b The how-to, the day's work.** Done 1405/10/05 (ADR 0091): «راهنما», last in the panel's menu, for every staff role:
  fourteen jobs (orders, contractors' work, their accounts), each a short piece with its steps, what to do when it went
  wrong and a link to the page itself; found by a question as people say it. A button's name is read from the screens'
  own words, so it cannot grow old; a task that changes a screen's steps changes its piece. Whole entry and report in
  docs/roadmap-done.md.
- **3.5c The how-to, the rest.** Split from 3.5b in its plan (1405/10/05), because the developer reads every word and the
  day's work was wanted first: a new model with its parts and rates, a rate changed; a contractor and his IBAN; the
  store (a model shown, its bags' photos, price, size, prints, Arabic and English names, the first page's photos); and, for
  the owner alone, users, a lost phone and the SMS. Before the go-live, and the store's part before the workshop fills the
  store. *Done when:* each of these jobs has its piece, done step by step in the running panel, and the owner's are seen by
  an owner alone.
  **Set aside 1405/10/06 by the developer**, when the store's part was planned (ten pieces): «کسی که با این پنل کار میکنن در
  نهایی دو سه نفرن و بعد از مدتی همه چی رو یاد میگیرن», so not if it takes much work. What the how-to is for, in his words, is
  learning, since a professional chat bot is wanted («میخایم که یه چت بات حرفه ای بذاریم»); the fourteen pieces of 3.5b, with
  their twenty questions, are enough to build and try 3.11 on. Those stay and are kept true, with the storeroom's three, written
  before he said it (6.2b), and 3.11's two (a new model with its rates, a new contractor).
  **Changed 1405/10/07 by the developer**: «همیشه راهنما رو بروز رسانی کن که هیچ موقع عقب نمونه از برنامه». A task that brings a new
  screen brings its piece (docs/design/UI.md), and «بانک و صندوق» got its three in 7.1c. What this entry still names has none and
  is his to ask for.
- **3.6 First-week fixes.** Whatever the operator trips over. *Done when:* the operator's list is
  empty.
- **3.7 Usability session (added 1405/09/04).** The operator gets a real task with no help and
  is watched in silence; every hesitation is noted. Repeated after each later go-live. Why: a
  few short sessions like this find most of what no code review can. *Done when:* the notes are
  turned into tasks or into changes to `docs/design/UI.md`.
- **3.8 A package with a known flaw.** Done 1405/09/21 (ADR 0058; report in docs/roadmap-done.md):
  `Microsoft.Bcl.Cryptography` pinned to 10.0.16 in `Yalfan.Infrastructure`, beneath the login's
  token library; the flaw reaches the API through the runtime, and the image shipped last runs the
  fixed runtime, 10.0.16; `check.ps1` marks a build with NuGet audit warnings `WARN`. 3.8b split
  from it on its plan. Nothing open: since 1405/09/23 the server check names the runtime the server
  runs (3.9), that day ASP.NET Core 10.0.16; the routine for .NET fixes after the go-live is 3.9's.
- **3.8b The development tools' known flaws.** Done 1405/09/22 (ADR 0059; report in
  docs/roadmap-done.md): ESLint 10.16.0 and typescript-eslint 8.74.0 (the nine moderate ones),
  `cross-spawn` 7.1.1 in the lock alone (the critical one), each published more than two weeks
  before; the lint's printed config and both apps' build output unchanged; `check.ps1` has a step
  `web audit`, `WARN` for any finding or an answer it cannot read. 3.8c split from it. Nothing open:
  3.8c took `minimatch`'s low flaw out on 1405/09/24.
- **3.8c `minimatch`'s low flaw.** Done 1405/09/24 (ADR 0059 point 1; report in docs/roadmap-done.md):
  `minimatch` 11.0.10 in all three places beneath ESLint and typescript-eslint, the lock alone,
  taken once its two weeks had passed; `npm audit` in `web` lists nothing and `web audit` is `PASS`.
  Nothing open.
- **3.8d `vite`'s critical flaw.** Done 1405/10/03 (ADR 0059 point 1): `vite` 8.3.5 to 8.3.8, the lock alone,
  the patch line's fix rather than 8.4; both apps' build output identical; `web audit` `PASS`. Nothing open.
  Whole entry and report in docs/roadmap-done.md.
- **3.8e `minimatch`'s moderate flaw.** Found 1405/10/09 by `web audit` (GHSA-p9q2-3w37-w9wr, slow on a pattern made to be slow): beneath ESLint alone, so nothing
  of it reaches a visitor. Taken as ADR 0059 has it, the lock alone, once its fix is two weeks old.
- **3.9 The monthly rebuild.** Done 1405/09/23 (ADR 0008 points 45 to 50; report in
  docs/roadmap-done.md): `deploy.ps1 -Rebuild` builds the commit checked out again on fresh base
  images under `<commit>-<yyyymmdd>` and ships only what changed; a dated tag is read as its commit
  and built only on its own day; each image carries the time it was built, and the server check
  names the release, its ASP.NET Core runtime and its images' age, `WARN` past 40 days. The server
  runs `e09c6c4c4e25-20261214` on 10.0.16. Still open: the monthly reminder in the developer's phone
  calendar (his step).
- **3.9b Old releases' images and the disk.** Done 1405/09/24 (ADR 0008 points 51 to 56; report in
  docs/roadmap-done.md): a deploy that passed adds its tag to `/opt/yalfan/releases` and removes the
  images of every release but its last three, so a rollback reaches the two before the running one;
  the server check reads the disk, `WARN` past 80%, and the releases held. Found on the server: Git's
  ssh cut a command past about 8191 characters without a word, so every script run on the server
  now travels on ssh's input (point 56). The server runs `ddaecbfe84e8-20261214`, holds three
  releases' images, its disk 12% used. Nothing open.
- **3.9c The server check locks out its own machine.** Done 1405/10/03 (ADR 0008 points 57 to 60): on the
  server the burst of wrong codes is sent from inside, under a made-up address new at every run, so the
  check shuts nobody out and runs again at once; from the machine that runs it goes one wrong code, which
  must not be refused and must be logged with its own address. Nothing open. Whole entry and report in
  docs/roadmap-done.md.
- **3.9d CI's stack check misreads the images' time.** Done 1405/10/03 (ADR 0008 point 47): the check read each
  image's label through `ConvertFrom-Json`, which in PowerShell 7, CI's, turns the time into a `DateTime`; it now
  asks Docker for the label itself, the same in both PowerShells, and names an image without one. CI green
  after the push, its `stack` job 96 of 96. Nothing open. Whole entry and report in docs/roadmap-done.md.
- **3.9e A ledger test red now and then.** Done 1405/10/03 (ADR 0039 point 13): taking an entry back asks whether
  it is reversed before it asks the account's revision, so a stale page is always told `ledger.account_changed`
  and loads the account again; a test lands the other save before each command of the request in turn. Nothing
  open. Whole entry and report in docs/roadmap-done.md.
- **3.9f An audit test red now and then.** Done 1405/10/03 (ADR 0011, "Logging is Serilog"): the tests' many hosts
  shared one logger, and a host starting just as another stopped was left without one, so its requests had no
  trace id; each host has its own now, and a test closes the shared one at that moment. The server, with its one
  host, never met it. Nothing open; whether 11.5b's one red .NET test, whose name was not kept, was this one stays
  unknown. Whole entry and report in docs/roadmap-done.md.
- **3.10 The developer's personal site behind Yalfan's proxy.** Done 1405/10/03 (ADR 0078): the site's names in
  `PERSONAL_HOSTS`, handed by Caddy to that project's one gateway on an internal, isolated network of the two;
  Yalfan's API and store called by names no other project has, since a login reached a neighbour's `api` while
  Yalfan's was down. On the server with 3.10b. Whole entry and report in docs/roadmap-done.md.
- **3.10b The personal site on the server.** Done 1405/10/03: `mahdiazghandi.ir` opens from the server through
  Yalfan's proxy, the three other names lead to it. The branch `release/personal-site` stays as long as the server
  keeps the release `51bf67484e27` (its last three), since a rollback to it reads its compose from that commit.
  Whole entry and report in docs/roadmap-done.md.
- **3.10c One deploy at a time.** Done 1405/10/04 (ADR 0086), Yalfan's half: what changes the server holds its
  turn, a lock in the home of the user both projects deploy as; a second deploy is refused with the first's name,
  before its upload and after, and a log there says who deployed what. On the server with the next release. **Still
  open:** the personal site's half, built in its own repository the same day (said by its session), counts only once
  a release with it runs on the server; until then the two sessions tell each other first, as before. Whole entry and report in
  docs/roadmap-done.md.
- **3.11 The panel's assistant: how do I do this?** Built 1405/10/06 (ADR 0092), off until 3.11c: «بپرس» under the how-to's
  search box sends a question the search did not answer to a model, which chooses the piece and says why in a sentence; the
  steps are always the how-to's own. The whole how-to goes with each question (about 6,000 tokens, not the 20,000 taken here
  before), so no RAG. Two new pieces with it, a new model with its rates and a new contractor. Whole entry and report in
  docs/roadmap-done.md.
- **3.11c The assistant's service.** Split from 3.11 on 1405/10/06, when the developer had it built before the services were
  tried and took the accounts and the credit on himself («من بعدا میرم و ثبت نام میکنم و شارژ خریداری میکنم»). His: an account at
  ParsinX and at Hibana, a little credit (ParsinX's least is 10,000 Toman), a key at each with a ceiling of 100,000 Toman a month
  on it, never sent in a chat; and ParsinX asked whether its models run in Iran and answer with the world cut off. Then
  `./scripts/assistant-trial.ps1 -Service parsinx`, and `-Service hibana`, from a PowerShell window (it asks for the key unseen);
  the answers in `artifacts/assistant/` are read together, the service and the model chosen (ADR 0092 points 19 to 21), and the
  key put on the server with a release (docs/server.md, part 2). *Done when:* the trial's questions get the right steps, one whose
  answer is not in the how-to gets «نمی‌دانم», and the operator asks it on the server.
- **3.11b The panel's assistant: questions about the numbers.** «این ماه چقدر به پیمانکارها بدهکاریم؟», after 3.11c; the
  store's (11.8) does not wait for it. The model calls the panel's own read-only reports (tool calling), because a number
  about money comes from the ledger and never from a model; with the rights of the user who asks, and nothing it can
  change. To settle first, with the owner: whether contractors' names and amounts may go to the service at all. *Done
  when:* its answers match the reports' pages, and it gives a user nothing that user cannot open.

## Phase 4 — Attendance, live

Goal: the owner sees on his phone who is in the workshop right now and who came late.

Open questions: O.7, O.8; fingerprint or face; one door or more; a wall screen or phone only.
Partly answered 1405/09/08 (Q.5): each worker may take a number of days of leave (the number,
and whether it is per month or per year, not given yet); each minute late takes three minutes
off the pay; the pay comes out of the system by itself from attendance and these rules.

- **4.0 Device spike.** Pick candidate devices available in Iran, test the push protocol against
  a throwaway endpoint, write ADR 0007 with the chosen model and the fallback. **No device is
  bought before this.** *Done when:* a real punch from a real or borrowed device reaches a local
  endpoint, or the fallback agent is chosen with reasons.
- **4.1 Device ingest.** Device registration and secret, `/device/*` endpoint, raw `Punch` stored
  idempotently, device heartbeat. *Done when:* replaying the same punches creates no duplicates.
- **4.2 Shifts and rules.** Shift hours, grace period, working days, holidays. *Done when:* the
  rules can express the workshop's real week.
- **4.3 Attendance day.** In, out, late, early leave, overtime, absent, calculated from punches
  and rules; recalculated when a late punch arrives. *Done when:* tests cover missing out-punch,
  double punch, punch after midnight, offline batch arriving late.
- **4.4 Corrections and leave.** Manual correction on top of raw punches, leave requests, all
  audited. *Done when:* a correction never changes a raw punch.
- **4.5 Live board.** SignalR hub and panel page: who is in, who is late, count inside, last time
  the device was heard. *Done when:* a punch changes the board on another screen within seconds.
- **4.6 Attendance reports.** Daily and monthly per worker, lateness ranking. *Done when:* the
  monthly sheet matches hand-calculated test data.
- **4.7 Install on site.** Device on the wall, workers enrolled, a week of side-by-side checking.
  *Done when:* a week of device data matches what really happened.

## Phase 5 — Payroll for in-house workers

Goal: month-end pay for the 20 workers comes out of the system.

Open questions: insurance and legal deductions in or out; pay period (monthly or weekly); loans
to workers paid back from their account (Q.15). O.9 is answered: in-house workers are paid a day
wage (1405/09/02).

- **5.1 Pay setup.** Per worker: fixed salary, hourly, piecework or mixed; overtime and lateness
  factors, with history. *Done when:* the terms valid on any date can be queried.
  Answered 1405/09/02: in-house workers are paid **a day wage**, so the terms are each worker's
  day wage with a start date, kept like the piece rates (ADR 0021: entries, never overwritten);
  piecework is for contractors only. Whether a day wage ever comes with a piece bonus is asked
  before Phase 5.
- **5.2 In-house work records.** Work orders for in-house workers or teams using the Phase 2
  model. *Done when:* an in-house stage is recorded with the same screens as a contractor's.
  **Not planned for now** (1405/09/08): in-house workers get no work orders and are paid a day
  wage from attendance; the developer says when this changes.
- **5.3 Advances.** Advance against pay, posted to the worker's ledger. *Done when:* advances
  reduce the next payslip.
- **5.4 Payslip calculation.** Period, attendance, piecework, overtime, deductions, advances.
  *Done when:* five hand-calculated workers match to the last Rial.
- **5.5 Pay and close.** Approve, pay, post to the ledger, lock the period. *Done when:* a locked
  period can only be corrected in the next one.
- **5.6 Panel screens.** Payroll run, payslip print, worker statement. *Done when:* a month's
  payroll is run end to end by the operator.

## Phase 6 — Stock and materials

Goal: fabric, zips and fittings are followed from purchase to finished bag.

**6.3 to 6.8 go to the project's end, after the other phases** (1405/10/05, read from the developer's wish on the plan of 6.2; on 1405/10/06
he said himself that nothing more is done on the storeroom for now, in the status above).

Open questions: O.10; units (metre, piece, roll); do contractors receive raw material or cut
pieces; how waste is judged.
**Asked 1405/09/24, then the phase set aside the same day by the developer; asked again when it
is taken up:** (1) what a contractor receives besides the cut
pieces, since Q.4 says «cut pieces and the hardware» but ADR 0033 puts the hardware and its fitting
inside the workshop; (2) each material's unit, bought and used, and whether the two differ (a roll
bought, metres used); (3) whether a contractor's shortfall of what he was given is taken from his
account; (4) whether cutting has an expected yield (bags per roll or per metre) to judge its waste;
(5) whether a size changes the quantities of the recipe (ADR 0016). O.10, the owner's list and
count, is needed only by 6.8. Warehouses (6.2), suppliers and how they are paid (6.3) and where
finished bags go (6.6) are asked in their tasks' plans.
**Taken up again 1405/10/04** at the developer's word («اره انجام بده»), the release of 11.2d left for later. The five above were
given to him in plain words to ask the workshop, not answered yet, (4) and (5) as one question, with two more: which hurts most
today, a material that runs out in the middle of work, not knowing what each contractor still holds, or not knowing what a bag
takes, because the answer says which tasks come first and how small the first step can be; and who decides the cloth and colour of
an order, and when, because an order names neither (6.4). Asked for with them: photos of two or three recent purchase invoices,
which show the real units better than memory does.
**Answered 1405/10/05 by the developer:**
- **What hurts most:** nothing in particular that he knows of. What runs out and what a bag takes, the two together, would be
  «خیلی خوب»; what each contractor holds is known already and is not needed («ب مشخصه و نیازی بهش نیست»).
- **What a contractor receives:** the cut cloth and nothing else, so the hardware and its fitting are the workshop's, as ADR 0033
  says, and Q.4's «and the hardware» no longer holds.
- **A contractor's shortfall** is taken from his account: a deduction typed there, built in 2.6.
- **What is used:** cloth, lining, zip, zip slider, hardware of many kinds, the label, thread, needles and more, bought in cash and
  by cheque. The units are not said yet: the invoices' photos are to come (never committed, the repository is public).
- **The cloth and its colour:** the manager says which cloths are laid out for cutting; the colour is chosen by those who cut,
  whenever they like, and matters little («خیلی مهم نیست رنگ»).
- **Not clear yet:** whether the bags a metre gives are known before cutting (his «اره» may answer that), and whether a larger size
  is counted as taking more; asked in 6.4's plan.

**The shape proposed from them, approved the same day with one change** («اره توی همین سشن شروعشون کن»): he doubts that stock can
come down by itself for thread, needles, lining, cloth «و خیلی چیزهای دیگه», and that the whole of it is right. So 6.1 and 6.2 come
first and must be useful alone: a purchase raises, a count puts right. Whether anything is taken off by itself (6.4) is **asked again
after them**, since the two may be enough; if it is, only for a material counted per bag (a zip slider, a label, hardware) whose
number the workshop types. The shape as it was proposed: 6.1, then 6.2, then 6.4, whose recipe is per model with no colour, shows
what an order needs and what is short before the cutting, and takes the materials out of stock by itself from the two counts
already typed on an order, the cloth and lining by the pieces cut and the rest by the bags ready (ADR 0042), because then
nobody types what was used; then 6.7, the count that puts right what such a reckoning misses. Cloth as one number in metres,
whatever its kind, to begin with, because no order says which cloth it is cut from. Thread and needles with no recipe, only
bought and counted, because nobody measures them per bag. 6.3's suppliers and debts beside Phase 7's cheques; 6.6 before Phase
8, which sells from it.

- **6.1 Materials and units.** Done 1405/10/05 (ADR 0004), with no category. Open: the six units are to be put right by the
  photos of the purchase invoices the developer sends.
- **6.2 Stock ledger.** Done 1405/10/05 (ADR 0004 points 13 to 28): what was bought and counted of each material, and what there is
  of it, the API alone; its screens are 6.2b.
- **6.2b The stock's screens.** Done 1405/10/06 (ADR 0004 points 17 and 29 to 37). Left open: the first count of the storeroom is one
  material's page after another, since one sheet for many is 6.7.
- **6.3 Suppliers and purchases.** Purchase receipt raises stock and posts the debt to the
  supplier's ledger with a cost snapshot. *Done when:* one purchase moves stock and money together
  or not at all.
- **6.4 Recipes (BOM).** Materials per product and per colour. *Done when:* the material need of
  a production order is calculated. An order names no colour or fabric since 2.12 (ADR 0080), and a model
  none since 2.12c (ADR 0082), so where the colour of a material comes from is asked in its plan.
- **6.5 Issue to contractors.** ~~A contractor is a warehouse; material handed over with a work
  order, returned, or written off as waste.~~ **Dropped 1405/10/05 by the developer:** a contractor is handed the cut
  cloth alone, counted already as his work order's pieces, and what he holds is known.
- **6.6 Finished goods.** Accepted final-stage pieces enter finished stock per SKU. *Done when:*
  finished stock equals accepted minus sold in tests. A SKU was a fabric × colour × size, which is
  gone (ADR 0080, ADR 0082): the proposal for its plan is to count by the store's bag (made by its photos,
  ADR 0070) and its size, typed when the pieces are ready.
- **6.7 Stock count.** Count sheet, differences posted as adjustments. *Done when:* a count
  corrects on-hand and leaves an audit trail.
- **6.8 Panel screens and reports.** Stock on hand, low stock, material flow, waste per
  contractor (the last one gone with 6.5). *Done when:* the opening stock (O.10) is entered and matches the count.

## Phase 7 — Cash, cheques, expenses

Goal: every Rial in or out sits in a named account.

**Taken up 1405/10/06**, beside 3.11, chosen by the assistant at the developer's word (the next task that does not touch 3.11's files):
Phases 4 and 5 wait for the device, Phase 6 is set aside, and the cheques, the expenses and the sales all name an account, so
the accounts come first. **Answered the same day:** which account the contractors are paid from he does not know, and it is taken as
the workshop's own, apart from his brother's («تو فرض کن جداست»), **an assumption to be asked of the owner before the accounts are
filled**; **asked again at the plan of 7.1b, he answered that they are paid from an account apart («از حساب جدا»)**; there is cash in
the workshop too; only the owner and the manager see what is in an account; what was in it on its
first day is written once, as it is added (ADR 0093).

- **7.1 Cash and bank accounts.** Done 1405/10/06, the API alone (ADR 0093): what is in each is its rows added up, transfers
  between them, a mistake taken back. Its screens are 7.1b, the contractors' payments 7.1c. On the server with the next release. Whole
  entry and report in docs/roadmap-done.md.
- **7.1b The accounts' screens.** Done 1405/10/06 (ADR 0093 points 16 to 24): «بانک و صندوق» for the owner and the manager. On the
  server with the next release. Whole entry and report in docs/roadmap-done.md. What its review found and left open is 7.1e.
- **7.1c Every payment names its account.** Done 1405/10/07 (ADR 0093 points 25 to 31): an advance or a payment names the bank account it
  left and is a row of it, taken back with it. On the server with the next release, **after which the first thing the owner or the
  manager does is add the workshop's bank account**, or no payment can be recorded. Whole entry and report in docs/roadmap-done.md.
- **7.1d The rows read from the bank.** Added 1405/10/07 at the developer's word: «این ورودی پول رو از بانک میگیره یا باید براش دستی ست
  کنیم؟؟؟ اگه از بانک بگیره خیلی بهتره وگرنه خیلی فایده نداره». The accounts of 7.1 are typed today. Two ways, neither settled: **an
  intermediary's API**, reading by itself (Finnotech documents one: a statement of up to 31 days, each row with its amount, balance and
  description, naming Mellat, Saderat, Keshavarzi, Karafarin and Ayandeh, «فقط به کسب‌وکارها»; no price, no full list of banks and no
  terms on its pages, read 1405/10/07); or **a statement's file** from the bank's site, once a week, if the bank gives Excel or CSV, which
  no page read confirms. Either way the bank does not say what a payment was for, so a row that looks like a contractor's payment is
  offered as one and a person says yes. Reading alone, no money moved, so none of Phase 15's risks; it takes the statement's half of 15.7.
  **Proposed before 7.2**, because every screen built on typing meanwhile would change with it. **Asked of him 1405/10/07**: which bank
  the contractors are paid from (Q.11), whether that account is a person's or a registered company's, and whether its site gives the
  statement as Excel. **Answered the same day:** a person's account, no registered company; the bank and the Excel he does not know,
  so both are to be asked of the owner, and it waits for them. What the first answer leaves: the intermediary's API is less likely, since
  Finnotech's page offers it to businesses only (whether a person with a trade licence counts as one is not known), so the statement's
  file is the likelier way. *Done when:* settled in its plan.
- **7.1e Old figures never shown as today's.** Done 1405/10/07 (ADR 0094): with the line down, the panel and the contractors' app say so in
  the place of the numbers of an earlier visit, also when the browser itself knows it is offline, and read again when the line is back. On
  the server with the next release. Whole entry and report in docs/roadmap-done.md.
- **7.2 Cheques.** Received and issued, due date, status changes, bounced cheque reopens the debt.
  *Done when:* every status change posts the right ledger entries, proven by tests.
- **7.3 What the money goes on.** Done 1405/10/08 (ADR 0096): money that goes out of an account names its category with one press, words only
  for «متفرقه»; the list is the owner's and the manager's to keep, a tab of «بانک و صندوق». The account's row is the expense, so nothing is
  typed twice. On the server with the next release. Whole entry and report in docs/roadmap-done.md.
- **7.3b What each month cost.** Done 1405/10/08 (ADR 0096 points 12 to 20): «خرج هر ماه», a tab of «بانک و صندوق»: what a Jalali month's money
  went on, beside the month before it, the contractors' payments a line of their own, what the owner took apart from the sum. Read only, no
  migration. On the server with the next release. Whole entry and report in docs/roadmap-done.md.
- **7.3c The expenses that come again.** Done 1405/10/08 (ADR 0096 points 21 to 29): a category that comes every month has its day, typed under
  its name in «دسته‌های خرج»; from that day on, until it is recorded, the dashboard says so to the owner and the manager, and so does the month
  in «خرج هر ماه». Nothing is recorded by itself, and no SMS until 7.4. After the release the workshop writes its days itself: none is on
  beforehand. On the server with the next release. Whole entry and report in docs/roadmap-done.md.
- **7.4 Reminders.** Daily job: cheques due soon, debts overdue. *Done when:* the list for a
  given day is right.
- **7.5 Panel screens.** The cheque book by due date; the accounts' screens came with 7.1b and the expenses' with 7.3. *Done when:* the
  operator records a received cheque and its clearing.

## Phase 8 — Sales in the panel

Goal: in-person and phone sales, which are most sales today, are recorded, so profit is real.

Open questions: wholesale price tiers; credit limits; return policy; Q.14.

Said by the developer on 1405/09/09 (during task 2.5), for when stock (Phase 6) and sales exist: **a
worker may buy from the workshop**, bags, and for his own work thread, needles, hardware (یراق) and
tools such as scissors, and the price is charged to his account. Not built before, because a sale
takes the goods out of stock at a price from a price list, which do not exist yet. In the ledger it
will be an entry of a kind of its own that takes from what he is owed, never a deduction typed by
hand and never a work entry (ADR 0038). Asked in its plan (Q.14).

- **8.1 Customers and price lists.** Retail and wholesale customers, price lists with tiers,
  minimum quantities and currency. *Done when:* the right price is found for a customer and quantity.
- **8.2 Sales orders.** One order model with a channel; price snapshot; reserves finished stock.
  ADR 0009. *Done when:* an order cannot sell stock that is not there without an override.
- **8.3 Proforma and invoice.** Numbered, printable, Persian. *Done when:* a proforma becomes an
  order without retyping.
- **8.4 Delivery and customer ledger.** Delivery reduces stock; the customer's debt, payments and
  cheques sit in the ledger. *Done when:* a customer statement is correct after partial payment.
- **8.5 Returns.** Returned goods come back into stock or scrap; the ledger is corrected.
  *Done when:* a return reverses money and stock together.
- **8.6 Order to production.** A sales order can raise a production order and stay linked.
  *Done when:* the order shows its production progress.
- **8.7 Panel screens.** Quick sale, order list, customer account. *Done when:* a walk-in sale is
  entered in under a minute.

## Phase 9 — Dashboard and reports

Goal: the owner opens one page and knows the state of the business.

- **9.1 Cost per bag.** Material cost + stage wages + a share of overhead per model. *Done when:*
  three models match hand-calculated costs.
- **9.2 Profit per model and per order.** *Done when:* totals reconcile with the ledger.
- **9.3 Owner dashboard.** Sales this month, production cost, work in progress, owed to
  contractors, owed by customers, cheques due, who is in the workshop. *Done when:* every number
  links to the report behind it.
- **9.4 Operational reports.** Late orders, sales per customer, worker and contractor performance
  (quantity, quality, on-time). *Done when:* each matches test data.
- **9.5 Export.** Excel and print for the main reports. *Done when:* exports open correctly with
  Persian text.

## Phase 10 — Worker and contractor app, and SMS

Goal: a worker or a contractor checks his own account on his phone instead of asking the office.

Decided 1405/08/24: one installable PWA for both, because a worker and a contractor need the same
thing (my work, my money) and one app is half the work to build and maintain. Wholesale buyers get
their own panel inside the store (Phase 13), also installable, also phone + SMS code.

Open questions: O.11; which events send an SMS (10.5 names them; confirmed in its plan); who pays
for SMS volume (**answered 1405/09/19: the cost does not matter**).

**Order changed 1405/09/19 (the developer): the contractors' half of this phase comes next, before
Phases 4 to 9** («قسمت پیمانکار ها رو کلا تموم کنیم و اپشو رو بسازیم که یه قسمت از کارگاه الان
بتونه بعد از فعال شدن پیامک شروع به کار کنه»): 10.2, 10.3 and 10.4 (the contractor's login, API and
app), then 10.1 and 10.5 (the SMS queue and the notices). 10.6 and 10.7, the workers' half, stay
after Phases 4 and 5. Why: everything the contractor's app needs was built in Phase 2, while Phase 4
waits for a device not bought yet and the rest of Phase 3 for the SMS line and the operator; so one
part of the workshop can start as soon as the SMS line is active, and the rest is added little by
little (in-house workers, accounting, bank work, loans to workers). Why the app before the notices:
the app is what the contractor uses; the notices are proven only with the real line. Answered the
same day: **the SMS cost does not matter** («در مورد هزینه مهم نیست»), so every notice the
roadmap names is built; Kavenegar's API key is still left out until the developer gets it (3.0b,
whose settings exist since 3.0). **The app shows only what is in the system, with no word about the
paper book** («شما کاری به دفتر اصلا و ابدا نداشته باش»): the paper is the workshop's own business
(3.4, dropped).

- **10.1 SMS sending.** The adapter itself moved to 3.0 (ADR 0044). What is left: more kinds of
  message (work accepted, payment made), each worded in `SmsTexts` within one SMS and ending with
  «لغو11», a queue so a slow provider never blocks a request. Moved from 3.0 (ADR 0044 points 12
  and 15): each message's delivery status fetched onto its `sent_sms` row (Kavenegar keeps it 48
  hours by message id), and the on/off switches, a row per kind, the login code never; who may
  turn them is asked in the plan (3.0's plan proposed the owner only; not answered). Also from
  3.0's review: the login code goes through the queue too, answered before sending, so a staff
  number's answer no longer takes longer than a stranger's (ADR 0044 point 10); and whether
  `sent_sms` stays out of the audit once business notices are in it (ADR 0013). *Done when:* a
  notice is queued, delivered and its status recorded.
  **Answered 1405/09/20, before its plan** (`docs/design/sms.md`): the contractors' messages and
  their words, approved by the developer, with four kinds the list above did not name (a new work
  order, a check corrected, a work order cancelled, an entry taken back) and an amount as its Rial
  figure only, no Toman words (an exception to ADR 0002 point 9, for the length); **only the owner
  turns them on and off** («صاحب کارگاه بتونه که همه دسترسی ها رو داشته باشه»), and other staff's
  own permissions are Q.16, not this task. Asked in its plan, proposed in that page: one switch per
  group of messages, never per message, so the list stays short as kinds are added («نمیخام یه
  لیست خیلی بلند از پیامک رو داشته باشم که مدیر گیج بشه»); the credit's words, «کم‌پرداخت», since
  the developer did not know «جبران»; a list of the messages sent with their status. Kavenegar is
  not ready yet, so it is built and checked against the stand-in (ADR 0044), which the developer
  approved so the work does not wait («اگه با شبیه ساز انجام میشه پس میتونیم انجام بدیم»).
  **Split 1405/09/20 on its plan** into 10.1, 10.1b and 10.1c, approved by the developer with every
  answer of the plan («همه درست هستش میتونی شروع کنی»), because the queue, the owner's page and the
  words in both apps are three diffs, each reviewed on its own. Answered on the plan: «کم‌پرداخت»
  and «برگهٔ کار» in the panel and the app too (10.1c); a message past 70 characters goes as two
  parts; one switch per group and the list of messages sent (10.1b); the queue in our own table,
  not Hangfire (reasons in its ADR).
  - **10.1 The queue, the words and the delivery status. Done 1405/09/20** (ADR 0054; report in
    docs/roadmap-done.md): a business message queued by the save of its event (`IOutgoingSms`),
    sent in a round every five seconds, tried again for a day with Kavenegar's `localid`; the login
    code through memory, answered before it is sent; every message of `docs/design/sms.md` worded;
    each delivery fetched; `sent_sms` stays out of the audit. Open, for 3.0b on the real line:
    `localid` on a real send, the statuses 2, 5, 6 and 14, whether a reply of `11` blocks the line.
  **10.1b split 1405/09/20 on its plan** into 10.1b (the API) and 10.1d (the page), approved by the
  developer («بقیه درسته»), because the switches with the list's query and the page are two diffs,
  each reviewed on its own, as 2.11 and 2.11b were. Answered on the plan: **a login code is never
  listed** («کد ورود رو نیاز نداریم، کسی دسترسی داشته باشه میتونه وارد بشه، پس اصلا نباید بهش
  دسترسی داشته باشه کسی»), though its code was never stored; the list is found by a name or part of
  a number; a group turned off stops only the messages after it, one already queued still goes.
  - **10.1b The owner's SMS page, the API. Done 1405/09/20** (ADR 0055; report in
    docs/roadmap-done.md): `sms_switches`, one row per group from its migration, each turn audited
    and shown with when and by whom; a group off queues nothing (`IOutgoingSms.AddAsync`), one
    already queued still goes; `/panel/sms` for the owner only: the groups, their turns, and the
    business messages newest first, by group, name or part of a number, worded again, never a
    login code. Nothing open; 10.1d builds the page.
  - **10.1d The owner's SMS page. Done 1405/09/20** (ADR 0055 points 12 to 19; report in
    docs/roadmap-done.md): «پیامک‌ها» in the owner's sidebar; the three groups switched where they
    stand, each with its messages and its last turn; the messages sent with the group, a search and
    pages in the address, each state and reason in the workshop's words, and over a group that is
    off since when nothing of it was sent. Answered on its plan: no Toman line under an amount
    quoted from a message; the groups named «کار کنتراتی» and «پول کنتراتی». Nothing open.
  - **10.1c The same words in both apps. Done 1405/09/20** (report in docs/roadmap-done.md): «برگهٔ
    کار» and «کم‌پرداخت» in every message of the panel and the app, the printed papers included;
    `web/checks/words.test.ts` fails on «جبران» or a bare «برگه» in either app's code. No `reviewer`
    run, at the developer's word (only words changed). Nothing open.
- **10.2 OTP login. Done 1405/09/19** (ADR 0046): the contractor's account linked to his profile,
  `/app/auth`, sessions of 30 days. Nothing open (`APP_HOST` set and deployed in 10.4f;
  Kavenegar's key is 3.0b's).
- **10.3 Contractor API. Done 1405/09/19** (ADR 0047): `/app/work-orders`, `/app/work-orders/{id}`
  and `/app/account`, read only, the contractor found from the token and checked active on every
  request, showing what his papers show. Open: whether a new mobile should cut the old phone's
  token at once rather than within ten minutes (ADR 0047 point 2; asked, a task of its own if so).
- **10.4 Contractor PWA**, split on 1405/09/19 into four (and 10.4d again into two, 10.4f), approved by the developer («شروع کن»),
  because it held a new app, the shared code planned for the second app, installing both apps and
  the server's second site: one session each, and moving the panel's tools never mixed with a new
  app's code in one diff. The whole: `web/contractor`, three or four large, simple screens,
  installable. *Done when (10.4f):* a contractor with no training finds his balance.
  - **10.4 The two apps' shared base. Done 1405/09/19** (ADR 0048): `web/` one npm workspace with
    `web/shared`; lint, format, build and the unit tests once over every frontend from `web/`
    (`check.ps1 -Only web`). Nothing open.
  - **10.4b The app's skeleton, its login and its home. Done 1405/09/19** (ADR 0049): `web/contractor`
    with its `app` document, the Development code at each door, one login form for both doors, and
    the home (his balance, the work still with him). Open: whether the panel's «خروج» gets the app's
    pending note too (ADR 0049 point 9; an office PC is shared less, and its sessions last 7 days).
  - **10.4c His work orders. Done 1405/09/19** (ADR 0050; split on its plan, 10.4e from it): his
    work orders and a work order's page as his slip says them, with the office's reasons; the
    panel's reason fields say that he reads them. Nothing open.
  - **10.4e His account and his settlements. Done 1405/09/19** (ADR 0051): his account at
    `/account`, opened from the home's balance, every entry the newest first with the balance after
    it, the statement's three figures from his last settlement, each settlement at its moment among
    the entries; a settlement's receipt at `/settlements/:number`, linked from a settled work order;
    the ledger's figures moved from the panel to `web/shared`. Open: the panel's printed statement
    still says a corrected check's pieces under its reversal, which the app leaves out (ADR 0051
    point 5; the panel's to change, if wanted).
  - **10.4d Installable, and the app's site in the stack. Done 1405/09/19** (ADR 0052; split on its
    plan, 10.4f from it, because the server's half waits for the DNS record and a real phone): both
    apps' manifests, and one icon, the workshop's logo on the theme's cream (the developer's
    choice), no service worker (installed from the browser's menu); Caddy's second site at `APP_HOST`, each site forwarding only its own door; `APP_HOST`
    required by the stack, and the deploy checks the release's compose against the server's `.env`
    before loading anything; the stack check on both hosts, with Chrome's own verdict on
    installing. Nothing open (10.4f deployed it).
  - **10.4f On the server. Done 1405/09/19** (ADR 0052 point 16 and Consequences; 10.4g added from
    its phone): the DNS record `app`, `APP_HOST` in the server's `.env`, deployed, the server check
    on both hosts with each site's certificate, a test contractor's balance found and the app
    installed on the developer's phone. Open: the test contractor «پیمانکار آزمایشی» and his model
    stay on the server, which holds test data only.
  - **10.4g The app offers to install itself. Done 1405/09/20** (ADR 0053): the card «نصب یلفان روی
    گوشی» on the login and at the top of the home, Chrome's offer on Android, the Share menu's steps
    on an iPhone, Samsung Internet sent to Chrome; checked on the developer's Android phone. Open:
    the steps on a real iPhone, which the developer has not had to hand (he says how they look when
    he has one); an Android package of our own (10.4h) only if contractors without a VPN need it.
- **10.5 Notices.** SMS on work accepted, payment made, work overdue. Each kind can be turned off.
  *Done when:* each event sends exactly one message.
  Added 1405/09/08: overdue work also sends an SMS to the manager, not only to the contractor
  (shown in the panel from 2.11 until then).
  **1405/09/20:** its events and their words are `docs/design/sms.md`'s (the four added kinds
  included); the late message goes once per work order at 09:00 the day after its return day, and
  the manager gets one summary a day, not one message per late work order. **1405/09/21, on
  10.5b's plan:** the summary goes to the owner's one number for now, not the managers («فقط فعلا
  مالک بره»); another reader is added to the setting later (ADR 0057 point 6).
  **Split 1405/09/21 on its plan** into 10.5 and 10.5b, approved by the developer with every answer
  as proposed («شروع کن»), because the notices of work and money add one line each to use cases
  that move money and production, while the late messages are a new background job with a table,
  a migration and a timing of their own: two diffs, each reviewed on its own. Answered on the plan:
  **pieces moved to another contractor send him «برگهٔ کار … برای شما نوشته شد»**, since to him it
  is a new work order with its own count and return day, the reason a new work order is told
  (`docs/design/sms.md`'s «no message» is about the one who hands them back, in person); **a check
  corrected to nothing** (typed on the wrong work order) **says «تحویل قبلی اشتباه بود و پس گرفته
  شد.»**, so the message he kept no longer says pieces the work order does not have; **a
  deactivated contractor still gets his messages**, since a payment or a deduction is true for him
  either way, and the last payment for his work is what he waits for.
  - **10.5 The notices of work and money. Done 1405/09/21** (ADR 0056; report in
    docs/roadmap-done.md): nine use cases each queue one message in their own save through
    `ContractorNotices`, to the mobile on his profile, active or not; pieces moved told to the one
    they go to; a check taken back alone says «تحویل قبلی اشتباه بود و پس گرفته شد.». Nothing open.
  - **10.5b The late messages. Done 1405/09/21** (ADR 0057; report in docs/roadmap-done.md): once a
    workshop day from 09:00 Tehran time and never from 20:00, in one save with the day's row; each
    late work order told to its contractor once ever; the day's summary, only when one is late, to
    the numbers of `LATE_SUMMARY_TO` that an active staff user logs in with (the owner's one number
    for now, the developer's choice); a work order found late while «دیرکرد» is off stays untold.
    `LATE_SUMMARY_TO` added to the server's `.env` the same day, in effect since the release's first
    deploy, 3.9's on 1405/09/23. Nothing else open.
- **10.6 Worker view.** The same app for in-house workers: today's and this month's attendance,
  lateness and overtime, piecework, advances, payslips and payments, always up to date.
  *Done when:* tests prove one worker can never read another's data.
  Said by the developer on 1405/09/02 (ADR 0020): some workers will not manage the app, for
  example a woman who cannot read well enough, so the app is never the only way: the office
  prints or reads the same statement (5.6), and nothing waits for a worker to log in.
- **10.7 Requests.** A worker asks for leave or an advance in the app; the manager approves with
  one tap. *Done when:* an approved request lands in Attendance or the ledger without retyping.

## Phase 11 — Store: three-language catalog

Goal: the brand is visible again on the web, in three languages, with real products.

Open questions: O.12; third language confirmed as English; where the store is served from for
foreign visitors (ADR 0008); show prices to everyone or wholesale prices only after login;
where Arabic and English text is entered, since the developer said on 1405/09/01 that no
translation is done in the panel (11.5 still lists translations and must change with the answer).
Each is asked in the plan of the first task it holds back: the photos (O.12) in 11.0, the rest in
11.1, and where the store is served from in 11.2b.
**Answered 1405/09/24 in 11.1's plan (ADR 0060 points 15 to 18):** the third language is English;
Arabic and English visitors see no price, for now («فعلا قیمت رو نذاری برای اون ها تا بعد شاید
عوضش کردیم»); the retail price is shown to everyone and a wholesale price only to an approved
wholesale buyer who has logged in (13.1); Arabic and English text is typed in optional fields on a
model's store page in the panel (11.5), by whoever knows the language, the Persian showing until
then; and a new model is not in the store until someone turns it on. Still open: O.12, and where
the store is served from (11.2b).
**Answered 1405/09/25 in 11.2b's plan (ADR 0062 points 1 and 15):** the store is served from the same
Iranian server, at `yalfan.ir`, its speed abroad measured in 11.7 and a CDN in front of it alone if
needed (the plan's recommendation, approved with the plan); and it stays off the server until it goes
public in 11.7 («فروشگاه تا ۱۱.۷ منتظر بمونه فعلا نیازی به ریلیس نیست»), so 11.2d puts it there just
before.

**Order changed 1405/09/24: Phase 11 comes next, before Phases 4 to 9** (the developer: «میتونی
ظاهر سایت یا فروشگاه رو درست کنی؟ … خودت این فاز رو تقسیم کن»). Why: Phases 4 and 5 wait for the
attendance device and Phase 6 for the owner's answers, all set aside by him the same day; the
store's look matters most to him («طراحی خیلی برام مهمه»); and the showcase (11.7c) is what eNamad
is applied for with (O.13), which is slow. Decided with it:
- **The look first, drawn before it is built** (11.0, 11.0b), as for the daily flows (2.0), because
  changing a drawing takes minutes and a built page hours; the brief is the developer's,
  `docs/design/store-brief.md`, with how it applies here.
- **No payment until Phase 12**: where a buyer would add a bag or pay, the store says «به زودی»
  («فعلا جای پرداخت رو خالی بذار و بنویس به زودی»).
- **Prices in Rial alone**, with no words line under them (ADR 0002 point 9, amended 1405/09/24).
- **The workshop uploads the photos in the panel** (11.4b), never through the developer; the
  developer gives a few for the drawings. **And everything else the store shows** (the developer,
  1405/09/24: «خودشون همش بتونن قیمت و ... مدل جدید و عکس ها و... همه رو اپلود کنن»): a new model,
  its price, its photos and its words are put in by the workshop in the panel, so 11.4b and 11.5
  are made for the office operator (few fields, safe defaults), and the store has nothing that only
  the developer can change. The words are written by the developer and the workshop themselves
  («همه رو خودمون مینوسیم»); the real model names come from the developer.
- **Split by the assistant at the developer's word**, so each task is one session: 11.0 and 11.0b
  (the look), 11.2b (the stack), 11.3b (a bag's page) and 11.4b (the photos' screen) added; 11.2d
  (the store on the server) split from 11.2b in its plan.

- **11.0 The store's look: the home and a list of bags.** Done 1405/09/24
  (`docs/design/store.md`): variant B «کاتالوگ آرام» in the brand's olive, chosen by the developer
  («فعلا ارام رو بذار», «زیتونی رو بذار»).
  Left open: the owner has not seen it; the real model names and the words come from the developer
  and the workshop; one card per pattern (as drawn) or per model, and whether the three groups are
  the workshop's own, are asked again in 11.0b.
- **11.0b The store's look: a bag's page.** Done 1405/09/24 (`docs/design/store.md`, "A bag's
  page"): gallery B, one photo with its small photos beside it, chosen by the developer
  («ب به نظرم بهتره»), and the plan's four defaults kept («بقیه همون که گفتی»): a pattern as one
  row of circles, a card per pattern, the contact page in place of buying until Phase 12, the
  three groups.
  Left open: the owner has not seen it; the photos at full size (O.12).
- **11.0c The store's look, second pass.** Done 1405/09/30 (`docs/design/store.md`, "The second look"):
  a page the developer brought himself, calm and even, with the workshop's photos in it. Two busier
  directions drawn first were turned down. Building it is 11.4d, after the photos. **Accepted for now, not
  loved** (the developer, 1405/09/30: «فعلا خوبه، با ظاهرش که حال نکردم»); he may change the first page.
  Left open: whether the workshop can photograph each cloth from close up (11.4b); the owner has not
  seen it; the story and contact pages in this look (11.3c).
- **11.1 Store API.** Done 1405/09/24 (ADR 0060): `/store/{locale}/catalog` and
  `/store/{locale}/bags/{number}`, no login, read only, the store's document committed as
  `web/store/openapi/store.json`; a switch per model, off for a new one, turned in the API by every
  staff role (its screen in 11.5) and shown in the model's history; each text in the asked language
  or in Persian with its language; a found answer kept a minute. The currency was dropped: no price
  yet, and Arabic and English show none for now (the developer). On the server with the next
  release (one migration). Left open: who reaches `/store` from outside, and a request limit, in
  11.2b.
- **11.2 Store shell.** Done 1405/09/24 (ADR 0061): `web/store`, Next.js 16 in the workspace; the
  language in the address, `/` always Persian; the header, the phone's menu, the footer, the
  language switch, the first page's band, not-found and error pages in three languages; the
  drawing's theme and faces; `hreflang` and the sitemap; the catalog kept a minute by the store's
  server. Left open: the Arabic words read by a native reader before 11.7; the store's screenshots
  (11.2c); serving it (11.2b).
- **11.2b The store in the stack.** Done 1405/09/25 (ADR 0062): `yalfan/store`, Next.js's
  standalone server as its own user, read only; Caddy's third site, `STORE_HOST`, none of it to the
  API, whose `/store` door only the store's server reads; its pages' own Content-Security-Policy, the
  panel's with a nonce per page; two internal networks of its own. Off the server until 11.7: its
  compose profile `store` off there and its image not shipped, so the next release needs nothing of
  it. Left open: the store on the server (11.2d); a request limit on its pages, and a CDN, in 11.7.
- **11.2c The store's screenshots and behaviour tests.** Done 1405/09/25 (ADR 0063): built and
  served by its standalone server in the pinned image, with a stand-in API for its server and a
  second store whose API is down; 21 pictures (the first page, "not found" and the error page in fa,
  ar and en at both widths, the phone's menu) and 9 behaviour tests; on every page no error, nothing
  refused by its policy, no request elsewhere; in `check.ps1` and CI. "Not found" and the error page
  stay drawn by their scripts, with the reason (ADR 0063 point 7; the developer: «باشه»).
- **11.3 Catalog pages: the home and the lists.** Done 1405/09/29 (ADR 0064): twenty bags, the
  newest models first, and the workshop's steps on the first page; the list of every bag, forty a page, with the group and
  colours chosen kept in the address and drawn whole by the server; a group's list in the sitemap. No
  photo yet: a card's frame carries the label sewn on the bags. Left open: what the drawing has and
  the catalog has not, in 11.4 (photos, the prints as circles, the workshop's photo) and 11.5 (price
  and its order, collections, the filter by print); stock state, with finished stock (6.6).
- **11.3d Search.** Done 1405/09/29 (ADR 0065): the header's field on a computer and a sheet on a
  phone, run on Enter; every word found in a bag's model, group, fabric, colour or number, in the three
  languages at once and however it is spelled; in the address beside the filters, which narrow it; kept
  by no search engine. Left open: a bag's print, with the field that names it (11.5d); suggestions while
  typing, asked again after the photos (11.4); the Arabic words, read with the rest before 11.7.
- **11.3b A bag's page.** Done 1405/09/29 (ADR 0066): its pattern and size chosen by links and kept in
  the address in one number, the workshop's words about it, «به زودی» with the bag's code to say on the
  telephone, four bags beside it, one address per model for search engines. Left open: the photos'
  gallery, their zoom and the patterns as circles (11.4c); the price, the measurements and the material
  (11.5); care and delivery, when the workshop writes them; the contact link, "not found" until 11.3c.
- **11.3c The story and contact pages.** Done 1405/10/03 (ADR 0077): both in the second look, in fa, ar and en;
  the workshop's number in large type, a tap dialling it, its messengers and hours, Telegram on the Arabic and
  English pages, Instagram, the address and a box for wholesale buyers; the story's words (the assistant's
  draft) beside the newest bag's first photo. **Before the push**, the developer's step: the number shown
  switched off for login in «کاربران» on the server and its slot emptied in the server's `.env` (ADR 0077 point
  3). Left open: the story's words, the workshop's to rewrite; Telegram's link, tried from another phone (ADR
  0077 point 4); the hours, until the assistant that answers people (11.8). Whole entry and report in
  docs/roadmap-done.md.
- **11.4 and 11.4b The photos, in the panel.** Done 1405/09/30 (ADR 0067), as one task: on the model's
  page, under the store's switch, a strip per fabric and colour where the operator puts in photos, drags
  them into order, the first being the main one, and takes one off; each made into six sizes, AVIF and
  JPEG. Left open: the photos in the store (11.4d); their backup (11.4e); a cloth from close up, a group's
  photo and the first page's (11.4d's plan); the time a photo takes on the server, measured only on two cores here (3 to 5 seconds); short
  silent videos, which come for certain (the developer, 1405/09/24), after 11.7.
- **11.4e The photos' backup.** Done 1405/10/03 (ADR 0074): the nightly run, after the dump, backs up each
  photo once, its folder in a tar encrypted for the backups' key beside a manifest of its own; the server keeps
  that second copy while a database backup there may name the photo; `backup-pull.ps1` copies them with the
  backups, a photo taken off kept in the encrypted copies here. On the server with the next release: then a
  backup by hand, the server check (its two photos' lines are new) and `backup-pull.ps1 -Verify` (the passphrase is
  the developer's). Left open: the restore (11.4l); the files with no row (11.4m). Whole entry and report in
  docs/roadmap-done.md.
- **11.4l The photos given back.** Done 1405/10/03 (ADR 0075): `restore.ps1` gives back, after the database (on the
  server once the stack runs), each photo the database uses whose folder is missing, never one taken off, never over
  one in place; each decrypted here into memory and sent in one stream to the API's own `restore-photos`, which checks
  it again and moves it into place whole; at most 1500 MB a run on the server; `-Photos` the photos alone (one lost
  while the database is whole, or the rest the next day); a photo still missing named, and the run failed. On the
  server with the next release, with 11.4e. Left open: a restore on the server with real photos, its upload timed.
  Whole entry and report in docs/roadmap-done.md.
- **11.4m The photos' folders no photo uses.** Done 1405/10/03 (ADR 0083): as it starts and once a day, the API
  removes the folders a stopped server left, with no row or half made, once a day old; none of the finished ones
  when more there are not in use than are, or more than ten, since the database may not be theirs; a photo in
  use whose folder is missing said in the log. On the server with the next release. Whole entry and report in
  docs/roadmap-done.md.
- **11.4n A bag found by its telephone code.** Done 1405/10/06 (ADR 0065 point 8, ADR 0070 point 7): «۱۰۹-۲», as a bag's
  page gives it, finds that one bag in the store's search and its model in the panel's; neither found anything
  before. On the server with the next release. Whole entry and report in docs/roadmap-done.md.
- **11.4c A bag's zoom.** Done 1405/10/03 (ADR 0073): the large photo opens it, the browser's own dialog; closer
  by a click, a tap, two fingers or a trackpad, moved by the mouse, a finger or the keys, from photo to photo by a
  swipe, the arrows or the bar; a photo's largest file only once it is taken closer. Left open: Android's Back and
  an iPhone's Safari, seen only on a phone. Whole entry and report in docs/roadmap-done.md.
- **11.4d The photos in the store, the card and the list.** Done 1405/10/01 (ADR 0068): each page asks for
  the width it shows, at the store's own address; the card, the list and the theme in the second look. Left
  open: the cloth from close up (11.4g); a bag's page (11.4f); the first page (11.4h).
- **11.4f A bag's page in the second look.** Done 1405/10/02 (ADR 0072): the photos in a strip swiped by CSS,
  small photos under it on a computer and a dot for each on a phone, each photo drawn one ahead of the one in
  view; the model's bags as squares of their first photo; the way to order a box with one main button; a card's
  photo growing into the page. The measurements came with 11.5b, the zoom with 11.4c. Whole entry
  and report in docs/roadmap-done.md.
- **11.4g The colours guessed from a bag's photo.** Done 1405/10/01 (ADR 0069): thirteen fixed names, up to
  three a bag, read by the API from a small copy as each photo is stored, its ground set aside; right for a bag
  alone on a plain ground, weak where people or streets fill the photo. Nothing keeps them yet (11.4i). Its
  plan turned from a photo of each cloth to this (whole entry and report in docs/roadmap-done.md).
- **11.4i A model's bags in the store, from its photos.** Done 1405/10/01 (ADR 0070): a store bag is a row of
  its own, made by its first photo, numbered in the model and never renumbered, with a fabric or none; its
  colours its first photo's guess. The panel's strip per bag with its telephone code «۱۰۱-۲»; the store at
  `/fa/bags/109?p=2&s=2`, its filter and search by the colours' words in fa, ar and en (moved here from 11.4j).
  Whole entry and report in docs/roadmap-done.md.
- **11.4j A wrong colour put right.** Done 1405/10/02 (ADR 0071): on each bag's strip the thirteen circles with
  no word, the guessed ones ticked, a tap saved at once, at most three; the operator's colours kept apart from
  the guess, the guess's own again no correction; the store shows his. No «ذخیره» button: the strip says the
  photos are on their way, the browser asks before the page is left, then «ذخیره شد». Whole entry and report
  in docs/roadmap-done.md.
- **11.4k A new photo's folder refused on Windows.** Done 1405/10/03 (ADR 0076): some part of Windows on drive C
  now and then opens a new file for under a millisecond, unseen from a user's rights (not our code, not libvips:
  a program of thirty lines apart from Yalfan is refused the same, in `%TEMP%` alone); the move of a photo's
  `.making` folder waits it out on Windows, for about a second, each wait logged, then throws as before; Linux,
  the server and CI unchanged. Left open: what holds the file, unnamed (Process Monitor run as an administrator
  would name it). Whole entry and report in docs/roadmap-done.md.
- **11.4h The first page in the second look.** Done 1405/10/04 (ADR 0087): as drawn, in fa, ar and en at both
  widths, each photo a bag's own until the workshop puts its own in on the panel's page «فروشگاه» (the top, each
  group, each of the three steps), backed up, given back and looked after with the bags'; the prints as squares of
  the cloth, each opening its list. Not built: the collections, asked in its plan and not answered, so for now none
  (ADR 0087 point 18). A release rolled back past it loses the workshop's photos there within a day (docs/server.md,
  "Roll back"). Whole entry and report in docs/roadmap-done.md.
- **11.5 A model's price in the store.** Done 1405/10/03 (ADR 0079): one Rial price for all a model's bags,
  typed in the store's part of its page by every staff role, each change in its history, a save from a page
  showing another price refused; shown on Persian pages alone, with the list's order by price; none yet says
  «قیمت را از کارگاه بپرسید». One price for every size too, for now. Whole entry and report in
  docs/roadmap-done.md.
- **11.5b How large a bag is, in the store.** Done 1405/10/03 (ADR 0081): width, height, depth and strap in
  whole centimetres, each optional, of each size or of a model with none, typed under the price on the model's
  page by every staff role, each change in its history; one line under the sizes on the bag's page, each measure
  named, in fa, ar and en. The body's material and colour got no field: each bag's photo has them since 11.4i.
  Whole entry and report in docs/roadmap-done.md.
- **11.5c Arabic and English names and descriptions.** Done 1405/10/03 (ADR 0084): a model's name, description and
  sizes typed one language at a time on its store card, a fabric's and a category's under its name in the lists;
  each optional, the Persian showing until then; no two alike in a language, a Persian letter refused in English;
  every change in the model's history. No change in the store, which had its part since 11.1. Whole entry and
  report in docs/roadmap-done.md.
- **11.5d A bag's prints.** Done 1405/10/03 (ADR 0085): «پلنگی», «گلیم», none to three words a buyer finds a bag by,
  from one shared list with its Arabic and English names; tapped on the bag's strip under its fabric, every change
  in the model's history; in the store the row «طرح پارچه» of the list's filters and a word of the search in the
  three languages, written on no card and no bag's page; never asked by production. Whole entry and report in
  docs/roadmap-done.md.
- **11.5e Care, delivery and returns.** Done 1405/10/08 (ADR 0095): the workshop's three texts, written once in the panel
  on «فروشگاه», in fa, ar and en, and folded under every bag. Settled the same day: seven working days for a return, the post paid with
  the bag (it takes no «پس‌کرایه»), 2,000,000 Rial and free from 60,000,000 on, every bag washable. **Later, at his word
  («یادت باشه»)**: the shipping methods, each with its cost and days, in the delivery text or in 12's checkout. The story's and contact
  page's words stay in the store's files until the workshop asks to change them. Whole entry and report in docs/roadmap-done.md.
- **11.6 SEO foundation (asked by the developer 1405/08/24).** Done 1405/10/04 (ADR 0088): a priced model told to
  search engines as a product, each page the way to it, one print's or one colour's list a page of its own from four
  bags on, a link opening in a messenger with its bag's photo and name, `robots.txt`, one sitemap. Split in its plan
  into 11.6b and 11.6c, with Search Console and the count of visits to 11.7. Left open for 11.7: Google's own word on
  the sitemap and on a page of the public site. Whole entry and report in docs/roadmap-done.md.
- **11.6b The pages' weight and speed kept under a budget.** Done 1405/10/04 (ADR 0089): on a phone's first visit on a
  slow line, the first page, a list and a bag's page each held to a weight and to how soon their photo shows, with the
  store's screenshots, so in `check.ps1` and CI; 60 KB of Latin letters taken off every Persian and Arabic page, nothing
  looking different; the first page's picture, red now and then since 11.4h, put right. CI's slower
  machines keep inside the times too, green after the push of 1405/10/04. Whole entry and report in docs/roadmap-done.md.
- **11.6c Short addresses for the groups and the prints.** Done 1405/10/04 (ADR 0090): `/fa/bags?group=handbags-1`,
  `?print=leopard-2`, the word from the English name and a number that never changes, the same in fa, ar and en; the
  number alone while there is no English name; an address with an older word opens the same list and points a search
  engine at today's; the ids sent to nobody. Nothing in the panel changed. Left for 11.7: an English name for each group
  and print. Whole entry and report in docs/roadmap-done.md.
- **11.6d The photo sooner on a slow line.** Closed 1405/10/04 with no code changed (ADR 0089 points 16 to 20): on a
  line really slowed the three pages show their photo in 1.2 to 1.4 s, connecting included, within the brief's 1.5;
  holding the scripts back gains nothing and the styles inside the page make it later. The check's own slow line, an
  imitation inside Chrome, says worse than a visitor sees; its limits stay. Left for 11.7: a real phone's time, with the
  workshop's own photos. Whole entry and report in docs/roadmap-done.md.
- **11.2d The store on the server.** Built 1405/10/04 (ADR 0062 points 17 to 23), **released 1405/10/08**: `yalfan.ir` and
  `www.yalfan.ir` answer from the server with their certificates, kept from search engines until 11.7c. What is entered there
  is kept from now on: never wipe it. Still open: the server's reboot after its security updates (the developer's, a quiet
  hour). How long a photo takes there, seen with his first four the same day: 35 to 49 seconds, so 11.7d was added. Whole
  entry and report in docs/roadmap-done.md.
- **11.7 The store ready for eNamad.** Done 1405/10/08 (ADR 0097): the terms of purchase and the privacy page in fa, ar and en, on
  every footer with the workshop's address, postal code and both numbers; a limit on the pages one address opens;
  `www.yalfan.ir` led to `yalfan.ir`; a bag, a group or a print named in Persian alone kept from search engines in Arabic and
  English. Split in its plan into 11.7, 11.7b and 11.7c. **Before the next release: the DNS record `www`** (docs/server.md, step
  12). Whole entry and report in docs/roadmap-done.md.
- **11.7b The cart, and a bag that is sold out.** Done 1405/10/08 (ADR 0098): anyone puts bags in a cart on the Persian pages, with no number
  asked; it is one cookie of his own browser, codes and counts alone, and ends in «تماس با ما» until the payment is there (12.3). On each bag in the panel a
  switch, «تمام شد», which leaves it in the store and out of the cart. Whole entry and report in docs/roadmap-done.md.
- **11.7d A photo sent faster, and one called back.** Added 1405/10/08 from the developer's first upload on the server («چرا انقدر طول
  میکشه؟», and no way to stop one he regrets), and **put aside the same day at his word**: not built, and nothing more sent to the
  server, until he takes it up. Its plan:
  1. *The speed.* The photo itself arrives in about a second; the rest is the server making its six AVIF sizes, the 2160 one alone
     15 to 19 seconds. ADR 0067 point 16 had guessed 3 to 5 for the whole. The way: libvips' `effort` for `Heifsave` in `PhotoFiles.cs`,
     left at its default 4 until now, to 2. Measured with sharp on this computer, one thread, two of the workshop's photos: 7.5 and
     13.3 seconds at 4, 1.1 and 1.7 at 2, the files about a tenth heavier; so some 5 seconds on the server, an estimate. The look
     compared by eye before it ships, and the time measured on the server after.
  2. *An × on each photo being sent.* One still in the queue is never sent; one on its way is stopped and not saved, the server's side
     included (`PhotoFiles.SaveAsync` does not look at the request again once it has begun).
  *Done when:* a photo of the workshop's is in within about 5 seconds on the server, and one called back is in neither the panel nor the store.
- **11.7e Photos on their way, still seen after leaving the page.** A fault the developer found, 1405/10/08; **only noted, at his
  word**: not built until he takes it up. While a model's photos are being sent in its store part, going to another page of the
  panel takes every sign of them away, there and on coming back: nobody can tell whether they are still going, are in, or were
  refused, though the sending itself goes on behind.
  *The cause, read in the code, not tried:* what is on its way is kept in the page's own state (`useSending` in
  `web/panel/src/features/catalog/sendPhotos.ts`), which goes with the page. Three more things go with it: a refusal's message,
  so a photo that failed is never told; the browser's question before the tab is closed or reloaded, so the photos left are lost
  without a word; and, on coming back, the lock on reordering while photos are being sent. The page «فروشگاه» uses the same
  code, so it has the same fault.
  *A way, to be settled in its plan:* the list of what is being sent kept above the pages, for the whole panel, so the tiles are
  there again on coming back and a small line says it on every other page. It touches the same code as 11.7d's ×, so the two are
  best planned together.
  *Done when:* with photos on their way, any page of the panel shows that they are, and then that they are in or which was
  refused; coming back shows them in their places; and closing the tab from any page asks first.
- **11.7f The store, a part of the panel by itself, with every bag in it.** Asked by the developer, 1405/10/08 («فروشگاه رو کلاً جدا بکنی
  توی قسمت پنل و داخل فروشگاه همه کیفا رو بیاری. وقتی که میزنی روی اون کیف بری داخلش و تمام عکساشو ببینی»); **only noted, at his word**.
  Today a bag's photos are in the last card of its model's page (ADR 0067 point 6), so a bag is reached only through its model, and
  the page «فروشگاه» holds the first page's photos alone. Wanted: «فروشگاه» lists every bag of the store by its photo; pressing one opens
  it, with all its photos and what is set for it.
  *To settle in its plan:* where the price, the measures, the Arabic and English texts and the store's switch go, since they are the
  model's and shared by all its bags; what stays on the model's page (a link to its bags, proposed); how a bag is found among many (its
  telephone code, its model, its group, «تمام شد»); and where the first page's photos and the care, delivery and returns texts sit
  beside the list. It changes ADR 0067 point 6, and the how-to's pieces on the photos with it (ADR 0091).
  *Done when:* from «فروشگاه» any bag is found and opened, and its photos seen, added, ordered and taken off there, without its model's page.
- **11.7g The day's 2 GB, watched.** Asked by the developer, 1405/10/08 («یه کاری بکن که بیشتر از اون نشه»); **only noted, at his word**.
  What is capped is what is sent **to** the server, 2 GB a day; what buyers download from it is not counted (ParsPack's support by word,
  1405/09/18; docs/server.md, part 3). Nothing counts it today: only a deploy and a restore are kept small by their own scripts, and the
  photos sent in the panel are not in any sum.
  *First, the developer's:* ask ParsPack what happens past 2 GB (cut off, slowed or charged), and when its day begins.
  *A way, to be settled in its plan:* the day's incoming bytes read on the server itself, shown by the server check and warned of
  from 1.5 GB; the panel takes no more photos that day past a limit, and says so in plain words; a deploy or a restore that would
  pass it stops and says so. It cannot be a full guarantee: what strangers send reaches the server before anything on it can refuse it.
  *Done when:* the day's figure is seen in the server check, and neither the panel's photos nor our scripts can take it past the limit.
- **11.7h The room the photos take.** Asked by the developer, 1405/10/08, because the models are many and change often («نمیخوایم عکس زیادی
  روی سرور نگه داریم»); **only noted, at his word**. The photos are not in the database: they are files beside it (ADR 0067 point 11), so
  what grows is the disk. Not urgent: the disk has room for about three thousand photos at a camera's size, or twenty thousand sent
  through a messenger, each counted twice for its backup (ADR 0074 point 11). A photo taken off in the panel already leaves the disk, and its backup some nights later.
  *Ways, to be weighed in its plan, on the workshop's own photos:*
  1. *Fewer JPEG copies of every photo.* Each size is kept as AVIF and as JPEG, and JPEG is only for browsers without AVIF and for
     messengers. In the development folder (14 small photos, 1405/10/08) the JPEGs are 58% of the room, the AVIFs 25%, the originals 16%.
     Nobody has anything to do for it.
  2. *A bag that is over keeps its original and one small copy*, for its old orders to show; the other sizes are made again if it comes back.
  3. *A bag that is over leaves the server whole*, its photos kept in the developer's own copies (`backup-pull.ps1`) and given back by
     `restore.ps1 -Photos`. The most room, and the most work to bring one back; the backup today lets go of a photo taken off, so it needs a mark of its own.
  *To ask the owner first:* when a bag is over for good, and how often one comes back. «تمام شد» (11.7b) does not say it: such a bag
  stays in the store.
  *Done when:* a bag that is over takes a fraction of its room, is brought back from the panel or by one command, and its old orders still show its photo.
- **11.7i The bags by group, ready for some twenty of them.** Asked by the developer, 1405/10/08 («کم کم باید دسته‌بندی رو اضافه کنیم ...
  20 تا طرح وجود داره ... هر کس روی اون دسته‌بندیش بزنه و وارد اون بشه و تمام عکساشو یک جا ببینه»); **only noted, at his word**.
  *There already:* the groups are made in «فهرست‌ها», «دسته‌بندی‌ها», and one is chosen on each model's page; in the store each has a
  photo on the first page once two of them have bags (ADR 0087), and pressing it opens its list, a card for each bag with its first
  photo, forty a page. So a first few groups need no code, only the workshop's names, with an English one for each (11.7c).
  *Not ready for twenty* (read in the code, not tried): the look was drawn for three. The computer's header writes every group, so twenty wrap
  into lines of a header that stays on the screen (`Header.tsx`); the phone's menu and the footer write all too; the first page would show twenty wide photos, seven
  rows on a computer and ten on a phone, above the newest bags. Their order is the one they were added in, and nothing in the panel changes it.
  *To ask him first:* what the twenty are: kinds of bag (a group), models, or what is drawn on the cloth (a print, «طرح», which has its
  own list, filter and squares on the first page, ADR 0085); and whether «all its photos» is a card for each bag, as now, or every
  photo of every bag.
  *Proposed, to be settled in its plan:* a few kinds at the top, and the twenty inside them, since a buyer first knows the kind they want
  and twenty names in one row are read by nobody; «همهٔ دسته‌ها» in the header past the first few; the groups' order dragged in the panel.
  Today a group has no group inside it, and a model has one at most. With 11.7f, whose list of bags is found by group too.
  *Done when:* with twenty groups the header, the menu and the first page read well on a phone and a computer, and one press on a group shows all its bags.
- **11.7c Showcase release.** The catalog goes live on `yalfan.ir` without online payment, once the store is on the server (11.2d) and
  filled by the workshop. **From 11.2d** (ADR 0062 points 8 and 20): the proxy's `noindex` taken out with its check, and whether a CDN
  stands in front, by the speed measured from abroad. **From 11.6** (1405/10/04), since both need the public site: Google Search
  Console, with the sitemap given to it and a bag's page passed through Google's rich-results test, and the count of visits, with a
  question for the developer first: what is counted and by what, since the store asks no other domain for anything
  (docs/design/store-brief.md) and its privacy page says no other company's tool is in it (ADR 0097 point 4). Before it: an English
  name for each group and print in «فهرست‌ها», since without one its address is a number alone, `?group=3` (ADR 0090), and its page is
  kept from search engines in English (ADR 0097); the Arabic words read by a native reader.
  **`yalfan.com` led to `yalfan.ir`** here too, proposed 1405/10/08 when the developer asked whether it needs its records: a site of its own in Caddy with
  its certificate first, then its DNS, since the records alone would open a warning of the browser.
  This is also what eNamad is applied for with (O.13), so it comes first. *Done when:* the site is public and indexed.
- **11.8 The store's assistant.** The developer, 1405/10/03: «توی این پروژه میخام دستیار هوش مصنوعی بذارم که جواب های
  مردم رو بده»; agreed 1405/10/04 as the panel's assistant (3.11) moved to the store. After 3.11 and 11.7c, and after
  11.5e, whose care and delivery words it answers from. Last of the three, because anyone can write to it: it needs a
  limit per visitor, a ceiling on the cost and a guard against misuse, where 3.11 has the panel's login in front of it. It
  finds bags through the store's own search and filters (tool calling), because a price must be the catalog's; it
  answers on delivery, care and the workshop from its own texts, as 3.11 does. Whether they go whole or as the pieces a search
  finds (RAG) is settled in its plan by measuring them: the how-to turned out short enough to go whole (ADR 0092 point 6), but
  here the number of questions has no bound.
  An answer given once is kept and shown again to the same question. What it costs a month, an estimate of 1405/10/04 on
  AvalAI's prices, to be worked out again on the service 3.11c chooses: 100 questions a day, half of them answered ready, about 220,000 to 440,000 Toman with a cheap model
  and 570,000 to 1,100,000 with a middle one, the higher figure when each question calls the model twice, as finding a
  bag does. It reads only what the store already shows, no customer's order and nothing of the panel. The contact
  page's hours (ADR 0077 point 8) change with it. To settle in its plan: its monthly ceiling and each visitor's limit, on
  the questions 3.11 really got; how long a kept answer lives when a text or a price changes; whether it answers in fa,
  ar and en, and where a question it cannot answer goes. *Done when:* a visitor finds a bag and gets a delivery answer from it, a question
  outside its texts gets «نمی‌دانم» and the workshop's number, and a flood of questions stops at the limit.

## Phase 12 — Store: retail orders

Goal: a retail buyer in Iran orders and pays online.

Open questions: O.13, O.14; whether the
gateway provider also offers payouts (15.0), because one provider for both is one contract.

**How a bag is bought, decided 1405/10/08** with the developer, in 11.7b's plan:
1. **The cart is open to anyone** (11.7b): no number, no account. Why: a forced sign-up sends buyers away (his word, and Baymard's research).
2. **A mobile and a code by SMS, only when the buyer goes on to pay** («فقط هم شماره تلفن و کد»), and nothing else is a sign-up. Why there and
   not after: the address he used before then comes by itself, and a false order needs a real phone. The codes have a ceiling, since anyone
   can ask for one to be sent to any number.
3. **Then where it goes, before the payment, not after.** He left which to the assistant. Why before: the total has the shipping in it, and a
   buyer who pays and closes the page would leave the workshop with money and no address. Quick, so nobody changes his mind: four fields
   that must be filled (name, city, address, house number), the mobile known already, the unit and the postal code optional.
4. **For someone else, or as a gift**: the receiver's own name and mobile, and the workshop calls the buyer, never the receiver. A gift is
   wrapped, with a card of the buyer's words, **free for now** (his «شاید رایگانش بذاریم»), and no price goes in the parcel. A gift goes by the post
   alone, since with Tipax and the freight company it is the receiver who would pay.
5. **The payment last, and the bag is sent only after it.** Zarinpal gives a gateway only with eNamad, and eNamad wants the site first, so until the
   real gateway comes the last button records the order and the workshop calls about the payment; then the same button pays, and nothing
   before it changes. 12.3 is built and tried on the gateway's sandbox meanwhile, so that the day it comes only its key is put in.
6. **The address is copied onto the order**: one changed later changes no earlier order.
7. **Arabic and English keep «تماس با ما»**: the workshop does not send abroad through the store (12.5 as it was).
8. **A map, last of all** (12.2c), for whoever knows where a home is on a map and not its address, his own or a friend's.
9. **The way in one line, said again on seeing the cart** (1405/10/08): the cart, «تکمیل خرید», a page of its own where the buyer gives his mobile and
   its code and then all of where it goes, the payment, and the bag is sent. **Until the gateway is there the cart keeps «تماس با ما»**, and
   «تکمیل خرید» then takes its place (his word, the same day). **Taken before anything else of the store, in this order: 12.1, 12.2, 12.3**
   (12.2d counts what is in stock and needs 6.6, so until then «تمام شد» stands for it), since eNamad and the gateway wait for them: the
   guides say eNamad wants a thing that can be ordered online, so 12.2's plan asks whether the button changes with the order or only with the payment.
Left out of the account he showed as an example (roboeq.ir): a wallet, points, a password, a picture, which a workshop's store has no use for.

- **12.1 done 1405/10/08**: a customer's login, at `/fa/checkout` (ADR 0099). Open: a real SMS from the store and its code offered by a phone, seen
  after the next release.
- **12.2 done 1405/10/09**: an order left at `/fa/checkout` and read by its buyer at `/fa/orders/…`, and the post's cost typed in the panel (ADR 0100). Split in its
  plan into 12.2, 12.2e and 12.2f. Open: nothing leads to the page until 12.2e. **For the release:** its migration takes the sentence with the post's two amounts
  out of the workshop's delivery text only where it stands word for word; if they have changed that text on the server, it is taken out by hand on «فروشگاه».
- **12.2e The store's orders in the panel.** «سفارش‌های فروشگاه», apart from production's orders, with «تازه», «قطعی», «فرستاده شد» and «لغو شد»: an order's bags with
  their photos, the address to be written on the parcel, whom to call, a gift's card, and moving it on. With it: the cart's «تماس با ما» becomes «تکمیل
  خرید» (agreed 1405/10/09), and the terms' «سفارش» and «قیمت و پرداخت», which say an order is left by phone, say how it is left on the site. *Done when:* an
  order left on a phone is seen in the panel with its address, and is moved to «فرستاده شد».
- **12.2f A buyer's details taken off when he asks**, as the privacy page promises, before the store is public (11.7c): his name, number and address off his orders, whose
  bags and prices stay for the accounts; asked in its plan who presses it and how he is known on the phone. With it, how long a number that asked for a code and
  never logged in stays in `otp_codes` and `sent_sms` (ADR 0099), and **how long an order still shows its name and address to whoever logs in with its number**, since a
  number may go to another person (ADR 0100, proposed: 90 days). *Done when:* afterwards nothing in the database says who he was, the audit with it.
- **12.2b An SMS to the workshop for each new order**, in a group of its own the owner turns off; to whom is asked in its plan. Before 11.7c,
  since from then on orders come at any hour.
- **12.1b «سفارش‌های من» and the saved addresses.** *Done when:* a customer sees only his own orders, and his second order asks for no address.
- **12.2c The address from a map.** Optional, opened by a button. Neshan turns a point into a Persian address: 600 Toman for a thousand tiles
  and 40,000 for a thousand addresses, so about 35,000 Toman a month at 300 uses, each of 60 tiles and two addresses (its price page,
  1405/10/08). Its questions page forbids keeping its answers, so whether an address it wrote may stay on an order is asked of it first. If
  not, or if another company's map is not wanted in the store: OpenStreetMap's Iran on our own server, 590 MB, which gives the point alone.
- **12.2d Stock.** Reserved when finished bags are counted (6.6). Was before 12.3; until 6.6 the workshop's «تمام شد» stands for it (1405/10/08), and a bag
  paid for that is not there is sewn or paid back, which 12.3's plan asks the workshop about. *Done when:* two buyers
  cannot buy the last piece.
- **12.3 Payment gateway.** Iranian gateway adapter, verification, failed and abandoned payments
  release stock. *Done when:* the gateway's sandbox covers success, failure and double callback.
  **Zarinpal's rules on the domain, read 1405/10/10** when the developer brought its guide to a subdomain of one's own. Shaparak wants three things on the one
  domain the gateway is registered for: the page the payment starts from, as the browser tells it (the referrer), the page that asks for the payment, and the
  page the buyer comes back to; otherwise the payment is stopped, and the gateway may be suspended
  ([the rule](https://www.zarinpal.com/blog/?p=7842), [an empty referrer](https://www.zarinpal.com/blog/?p=8224), errors -14 and -18 of
  [its list](https://www.zarinpal.com/docs/paymentGateway/errorList.html)). So:
  - **No `pay.yalfan.ir`.** It is for a shop with no site of its own, whose pages Zarinpal hosts, or for an app or a bot. The store is on `yalfan.ir`, starts the payment
    there and takes the buyer back there, and `www` is led to it. A name under our domain in another company's hands is one more thing to guard, for nothing.
    The gateway is registered for `yalfan.ir`.
  - **The store tells other sites nothing of itself today** (`Referrer-Policy: same-origin`, ADR 0098 point 5), so the referrer would come empty and the payment could be
    stopped. 12.3 changes it to `strict-origin`: the store's name alone, never the page's address, which is what Zarinpal's guide takes. Not `no-referrer`: that broke the cart's forms.
  - **`form-action 'self'`** in the store's policy stops a form that is led on to another site, as the button would be with no script; a plain link to the gateway, or
    its name in the checkout's policy, is settled in the plan. Zarinpal warns of 301 and 302 on the way as well: some lose the referrer.
  - **The server's address is registered too.** Zarinpal asks for it first and goes no further without it (the developer, 1405/10/10); since 1405/06/15 Shaparak takes a
    payment only from an address registered for the gateway, five at most ([its guide](https://www.zarinpal.com/blog/?p=8795)). It is the address our requests leave the
    server from, not the one the site is seen at; ours should be one and the same, checked from inside the server before 12.3 goes live. A server that moves has its new
    address registered first, or nobody can pay: 12.3 writes that into docs/server.md, without the address. A trial from the developer's own computer is likely refused, so
    12.3 is tried in Zarinpal's sandbox and then from the server.
- **12.4 Fulfilment.** Packing list, shipment, tracking code, status SMS. *Done when:* an order
  goes from paid to delivered in the panel.
- **12.5 Foreign visitors.** In ar and en, "pay" is replaced by "request a proforma", which lands
  in the panel as a lead. *Done when:* no payment button is reachable in ar or en.

### Marketing track (ongoing, not a build task)

Asked by the developer on 1405/08/24. Ranking and advertising are continuous work with a monthly
budget, not something that is finished once, so they sit beside the phases:
- **Ongoing SEO:** content, internal links, fixing what Search Console reports. Ranking takes
  months and cannot be promised.
- **Product feed (code, one task when needed):** an export of products and prices for Iranian
  price-comparison and marketplace sites.
- **Advertising:** Iranian ad networks and large sites, marketplaces, Instagram. Google Ads is
  not directly available to an Iranian business. Which channels and what budget is the owner's
  decision.

## Phase 13 — Store: wholesale and custom orders

Goal: shops and foreign buyers order in bulk, and bulk orders drive production.

- **13.1 Wholesale accounts.** Application, approval in the panel, price tier. *Done when:* an
  approved buyer sees wholesale prices and minimum quantities.
- **13.2 Wholesale ordering.** Quantity grid per colour, proforma, order on approval.
  *Done when:* a 500-piece order is placed in a few steps.
- **13.3 Wholesale panel.** Own orders, production status, invoices, balance. *Done when:* a buyer
  sees how far his order is.
- **13.4 Custom production requests.** Colours, quantity, own logo, files; quote from the panel.
  *Done when:* an accepted quote becomes a sales order and a production order.
- **13.5 Translation pass.** Real Arabic and English content for the products that sell abroad.
  *Done when:* the chosen products are complete in all three languages.

## Phase 14 — Hardening

- **14.1 Security review.** Auth, permissions, uploads, rate limits, dependency audit, and a
  secret scan of the whole git history with gitleaks. Why gitleaks (added 1405/09/02): the check
  on that day was a hand-written grep over 16 commits and found nothing, but gitleaks knows far
  more key formats than a hand-written pattern.
  *Done when:* the review's findings are fixed or accepted in writing.
- **14.2 Performance.** Realistic data volume, slow-query review, indexes, page weight on mobile
  internet. *Done when:* the main screens stay fast with three years of data.
- **14.3 Monitoring.** Uptime check, error alerts, disk and backup alerts. *Done when:* a failed
  backup sends an alert.
- **14.4 Documentation.** Deployment runbook, business rules, operator guide in Persian.
  *Done when:* the documents match the running system.

## Phase 15 — Payouts through the bank

Goal: the owner ticks who gets paid, approves once, and the money goes out and is recorded,
with no hand transfers. Design: docs/ARCHITECTURE.md 7.5.

Decided by the developer on 1405/08/24: the target is **API payout**, the design is
**bank-agnostic**, and feasibility is checked afterwards. The tasks are ordered so that nothing
built is wasted whatever 15.0 finds: 15.1 to 15.5 are needed by every outcome, and only 15.6
depends on a provider saying yes.

**When (decided 1405/08/24):** this is the last management phase, built after the panel and the
store are live and their bugs are fixed (Phase 14). There is no hurry. Why last: it is the one
feature that can lose real money, so it goes on top of a system that has already proved itself;
and the likely providers want eNamad and a payment gateway first, which only exist after
Phase 12. Until then payments are made by hand and recorded in the panel (2.6).

**Prepared from the start**, so this phase adds a module and changes nothing underneath:
- 1.3 and 1.4 store each contractor's and worker's IBAN (optional, validated, encrypted).
- 2.6 records every advance and payment as a bank transfer with the IBAN copied, the day and the
  bank's reference (ADR 0039), so a payment made by a payout item later is the same kind of record
  as one typed by the operator.
- 2.7 settlements and 5.5 payslips end in "approved and unpaid" amounts, which is exactly what a
  payout batch is built from.
- 12.3 chooses the store's payment gateway with payouts in mind (same provider if possible).

Open questions: is the workshop a registered company or does the owner work as an individual
(most bank APIs are offered to registered companies); the owner's bank; how often contractors
are paid today and how (cash, card transfer); who besides the owner may approve.

- **15.0 Feasibility (no code; best done together with the gateway choice in Phase 12).** For the owner's bank and for two or three
  licensed payment providers find out, from the provider itself and in writing where possible:
  who may sign up (individual or company only), required documents, whether payouts to third
  parties (wages, contractors) are allowed, from which account the money leaves, the APIs offered
  (group transfer, per-transfer status, balance, IBAN holder inquiry, statement), fees, ceilings,
  settlement timing, a sandbox. The developer's ChatGPT research of 1405/08/24 (named banks,
  an open-banking platform, a payment provider, transfer ceilings) is a list of leads, **not yet
  verified**; each claim is checked here. ADR 0010. *Done when:* a comparison table with real
  terms and a go or no-go for API payout.
  Lead added 1405/08/24 from a Jibit article the developer supplied (a marketing page, not API
  documentation, undated): it describes payout by panel or API, single or in batches, as an
  interbank cycle transfer to any IBAN or as an instant transfer, from a balance topped up at the
  provider, plus inquiry services (IBAN holder, card to IBAN, national ID against mobile number).
  It names brokers, exchanges and online selling platforms as its customers and ties its side
  services to having its payment gateway. So ask them exactly: can a workshop sign up, as an
  individual or only as a company; is a payment gateway (and so eNamad) a precondition; is paying
  wages and contractors an allowed use; how is the balance topped up; fees per transfer for each
  method; ceilings; does the API accept an idempotency key and give per-transfer status and the
  balance; is there a sandbox. If the answer is yes, the store's payment gateway (Phase 12) and
  payouts may be the same provider, which would be one contract instead of two.
- **15.1 Payee bank accounts.** IBAN with checksum validation, encrypted storage, masked display,
  verification state, holding period after a change, audit. *Done when:* an unverified or
  just-changed IBAN cannot be put in a batch.
  Decided by the developer on 1405/09/02 (ADR 0020): the IBAN is verified against the holder's
  **national ID**, so this task adds the national ID to contractors and workers (they have none
  until then, because nothing else uses it).
- **15.2 Payout batch.** Build a batch from approved, unpaid payroll, settlements and advances;
  per-item idempotency key and status; checks (duplicates, ceilings, total against balance);
  owner approval. *Done when:* the same payable can never be in two open batches.
- **15.3 Provider port and file adapter.** `IPayoutProvider` with capability flags, and
  `BankFileProvider` that writes the bank's group-transfer file. *Done when:* a five-person batch
  produces a file the bank's own checker accepts.
- **15.4 Settlement.** Item confirmed settled posts the ledger entry and sends the SMS; failed or
  returned makes the amount payable again; a batch can be partly settled. *Done when:* tests
  cover all-settled, partly failed, returned after settlement.
- **15.5 Panel screens.** Tick payees, see total against balance, approve, watch each item's
  status. *Done when:* the owner pays a test batch end to end from his phone.
- **15.6 First API adapter (only after a go from 15.0).** Submit, status polling job, balance,
  IBAN inquiry if offered. *Done when:* the provider's sandbox passes: success, timeout then
  re-query without double payment, partial failure, duplicate submit refused.
- **15.7 Reconciliation.** Statement by API or file import (reading it may come earlier, as 7.1d), matched to items by bank reference;
  differences listed. *Done when:* a statement with one missing and one extra line is caught.
- **15.8 Safety.** Dedicated payout account, one-time code on approval, daily ceiling, alert on
  every submitted batch, a kill switch that stops all payouts. *Done when:* each guard has a test
  that proves it blocks.

## Later ideas (not planned)

- QR labels on work-order batches, scanned on return, so receiving needs no typing.
- A photo attached to a QC reject, visible to the contractor in the app.
- The contractor confirms in the app what he was handed, so both sides have the same record.
- A nightly summary to the owner: today's output, who was absent, what is due tomorrow.
- A wall screen in the workshop for the live board.

## Open questions, all in one place

| # | Question | Blocks |
|---|---|---|
| Q.1 | Real stages of making a bag, and which are done outside. **Answered 1405/09/01:** cutting (in-house only), sewing (contractors or in-house day-wage workers), packing; one shared list, no route per model (ADR 0018) | Phase 1 |
| Q.2 | Contractor pay method and rates; what happens to rejects. **Method answered 1405/09/02:** by the piece, per model and stage (ADR 0021). **Rejects answered 1405/09/06:** a bad piece goes back to be fixed and only pieces done right are paid; a payment warns while pieces are out for rework, but is not refused. **Answered 1405/09/08:** a rate per model and part, not stage (parts in 2.0b, ADR 0033; rates in 2.0c); another rate may be given to one contractor on one work order | Phase 2 |
| Q.3 | Stored money unit: Toman or Rial. **Answered 1405/08/24: Rial, everywhere** (stored and shown), ADR 0002. **Added 1405/09/02:** under every Rial amount shown, its Toman equivalent and its words in Toman (ADR 0002 point 9). **Changed 1405/09/04:** only the words in Toman, no Toman figure (ADR 0024) | 0.3 |
| Q.4 | Do contractors receive raw material or cut pieces. **Answered 1405/09/06:** cut pieces and the hardware; what is handed over is tracked with stock in Phase 6. **Changed 1405/10/05:** the cut cloth alone, no hardware, and not tracked apart from the work order (6.5, dropped) | Phase 2 / 6 |
| Q.5 | Shift hours, grace period, overtime, leave rules. **Partly answered 1405/09/08:** a number of leave days per worker (not given yet); each minute late takes three minutes off the pay; the pay is calculated by the system | Phase 4 |
| Q.6 | In-house pay types; legal deductions in scope or not. **Pay type answered 1405/09/02: a day wage**; legal deductions still open | Phase 5 |
| Q.7 | Wholesale price tiers, credit and return policy | Phase 8 |
| Q.8 | Third language is English (assumed) | Phase 11 |
| Q.9 | Where the store is served from for foreign visitors | Phase 11 |
| Q.10 | Number of models and colours today. **Answered 1405/09/01: many** (no exact count); models have no codes today; a bag is model + fabric + colour + optional size (see Phase 1) | Phase 1 |
| Q.11 | Registered company or individual; which bank. **Partly answered 1405/10/07:** no registered company, the account is a person's; which bank the developer does not know, to be asked of the owner | 7.1d / 12.3 / 15.0 |
| Q.12 | How often and how contractors are paid today. **Answered 1405/09/06:** advances at the owner's discretion; the settlement after the work is checked; never cash, always to the contractor's IBAN | Phase 2 |
| Q.13 | Two users saving the same record from two open pages: is "the last save wins" accepted (three office users, every change audited), or does each edit carry the row's version so a save from a stale page is refused? Found by the review of 1.6.4 (ADR 0025). **Answered 1405/09/06:** a record holding counts or money refuses a save from a stale page; the Phase 1 lists keep "the last save wins" | Before Phase 2 |
| Q.14 | A worker's purchases from the workshop charged to his account (said 1405/09/09, again 1405/09/16): who buys (in-house workers, contractors or both), at which price (retail, wholesale, cost), whether it is a sales order whose customer is the worker, and whether in-house workers have an account by then (Phase 5) | Phase 8 |
| Q.15 | Loans to a worker, paid back from his account (said 1405/09/16; only noted, nothing decided): who can get one (in-house workers, contractors or both); how it differs from an advance (2.6 for contractors, 5.3 for in-house workers), which comes off the balance at once: paid back in instalments or not, and who sets each instalment; whether an instalment can be skipped in a hard month; what happens to the rest when the worker leaves. Until it is decided, a loan to a contractor can only be typed as an advance. **1405/09/19:** the developer named loans to workers, «چ ثابت چ کنتراتی», among what is added little by little after the contractor's app, so both may get one; the rest is still open | Phase 5 (earlier if contractors get loans) |
| Q.16 | Each staff member's own permissions, given by the owner (said 1405/09/20, for the SMS switches: «صاحب کارگاه بتونه که همه دسترسی ها رو داشته باشه … بقیه باید جدا بهشون دسترسی های خاص خودشون داده بشه»). Today the panel has three fixed roles (Owner, Manager, Operator; docs/ARCHITECTURE.md, "Fine-grained permissions on top"). Open: which rights are given one by one, whether the owner gives them from a screen, and whether it is needed before the go-live (3.5); a task of its own once answered. **Answered 1405/09/23: not before the go-live** («نه پیش از راه اندازی دسترسی خاصی نداریم»): the go-live runs on the three fixed roles, so Q.16 no longer holds 3.5 back; which rights are given one by one, and how, is asked again when the developer brings it up | After 3.5 |
