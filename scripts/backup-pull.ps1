<#
.SYNOPSIS
    Copies the server's new backups to this machine and checks each one.

.DESCRIPTION
    The copy off the server (ADR 0045; docs/server.md, part 2):
      - asks the server for its finished backups, those with a manifest (deploy/db/backup.sh
        writes the manifest last);
      - copies each one this machine lacks with sftp, the dump and then its manifest, each under a
        hidden part name;
      - checks the dump against the SHA-256 in its manifest, and only then gives both their names,
        so a copy that broke off is copied again next time instead of being taken for a backup;
      - reports a new backup made for any key but the expected one
        (deploy/db/backup-key.fingerprint), which nobody may be able to open;
      - copies the photos' backups this machine lacks the same way (ADR 0074): each photo's
        folder encrypted, with its manifest, into the folder photos, a hundred at a time, each
        checked before it is named, so a connection that breaks off loses only the hundred on its
        way; a photo not copied whole is counted as taken off only if the server no longer has its
        manifest, and fails the pull otherwise;
      - with -Verify, decrypts the newest backup here and compares the plaintext's SHA-256 with
        the manifest: proof that the private key opens it; and the newest photo's the same way.
        gpg asks for the key's passphrase; the plaintext only passes through memory, never into
        a file.
    Nothing is deleted, here or on the server: the server keeps its newest fourteen by itself, and
    the copies here are a few MB a year, the photos' a few MB each. A photo taken off stays in the
    copies here, encrypted, as everything else the backups hold (ADR 0074; docs/server.md, part 2,
    says how to delete one).

    Pulled, not pushed: the server holds nothing that reaches the copies, so a break-in there
    cannot delete them. A download costs nothing of the server's 2 GB daily upload cap.

    The server's address is not here or in the repository: -Server is a host name from
    ~/.ssh/config. ssh and sftp run in batch mode, which cannot ask for a passphrase, so run it
    from Git Bash with the key in the agent (docs/server.md, step 4), as
    `powershell -NoProfile -File scripts/backup-pull.ps1`.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Server
    The host name in ~/.ssh/config; yalfan by default.

.PARAMETER Directory
    The backups' directory on the server; /opt/yalfan/backups by default.

.PARAMETER Destination
    The folder here; yalfan-backups in your home folder by default, outside the repository, so
    that no clean of the working tree can take the copies with it.

.PARAMETER Verify
    Also decrypt the newest backup with the private key and check it against its manifest.

.EXAMPLE
    ./scripts/backup-pull.ps1 -Verify
#>
[CmdletBinding()]
param(
    [string]$Server = 'yalfan',
    [string]$Directory = '/opt/yalfan/backups',
    [string]$Destination = (Join-Path $HOME 'yalfan-backups'),
    [switch]$Verify
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

# Every value below reaches a remote shell or an sftp batch, so each is held to a plain shape.
if ($Server -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]*\z') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($Directory -cnotmatch '^/[A-Za-z0-9._/-]+\z') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }
$namePattern = '^yalfan-\d{8}T\d{6}Z\z'
# A photo's id, the name of its folder (ADR 0067).
$photoPattern = '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\z'
$photoDestination = Join-Path $Destination 'photos'
# The key the backups must be encrypted for, kept beside its public half (ADR 0045 point 5). A
# backup made for another key is one nobody may be able to open, so it is reported, not trusted.
$fingerprintFile = Join-Path (Split-Path -Parent $PSScriptRoot) 'deploy\db\backup-key.fingerprint'
$expectedKey = if (Test-Path -LiteralPath $fingerprintFile) { ([IO.File]::ReadAllText($fingerprintFile)).Trim() } else { '' }

function Invoke-Native {
    # Stops on a failed exit code; returns what the command printed on its standard output. Input,
    # when given, goes to its standard input one line each.
    param([string]$Command, [string[]]$Arguments, [string[]]$InputLines)
    $ErrorActionPreference = 'Continue'
    $output = if ($InputLines) { $InputLines | & $Command @Arguments } else { & $Command @Arguments }
    if ($LASTEXITCODE -ne 0) { throw "'$Command $($Arguments -join ' ')' failed with exit code $LASTEXITCODE." }
    $output
}

function Read-Manifest([string]$Path) {
    $manifest = @{}
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        if ($line -match '^([a-z][A-Za-z0-9._]*)=(.*)$') { $manifest[$Matches[1]] = $Matches[2] }
    }
    $manifest
}

