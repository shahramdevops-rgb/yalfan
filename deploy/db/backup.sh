#!/usr/bin/env bash
# One backup of the database (ADR 0045): an encrypted dump and its manifest in /backups, the
# newest BACKUP_KEEP (14) kept. Runs in the compose's one-shot `backup` service, from the database
# image, so pg_dump is the server's own version; started each night by the systemd timer
# yalfan-backup (deploy/systemd), and by hand before anything risky (docs/server.md, part 2).
#
# What it writes, named by the dump's time in UTC:
#   yalfan-20261209T233000Z.dump.gpg   pg_dump's custom format, encrypted with the public key baked
#                                      into this image (deploy/db/backup-key.asc)
#   yalfan-20261209T233000Z.manifest   what is inside, in plain text, with no personal data
# The manifest is written last, so a dump without one is unfinished: it is never pulled, and the
# next run deletes it.
#
# The plaintext dump stays in /tmp, a tmpfs in memory, until it is encrypted, so no unencrypted
# copy is ever written to a file on disk (memory may still be swapped out, like the database's own
# pages, which are plaintext on the same disk); the server holds no key that decrypts what is
# written.
set -euo pipefail
umask 077
export LC_ALL=C

key="${BACKUP_KEY:-/etc/yalfan/backup-key.asc}"
keep="${BACKUP_KEEP:-14}"
out=/backups

fail() {
    echo "backup failed: $1" >&2
    exit 1
}

[[ "$keep" =~ ^[1-9][0-9]{0,3}$ ]] || fail "BACKUP_KEEP must be a whole number from 1 to 9999, not '$keep'"
[[ -r "$key" ]] || fail "no public key at $key"
# Written as the directory's owner (the systemd unit passes --user), so the files stay its own.
unwritable="$out is not a directory this user ($(id -u)) can write: run with --user \"\$(id -u):\$(id -g)\" of its owner"
[[ -d "$out" && -w "$out" ]] || fail "$unwritable"

# One run at a time: a backup by hand during the nightly one would otherwise delete its parts.
if ! { exec 9> "$out/.lock"; } 2> /dev/null; then fail "$unwritable"; fi
flock --nonblock 9 || fail "another backup is running in $out"

work="$(mktemp -d /tmp/backup.XXXXXX)"
trap 'rm -rf "$work"' EXIT
export GNUPGHOME="$work/gnupg"
mkdir -m 700 "$GNUPGHOME"

# The key: one key, able to encrypt. Its fingerprint goes into the manifest, so each backup names
# the key that opens it.
listing="$(gpg --batch --with-colons --show-keys "$key" 2> /dev/null)" || fail "$key is not a public key gpg can read"
[[ "$(grep -c '^pub:' <<< "$listing")" == 1 ]] || fail "$key must hold exactly one key"
awk -F: '$1 == "pub" && $12 ~ /E/ { found = 1 } END { exit !found }' <<< "$listing" ||
    fail "$key cannot encrypt (no usable encryption subkey)"
fingerprint="$(awk -F: '$1 == "fpr" { print $10; exit }' <<< "$listing")"

now="$(date -u +%s)"
name="yalfan-$(date -u -d "@$now" +%Y%m%dT%H%M%SZ)"
created="$(date -u -d "@$now" +%Y-%m-%dT%H:%M:%SZ)"
[[ ! -e "$out/$name.manifest" && ! -e "$out/$name.dump.gpg" ]] || fail "a backup named $name exists already"

# Left by a run that stopped half way: parts, and dumps whose manifest was never written.
find "$out" -maxdepth 1 -type f -name '.yalfan-*.part' -delete
for dump in "$out"/yalfan-*.dump.gpg; do
    if [[ -e "$dump" && ! -e "${dump%.dump.gpg}.manifest" ]]; then rm -f -- "$dump"; fi
done

# As the table owner over the data network, because only it reads every table, the migrations'
# history included; libpq takes the password from PGPASSWORD (deploy/compose.yml).
pg_dump --host=db --username=yalfan --dbname=yalfan --no-password --format=custom --file="$work/dump"

# Rows per table, counted from the dump itself rather than asked of the database, so a row written
# while the dump ran cannot make the two disagree. In COPY's text format each row is one line (a
# newline inside a value is written \n) and a table's rows end with a line holding only \. ,
# which no row can be (a backslash inside a value is written \\). A table's header is looked for
# only between tables, because a row may itself read like one (found by the review). The newest
# migration is the greatest id in the migrations' history, whose ids begin with their time.
pg_restore --data-only --file=- "$work/dump" | awk -v migrationFile="$work/migration" '
    !inside && /^COPY / && / FROM stdin;$/ { table = $2; gsub(/"/, "", table); rows = 0; inside = 1; next }
    inside && $0 == "\\." { print table, rows; inside = 0; next }
    inside {
        rows++
        if (table ~ /\.__EFMigrationsHistory$/) { split($0, field, "\t"); if (field[1] > last) last = field[1] }
    }
    END { print last > migrationFile }
' > "$work/rows"
[[ -s "$work/rows" ]] || fail "the dump holds no table"
server_version="$(pg_restore --list "$work/dump" | sed -n 's/^;[[:space:]]*Dumped from database version: \([^ ]*\).*/\1/p')"

gpg --batch --quiet --no-tty --trust-model always --compress-algo none \
    --recipient-file "$key" --output "$work/dump.gpg" --encrypt "$work/dump"

dump_sha256="$(sha256sum "$work/dump" | cut -c1-64)"
file_sha256="$(sha256sum "$work/dump.gpg" | cut -c1-64)"
file_bytes="$(stat -c %s "$work/dump.gpg")"

{
    echo "format=yalfan-backup 1"
    echo "name=$name"
    echo "created=$created"
    echo "release=${YALFAN_TAG:-}"
    echo "postgres=$server_version"
    echo "migration=$(cat "$work/migration")"
    echo "key=$fingerprint"
    echo "file=$name.dump.gpg"
    echo "file.bytes=$file_bytes"
    echo "file.sha256=$file_sha256"
    echo "dump.sha256=$dump_sha256"
    awk '{ print "rows." $1 "=" $2 }' "$work/rows"
} > "$work/manifest"

# Into place by rename, the dump first, so neither is ever seen half written.
cp "$work/dump.gpg" "$out/.$name.dump.gpg.part"
mv "$out/.$name.dump.gpg.part" "$out/$name.dump.gpg"
cp "$work/manifest" "$out/.$name.manifest.part"
mv "$out/.$name.manifest.part" "$out/$name.manifest"

# The newest $keep stay. An older one goes manifest first, so a half-deleted backup is never taken
# for a finished one. Names sort by time.
mapfile -t manifests < <(find "$out" -maxdepth 1 -type f -name 'yalfan-*.manifest' -printf '%f\n' | sort)
excess=$((${#manifests[@]} - keep))
for ((i = 0; i < excess; i++)); do
    base="${manifests[i]%.manifest}"
    rm -f -- "$out/$base.manifest" "$out/$base.dump.gpg"
done
kept=$((${#manifests[@]} < keep ? ${#manifests[@]} : keep))

tables="$(wc -l < "$work/rows")"
rows="$(awk '{ total += $2 } END { print total + 0 }' "$work/rows")"
echo "backup $name: $file_bytes bytes encrypted for key $fingerprint; $tables tables, $rows rows; $kept kept"
