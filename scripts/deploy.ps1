<#
.SYNOPSIS
    Ships the production images to the server and starts them there.

.DESCRIPTION
    The remote half of shipping (ADR 0008 points 18, 24 and 32 to 39):
      - the tag is the commit, as build-images.ps1 makes it; a tree with uncommitted changes is
        refused unless -Tag names another tag;
      - what a release needs is read on the server from the release's own compose and the .env there
        (11.2d, ADR 0062 point 18): the images its `up` starts, so a rollback to a release from
        before the store asks for three and today's for four; and a setting .env lacks is named
        before anything is sent;
      - if the server already holds those images with that tag, nothing is copied: a deploy
        repeated after a change to .env costs no upload;
      - otherwise only the layers the server lacks travel (3.1d). The server names the release it
        runs (the tag in its .env) and lists the blobs of its images; from the file made by
        `build-images.ps1 -Save` (made here first if it is missing) a partial file is written with
        every entry except those blobs, plus the list of every blob of the whole file. On the
        server the whole file is rebuilt from what was sent and from `docker save` of the running
        release, every blob is checked against its name (its SHA-256), and the whole file goes to
        `docker load`, so the server loads exactly what CI proves. With nothing to lend (a first
        deploy, no release running) or with -Full, the whole file travels as before;
      - the copy goes with sftp, resumed where it broke off when the connection drops, its SHA-256
        compared on the server, and deleted there once loaded; the images stay in Docker. The name
        it travels under carries the start of its SHA-256, so a copy is only ever resumed onto the
        same file; the partial file comes out byte for byte the same from the same input, so a
        deploy run again resumes it too;
      - one deploy at a time (ADR 0086): what changes the server runs with the server's turn
        (deploy/server-turn.sh), which the developer's personal site, on the same machine, takes
        too. While somebody has it this stops, says who and since when, and changes nothing: looked
        at before the upload, taken after it, since a copy changes nothing that runs and may take
        twenty minutes. Refused after the upload, the file stays there for the next run, which sends
        another only if the release running there, which lends the rest, has changed by then;
      - deploy/compose.yml is sent every time, as it is in the commit the tag names, so a
        rollback gets the compose its images were made with, not today's; .env never is: it is
        made on the server, with keys that never leave it (docs/server.md);
      - the tag is written into the server's .env, so a later `docker compose up` by hand runs
        the same images instead of quietly going back to the last ones;
      - `docker compose up -d --wait` there, then the services' state, and a warning when the
        server waits for a reboot after its security updates;
      - once that passed, the tag is added to the history of releases, /opt/yalfan/releases, and
        the images of every release but its last three are removed (3.9b, ADR 0008 points 51 to
        53), so a rollback reaches the two before the running one; a failure there is said and the
        deploy still passes.
    The server's address is not here or in the repository: -Server is a host name from
    ~/.ssh/config. The copy runs sftp in batch mode, which cannot ask for a passphrase, so a key
    behind one needs an ssh agent holding it (docs/server.md).

    Why resumable: the first deploy, on 1405/09/18, sent 141 of 295 MB in nine minutes from the
    developer's home connection (about 2 Mbit/s up) before the connection was reset; a copy that
    starts again from nothing could fail the same way every time. Why only the missing layers: a
    whole file took about 20 minutes, most releases change only the API's and the panel's layers
    (a few MB), and the server's uploads are capped at 2 GB a day (docs/server.md).

    Rolling back is running it with -Tag set to the previous tag, which the server still holds
    for the two releases before the running one.
    The old images then run with today's .env, and a setting they refuse stops them: a release
    older than 3.1c, for one, refuses SMS_PROVIDER=Log. If neither the server nor this machine
    holds that tag's images, the script stops rather than build today's tree under the old name.

    The monthly rebuild (ADR 0008 points 45 to 50; docs/server.md, part 2) is -Rebuild: the commit
    checked out, with nothing changed, built again on fresh base images under the tag
    <commit>-<yyyymmdd>, the build's date in UTC, and shipped like any release. Under the commit's
    own tag a fresh image would never reach a server that already holds that tag. A dated tag is
    read as its commit: its compose goes with it, a hash git does not know is refused, and one
    whose images neither end holds is built only on its own day, so a build never carries
    another day's name.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Server
    The host name in ~/.ssh/config; yalfan by default.

.PARAMETER Tag
    The tag to deploy; the commit's first 12 characters by default.

.PARAMETER Directory
    The application's directory on the server; /opt/yalfan by default.