function Get-Sha256([IO.Stream]$Stream) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { -join ($sha.ComputeHash($Stream) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
}

function Test-Decrypted([string]$Label, [string]$Path, [string]$Expected) {
    # Decrypts one file with the private key, its plaintext only hashed on its way through memory;
    # returns the failure, or nothing when the plaintext's SHA-256 is the manifest's.
    $start = New-Object Diagnostics.ProcessStartInfo (Find-Gpg)
    $start.Arguments = "--quiet --decrypt `"$Path`""
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [Diagnostics.Process]::Start($start)
    $errors = $process.StandardError.ReadToEndAsync()
    $plain = Get-Sha256 $process.StandardOutput.BaseStream
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { return "$Label did not decrypt (gpg exit $($process.ExitCode)): $($errors.Result.Trim())" }
    if ($plain -ne $Expected) { return "$Label decrypted, but to SHA-256 $plain where the manifest says $Expected" }
    Write-Host "  $Label opens with the private key and matches its manifest."
}

function Invoke-Server([string]$Script) {
    # One script in a shell on the server; returns the lines it printed. The script travels in
    # base64, because Windows PowerShell mangles the double quotes of a native command's arguments,
    # and on ssh's standard input into a file there, never in the command, which Git's ssh cuts past
    # about 8191 characters without a word (ADR 0008 point 56). -i, since PowerShell ends each line it
    # sends with a CR.
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($Script))
    $run = 'f=$(mktemp) && base64 -di > $f && bash $f; c=$?; rm -f $f; exit $c'
    @(Invoke-Native ssh @('-o', 'BatchMode=yes', $Server, $run) -InputLines @($encoded) | ForEach-Object { "$_".Trim() } | Where-Object { $_ })
}

function Invoke-Sftp([string[]]$Lines) {
    # One sftp batch; a failed line stops it, unless it begins with -.
    $batch = Join-Path ([IO.Path]::GetTempPath()) "yalfan-backup-pull-$PID.sftp"
    try {
        [IO.File]::WriteAllText($batch, (($Lines -join "`n") + "`n"))
        Invoke-Native sftp @('-q', '-o', 'BatchMode=yes', '-b', $batch, $Server) | Out-Null
    }
    finally { if (Test-Path -LiteralPath $batch) { Remove-Item -LiteralPath $batch } }
}

function Find-Gpg {
    # Git Bash puts Git's own gpg on the path; from a PowerShell window it is found beside git.
    $command = Get-Command gpg -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) {
        $beside = Join-Path (Split-Path -Parent (Split-Path -Parent $git.Source)) 'usr\bin\gpg.exe'
        if (Test-Path -LiteralPath $beside) { return $beside }
    }
    throw 'gpg was not found: run this from Git Bash, which has it.'
}

New-Item -ItemType Directory -Path $Destination -Force | Out-Null
New-Item -ItemType Directory -Path $photoDestination -Force | Out-Null
# Parts left by a copy that broke off; the next copy makes them again.
Get-ChildItem -LiteralPath $photoDestination -Filter '.*.part' -Force | Remove-Item -Force

# The server's finished backups, and the photos' after them: none on a server whose release is
# older than 11.4e, but a photos' folder that cannot be read fails the list rather than reading as
# empty (found by the review).
$remote = Invoke-Server ("set -o pipefail; cd '$Directory' && find . -maxdepth 1 -type f -name 'yalfan-*.manifest' -printf '%f\n' | sort && " +
    "if [ -d photos ]; then find ./photos -maxdepth 1 -type f -name '*.manifest' -printf 'photos/%f\n' | sort; fi")
$names = [System.Collections.Generic.List[string]]::new()
$photos = [System.Collections.Generic.List[string]]::new()
foreach ($line in $remote) {
    $name = $line -replace '\.manifest\z', ''
    if ($name -cmatch $namePattern) { $names.Add($name) }
    elseif ($name -clike 'photos/*' -and $name.Substring(7) -cmatch $photoPattern) { $photos.Add($name.Substring(7)) }
    else { throw "Unexpected name in ${Server}:${Directory}: '$line'." }
}
if ($names.Count -eq 0) { throw "${Server}:$Directory holds no finished backup yet." }

$missing = @($names | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Destination "$_.manifest")) })
$missingPhotos = @($photos | Where-Object { -not (Test-Path -LiteralPath (Join-Path $photoDestination "$_.manifest")) })
$failed = [System.Collections.Generic.List[string]]::new()
if ($missing.Count -gt 0 -or $missingPhotos.Count -gt 0) {
    Write-Host "Copying $($missing.Count) new backup(s) and $($missingPhotos.Count) photo(s) from $Server..."
    $local = ($Destination -replace '\\', '/')
    if ($missing.Count -gt 0) {
        Invoke-Sftp @(foreach ($name in $missing) {
                "get `"$Directory/$name.dump.gpg`" `"$local/.$name.dump.gpg.part`""
                "get `"$Directory/$name.manifest`" `"$local/.$name.manifest.part`""
            })
    }

    foreach ($name in $missing) {
        $dumpPart = Join-Path $Destination ".$name.dump.gpg.part"
        $manifestPart = Join-Path $Destination ".$name.manifest.part"
        $manifest = Read-Manifest $manifestPart
        $stream = [IO.File]::OpenRead($dumpPart)
        try { $sum = Get-Sha256 $stream } finally { $stream.Dispose() }
        if ($manifest['name'] -ne $name -or $sum -ne $manifest['file.sha256']) {
            Remove-Item -LiteralPath $dumpPart, $manifestPart
            $failed.Add("$name (the copy's SHA-256 $sum, the manifest's '$($manifest['file.sha256'])')")
            continue
        }
        # The dump first, the manifest last: a manifest here means its dump is whole.
        Move-Item -LiteralPath $dumpPart -Destination (Join-Path $Destination "$name.dump.gpg") -Force
        Move-Item -LiteralPath $manifestPart -Destination (Join-Path $Destination "$name.manifest") -Force
        Write-Host "  $name  $([Math]::Round([long]$manifest['file.bytes'] / 1KB)) KB, checked"
        if ($expectedKey -and $manifest['key'] -ne $expectedKey) {
            $failed.Add("$name is encrypted for key '$($manifest['key'])', not the expected $expectedKey (deploy/db/backup-key.fingerprint)")
        }
    }

    # The photos the same way, the photo first and its manifest last, counted rather than listed; a
    # hundred at a time, each hundred checked and named before the next, so a connection that breaks
    # off loses only the hundred on its way (found by the review). A leading - lets sftp go on past a
    # photo whose backup the night's run removed since the list.
    $copied = 0
    $bytes = [long]0
    $otherKeys = 0
    $incomplete = [System.Collections.Generic.List[string]]::new()
    for ($first = 0; $first -lt $missingPhotos.Count; $first += 100) {
        $chunk = @($missingPhotos[$first..([Math]::Min($first + 99, $missingPhotos.Count - 1))])
        Invoke-Sftp @(foreach ($id in $chunk) {
                "-get `"$Directory/photos/$id.tar.gpg`" `"$local/photos/.$id.tar.gpg.part`""
                "-get `"$Directory/photos/$id.manifest`" `"$local/photos/.$id.manifest.part`""
            })
        foreach ($id in $chunk) {
            $filePart = Join-Path $photoDestination ".$id.tar.gpg.part"
            $manifestPart = Join-Path $photoDestination ".$id.manifest.part"
            if (-not (Test-Path -LiteralPath $filePart) -or -not (Test-Path -LiteralPath $manifestPart)) {
                foreach ($part in $filePart, $manifestPart) { if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part } }
                $incomplete.Add($id)
                continue
            }
            $manifest = Read-Manifest $manifestPart
            $stream = [IO.File]::OpenRead($filePart)
            try { $sum = Get-Sha256 $stream } finally { $stream.Dispose() }
            if ($manifest['photo'] -ne $id -or $sum -ne $manifest['file.sha256']) {
                Remove-Item -LiteralPath $filePart, $manifestPart
                $failed.Add("photo $id (the copy's SHA-256 $sum, the manifest's '$($manifest['file.sha256'])')")
                continue
            }
            Move-Item -LiteralPath $filePart -Destination (Join-Path $photoDestination "$id.tar.gpg") -Force
            Move-Item -LiteralPath $manifestPart -Destination (Join-Path $photoDestination "$id.manifest") -Force
            $copied++
            $bytes += [long]$manifest['file.bytes']
            if ($expectedKey -and $manifest['key'] -ne $expectedKey) { $otherKeys++ }
        }
    }
    # One line for them all: after a mistake with the key there may be thousands.
    if ($otherKeys -gt 0) {
        $failed.Add("$otherKeys photo(s) just copied are encrypted for another key than the expected $expectedKey (deploy/db/backup-key.fingerprint)")
    }
    # A photo not copied whole went from the server since the list only if its manifest is gone there
    # too, since the night's run removes the manifest first (ADR 0074 point 12); else it could not be
    # copied, and is said (found by the review).
    $gone = 0
    if ($incomplete.Count -gt 0) {
        $still = @(Invoke-Server ("cd '$Directory/photos' && for id in $($incomplete -join ' '); do " +
                'if [ -e "$id.manifest" ]; then echo "$id"; fi; done'))
        foreach ($id in $incomplete) {
            if ($still -contains $id) { $failed.Add("photo $id could not be copied whole, though the server still has its manifest") }
            else { $gone++ }
        }
    }
    if ($missingPhotos.Count -gt 0) {
        $size = if ($bytes -lt 1MB) { "$([Math]::Round($bytes / 1KB)) KB" } else { "$([Math]::Round($bytes / 1MB, 1)) MB" }
        Write-Host "  $copied photo(s), $size, checked$(if ($gone) { "; $gone gone from the server since the list (taken off)" })"
    }
}
else { Write-Host "Nothing new on ${Server}: this machine already holds its $($names.Count) backup(s) and $($photos.Count) photo(s)." }

