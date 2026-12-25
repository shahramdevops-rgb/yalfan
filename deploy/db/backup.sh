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
# Then the bags' photos (ADR 0074), from the photos' volume, mounted read only at /photos: each
# photo's folder, as the API made it (ADR 0067), once, since a photo never changes:
#   photos/<id>.tar.gpg                the folder in a tar, encrypted for the same key
#   photos/<id>.manifest               what is inside, written last, as for the dump
#   photos/<id>.gone                   beside a photo taken off (its folder gone, its row in the
#                                      night's dump taken off or none): the time of the run that
#                                      first found it gone; its backup goes once no database backup
#                                      kept here was made before that
#   photos/status                      the run's counts, among them the photos the database still
#                                      uses whose folder is missing, which the server check reads
#
# The plaintext dump stays in /tmp, a tmpfs in memory, until it is encrypted, and a photo's tar
# goes straight from tar to gpg, so no unencrypted copy is ever written to a file on disk (memory
# may still be swapped out, like the database's own pages, which are plaintext on the same disk);
# the server holds no key that decrypts what is written.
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

# The bags' photos (ADR 0074), only now: the night's dump is whole whatever happens to them. Each
# photo once, by its id, since a photo never changes (another photo is another id, ADR 0067); again
# only when its backup was made for another key, or its file is not the size its manifest says.
photos_in=/photos
photos_out="$out/photos"
[[ -d "$photos_in" && -r "$photos_in" && -x "$photos_in" ]] ||
    fail "no photos' volume this user ($(id -u)) can read at $photos_in (deploy/compose.yml mounts it)"
[[ -d "$photos_out" ]] || mkdir -m 700 "$photos_out"