.PARAMETER Full
    Sends the whole file even when the server could lend layers: the way out if lending ever
    fails on the server.

.PARAMETER Rebuild
    Builds the commit checked out again on fresh base images, under the tag <commit>-<yyyymmdd>,
    and ships it: the monthly rebuild, for the base images' security fixes. Not with -Tag.

.EXAMPLE
    ./scripts/deploy.ps1

.EXAMPLE
    ./scripts/deploy.ps1 -Rebuild
#>
[CmdletBinding()]
param(
    [string]$Server = 'yalfan',
    [string]$Tag,
    [string]$Directory = '/opt/yalfan',
    [switch]$Full,
    [switch]$Rebuild
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot

# Every value below reaches a remote shell, so each is held to a plain shape.
if ($Server -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]*\z') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($Directory -cnotmatch '^/[A-Za-z0-9._/-]+\z') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }

function Send-Resumable {
    # Copies one file into the application's directory, resuming after each break: sftp's reput
    # continues from the size the server already holds. Gives up after 30 breaks in a row.
    param([string]$Local, [string]$RemoteName)
    $remotePath = "$Directory/$RemoteName"
    $length = (Get-Item -LiteralPath $Local).Length
    $batch = Join-Path ([IO.Path]::GetTempPath()) "yalfan-deploy-$PID.sftp"
    try {
        for ($try = 1; $try -le 30; $try++) {
            $exit = 1
            try {
                # What the server holds of it: nothing, a part to resume, all of it, or (never
                # expected, the name carries the content's hash) more, which is thrown away.
                $held = [long](Invoke-Remote "stat -c %s `"`$1`" 2>/dev/null || echo 0" @($remotePath) | Out-String).Trim()
                if ($held -eq $length) { return }
                if ($held -gt $length) { Invoke-Remote "rm -f `"`$1`"" @($remotePath) | Out-Null; $held = 0 }
                $command = if ($held -gt 0) { 'reput' } else { 'put' }
                if ($held -gt 0) { Write-Host "The server holds $([Math]::Round($held / 1MB)) of $([Math]::Round($length / 1MB)) MiB; resuming." }
                [IO.File]::WriteAllText($batch, "$command `"$($Local -replace '\\', '/')`" `"$remotePath`"`n")
                $ErrorActionPreference = 'Continue'
                & sftp -o ServerAliveInterval=15 -o ServerAliveCountMax=4 -b $batch $Server
                $exit = $LASTEXITCODE
            }
            catch { Write-Host $_.Exception.Message }
            finally { $ErrorActionPreference = 'Stop' }
            if ($exit -eq 0) { return }
            Write-Host "The copy broke off (break $try); trying again in 10 s."
            Start-Sleep -Seconds 10
        }
        throw "The copy to $Server broke off 30 times; run the deploy again to resume it."
    }
    finally {
        if (Test-Path -LiteralPath $batch) { Remove-Item -LiteralPath $batch }
    }
}

function Invoke-Remote {
    # Runs a bash script on the server with plain arguments. The script travels in base64, because
    # Windows PowerShell mangles the double quotes of a native command's arguments, and on ssh's
    # standard input into a file there, never in the command: Git's ssh started from Windows
    # PowerShell cuts a command past about 8191 characters without a word, and when the start
    # script outgrew that (3.9b) the cut command only echoed its text, so a deploy that started
    # nothing said it had deployed. -i, since PowerShell ends each line it sends with a CR.
    # stderr is left alone: ssh prints there what the server says of a failure, and in Windows
    # PowerShell a redirected stderr line under 'Stop' would end the script.
    param([string]$Script, [string[]]$Arguments)
    foreach ($argument in $Arguments) {
        if ($argument -cnotmatch '^[A-Za-z0-9._/:=-]*\z') { throw "A remote argument has an unexpected character: '$argument'." }
    }
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Script -replace "`r", '')))
    $command = 'f=$(mktemp) && base64 -di > $f && bash $f ' + ($Arguments -join ' ') + '; c=$?; rm -f $f; exit $c'
    $ErrorActionPreference = 'Continue'
    $encoded | & ssh $Server $command
    if ($LASTEXITCODE -eq 75) {
        throw "Refused: somebody else is deploying to $Server (named above). Run this again once that deploy is done; a file already sent stays there, and is sent again only if the running release has changed by then."
    }
    if ($LASTEXITCODE -ne 0) { throw "The script run on $Server failed with exit code $LASTEXITCODE." }
}

function Copy-Bytes {
    # Moves Count bytes from one stream to the other, or past them when To is null.
    param([IO.Stream]$From, [IO.Stream]$To, [long]$Count, [byte[]]$Buffer)
    while ($Count -gt 0) {
        $read = $From.Read($Buffer, 0, [int][Math]::Min($Count, [long]$Buffer.Length))
        if ($read -le 0) { throw 'The image file ends inside an entry.' }
        if ($To) { $To.Write($Buffer, 0, $read) }
        $Count -= $read
    }
}

function New-TarHeader {
    # A plain ustar header for one file: mode 0444, owner 0, time 0, so its bytes never change.
    param([string]$Name, [long]$Size)
    $header = New-Object byte[] 512
    $fields = @(
        @(0, $Name), @(100, '0000444'), @(108, '0000000'), @(116, '0000000'),
        @(124, [Convert]::ToString($Size, 8).PadLeft(11, '0')), @(136, '00000000000'),
        @(148, '        '), @(156, '0'), @(257, 'ustar'), @(263, '00'))
    foreach ($field in $fields) {
        $bytes = [Text.Encoding]::ASCII.GetBytes($field[1])
        [Array]::Copy($bytes, 0, $header, $field[0], $bytes.Length)
    }
    # The checksum is the sum of the header's bytes with its own field read as spaces.
    $sum = 0
    foreach ($byte in $header) { $sum += $byte }
    $bytes = [Text.Encoding]::ASCII.GetBytes([Convert]::ToString($sum, 8).PadLeft(6, '0'))
    [Array]::Copy($bytes, 0, $header, 148, 6)
    $header[154] = 0
    $header[155] = 32
    return , $header
}

function New-PartialFile {
    # Writes Target from the image file Source: every entry, its header block and content copied
    # byte for byte, except the blobs in Held, which the server lends; then yalfan-blobs.txt, the
    # list of every blob in Source, from which the server rebuilds the whole file. Gzipped by .NET
    # like the image file, so the same input gives the same bytes. docker save writes plain ustar
    # entries, files and folders only, with short names; anything else is refused, and -Full sends
    # the whole file instead.
    param([string]$Source, [string]$Target, [System.Collections.Generic.HashSet[string]]$Held)
    $blobs = New-Object System.Collections.Generic.List[string]
    $lent = 0
    $header = New-Object byte[] 512
    $buffer = New-Object byte[] 1048576
    $reader = New-Object IO.Compression.GZipStream([IO.File]::OpenRead($Source), [IO.Compression.CompressionMode]::Decompress)
    try {
        $file = [IO.File]::Create($Target)
        try {
            $writer = New-Object IO.Compression.GZipStream($file, [IO.Compression.CompressionLevel]::Optimal)
            try {
                while ($true) {
                    $got = 0
                    while ($got -lt 512) {
                        $read = $reader.Read($header, $got, 512 - $got)
                        if ($read -le 0) { throw "$Source ends without the end of its archive." }
                        $got += $read
                    }
                    # The first block of zeros ends the archive. Only zeros may follow it, and the
                    # rest is read to the end, so .NET checks the gzip trailer's CRC: the entries
                    # the server does not check by their names (index.json, manifest.json) are
                    # then known to be the file's own.
                    if (-not ($header -ne 0)) {
                        while (($read = $reader.Read($buffer, 0, $buffer.Length)) -gt 0) {
                            if ($buffer[0..($read - 1)] -ne 0) { throw "$Source has data after the end of its archive." }
                        }
                        break
                    }
                    $end = [Array]::IndexOf($header, [byte]0, 0, 100)
                    $name = [Text.Encoding]::ASCII.GetString($header, 0, $(if ($end -lt 0) { 100 } else { $end }))
                    $type = $header[156]
                    if ($type -notin 0, 48, 53 -or $header[345] -ne 0 -or ($header[124] -band 0x80)) {
                        throw "An entry of $Source ($name) is not a plain file or folder; deploy with -Full."
                    }
                    $sizeText = [Text.Encoding]::ASCII.GetString($header, 124, 12).Trim([char]0, ' ')
                    $size = if ($sizeText) { [Convert]::ToInt64($sizeText, 8) } else { [long]0 }
                    $padded = $size + ((512 - $size % 512) % 512)
                    $keep = $true
                    if ($type -ne 53 -and $name -match '^blobs/sha256/([0-9a-f]{64})$') {
                        $blobs.Add($Matches[1])
                        if ($Held.Contains($Matches[1])) { $keep = $false; $lent++ }
                    }
                    if ($keep) {
                        $writer.Write($header, 0, 512)
                        Copy-Bytes $reader $writer $padded $buffer
                    }
                    else { Copy-Bytes $reader $null $padded $buffer }
                }
                $list = [Text.Encoding]::ASCII.GetBytes((($blobs | ForEach-Object { "$_`n" }) -join ''))
                $writer.Write((New-TarHeader 'yalfan-blobs.txt' $list.Length), 0, 512)
                $writer.Write($list, 0, $list.Length)
                # The list padded to a whole block, then the two blocks of zeros that end an archive.
                $zeros = New-Object byte[] (((512 - $list.Length % 512) % 512) + 1024)
                $writer.Write($zeros, 0, $zeros.Length)
            }
            finally { $writer.Dispose() }
        }
        finally { $file.Dispose() }
    }
    finally { $reader.Dispose() }
    [pscustomobject]@{ Blobs = $blobs.Count; Lent = $lent }
}

# The server's turn (deploy/server-turn.sh, ADR 0086), put before both scripts below: the survey only
# looks at it, so a deploy that would be refused is refused before its upload, and the start script
# holds it for as long as it changes the server.
$turn = [IO.File]::ReadAllText((Join-Path $repoRoot 'deploy\server-turn.sh'))

# Which images, for both scripts below, which run in the application's directory with the release's
# compose in $compose_new. Four since the store is one of them, but not in every release a server has
# or goes back to, so neither script counts on a list of its own (ADR 0062 point 18).
$imagesOf = @'
# The images `up` would start release $1 from, one a line: the release's own compose with this
# server's .env, whose tag the one given here goes before.
needed_images() {
    printf '%s' "$compose_new" | base64 -d | YALFAN_TAG="$1" docker compose --file - config --images | sort -u
}
# The images of release $1 this server holds, one a line.
held_images() {
    local name
    for name in api db proxy store; do
        if docker image inspect "yalfan/$name:$1" >/dev/null 2>&1; then echo "yalfan/$name:$1"; fi
    done
}
# Why compose refuses the release, from its error on standard input: the settings .env lacks, by the
# names compose.yml gives them. Any other error is not repeated, since for a line of .env it cannot
# read compose prints that line, and the key on it (found by the review of 11.2d, and tried).
why_refused() {
    local lacks
    lacks="$(grep -oE 'required variable [A-Za-z_][A-Za-z0-9_]* is missing' \
        | awk '!seen[$3]++ { printf "%s%s", (n++ ? ", " : ""), $3 }')" || true
    if [ -n "$lacks" ]; then
        echo "it has no $lacks; add it first (deploy/.env.example; docs/server.md, part 2)"
    else
        echo "compose cannot read it or the release's compose; on the server, docker compose config --quiet says why, and may show a key"
    fi
}
'@

# What the server holds already: Docker, the directory and its .env, whether the release's compose
# starts with that .env, and this tag's images. When one is missing and lending is asked for, the
# release it runs (the tag in .env, the only line read from it) and the blobs of that release's
# images, which it can lend to the rebuilt file.
$survey = @'
set -euo pipefail
tag="$1"; dir="$2"; lend="$3"
look_at_turn
if ! command -v docker >/dev/null; then echo missing-docker; exit 0; fi
if [ ! -f "$dir/.env" ]; then echo missing-env; exit 0; fi
cd "$dir"
needed="$(needed_images "$tag" 2>/dev/null)" || { echo "refused $({ needed_images "$tag" 2>&1 || true; } | why_refused)"; exit 0; }
[ -n "$needed" ] || { echo 'refused the compose names no image'; exit 0; }
missing=""
for image in $needed; do docker image inspect "$image" >/dev/null 2>&1 || missing=yes; done
if [ -z "$missing" ]; then
    echo images-present
    exit 0
fi
echo images-missing
[ "$lend" = lend ] || exit 0
from="$(sed -n 's/^YALFAN_TAG=//p' "$dir/.env" | tail -n 1)"
case "$from" in ''|*[!A-Za-z0-9._-]*) exit 0 ;; esac
held="$(held_images "$from")"
[ -n "$held" ] || exit 0
blobs="$(docker save $held \
    | tar -t | sed -n 's|^blobs/sha256/\([0-9a-f]\{64\}\)$|\1|p')" || { echo "lend-failed $from"; exit 0; }
echo "lend $from"
printf '%s\n' "$blobs"
'@

# Load what was copied, put the release's compose beside it, name the tag in .env and start it. Runs
# only after the survey passed, and with the turn from its first change to its last: the compose comes
# with the script, in $compose_new, since one copied before the turn was taken could replace that of a
# deploy still loading its images. Until the images are loaded and found, nothing that runs is
# touched, compose.yml included, so a failure before then leaves the running release as it was.
$start = @'
set -euo pipefail
export LC_ALL=C
tag="$1"; dir="$2"; file="${3:-}"; sum="${4:-}"; from="${5:-}"
cd "$dir"
stage="$dir/load"
fail() { echo "$1; nothing was loaded." >&2; exit 4; }
take_turn "yalfan deploy $tag"
trap 'code=$?; rm -rf "$stage" || true; end_turn "$code"' EXIT
printf '%s' "$compose_new" | base64 -d > compose.yml.new
# The releases whose images stay (ADR 0008 points 51 to 53). Run only once a deploy has passed: its
# tag is added to the history, one line a deploy in the order run (the release it replaced first,
# when the history does not end with it), and the images of every release but the history's last three
# tags, the running one among them, are removed, so a rollback reaches the two before it, and a
# rollback keeps the release it left. A history that names fewer than three removes nothing, since
# an image it does not place could be the one a rollback needs. Only yalfan's own repositories,
# and never with -f, so an image a container uses stays. A failure here is said and leaves the
# deploy passed, since the release it started runs.
keep_releases() {
    local history="$1" tag="$2" previous="$3" last="" kept count images ref name removed="" stuck=""
    local unread="NOTE: $history could not be written or read (its error is above), so no old release's images were removed."
    case "$previous" in ''|*[!A-Za-z0-9._-]*) previous="" ;; esac
    # Docker's tags take no other character, so the running one always heads the three kept.
    case "$tag" in ''|*[!A-Za-z0-9._-]*) echo "NOTE: the tag '$tag' is not plain, so no images were removed."; return 0 ;; esac
    # The release replaced goes in first whenever the history does not end with it: with no history
    # yet, or after a deploy whose line could not be added (found by the review), so it is never
    # the one removed. awk reads to the end, so no stage of a pipe is cut off (pipefail).
    if [ -f "$history" ]; then
        last="$(tac "$history" | awk '/^[A-Za-z0-9._-]+$/ && !n { print; n = 1 }')" || { echo "$unread"; return 0; }
    fi
    if [ -n "$previous" ] && [ "$previous" != "$tag" ] && [ "$previous" != "$last" ]; then
        printf '%s\n' "$previous" >> "$history" || { echo "$unread"; return 0; }
    fi
    printf '%s\n' "$tag" >> "$history" || { echo "$unread"; return 0; }
    # A malformed line is skipped.
    kept="$(tac "$history" | awk '/^[A-Za-z0-9._-]+$/ && !seen[$0]++ && n < 3 { print; n++ }')" ||
        { echo "$unread"; return 0; }
    count="$(printf '%s\n' "$kept" | awk 'NF { n++ } END { print n + 0 }')"
    if [ "$count" -lt 3 ]; then
        echo "Releases kept: every one held; the history ($history) names $count of the 3 a removal needs."
    elif ! images="$(docker image ls --format '{{.Repository}}:{{.Tag}}')"; then
        echo "NOTE: Docker did not list its images, so no old release's images were removed."
    else
        while read -r ref; do
            case "$ref" in yalfan/api:*|yalfan/db:*|yalfan/proxy:*|yalfan/store:*) ;; *) continue ;; esac
            name="${ref#*:}"
            case "$name" in ''|*[!A-Za-z0-9._-]*) continue ;; esac
            if grep -qxF -- "$name" <<< "$kept"; then continue; fi
            if docker image rm "$ref" >/dev/null; then removed="$removed $ref"; else stuck="$stuck $ref"; fi
        done <<< "$images"
        echo "Releases kept: $(printf '%s\n' "$kept" | paste -sd ' ') (the running one first); removed:${removed:- none}."
        if [ -n "$stuck" ]; then
            echo "NOTE: Docker kept${stuck} (its error is above); remove them by hand once nothing uses them."
        fi
    fi
    # Images left with no name (a trial tag loaded again) are reached by nothing else.
    docker image prune --force >/dev/null || echo "NOTE: docker image prune failed (its error is above)."
}
# A service the release before had and this one does not start (the store, on a rollback past 11.2d)
# would go on running: compose neither starts it nor stops it, and the older proxy would show it without
# what came with it, the store's noindex (found by the review of 11.2d). So its container goes, before
# the release comes up. Only those `up` makes, not one `run` makes, a backup's; no volume; and a failure is
# said and does not hold the release back.
stop_leftovers() {
    local services running id name
    if ! services="$(docker compose config --services 2>/dev/null)" || [ -z "$services" ] ||
        ! running="$(docker ps --all --filter label=com.docker.compose.project=yalfan --filter label=com.docker.compose.oneoff=False \
            --format '{{.ID}} {{.Label "com.docker.compose.service"}}')"; then
        echo "NOTE: the services could not be listed, so one this release does not run may still be running."
        return 0
    fi
    while read -r id name; do
        if [ -z "$name" ] || grep -qxF -- "$name" <<< "$services"; then continue; fi
        if docker stop "$id" >/dev/null && docker rm "$id" >/dev/null; then echo "Stopped $name: this release does not run it."
        else echo "NOTE: $name still runs, and this release does not run it (Docker's error is above): stop it by hand."; fi
    done <<< "$running"
}
# The release's compose must read this server's .env as it is, before anything is loaded or
# replaced: once compose.yml asks for a setting .env lacks (APP_HOST since 10.4d, ADR 0052), compose
# refuses every command, the nightly backup's included, while the old release runs on unnamed.
config="$(docker compose --file compose.yml.new config --quiet 2>&1)" \
    || fail "The release's compose does not start with $dir/.env as it is: $(why_refused <<< "$config")"
