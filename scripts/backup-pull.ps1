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
      - with -Verify, decrypts the newest backup here and compares the plaintext's SHA-256 with
        the manifest: proof that the private key opens it. gpg asks for the key's passphrase; the
        plaintext only passes through memory, never into a file.
    Nothing is deleted, here or on the server: the server keeps its newest fourteen by itself, and
    the copies here are a few MB a year.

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

# The server's finished backups. The script travels in base64, because Windows PowerShell mangles
# the double quotes of a native command's arguments, and on ssh's standard input into a file there,
# never in the command, which Git's ssh cuts past about 8191 characters without a word (ADR 0008
# point 56). -i, since PowerShell ends each line it sends with a CR.
$list = "cd '$Directory' && find . -maxdepth 1 -type f -name 'yalfan-*.manifest' -printf '%f\n' | sort"
$encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($list))
$run = 'f=$(mktemp) && base64 -di > $f && bash $f; c=$?; rm -f $f; exit $c'
$remote = @(Invoke-Native ssh @('-o', 'BatchMode=yes', $Server, $run) -InputLines @($encoded) |
        ForEach-Object { "$_".Trim() } | Where-Object { $_ })
$names = @(foreach ($line in $remote) {
        $name = $line -replace '\.manifest\z', ''
        if ($name -cnotmatch $namePattern) { throw "Unexpected name in ${Server}:${Directory}: '$line'." }
        $name
    })
if ($names.Count -eq 0) { throw "${Server}:$Directory holds no finished backup yet." }

$missing = @($names | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Destination "$_.manifest")) })
$failed = [System.Collections.Generic.List[string]]::new()
if ($missing.Count -gt 0) {
    Write-Host "Copying $($missing.Count) new backup(s) from $Server..."
    $batch = Join-Path ([IO.Path]::GetTempPath()) "yalfan-backup-pull-$PID.sftp"
    $local = ($Destination -replace '\\', '/')
    $lines = foreach ($name in $missing) {
        "get `"$Directory/$name.dump.gpg`" `"$local/.$name.dump.gpg.part`""
        "get `"$Directory/$name.manifest`" `"$local/.$name.manifest.part`""
    }
    try {
        [IO.File]::WriteAllText($batch, (($lines -join "`n") + "`n"))
        Invoke-Native sftp @('-q', '-o', 'BatchMode=yes', '-b', $batch, $Server) | Out-Null
    }
    finally { if (Test-Path -LiteralPath $batch) { Remove-Item -LiteralPath $batch } }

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
}
else { Write-Host "Nothing new on ${Server}: this machine already holds its $($names.Count) backup(s)." }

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
        $start = New-Object Diagnostics.ProcessStartInfo (Find-Gpg)
        $start.Arguments = "--quiet --decrypt `"$dump`""
        $start.UseShellExecute = $false
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        $process = [Diagnostics.Process]::Start($start)
        $errors = $process.StandardError.ReadToEndAsync()
        $plain = Get-Sha256 $process.StandardOutput.BaseStream
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) {
            $failed.Add("$($newest['name']) did not decrypt (gpg exit $($process.ExitCode)): $($errors.Result.Trim())")
        }
        elseif ($plain -ne $newest['dump.sha256']) {
            $failed.Add("$($newest['name']) decrypted, but to SHA-256 $plain where the manifest says $($newest['dump.sha256'])")
        }
        else { Write-Host "  $($newest['name']) opens with the private key and matches its manifest." }
    }
}

if ($failed.Count -gt 0) {
    foreach ($line in $failed) { Write-Host "FAIL  $line" }
    exit 1
}
exit 0
