<#
.SYNOPSIS
    Ships the production images to the server and starts them there.

.DESCRIPTION
    The remote half of shipping (ADR 0008 points 18 and 24):
      - the tag is the commit, as build-images.ps1 makes it; a tree with uncommitted changes is
        refused unless -Tag names another tag;
      - if the server already holds the three images with that tag, nothing is copied: a deploy
        repeated after a change to .env costs no upload;
      - otherwise the file made by `build-images.ps1 -Save` (made here first if it is missing) is
        copied with sftp, resumed where it broke off when the connection drops, its SHA-256
        compared on the server, loaded with `docker load`, and deleted there; the images stay in
        Docker. The name it travels under carries the start of its SHA-256, so a copy is only ever
        resumed onto the same file;
      - deploy/compose.yml is copied every time, as it is in the commit the tag names, so a
        rollback gets the compose its images were made with, not today's; .env never is: it is
        made on the server, with keys that never leave it (docs/server.md);
      - the tag is written into the server's .env, so a later `docker compose up` by hand runs
        the same images instead of quietly going back to the last ones;
      - `docker compose up -d --wait` there, then the services' state, and a warning when the
        server waits for a reboot after its security updates.
    The server's address is not here or in the repository: -Server is a host name from
    ~/.ssh/config. The copy runs sftp in batch mode, which cannot ask for a passphrase, so a key
    behind one needs an ssh agent holding it (docs/server.md).

    Why resumable: the first deploy, on 1405/09/18, sent 141 of 295 MB in nine minutes from the
    developer's home connection (about 2 Mbit/s up) before the connection was reset; a copy that
    starts again from nothing could fail the same way every time.

    Rolling back is running it with -Tag set to the previous tag, which the server still holds.
    The old images then run with today's .env, and a setting they refuse stops them: a release
    older than 3.1c, for one, refuses SMS_PROVIDER=Log.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Server
    The host name in ~/.ssh/config; yalfan by default.

.PARAMETER Tag
    The tag to deploy; the commit's first 12 characters by default.

.PARAMETER Directory
    The application's directory on the server; /opt/yalfan by default.

.EXAMPLE
    ./scripts/deploy.ps1
#>
[CmdletBinding()]
param(
    [string]$Server = 'yalfan',
    [string]$Tag,
    [string]$Directory = '/opt/yalfan'
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot

# Every value below reaches a remote shell, so each is held to a plain shape.
if ($Server -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($Directory -notmatch '^/[A-Za-z0-9._/-]+$') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }

function Invoke-Native {
    # Stops on a failed exit code. stderr is left alone: ssh, scp and docker print progress there,
    # and in Windows PowerShell a redirected stderr line under 'Stop' would end the script.
    param([string]$Command, [string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "'$Command $($Arguments -join ' ')' failed with exit code $LASTEXITCODE." }
}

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
                if ($held -gt 0) { Write-Host "The server holds $([Math]::Round($held / 1MB)) of $([Math]::Round($length / 1MB)) MB; resuming." }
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
    # Windows PowerShell mangles the double quotes of a native command's arguments.
    param([string]$Script, [string[]]$Arguments)
    foreach ($argument in $Arguments) {
        if ($argument -notmatch '^[A-Za-z0-9._/:=-]*$') { throw "A remote argument has an unexpected character: '$argument'." }
    }
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Script -replace "`r", '')))
    Invoke-Native ssh @($Server, "echo $encoded | base64 -d | bash -s -- $($Arguments -join ' ')")
}

# What the server holds already: Docker, the directory and its .env, and this tag's images.
$survey = @'
set -eu
tag="$1"; dir="$2"
if ! command -v docker >/dev/null; then echo missing-docker; exit 0; fi
if [ ! -f "$dir/.env" ]; then echo missing-env; exit 0; fi
if docker image inspect "yalfan/api:$tag" "yalfan/db:$tag" "yalfan/proxy:$tag" >/dev/null 2>&1; then
    echo images-present
else
    echo images-missing
fi
'@

# Load what was copied, name the tag in .env and start it. Runs only after the survey passed.
$start = @'
set -eu
tag="$1"; dir="$2"; file="${3:-}"; sum="${4:-}"
cd "$dir"
if [ -n "$file" ]; then
    if ! echo "$sum  $file" | sha256sum --check --quiet; then
        rm -f "$file"
        echo "The copy on the server does not match the file sent; nothing was loaded." >&2
        exit 4
    fi
    docker load --input "$file"
    rm -f "$file"