if [ -n "$file" ]; then
    if ! echo "$sum  $file" | sha256sum --check --quiet; then
        rm -f "$file"
        fail "The copy on the server does not match the file sent"
    fi
    # The whole file docker save wrote is rebuilt in the stage: what was sent, and the blobs the
    # running release lends, taken from its own docker save.
    rm -rf "$stage"
    mkdir -m 700 "$stage" "$stage/image"
    tar -xzf "$file" -C "$stage/image"
    rm -f "$file"
    if [ -f "$stage/image/yalfan-blobs.txt" ]; then
        mv "$stage/image/yalfan-blobs.txt" "$stage/blobs.txt"
        if grep -qvE '^[0-9a-f]{64}$' "$stage/blobs.txt"; then fail "The list of blobs sent is malformed"; fi
        while read -r blob; do
            [ -f "$stage/image/blobs/sha256/$blob" ] || echo "blobs/sha256/$blob"
        done < "$stage/blobs.txt" > "$stage/lent.txt"
        if [ -s "$stage/lent.txt" ]; then
            case "$from" in ''|*[!A-Za-z0-9._-]*) fail "Blobs are missing and no release was named to lend them" ;; esac
            docker save $(held_images "$from") \
                | tar -x -C "$stage/image" -T "$stage/lent.txt" \
                || fail "The running release $from could not lend the blobs not sent (deploy with -Full)"
        fi
        ls "$stage/image/blobs/sha256" | sort | cmp -s - <(sort "$stage/blobs.txt") \
            || fail "The rebuilt file does not hold exactly the blobs of the one made for $tag"
    fi
    # Every blob against its name, which is its SHA-256.
    (cd "$stage/image/blobs/sha256" && for blob in *; do printf '%s  %s\n' "$blob" "$blob"; done | sha256sum --check --quiet) \
        || fail "A blob does not match its name"
    (cd "$stage/image" && tar -c -- *) | docker load
    rm -rf "$stage"