# Left by a run that stopped half way: parts, photos whose manifest was never written, and the
# marks of photos whose backup is gone.
find "$photos_out" -maxdepth 1 -type f -name '.*.part' -delete
for file in "$photos_out"/*.tar.gpg; do
    if [[ -e "$file" && ! -e "${file%.tar.gpg}.manifest" ]]; then rm -f -- "$file"; fi
done
for file in "$photos_out"/*.gone; do
    if [[ -e "$file" && ! -e "${file%.gone}.manifest" ]]; then rm -f -- "$file"; fi
done

# What the night's dump says of each photo: its row in use, or taken off (removed_at set, ADR 0067
# point 20). A folder missing means the photo is gone only when its row is taken off or there is
# none; a row still in use whose folder is missing is a fault to repair (a volume lost, a removal
# stopped half way), and its backup is what repairs it, so it is never let go (found by the review).
# The dump is the night's own, in memory, so the rows and the folders are read the same night.
# Two tables hold photos, the bags' and the store's first page's (ADR 0087), and both must be read: a
# photo of a table left out would look like one with no row, and be let go once its folder is lost.
if ! pg_restore --data-only --table=product_photos --table=store_page_photos --file=- "$work/dump" | awk '
    !inside && /^COPY / && / FROM stdin;$/ {
        columns = $0
        sub(/^[^(]*\(/, "", columns)
        sub(/\) FROM stdin;$/, "", columns)
        n = split(columns, names, ", ")
        idc = rc = 0
        for (i = 1; i <= n; i++) {
            gsub(/"/, "", names[i])
            if (names[i] == "id") idc = i
            if (names[i] == "removed_at") rc = i
        }
        if (idc && rc) seen++
        inside = 1
        next
    }
    inside && $0 == "\\." { inside = 0; next }
    inside { split($0, field, "\t"); print field[idc], (field[rc] == "\\N" ? "used" : "removed") }
    END { if (seen != 2) exit 3 }
' > "$work/photo-rows"; then
    fail "the dump does not hold both tables product_photos and store_page_photos with the columns id and removed_at"
fi
declare -A row
while read -r id state; do row[$id]="$state"; done < "$work/photo-rows"

# What is backed up already: each manifest's key and size, and each file's own size. Read into names
# of their own: read empties its variables at the end, and $key is the public key's path.
declare -A backed_key backed_bytes held_bytes
while read -r backed_id backed_fpr backed_size; do
    backed_key[$backed_id]="$backed_fpr"
    backed_bytes[$backed_id]="$backed_size"
done < <(find "$photos_out" -maxdepth 1 -type f -name '*.manifest' -print0 | xargs -0 -r awk -F= '
    FNR == 1 { if (id != "") print id, key, bytes; id = FILENAME; sub(/^.*\//, "", id); sub(/\.manifest$/, "", id); key = "-"; bytes = "-" }
    $1 == "key" { key = $2 }
    $1 == "file.bytes" { bytes = $2 }
    END { if (id != "") print id, key, bytes }
')
while read -r held_name held_size; do held_bytes[${held_name%.tar.gpg}]="$held_size"; done < <(
    find "$photos_out" -maxdepth 1 -type f -name '*.tar.gpg' -printf '%f %s\n')

# A finished photo is a folder named by its id alone: one being made is <id>.making until it is
# moved into place whole (ADR 0067), so it is never taken half made. Listed into a file, so a
# folder that cannot be read fails the run instead of looking empty.
find "$photos_in" -mindepth 1 -maxdepth 1 -type d -printf '%f\n' > "$work/folders" || fail "$photos_in cannot be listed"
mapfile -t ids < <(grep -E '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$' "$work/folders" | sort)

# The tar's own SHA-256, taken on its way to gpg, for the restore to check what it decrypts.
mkfifo "$work/tar"
made=0
again=0
for id in "${ids[@]}"; do
    if [[ "${backed_key[$id]:-}" == "$fingerprint" && "${held_bytes[$id]:-none}" == "${backed_bytes[$id]:-}" ]]; then continue; fi
    # Taken off just now, it counts none, and tar below finds it gone.
    files="$(find "$photos_in/$id" -type f 2> /dev/null | wc -l)" || true
    part="$photos_out/.$id.tar.gpg.part"
    sha256sum < "$work/tar" > "$work/tar.sha256" &
    hasher=$!
    if ! tar --create --file=- --directory="$photos_in" --sort=name --numeric-owner -- "$id" 2> "$work/tar.err" |
        tee "$work/tar" |
        gpg --batch --quiet --no-tty --trust-model always --compress-algo none \
            --recipient-file "$key" --output "$part" --encrypt; then
        wait "$hasher" || true
        rm -f -- "$part"
        # Taken off while it was read: there is nothing left to keep.
        if [[ ! -d "$photos_in/$id" ]]; then continue; fi
        # Else unreadable, or gpg could not write it (its own words are above, a full disk among them).
        fail "the photo $id could not be backed up: $(head -c 500 "$work/tar.err")"
    fi
    wait "$hasher" || fail "the photo $id's tar could not be hashed"
    # Each value checked before it is written, since a manifest is never written again for nothing.
    file_bytes="$(stat -c %s "$part")"
    file_sum="$(sha256sum "$part" | cut -c1-64)"
    tar_sum="$(cut -c1-64 "$work/tar.sha256")"
    [[ "$file_bytes" =~ ^[0-9]+$ && "$file_sum" =~ ^[0-9a-f]{64}$ && "$tar_sum" =~ ^[0-9a-f]{64}$ ]] ||
        fail "the photo $id's backup could not be measured"
    {
        echo "format=yalfan-photo 1"
        echo "photo=$id"
        echo "created=$created"
        echo "key=$fingerprint"
        echo "files=$files"
        echo "file=$id.tar.gpg"
        echo "file.bytes=$file_bytes"
        echo "file.sha256=$file_sum"
        echo "tar.sha256=$tar_sum"
    } > "$photos_out/.$id.manifest.part"
    # On the disk before it is named, so a power cut never leaves a named photo empty.
    sync -- "$part" "$photos_out/.$id.manifest.part"
    # Made again: the old manifest goes first, so the old manifest never names the new file. Then the
    # photo, then its manifest, as for the dump.
    if [[ -e "$photos_out/$id.manifest" ]]; then
        rm -f -- "$photos_out/$id.manifest"
        again=$((again + 1))
    else
        made=$((made + 1))
    fi
    mv -- "$part" "$photos_out/$id.tar.gpg"
    mv -- "$photos_out/.$id.manifest.part" "$photos_out/$id.manifest"
done

# A photo taken off keeps its backup while a database backup kept here was made before it went, so
# every one of them still finds its photos here; then it goes, manifest first. The run that first
# finds it gone writes its own time beside it, and a photo back in place (restored), or whose row is
# in use again (a database restored), loses the mark.
# sed reads the whole list, where head would close the pipe early (pipefail).
oldest="$(find "$out" -maxdepth 1 -type f -name 'yalfan-*.manifest' -printf '%f\n' | sort | sed -n 1p)"
oldest_time="$(date -u -d "$(sed -n 's/^created=//p' "$out/$oldest")" +%s)" || fail "the oldest backup, $oldest, has no time"
held=0
gone=0
removed=0
for manifest in "$photos_out"/*.manifest; do
    [[ -e "$manifest" ]] || continue
    id="$(basename "$manifest" .manifest)"
    mark="$photos_out/$id.gone"
    if [[ -d "$photos_in/$id" || "${row[$id]:-}" == used ]]; then
        rm -f -- "$mark"
        if [[ -d "$photos_in/$id" ]]; then held=$((held + 1)); fi
        continue
    fi
    since="$(cat "$mark" 2> /dev/null || true)"
    if [[ ! "$since" =~ ^[0-9]{1,12}$ ]]; then
        echo "$now" > "$mark"
        since="$now"
    fi
    if ((oldest_time > since)); then
        rm -f -- "$manifest" "$photos_out/$id.tar.gpg" "$mark"
        removed=$((removed + 1))
    else
        gone=$((gone + 1))
    fi
done

# The photos the database still uses whose folder is missing: a gap the store shows. Said here and
# kept in the status, which the server check reads (ADR 0074): their backups are what gives them back.
missing=()
unbacked=0
for id in "${!row[@]}"; do
    if [[ "${row[$id]}" == used && ! -d "$photos_in/$id" ]]; then
        missing+=("$id")
        if [[ ! -e "$photos_out/$id.manifest" ]]; then unbacked=$((unbacked + 1)); fi
    fi
done
{
    echo "created=$created"
    echo "new=$made"
    echo "again=$again"
    echo "held=$held"
    echo "gone=$gone"
    echo "removed=$removed"
    echo "missing=${#missing[@]}"
    echo "missing.nobackup=$unbacked"
    echo "missing.ids=$(printf '%s\n' "${missing[@]}" | sort | sed -n 1,20p | paste -sd, -)"
} > "$photos_out/.status.part"
mv -- "$photos_out/.status.part" "$photos_out/status"
echo "photos: $made new, $again made again, $held held, $gone taken off and kept while a backup here names them, $removed removed, ${#missing[@]} in use with no folder ($unbacked of them with no backup here)"