$held = @(Get-ChildItem -LiteralPath $Destination -Filter 'yalfan-*.manifest' | Sort-Object Name)
if ($held.Count -gt 0) {
    $newest = Read-Manifest $held[-1].FullName
    $created = [DateTime]::Parse($newest['created'], [Globalization.CultureInfo]::InvariantCulture,
        [Globalization.DateTimeStyles]::AdjustToUniversal -bor [Globalization.DateTimeStyles]::AssumeUniversal)
    $hours = [Math]::Round(([DateTime]::UtcNow - $created).TotalHours, 1)
    Write-Host "$($held.Count) backup(s) in $Destination; the newest, $($newest['name']), is $hours h old (release $($newest['release']), key $($newest['key']))."

    if ($Verify) {
        $dump = Join-Path $Destination "$($newest['name']).dump.gpg"
        Write-Host "Decrypting $($newest['name']) with the private key (gpg may ask for its passphrase)..."
        $problem = Test-Decrypted $newest['name'] $dump $newest['dump.sha256']
        if ($problem) { $failed.Add($problem) }
    }
}

# A photo's id begins with its time (ADR 0067), so the last by name is the newest.
$heldPhotos = @(Get-ChildItem -LiteralPath $photoDestination -Filter '*.manifest' | Sort-Object Name)
if ($heldPhotos.Count -gt 0) {
    Write-Host "$($heldPhotos.Count) photo(s) in $photoDestination."
    # After a new key pair the server makes each photo again for it, but a copy here is never
    # replaced: moving this folder aside and pulling again takes them all for the new key.
    $otherKey = @($heldPhotos | Where-Object { $expectedKey -and (Read-Manifest $_.FullName)['key'] -ne $expectedKey })
    if ($otherKey.Count -gt 0) {
        Write-Host "note  $($otherKey.Count) photo(s) here are encrypted for another key than the expected one; after a new key pair, move $photoDestination aside and pull again (docs/server.md, part 2)."
    }
    if ($Verify) {
        $photo = Read-Manifest $heldPhotos[-1].FullName
        $problem = Test-Decrypted "photo $($photo['photo'])" (Join-Path $photoDestination "$($photo['photo']).tar.gpg") $photo['tar.sha256']
        if ($problem) { $failed.Add($problem) }
    }
}

if ($failed.Count -gt 0) {
    foreach ($line in $failed) { Write-Host "FAIL  $line" }
    exit 1
}
exit 0
