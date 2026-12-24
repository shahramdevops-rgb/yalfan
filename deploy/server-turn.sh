# The server's turn (ADR 0086): one deploy at a time on the machine Yalfan shares with the developer's
# personal site. Sourced as text: scripts/deploy.ps1 puts it before the bash it runs on the server.
#
# The contract, which the other project's deploy keeps in its own repository:
#   ~/server-turn/lock  An exclusive flock on it, held by the process that changes the server, is the
#                       turn. The kernel gives it back once that process and the children it started
#                       have ended, however they end, so a deploy cut off never leaves the server taken,
#                       and one whose `docker compose` still works keeps it. Something meant to outlive
#                       the deploy is started without the file (9>&-). While the turn is held the file
#                       says by whom, in one line; the holder empties it before letting go.
#   ~/server-turn/log   One line as a deploy starts and one as it ends, in UTC, from both projects:
#                         2026-12-25T10:20:03Z yalfan deploy 6c827c6c58c6: started
#                         2026-12-25T10:22:41Z yalfan deploy 6c827c6c58c6: done
# In the home of the one user both projects deploy as, so neither project's folder holds the other's
# file and nothing needs root.
#
# Exit code 75 (EX_TEMPFAIL) is "somebody else has the turn; nothing was changed".

server_turn="$HOME/server-turn"

turn_refuse() {
    local holder
    holder="$(cat "$server_turn/lock" 2>/dev/null || true)"
    echo "Another deploy has this server's turn: ${holder:-one that has not said its name yet}. Nothing was changed." >&2
    exit 75
}

turn_log() {
    printf '%s %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$1" >> "$server_turn/log"
}

# Stops when somebody has the turn; takes nothing. For a look before a long upload.
look_at_turn() {
    [ -f "$server_turn/lock" ] || return 0
    flock --shared --nonblock "$server_turn/lock" true || turn_refuse
}

# take_turn "yalfan deploy <tag>": takes the turn until this process ends, or stops. Two seconds of
# patience, for somebody's look_at_turn or a deploy that is just ending.
take_turn() {
    local left
    turn_name="$1"
    turn_passed=""
    mkdir -p -m 700 "$server_turn"
    # Opened without emptying it: until the turn is ours, the line in it is the holder's.
    exec 9<> "$server_turn/lock"
    flock --exclusive --timeout 2 9 || turn_refuse
    left="$(cat "$server_turn/lock")"
    if [ -n "$left" ]; then
        turn_log "$left: cut off, it never said its end"
        echo "NOTE: the deploy before this one was cut off, so look at what it left: $left."
    fi
    printf '%s, since %s\n' "$turn_name" "$(date -u +%Y-%m-%dT%H:%M:%SZ)" > "$server_turn/lock"
    turn_log "$turn_name: started"
}

# end_turn <exit code>: for the EXIT trap, so an end is written whether the deploy passed or not. The
# lock itself goes with the process. "done" only once the deploy's last line has set turn_passed: bash
# runs the trap when a signal ends it too (a reboot, a connection that drops), with the exit code of the
# last command, most often 0. Such a one is cut off like a killed one: its name stays, for the next to say.
end_turn() {
    if [ "$1" -ne 0 ]; then turn_log "$turn_name: failed (exit $1)"
    elif [ -n "$turn_passed" ]; then turn_log "$turn_name: done"
    else return 0; fi
    : > "$server_turn/lock"
}
