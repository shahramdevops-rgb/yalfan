#!/usr/bin/env bash
# One restore into an empty database (ADR 0045 points 24 to 37, task 3.3b). Runs in the compose's
# one-shot `restore` service, from the database image, so pg_restore is the server's own version.
# Started by scripts/restore.ps1, which decrypts a backup on the developer's machine (the only
# place its private key is) and streams the plaintext dump to this script's standard input.
#
#   yalfan-restore --check   only says whether the database can take a restore; nothing is read
#   yalfan-restore           reads the dump on standard input and restores it; RESTORE_SHA256 is
#                            the manifest's dump.sha256
#
# Refused, before anything is read: a database that holds any table, sequence or view (a restore
# never replaces data: emptying a database is a person's own step, docs/server.md), and one
# without the role yalfan_app, which the dump grants its rights to (ADR 0008 point 5). Then the
# dump must have the manifest's SHA-256 and be one pg_restore reads; it is restored in one
# transaction, so a restore that fails half way leaves the database as empty as it was.
#
# The dump stays in /tmp, a tmpfs in memory, so no plaintext copy is written to a file on disk
# (memory may still be swapped out, like the database's own pages).
set -euo pipefail
umask 077
export LC_ALL=C

fail() {
    echo "restore failed: $1" >&2
    exit 1
}

check_only=false
case "${1:-}" in
    --check) check_only=true ;;
    "") ;;
    *) fail "unknown argument '$1'; the only one is --check" ;;
esac

expected="${RESTORE_SHA256:-}"
if ! $check_only; then
    [[ "$expected" =~ ^[0-9a-f]{64}$ ]] || fail "RESTORE_SHA256 must be the manifest's dump.sha256, 64 hex digits"
    [[ ! -t 0 ]] || fail "the dump must come on standard input"
fi

# As the table owner over the data network, because the restore creates the tables and owns them,
# as the migrate step does; libpq takes the password from PGPASSWORD (deploy/compose.yml).
connect=(--host=db --username=yalfan --dbname=yalfan --no-password)
ask() { psql "${connect[@]}" --no-psqlrc --tuples-only --no-align -v ON_ERROR_STOP=1 --command "$1"; }

roles="$(ask "SELECT count(*) FROM pg_roles WHERE rolname = 'yalfan_app'")" || fail "the database does not answer"
[[ "$roles" == 1 ]] ||
    fail "the role yalfan_app does not exist; the database image creates it on its first start, from YALFAN_APP_PASSWORD"
# Every relation outside PostgreSQL's own schemas: tables, sequences, views, in any schema.
held="$(ask "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname !~ '^pg_(toast|temp)'")"
[[ "$held" == 0 ]] ||
    fail "the database is not empty ($held tables, sequences or views): a restore goes only into an empty one (docs/server.md, part 2)"

if $check_only; then
    echo "restore: the database is empty and yalfan_app exists"
    exit 0
fi

work="$(mktemp -d /tmp/restore.XXXXXX)"
trap 'rm -rf "$work"' EXIT
cat > "$work/dump"
[[ -s "$work/dump" ]] || fail "nothing came on standard input"
actual="$(sha256sum "$work/dump" | cut -c1-64)"
[[ "$actual" == "$expected" ]] || fail "the dump's SHA-256 is $actual where the manifest says $expected"
tables="$(pg_restore --list "$work/dump" 2> /dev/null | grep -c ' TABLE DATA ')" || fail "pg_restore cannot read the dump"

pg_restore "${connect[@]}" --single-transaction --exit-on-error "$work/dump" || fail "pg_restore stopped; nothing was restored"
echo "restore: $tables tables restored, $(stat -c %s "$work/dump") bytes"