fi
needed="$(needed_images "$tag")"
[ -n "$needed" ]
for image in $needed; do docker image inspect "$image" >/dev/null; done
# The release being replaced, the one line of .env read, for the history of releases below.
previous="$(sed -n 's/^YALFAN_TAG=//p' .env | tail -n 1)"
# The compose of the release being started, written as compose.yml.new, replaces the running one only
# now, so compose.yml and the tag in .env always belong to the same release.
mv -f compose.yml.new compose.yml
# GNU sed -i keeps the file's mode, so .env stays readable only by its owner.
if grep -q '^YALFAN_TAG=' .env; then
    sed -i "s/^YALFAN_TAG=.*/YALFAN_TAG=$tag/" .env
else
    # A last line without its newline would otherwise get the tag glued onto its value.
    [ -z "$(tail -c 1 .env)" ] || echo >> .env
    printf 'YALFAN_TAG=%s\n' "$tag" >> .env
fi
stop_leftovers
docker compose up --detach --wait --wait-timeout 300
docker compose ps --all --format 'table {{.Service}}\t{{.Status}}'
keep_releases "$dir/releases" "$tag" "$previous"
# A copy left by a deploy that was given up on would otherwise stay on the disk. Only the names a
# deploy gives its copies (yalfan-<tag>-<12 hex of its SHA-256>.tar.gz), so no other file is lost, and
# only once a day old: a younger one may be a deploy's still sending, or refused and to be run again.
find "$dir" -maxdepth 1 -type f -mmin +1440 -regextype posix-extended \
    -regex '.*/yalfan-[A-Za-z0-9._-]+-[0-9a-f]{12}\.tar\.gz' -delete
