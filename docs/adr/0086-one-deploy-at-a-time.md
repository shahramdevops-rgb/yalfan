# ADR 0086 — One deploy at a time on the server two projects share: a turn both take, held by the kernel, and a log both write

- Status: accepted
- Date: 2026-12-25 (1405/10/04)
- Written in: roadmap task 3.10c
- Builds on: ADR 0008 (the deploy: its survey, its resumable copy, its start script), ADR 0078 (the developer's
  personal site on the same server)

## Context

Since 3.10b two projects are deployed to one machine, each by a session of its own. The developer asked that they
know of each other, so that nothing is done by mistake («از هم باخبر باشن که اشتباهی این کار رو نکنن»). Until now
the sessions told each other, which rests on both being open and on neither forgetting.

What two deploys at once can do: Yalfan's restarts the proxy, so the site's own check over HTTPS fails for a
reason that is not the site's; Yalfan's ends with `docker image prune` while the other may be loading images; both
load the same 3.8 GiB of memory. And two of Yalfan's own, from two sessions: the compose file was copied to
`compose.yml.new` before anything else, so the second's could be put in place by the first, beside the first's tag.

A deploy of Yalfan runs from the developer's machine over several connections (a look, a copy resumed as often as it
breaks, a start); the site's runs on the server in one.

The plan was accepted on 1405/10/04 («بکن شروع کن»), with nothing to be sent to the server for now.

## Decision

1. **The turn is an exclusive `flock` on `~/server-turn/lock`**, held by the process that changes the server. Why the
   kernel's lock and not a file that says "busy": a file outlives a deploy that was cut off, and somebody then has to
   judge whether it is old, while this one goes with its process.
2. **Yalfan holds it for the start script alone, not for the copy.** The start script loads the images, replaces the
   compose file and the tag, starts the stack and removes old images: everything that changes something. The copy
   changes nothing that runs and may take twenty minutes over connections that break, so a turn held through it would
   need a lock that outlives a connection, the very thing point 1 avoids, and would keep the other project waiting
   for nothing.
3. **It is looked at before the copy too**, by the survey, which takes nothing. Why: a deploy that would be refused is
   refused before its upload, not after it.
4. **The second one is refused, not queued**: it says who has the turn and since when, changes nothing and ends with
   exit code 75. Why: whoever started it should see what the other left before going on. Refused after its copy, it
   leaves the file on the server, and the next run does not send it again, unless the release that lends the layers
   not sent (ADR 0008 point 32) has changed meanwhile, as after another deploy of Yalfan's: its file is then another.
5. **The holder's name is in the lock file, and emptied at the end.** So a name found by the one who takes the turn
   next means a deploy that was cut off: it is said, and written in the log. "Done" is written only when the deploy
   reached its last line, not from its exit code: a bash ended by a signal runs its EXIT trap with the code of the
   last command, most often 0 (found by the review).
6. **`~/server-turn/log` gets one line at each start and each end**, passed or failed, from both projects, in UTC.
7. **Both files are in the home of `yalfan`**, the user both projects deploy as. Why: neither project's folder holds
   the other's file, and nothing needs root, so there is no step for the developer.
8. **The contract is text, in `deploy/server-turn.sh`**, and each project keeps it with lines of its own. Why not one
   script installed on the server: it would be a third thing to deploy, and a release rolled back would meet a
   version it does not know.
9. **The release's compose travels inside the start script**, no more as a file copied before it, so it is written
   with the turn held. This closes the fault between two of Yalfan's own deploys.
10. **Copies left on the server by a deploy given up on are removed once a day old**, where every one was removed
    after any deploy that passed. Why: a younger one may belong to a deploy still sending, or to one just refused.
11. **Not in the turn:** the restore, a change of `.env`, a restart, a reboot, both nightly backups. The first four are
    done by hand and rarely, and the sessions still tell each other (docs/server.md); the backups change nothing that
    a deploy does, and a deploy at three in the morning is not made.

## Consequences

- **The site's half is its own**, in its repository and with the developer's yes there. Its session read the contract
  on 1405/10/04, changed nothing in it, and said the same day that its half is built and tried against
  `deploy/server-turn.sh`, both ways; not released. Its images will come as a file, `/opt/personalsite/personalsite-<version>.tar.gz`,
  sent outside the turn and loaded inside it, so such a file alone does not mean a deploy at work.
- **Its half counts only once a release that has it is checked out on the server** (said by its session): its script
  comes with the release, so the deploy that brings it still runs the old one, and a rollback before it has none.
- **A child keeps the turn** (said by its session): when a deploy is killed and its `docker compose` still works, the
  server stays taken until that ends too, which is right. Something meant to go on after a deploy must be started
  without the lock's file (`9>&-`); neither deploy starts such a thing.
- A rollback of Yalfan runs today's `deploy.ps1`, so it takes the turn whatever release it goes back to.

## Tested

In the stack check, so on every push in CI (`Invoke-TurnChecks`): the survey and the start script as `deploy.ps1` has
them, run in a container with a `docker` that only answers, the other project a stand-in with lines of its own. A
second deploy refused at the look and at the start by the first's name, the compose, the tag and the file sent
untouched; the turn held both ways between the projects; given back after a deploy that passed, failed, was killed or
was ended by a signal; the log's lines as expected. Each of seven faults put into a copy of the code (no turn taken, no
look, no lock, no end written, "done" from the exit code, the compose written first, the copy removed at once) turned at least one of the four red.

By hand, the whole of `deploy.ps1` over real ssh and sftp to a throwaway container, `docker` again a stand-in: refused
before the copy, with nothing sent; refused after 288 MiB had been copied, the file kept; then passed without sending
it again, the compose byte for byte the repository's. Not yet run on the server: with the next release.

## Review

`reviewer` on sonnet found nothing that breaks a deploy or lets two hold the turn. Its two findings, both taken:
1. A deploy ended by a signal was logged as done and its name emptied (point 5). The check cut one only with `KILL`,
   which runs no trap; it ends one with `TERM` too.
2. "Not sent again" was said without its exception (point 4), here, in the runbook and in the script's own message.
