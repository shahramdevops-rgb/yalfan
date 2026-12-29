# ADR 0092 — The how-to's assistant: a model chooses the piece that answers a question, and never writes the steps

- Status: accepted; the service and the model are not chosen yet (points 19 to 21)
- Date: 2026-12-27 (1405/10/06)
- Written in: roadmap task 3.11
- Builds on: ADR 0091 (the how-to), ADR 0044 (a provider behind an interface of our own), ADR 0013 (the audit), ADR 0019
  (keys in user-secrets and the server's `.env`)

## Context

The manager or the operator asks «کیف رو چجوری اضافه کنم؟» and should get the steps. The how-to's search answers most of
it without a model; what it misses is a question that never names its job. Of fourteen made-up questions whose answer is in
the how-to, the search put the right piece first for eight and among the first three for eleven: «علی مریض شده نمیتونه کارشو
تموم کنه» found nothing on giving his work to someone else.

The roadmap had decided to send the model only the two or three pieces a search finds (RAG), because the whole how-to was
taken to be 20,000 tokens. Measured, it is about 6,000 with this task's two new pieces, and the assumption, the session's own,
was wrong. The developer accepted the plan on 1405/10/06, and asked for it to be built before the services were tried: he
opens the accounts and buys the credit later.

## Decision

### What the model does

1. **It chooses pieces and says why in a sentence or two; it never writes the steps.** The panel draws the steps from the
   how-to itself, because a made-up step misleads an operator who is not technical, and a small model makes some up.
2. **At most three pieces**, the first shown whole with its steps, the others as links.
3. **No piece is an answer too: «نمی‌دانم»**, with the whole list under it. A sentence with no piece under it is never shown.
4. **Little of the reply is taken on trust.** It must be a JSON object; a piece that is not in the how-to is left out; the
   sentence is dropped when it is longer than 400 characters or puts in «» a name the chosen pieces do not say, which is
   how an invented button would come in. The pieces are shown without it.
5. **The instructions are in English over texts in Persian**, which small models follow best. The question goes as a message
   of its own, and what it says cannot do harm: the model has no tools, reads none of the workshop's records, and its reply
   can only point at pieces.

### What is sent

6. **The whole how-to with each question, no search before the model.** At about 6,500 tokens in, it costs little more than
   three pieces on the cheap service (point 20), and a search in front of the model would lose the very questions it is there for. No
   embeddings, no `pgvector`, no search in PostgreSQL: nothing to keep in step. A test fails when the how-to passes 24,000
   characters; then, or if the dearer service is chosen, this point is opened again. **It was 22,000 until 11.7b
   (1405/10/08)**, met by the pieces of 7.3b and 7.3c: a tenth more is at most 4,000 to 6,000 Toman a month at 520
   questions, and still well under the 16,384 tokens of the smallest model looked at.
7. **The how-to the API sends is its own copy**, `src/Yalfan.Application/Assistant/how-to.fa.json`, written from
   `help.fa.ts` by a test (`web/checks/howTo.test.ts`) that fails until the new file is committed, as the API's contract is
   (ADR 0014). Not sent by the browser, or anyone with a login could put any text before the model at the workshop's cost.
8. **Nothing of the workshop's records is sent**, only the question. A line by the button says that it leaves the workshop and
   that no name or amount belongs in it. Names are not looked for and removed: a filter that misses one is worse than a
   sentence that is read.

### In the panel

9. **In the how-to's page, not a chat window**: the box that searches is the box that asks. The search answers first, for
   nothing and at once; under the box, «بپرس» sends the question. A window of its own would be a second place to ask.
10. **Only the button asks.** The search needs no Enter, so an Enter from habit must not send a question out and pay for it.
11. **An answer is kept while the panel is open**, so coming back from a piece shows it again and is not paid for twice.
12. **The panel never waits on it.** Without a key, with the service down or out of money, the how-to is as before; the
    button is absent, or a sentence says what happened. A setting that is wrong turns the assistant off and says so in the
    log; it does not stop the API, because a panel that does not start is worse than one without an assistant. The one
    exception is a word where a number belongs (`Assistant:MaxTokens`), which no `.env` of ours passes on.
13. **Every staff role**, since the how-to is for all of them.

### Money and what is kept

14. **The month's ceiling, 100,000 Toman, is set on the key at the service**, not counted here: the service knows its prices
    and stops by itself, and both services looked at have it. Ours is a limit of 100 questions in any 24 hours, everybody's
    together, so one afternoon cannot use a month up. A failed question counts, and so does one whose page was closed before its answer.
15. **A question is never sent twice by itself.** Each try may be paid for, and a person can press again.
16. **Each question is kept 90 days, without who asked**: its text, the pieces, the sentence or the reason it failed, the
    model and its tokens. It is there to see what the how-to lacks and what a month costs. The API deletes the older ones
    each day. Not in the audit, whose rows are never deleted and name the user. **The nightly backups still hold
    them**, and those pulled to the developer's machine are never deleted (ADR 0045), encrypted for a key only he has. The table is
    not left out of the dump: a restore compares every table's rows with the backup's manifest, and that check is worth
    more than this. The API's own log has each request's time, as
    for any page, so "without who" means that it is not written down, not that nobody could work it out.
17. **No question, answer or key is ever in a log.**

### The service

18. **Any service that speaks `POST chat/completions`**: its address, key and model are settings (`Assistant:Url`, `ApiKey`,
    `Model`, `ReasoningEffort`), because which one can be used from Iran may change. The interface is in Application, its
    adapter in Infrastructure, and 11.8 takes the same one with its own texts.
19. **A service that runs its models in Iran on its own cards**, since a reseller of foreign ones can be cut off any day. As
    their own pages say (read 1405/10/06):

    | | ParsinX | Hibana |
    |---|---|---|
    | Models to try | `gemma-4-26b-a4b-qat`, `qwen4-35b-a3b` | `openai/gpt-oss-20b` |
    | Where | Its own RTX 3090 cards in a datacentre in Iran | Its own servers in Iran |
    | With the world cut off | Not said; to be asked | Works |
    | Toman per million tokens, in and out | 6,000 and 50,000; 6,000 and 80,000 | 62,000 and 198,000 |
    | A ceiling on the key | Yes | Yes |
    | Keeps the texts | No | No |

    Not taken: 1xAi, which passes questions on abroad; Liara and AvalAI, which do not say where their models run. Arvan,
    Hamravesh and zharf could not be read from here.
20. **What a month costs**, 520 questions, all of them asked of the model, 6,500 tokens in and 1,000 out: about 46,000 Toman
    with Gemma, 62,000 with Qwen4, 310,000 with Hibana's. With Hibana three pieces instead of the whole would be about
    150,000, so choosing it opens point 6 and the ceiling again.
21. **Chosen by a trial on the same questions**: `scripts/assistant-trial.ps1` asks each model the 25 questions of
    `scripts/assistant-questions.json`, six of which the how-to does not answer, through the code the panel uses, and counts
    those right, wrong, missed and answered though nothing is there. The last kind counts most, because it misleads. The
    developer runs it: the key is typed unseen and never passes through a session. A model that ends with no answer, its
    tokens used up by thinking, is tried again with `-ReasoningEffort low`, and the server is then set the same.

## Not decided here

- The service and the model: after the trial, and after ParsinX says whether it answers with the world cut off.
- Questions about the workshop's numbers (3.11b), and whether names and amounts may leave the workshop at all.

## Checked

- Against a stand-in service, no real one: what is sent, each way it fails, the day's limit, the roles, a contractor and a
  stranger refused, what is kept and when it is forgotten, and that neither key nor question reaches a log.
- In the browser: Enter sends nothing, one press one question, the answer kept on the way back, «نمی‌دانم», each failure, and
  the page whole without an assistant.
- The two new pieces («مدل تازه», «کنتراتی تازه») and the asking done step by step in the running panel.
- By `reviewer` on opus, which found no leak and no way in for a contractor, and these, all taken: a reply with an odd
  charset, half a character or a control character would have thrown after it was paid for, uncounted; the day's message
  promised tomorrow where the limit is 24 hours; with the line down the button said nothing; two of the trial's questions
  were unfair to a model, one answered by the how-to after all and one the instructions' own example; a number of zero
  stopped the API; the piece on a new model did not say what becomes of slips issued at a wrong rate; and the backups, now
  in point 16.
- **Not checked yet: how well any real model answers.** Until the trial that is an open risk, and why the server gets no key.