if [ -f /var/run/reboot-required ]; then
    echo "NOTE: the server waits for a reboot after its security updates; reboot it at a quiet hour (docs/server.md)."
fi
# The last line: without it the turn's end is not "done" (deploy/server-turn.sh).
turn_passed=yes
'@

$partial = $null
Push-Location -LiteralPath $repoRoot
try {
    $dirty = [bool](& git status --porcelain)
    $head = (& git rev-parse HEAD).Trim()
    $today = [DateTime]::UtcNow.ToString('yyyyMMdd', [Globalization.CultureInfo]::InvariantCulture)
    if ($Rebuild -and $Tag) { throw '-Rebuild names its own tag, the commit and the date; leave -Tag out.' }
    if (-not $Tag) {
        if ($dirty) {
            $how = if ($Rebuild) { 'Commit first.' } else { 'Commit first, or pass -Tag.' }
            throw "The tree has uncommitted changes, so its images would not be the commit their tag names. $how"
        }
        $Tag = $head.Substring(0, 12)
        if ($Rebuild) { $Tag = "$Tag-$today" }
    }

    # A commit built again on fresh base images is tagged with the commit and the build's date
    # (ADR 0008 point 45), and is read as its commit.
    $dated = $Tag -cmatch '^([0-9a-f]{12})-([0-9]{8})\z'
    $named = if ($dated) { $Matches[1] } else { $Tag }
    $builtOn = if ($dated) { $Matches[2] } else { $null }

    # The compose file of the commit the tag names, when git knows the tag as one, so a rollback
    # gets the compose its images were made with; otherwise (a tag such as "try1", built from the
    # working tree) the working tree's.
    $compose = [IO.File]::ReadAllText((Join-Path $repoRoot 'deploy\compose.yml'))
    $ErrorActionPreference = 'Continue'
    $commit = & git rev-parse --quiet --verify "$named^{commit}" 2>$null
    $found = $LASTEXITCODE -eq 0 -and $commit
    $ErrorActionPreference = 'Stop'
    if ($found) {
        $compose = ((& git show "${commit}:deploy/compose.yml") -join "`n") + "`n"
    }
    else { Write-Host "Note: $Tag is not a commit, so the working tree's compose.yml goes with it." }
    $given = "compose_new='$([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($compose)))'`n$turn$imagesOf`n"
    $start = "$given$start"

    Write-Host "Asking $Server what it holds for $Tag..."
    $lines = @(Invoke-Remote "$given$survey" @($Tag, $Directory, $(if ($Full) { 'whole' } else { 'lend' })) |
            ForEach-Object { "$_".Trim() } | Where-Object { $_ })
    $answer = if ($lines.Count -gt 0) { $lines[0] } else { '' }

    if ($answer -eq 'missing-docker') { throw "$Server has no Docker yet: install it first (docs/server.md)." }
    if ($answer -eq 'missing-env') { throw "$Server has no $Directory/.env yet: make it first (docs/server.md)." }
    if ($answer -clike 'refused *') {
        throw "The compose of $Tag does not start with $Directory/.env as it is: $($answer.Substring(8)). Nothing was sent."
    }
    if ($answer -notin 'images-present', 'images-missing') { throw "Unexpected answer from ${Server}: $($lines -join ' ')" }
    if ($answer -eq 'images-present') {
        Write-Host "The server already holds the images tagged $Tag; nothing to upload."
        if (-not $dated -and $found -and "$commit".Trim() -eq $head) {
            Write-Host 'To take the base images'' security fixes, build it again on fresh ones with -Rebuild (docs/server.md, part 2).'
        }
        Invoke-Remote $start @($Tag, $Directory)
    }
    else {
        $file = Join-Path $repoRoot "artifacts\images\yalfan-$Tag.tar.gz"
        if (-not (Test-Path -LiteralPath $file)) {
            # Made here only from what the tag names: the commit checked out with nothing changed,
            # or a tag that is no commit (such as "try1"), from the working tree. An older commit's
            # tag made from today's tree would run today's code under that commit's name, and so
            # would a hash git does not know (a mistyped rollback), so neither is made.
            # And a dated tag only on its own day, so a build never carries another day's name.
            if ($found -and ("$commit".Trim() -ne $head -or $dirty)) {
                $how = if ($dated) { "Check out $named with nothing changed and deploy with -Rebuild, today's build." }
                else { "Check out $Tag with nothing changed, run ./scripts/build-images.ps1 -Save, then deploy -Tag $Tag." }
                throw "Neither $Server nor this machine holds the images of $Tag. $how"
            }
            if (-not $found -and $named -cmatch '^[0-9a-f]{7,40}\z') {
                throw "$Tag looks like a commit, but git does not know it, and neither $Server nor this machine holds its images. Check the tag; a trial build needs a name that is no hash."
            }
            if ($dated -and $builtOn -ne $today) {
                throw "$Tag names a build of $builtOn, which neither $Server nor this machine holds, and a build made today would carry that day's name. Deploy with -Rebuild for today's."
            }
            Write-Host "Making $file..."
            & (Join-Path $PSScriptRoot 'build-images.ps1') -Tag $Tag -Save
        }
        else {
            # A file made earlier is shipped as it is, its base images as old as it (found by the
            # review of 3.9): said, so a deploy meant as the month's rebuild is not taken for one.
            $days = [int][Math]::Floor(([DateTime]::UtcNow - (Get-Item -LiteralPath $file).LastWriteTimeUtc).TotalDays)
            Write-Host "Shipping $file as it is, made $days day(s) ago with the base images of then; delete it first for fresh ones."
        }
        $send = $file
        $wholeMegabytes = [Math]::Round((Get-Item -LiteralPath $file).Length / 1MB)
        $from = $null
        if ($lines.Count -gt 1 -and $lines[1] -cmatch '^lend-failed ') {
            # Not the whole file instead, unasked: it is a seventh of the server's 2 GB a day.
            throw "$Server runs $($lines[1].Substring(12)) but could not list its blobs (its error is above). Deploy with -Full to send the whole file ($wholeMegabytes MiB)."
        }
        if ($lines.Count -gt 1) {
            if ($lines[1] -cnotmatch '^lend ([A-Za-z0-9._-]+)\z') { throw "Unexpected answer from ${Server}: $($lines[1])" }
            $from = $Matches[1]
            $held = New-Object 'System.Collections.Generic.HashSet[string]'
            foreach ($line in ($lines | Select-Object -Skip 2)) {
                if ($line -cnotmatch '^[0-9a-f]{64}\z') { throw "Unexpected answer from ${Server}: $line" }
                [void]$held.Add($line)
            }
            $partial = Join-Path ([IO.Path]::GetTempPath()) "yalfan-$Tag-from-$from.tar.gz"
            $made = New-PartialFile $file $partial $held
            Write-Host "$Server runs $from and lends $($made.Lent) of the $($made.Blobs) blobs; the other $($made.Blobs - $made.Lent) travel."
            $send = $partial
        }
        elseif ($Full) { Write-Host 'With -Full the whole file travels.' }
        else { Write-Host "$Server runs no release it can lend from, so the whole file travels." }

        $sum = (Get-FileHash -LiteralPath $send -Algorithm SHA256).Hash.ToLowerInvariant()
        $name = "yalfan-$Tag-$($sum.Substring(0, 12)).tar.gz"
        $megabytes = [Math]::Round((Get-Item -LiteralPath $send).Length / 1MB, 1)
        Write-Host "Copying $megabytes MiB (the whole file is $wholeMegabytes MiB) to $Server as $name..."
        $watch = [Diagnostics.Stopwatch]::StartNew()
        Send-Resumable $send $name
        Write-Host "Copied in $([Math]::Round($watch.Elapsed.TotalMinutes, 1)) min."
        $arguments = @($Tag, $Directory, $name, $sum)
        if ($from) { $arguments += $from }
        Invoke-Remote $start $arguments
    }
    Write-Host "Deployed $Tag. Check it from outside: ./scripts/stack-check.ps1 -Server $Server"
}
finally {
    if ($partial -and (Test-Path -LiteralPath $partial)) { Remove-Item -LiteralPath $partial }
    Pop-Location
}