fi
for image in api db proxy; do docker image inspect "yalfan/$image:$tag" >/dev/null; done
# GNU sed -i keeps the file's mode, so .env stays readable only by its owner.
if grep -q '^YALFAN_TAG=' .env; then
    sed -i "s/^YALFAN_TAG=.*/YALFAN_TAG=$tag/" .env
else
    # A last line without its newline would otherwise get the tag glued onto its value.
    [ -z "$(tail -c 1 .env)" ] || echo >> .env
    printf 'YALFAN_TAG=%s\n' "$tag" >> .env
fi
docker compose up --detach --wait --wait-timeout 300
docker compose ps --all --format 'table {{.Service}}\t{{.Status}}'
if [ -f /var/run/reboot-required ]; then
    echo "NOTE: the server waits for a reboot after its security updates; reboot it at a quiet hour (docs/server.md)."
fi
'@

$compose = $null
Push-Location -LiteralPath $repoRoot
try {
    $dirty = [bool](& git status --porcelain)
    if (-not $Tag) {
        if ($dirty) {
            throw 'The tree has uncommitted changes, so its images would not be the commit their tag names. Commit first, or pass -Tag.'
        }
        $Tag = (& git rev-parse HEAD).Trim().Substring(0, 12)
    }

    # The compose file of the commit the tag names, when git knows the tag as one, so a rollback
    # gets the compose its images were made with; otherwise (a tag such as "try1", built from the
    # working tree) the working tree's.
    $compose = Join-Path $repoRoot 'deploy\compose.yml'
    $ErrorActionPreference = 'Continue'
    $commit = & git rev-parse --quiet --verify "$Tag^{commit}" 2>$null
    $found = $LASTEXITCODE -eq 0 -and $commit
    $ErrorActionPreference = 'Stop'
    if ($found) {
        $compose = Join-Path ([IO.Path]::GetTempPath()) "yalfan-compose-$PID.yml"
        [IO.File]::WriteAllText($compose, ((& git show "${commit}:deploy/compose.yml") -join "`n") + "`n")
    }
    else { Write-Host "Note: $Tag is not a commit, so the working tree's compose.yml goes with it." }

    Write-Host "Asking $Server what it holds for $Tag..."
    $answer = (Invoke-Remote $survey @($Tag, $Directory) | Out-String).Trim()

    if ($answer -eq 'missing-docker') { throw "$Server has no Docker yet: install it first (docs/server.md)." }
    if ($answer -eq 'missing-env') { throw "$Server has no $Directory/.env yet: make it first (docs/server.md)." }
    if ($answer -notin 'images-present', 'images-missing') { throw "Unexpected answer from ${Server}: $answer" }
    if ($answer -eq 'images-present') {
        Write-Host "The server already holds the images tagged $Tag; nothing to upload."
        Invoke-Native scp @('-q', $compose, "${Server}:$Directory/compose.yml")
        Invoke-Remote $start @($Tag, $Directory)
    }
    else {
        $file = Join-Path $repoRoot "artifacts\images\yalfan-$Tag.tar.gz"
        if (-not (Test-Path -LiteralPath $file)) {
            Write-Host "Making $file..."
            & (Join-Path $PSScriptRoot 'build-images.ps1') -Tag $Tag -Save
        }
        $sum = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        $name = "yalfan-$Tag-$($sum.Substring(0, 12)).tar.gz"
        $megabytes = [Math]::Round((Get-Item -LiteralPath $file).Length / 1MB)
        Write-Host "Copying $(Split-Path -Leaf $file) ($megabytes MB) to $Server as $name..."
        $watch = [Diagnostics.Stopwatch]::StartNew()
        Send-Resumable $file $name
        Write-Host "Copied in $([Math]::Round($watch.Elapsed.TotalMinutes, 1)) min."
        Invoke-Native scp @('-q', $compose, "${Server}:$Directory/compose.yml")
        Invoke-Remote $start @($Tag, $Directory, $name, $sum)
    }
    Write-Host "Deployed $Tag. Check it from outside: ./scripts/stack-check.ps1 -Server $Server"
}
finally {
    if ($compose -and $compose.StartsWith([IO.Path]::GetTempPath()) -and (Test-Path -LiteralPath $compose)) {
        Remove-Item -LiteralPath $compose
    }
    Pop-Location
}
