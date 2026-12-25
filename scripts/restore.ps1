<#
.SYNOPSIS
    Restores a backup into an empty database, on this machine or on the server, and proves it.

.DESCRIPTION
    The restore (task 3.3b, ADR 0045 points 24 to 37; docs/server.md, part 2):
      - takes a backup this machine holds (the newest in -Source, or the one -Backup names) and
        checks its encrypted file against the manifest;
      - asks the target whether it can take a restore, before anything is decrypted: a database
        holding any table, or lacking the role yalfan_app, is refused, because a restore never
        replaces data (emptying a database is a person's own step);
      - decrypts the backup here with the private key, which never leaves this machine (gpg asks
        for its passphrase), and streams the plaintext straight into the stack's one-shot restore
        service, never into a file; on the server through ssh;
      - the service checks the plaintext against the manifest's SHA-256 and restores it in one
        transaction, so a restore that fails leaves the database empty;
      - compares the rows of every table with the manifest;
      - runs the migrations, since the release may be newer than the backup;
      - reads every stored IBAN with the stack's key (the API's check-ibans), because only the key
        the IBANs were written with reads them (ADR 0019); with none stored, it says the key is
        not proven;
      - on the server, only then starts the stack, so a wrong key never goes live;
      - gives back the bags' photos the restored database uses (task 11.4l, ADR 0075): the stack
        says which have no folder, and each one's backup here (backup-pull.ps1 copies them into
        photos beside the backups) is checked against its manifest, decrypted here into memory and
        sent to the stack's restore-photos service, all in one stream, never into a file; there
        each is checked again and put in place whole, never over a photo already there, never one
        taken off; the photos still missing are named, and the run then fails;
      - prints how long each step took.

    With -Photos only the photos are given back, into the database as it is: a photo whose folder
    was lost while the database is whole (the server check names it), or the rest of a restore
    whose photos did not all go in one day. Each run sends only those still missing.

    Without -Server the target is a throwaway stack on this machine (the project yalfan-restore,
    from deploy/compose.yml and the images of the release that made the backup), with a .env of
    fresh passwords made by deploy/new-env.sh, and the IBAN key typed here: the copy in the
    password manager. The key is held only in this process's environment, which compose reads
    before the .env, and never in a file, so it never sits next to the backups. The stack is
    removed at the end unless -Keep; a kept one is used again by the next run, which then refuses
    it as not empty until it is removed. Run it from a PowerShell window, where the key can be
    typed unseen.

    With -Server the target is the server's stack in -Directory, with the server's own .env and
    IBAN key; its database must be empty (docs/server.md, part 2, says how), and -Backup must name
    the backup, the one from before the problem, since the newest here may be the one just taken
    of the very data being undone. Run it from Git Bash
    with the key in the agent, as `powershell -NoProfile -File scripts/restore.ps1 -Server yalfan`,
    as the other server scripts. The dump travels to the server (it counts against the server's
    daily upload cap, a few MB), and so do the photos, after the stack is started, so the office
    works while they go: at most -PhotoLimitMB a run, the rest sent by a run with -Photos the next
    day.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Backup
    The backup's name, such as yalfan-20261209T184238Z; the newest in -Source by default here,
    required with -Server.

.PARAMETER Source
    The folder holding the backups; yalfan-backups in your home folder, where backup-pull.ps1
    copies them, by default.

.PARAMETER Server
    Restore into the server's stack instead: the host name in ~/.ssh/config.

.PARAMETER Directory
    With -Server: the application's directory on the server; /opt/yalfan by default.

.PARAMETER Tag
    Without -Server: the release whose images run the throwaway stack; the one that made the
    backup by default. A newer one works too: its migrations run after the restore.

.PARAMETER Project
    Without -Server: the throwaway stack's compose project; yalfan-restore by default.

.PARAMETER IbanKey
    Without -Server: the key the IBANs were written with. Asked for when not given.

.PARAMETER GnuPgHome
    gpg's home folder, for a key kept outside your own keyring (the stack check's); gpg's own
    default when not given.

.PARAMETER Keep
    Without -Server: leave the throwaway stack running, for a look with psql.

.PARAMETER Photos
    Give back only the photos the database uses whose folder is missing, with no database restore:
    on the server, or here into a stack kept by -Keep.

.PARAMETER PhotoLimitMB
    The most MB of photos one run sends; 1500 with -Server, where uploads are capped at 2 GB a
    day, and no limit here. 0 is no limit. The rest wait for a run with -Photos.

.EXAMPLE
    ./scripts/restore.ps1

.EXAMPLE
    ./scripts/restore.ps1 -Server yalfan -Backup yalfan-20261209T184238Z

.EXAMPLE
    ./scripts/restore.ps1 -Server yalfan -Photos
#>
[CmdletBinding()]
param(
    [string]$Backup,
    [string]$Source = (Join-Path $HOME 'yalfan-backups'),
    [string]$Server,
    [string]$Directory = '/opt/yalfan',
    [string]$Tag,
    [string]$Project = 'yalfan-restore',
    [Security.SecureString]$IbanKey,
    [string]$GnuPgHome,
    [switch]$Keep,
    [switch]$Photos,
    [double]$PhotoLimitMB = -1
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot 'deploy\compose.yml'
$workDir = Join-Path $repoRoot 'artifacts\restore'
$envFile = Join-Path $workDir "$Project.env"
$remote = [bool]$Server
$onWindows = $env:OS -eq 'Windows_NT'
# A word every half minute while a long restore or migration prints nothing, so the connection to
# the server is not taken for an idle one and dropped on the way.
$keepAlive = @('-o', 'ServerAliveInterval=30', '-o', 'ServerAliveCountMax=6')
# Whole, so it works from any folder: the restored copy of real data is in that stack's volume.
$removeKept = "docker compose --project-name $Project --file `"$composeFile`" --env-file `"$envFile`" down --volumes --remove-orphans; then delete $envFile"

# Every value below reaches a remote shell or a command line, so each is held to a plain shape.
if ($remote -and $Server -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]*\z') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($remote -and $Directory -cnotmatch '^/[A-Za-z0-9._/-]+\z') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }
if ($Backup -and $Backup -cnotmatch '^yalfan-\d{8}T\d{6}Z\z') { throw "-Backup must be a backup's name, such as yalfan-20261209T184238Z, not '$Backup'." }
if ($Tag -and $Tag -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,127}\z') { throw "-Tag must be an image tag, not '$Tag'." }
if ($Project -cnotmatch '^[a-z0-9][a-z0-9_-]*\z') { throw "-Project must be a compose project name, not '$Project'." }
if ($remote -and ($Tag -or $IbanKey -or $Keep -or $PSBoundParameters.ContainsKey('Project'))) {
    throw '-Tag, -Project, -IbanKey and -Keep are for a restore on this machine; on the server its own .env names them.'
}
if ($Photos -and ($Backup -or $Tag -or $IbanKey -or $Keep)) {
    throw '-Photos gives back the photos alone, into the stack as it is: -Backup, -Tag, -IbanKey and -Keep are for a restore of the database.'
}
if ($PSBoundParameters.ContainsKey('PhotoLimitMB') -and $PhotoLimitMB -lt 0) { throw "-PhotoLimitMB must be 0 (no limit) or more, not $PhotoLimitMB." }
# The server's uploads are capped at 2 GB a day (docs/server.md); a run leaves room for a deploy.
if (-not $PSBoundParameters.ContainsKey('PhotoLimitMB')) { $PhotoLimitMB = if ($remote) { 1500 } else { 0 } }
$photoSource = Join-Path $Source 'photos'
# On the server the backup is always named: the newest here is often the one taken just before,
# of the very data being undone, or of a new server's empty database (found by the review).
if ($remote -and -not $Backup -and -not $Photos) {
    throw '-Server needs -Backup <name>: the backup from before the problem (ls ~/yalfan-backups). The newest may be the one just taken.'
}

function Invoke-Native {
    # Runs a command and returns its exit code and everything it printed, stderr included.
    param([string]$Command, [string[]]$Arguments, [string[]]$InputLines)
    $ErrorActionPreference = 'Continue'
    $format = {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.Exception.Message } else { [string]$_ }
    }
    $output = if ($InputLines) { @($InputLines | & $Command @Arguments 2>&1 | ForEach-Object $format) }
    else { @(& $Command @Arguments 2>&1 | ForEach-Object $format) }
    [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}

function Invoke-Server([string]$Command) {
    # One command in a shell on the server. It travels in base64, because Windows PowerShell
    # mangles the double quotes of a native command's arguments, and on ssh's standard input into
    # a file there, never in the command, which Git's ssh cuts past about 8191 characters without a
    # word (ADR 0008 point 56). -i, since PowerShell ends each line it sends with a CR.
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Command -replace "`r", '')))
    $run = 'f=$(mktemp) && base64 -di > $f && bash $f; c=$?; rm -f $f; exit $c'
    $ran = Invoke-Native ssh (@('-o', 'BatchMode=yes') + $keepAlive + @($Server, $run)) -InputLines @($encoded)
    # For a line of .env it cannot read, compose prints that line, and the key on it: not repeated here
    # (found by the review of 11.2d).
    $ran.Output = $ran.Output -replace '(?m)(\.env: line \d+: ).*$', '$1(not shown, it may hold a key)'
    $ran
}

function Invoke-Compose([string[]]$Arguments) {
    # docker compose for the target: here, the throwaway project with its own .env; on the server,
    # in the application's directory, each word single-quoted for its shell.
    if ($remote) {
        $words = @($Arguments | ForEach-Object { "'" + $_.Replace("'", "'\''") + "'" })
        return Invoke-Server "cd $Directory && docker compose $($words -join ' ')"
    }
    Invoke-Native docker (@('compose', '--project-name', $Project, '--file', $composeFile, '--env-file', $envFile) + $Arguments)
}

function Get-ComposeCommandLine([string[]]$Arguments) {
    # The same, as a command and its words, for a process whose standard input this script feeds.
    # The server's shell reads them from ssh's command line, not from its standard input, which
    # carries the dump; each word there is plain (checked above), so ssh joins them unquoted.
    if ($remote) { return , (@('ssh', '-o', 'BatchMode=yes') + $keepAlive + @($Server, 'cd', $Directory, '&&', 'docker', 'compose') + $Arguments) }
    , (@('docker', 'compose', '--project-name', $Project, '--file', $composeFile, '--env-file', $envFile) + $Arguments)
}

function Get-Lines([string]$Output) {
    # What a failed compose command said, without its progress lines.
    @($Output -split "`n" | ForEach-Object { $_.Trim() } |
        Where-Object { $_ -and $_ -notmatch '^(Container|Network|Volume|Image) \S+ +(Creating|Created|Starting|Started|Waiting|Healthy|Running|Stopping|Stopped|Removing|Removed|Recreate|Recreated)' }) -join ' | '
}

function ConvertTo-CommandLine([string[]]$Arguments) {
    # One command line, quoted as Windows and .NET split it again.
    ($Arguments | ForEach-Object {
            if ($_ -ne '' -and $_ -notmatch '[\s"]') { $_ }
            else { '"' + (($_ -replace '(\\*)"', '$1$1\"') -replace '(\\+)\z', '$1$1') + '"' }
        }) -join ' '
}

function Start-Piped([string]$Command, [string[]]$Arguments, [switch]$WithInput) {
    # Found as PowerShell finds it, so Git Bash's ssh, the one that reaches its agent, comes first.
    $start = New-Object Diagnostics.ProcessStartInfo (Get-Command $Command -CommandType Application | Select-Object -First 1).Source
    $start.Arguments = ConvertTo-CommandLine $Arguments
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.RedirectStandardInput = [bool]$WithInput
    # Windows PowerShell's .NET writes the console's input encoding's preamble into a child's
    # standard input as it starts it: with UTF-8 that is a BOM before the dump, which the restore
    # service then refused for its SHA-256 (found while building). An encoding without one, while
    # the process starts. If the console refuses the change, the SHA-256 check still refuses the dump.
    $saved = [Console]::InputEncoding
    $swap = $WithInput -and $saved.GetPreamble().Length -gt 0
    if ($swap) { try { [Console]::InputEncoding = New-Object Text.UTF8Encoding $false } catch { $swap = $false } }
    try { [Diagnostics.Process]::Start($start) }
    finally { if ($swap) { [Console]::InputEncoding = $saved } }
}

function Read-Manifest([string]$Path) {
    $manifest = @{}
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        if ($line -match '^([a-z][A-Za-z0-9._]*)=(.*)$') { $manifest[$Matches[1]] = $Matches[2] }
    }
    $manifest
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
    throw 'gpg was not found: install Git for Windows, which has it.'
}

function ConvertTo-GpgHome([string]$Gpg, [string]$Path) {
    # Git's gpg is an MSYS program: it takes D:\x and even D:/x for relative paths in --homedir
    # (seen 1405/09/18), and only /d/x for the folder itself. Files it takes as Windows writes them.
    if ($Gpg -match '\\usr\\bin\\gpg\.exe\z' -and $Path -match '^([A-Za-z]):[\\/](.*)\z') {
        return '/' + $Matches[1].ToLowerInvariant() + '/' + ($Matches[2] -replace '\\', '/')
    }
    $Path
}

function Get-DecryptArguments([string]$Gpg, [string]$File) {
    # gpg's words to decrypt a file to its standard output; with a home of its own (the stack check's
    # key), in batch, where no passphrase is asked.
    $arguments = @()
    if ($GnuPgHome) { $arguments += @('--homedir', (ConvertTo-GpgHome $Gpg $GnuPgHome), '--batch') }
    $arguments + @('--quiet', '--decrypt', $File)
}

function Get-Sha256([byte[]]$Bytes) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { -join ($sha.ComputeHash($Bytes) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
}

function Get-FileSha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { -join ($sha.ComputeHash($stream) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose(); $stream.Dispose() }
}

function Format-Megabytes([long]$Bytes) {
    ($Bytes / 1MB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' MB'
}

function Format-Ids([string[]]$Ids) {
    # The first twenty: there may be thousands.
    $shown = @($Ids | Select-Object -First 20) -join ', '
    if ($Ids.Count -gt 20) { "$shown and $($Ids.Count - 20) more" } else { $shown }
}

function Format-Seconds([Diagnostics.Stopwatch]$Watch) {
    $Watch.Elapsed.TotalSeconds.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' s'
}

function Restore-Stream([string]$Dump, [string]$Sha256) {
    # gpg's plaintext straight into the restore service's standard input: it passes through this
    # process's memory, a buffer at a time, and is never written to a file. The service, and on the
    # server its ssh connection, starts only once gpg has given its first bytes, that is once the
    # passphrase is typed, however long that takes: a connection held open while gpg waited was
    # closed by the server after twenty idle minutes (found on the server). Returns the service's
    # output and the time from the first byte, so the passphrase is not counted.
    $gpgPath = Find-Gpg
    $gpg = Start-Piped $gpgPath (Get-DecryptArguments $gpgPath $Dump)
    $gpgErrors = $gpg.StandardError.ReadToEndAsync()
    $buffer = New-Object byte[] 65536
    $from = $gpg.StandardOutput.BaseStream
    $read = $from.Read($buffer, 0, $buffer.Length)
    if ($read -le 0) {
        # Nothing decrypted (a wrong passphrase, a cancelled prompt, another key): nothing was sent.
        $gpg.WaitForExit()
        return [pscustomobject]@{ Started = $false; GpgExit = $gpg.ExitCode; GpgErrors = $gpgErrors.Result.Trim() }
    }

    $watch = [Diagnostics.Stopwatch]::StartNew()
    $line = Get-ComposeCommandLine @('--profile', 'restore', 'run', '--rm', '-T', '-e', "RESTORE_SHA256=$Sha256", 'restore')
    $service = Start-Piped $line[0] ($line | Select-Object -Skip 1) -WithInput
    $serviceOutput = $service.StandardOutput.ReadToEndAsync()
    $serviceErrors = $service.StandardError.ReadToEndAsync()
    $bytes = 0L
    $broken = $false
    $to = $service.StandardInput.BaseStream
    try {
        do {
            $to.Write($buffer, 0, $read)
            $bytes += $read
        } while (($read = $from.Read($buffer, 0, $buffer.Length)) -gt 0)
    }
    catch [IO.IOException] { $broken = $true }
    finally {
        try { $to.Close() } catch [IO.IOException] { $broken = $true }
    }
    if ($broken -and -not $gpg.HasExited) { $gpg.Kill() }
    $gpg.WaitForExit()
    $service.WaitForExit()
    $watch.Stop()

    [pscustomobject]@{
        Started   = $true
        GpgExit   = $gpg.ExitCode
        GpgErrors = $gpgErrors.Result.Trim()
        ExitCode  = $service.ExitCode
        Output    = ($serviceOutput.Result + "`n" + $serviceErrors.Result).Trim()
        Broken    = $broken
        Bytes     = $bytes
        Watch     = $watch
    }
}

function Get-MissingPhotos {
    # The photos the database uses whose folder is missing, as the stack's API finds them (ADR 0075).
    $asked = Invoke-Compose @('--profile', 'restore', 'run', '--rm', '-T', 'restore-photos', 'restore-photos', '--missing')
    $count = [regex]::Match($asked.Output, 'Photos in use with no folder: (\d+)')
    if ($asked.ExitCode -ne 0 -or -not $count.Success) {
        # An API older than 11.4l does not know the command: it starts the whole API instead, which
        # refuses to start without its keys, and the service has none.
        $hint = if ($asked.Output -match 'no such service') { ' The release there is older than 11.4l: deploy a newer one first.' }
        elseif ($asked.Output -match 'Jwt:SigningKey') { ' Its API is older than 11.4l and has no restore-photos: deploy a newer release there (here, pass -Tag with one).' }
        else { '' }
        $said = Get-Lines $asked.Output
        if ($said.Length -gt 800) { $said = $said.Substring(0, 800) + ' ...' }
        throw "The stack could not say which photos are missing: $said.$hint"
    }
    $ids = @([regex]::Matches($asked.Output, 'Missing photo ([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})') | ForEach-Object { $_.Groups[1].Value })
    if ($ids.Count -ne [int]$count.Groups[1].Value) { throw "The stack said $($count.Groups[1].Value) photos are missing but named $($ids.Count)." }
    , $ids
}

function Read-PhotoTar([string]$Gpg, [string]$Id) {
    # A photo's backup here (ADR 0074), checked against its manifest and decrypted into this process's
    # memory, never into a file: its tar and how many files it holds, or why it cannot be sent.
    $manifestPath = Join-Path $photoSource "$Id.manifest"
    $filePath = Join-Path $photoSource "$Id.tar.gpg"
    $refuse = { param([string]$Why, [bool]$ByGpg = $false) [pscustomobject]@{ Problem = $Why; ByGpg = $ByGpg } }
    $photo = Read-Manifest $manifestPath
    if ($photo['format'] -ne 'yalfan-photo 1' -or $photo['photo'] -ne $Id -or "$($photo['files'])" -cnotmatch '^[1-9][0-9]{0,3}\z' -or
        "$($photo['file.bytes'])" -cnotmatch '^[0-9]{1,12}\z' -or "$($photo['file.sha256'])" -cnotmatch '^[0-9a-f]{64}\z' -or
        "$($photo['tar.sha256'])" -cnotmatch '^[0-9a-f]{64}\z') {
        return & $refuse 'its manifest here is not a photo''s'
    }
    # A copy here is never replaced by the pull (ADR 0074 point 15): a damaged one is moved aside first.
    if ((Get-Item -LiteralPath $filePath).Length -ne [long]$photo['file.bytes'] -or (Get-FileSha256 $filePath) -ne $photo['file.sha256']) {
        return & $refuse 'its file here is not the one its manifest describes: move both aside and pull them again (backup-pull.ps1)'
    }

    # Not $gpg: PowerShell's names ignore case, and that is the path's [string] parameter.
    $decrypting = Start-Piped $Gpg (Get-DecryptArguments $Gpg $filePath)
    $errors = $decrypting.StandardError.ReadToEndAsync()
    $memory = New-Object IO.MemoryStream
    try {
        $decrypting.StandardOutput.BaseStream.CopyTo($memory)
        $decrypting.WaitForExit()
        if ($decrypting.ExitCode -ne 0 -or $memory.Length -eq 0) {
            return & $refuse "gpg could not decrypt it (exit $($decrypting.ExitCode)): $($errors.Result.Trim() -replace '\s+', ' ')" $true
        }
        $tar = $memory.ToArray()
    }
    finally { $memory.Dispose() }
    $sum = Get-Sha256 $tar
    if ($sum -ne $photo['tar.sha256']) { return & $refuse "its tar's SHA-256 is $sum where its manifest says $($photo['tar.sha256'])" }
    [pscustomobject]@{ Problem = $null; Tar = $tar; Files = [int]$photo['files']; Sha256 = $sum }
}

function Restore-Photos {
    # The photos the database uses whose folder is missing, given back from their backups here
    # (ADR 0075): each decrypted into memory and sent in one stream to the stack's restore-photos
    # service, which checks each again and puts it in place whole. The service, and on the server
    # its ssh connection, starts only once the first photo is decrypted, so gpg may ask for the
    # passphrase first, however long that takes. At most -PhotoLimitMB is sent; the rest wait for
    # a run with -Photos. Says what it did, and returns whether no photo is missing any more.
    $step = [Diagnostics.Stopwatch]::StartNew()
    $missing = Get-MissingPhotos
    if ($missing.Count -eq 0) {
        Write-Host "Photos: none the database uses lacks its folder ($(Format-Seconds $step))."
        return [pscustomobject]@{ AllThere = $true; Summary = 'no photo missing' }
    }
    $withBackup = @($missing | Where-Object {
            (Test-Path -LiteralPath (Join-Path $photoSource "$_.manifest")) -and (Test-Path -LiteralPath (Join-Path $photoSource "$_.tar.gpg"))
        })
    $noBackup = @($missing | Where-Object { $withBackup -notcontains $_ })
    $limit = [long]($PhotoLimitMB * 1MB)
    $limitNote = if ($limit -gt 0) { ", at most $(Format-Megabytes $limit) this run" } else { '' }
    Write-Host "Photos: $($missing.Count) the database uses have no folder, $($withBackup.Count) of them with a backup in $photoSource; giving them back$limitNote..."

    $gpgPath = if ($withBackup.Count -gt 0) { Find-Gpg } else { $null }
    $refusedHere = New-Object Collections.Generic.List[string]
    $left = @()
    $service = $null
    $to = $null
    $broken = $false
    $sent = 0L
    $sentCount = 0
    $gpgFailures = 0
    $gpgStopped = $false
    $progress = 0L
    for ($i = 0; $i -lt $withBackup.Count; $i++) {
        $id = $withBackup[$i]
        $photo = Read-PhotoTar $gpgPath $id
        if ($photo.Problem) {
            $refusedHere.Add("$id ($($photo.Problem))")
            # gpg failing three times in a row is a wrong passphrase or a prompt nobody answers (its agent
            # keeps the passphrase two hours at most, so a long run may ask again): stopped, rather than
            # asking once for every photo; the stream is ended, and those sent stay.
            if ($photo.ByGpg -and ++$gpgFailures -ge 3) {
                $gpgStopped = $true
                $left = @($withBackup | Select-Object -Skip ($i + 1))
                break
            }
            continue
        }
        $gpgFailures = 0
        $line = [Text.Encoding]::ASCII.GetBytes("photo $id $($photo.Files) $($photo.Tar.Length) $($photo.Sha256)`n")
        if ($limit -gt 0 -and $sent + $line.Length + $photo.Tar.Length -gt $limit) {
            $left = @($withBackup | Select-Object -Skip $i)
            break
        }
        if (-not $service) {
            $command = Get-ComposeCommandLine @('--profile', 'restore', 'run', '--rm', '-T', 'restore-photos')
            $service = Start-Piped $command[0] ($command | Select-Object -Skip 1) -WithInput
            $serviceOutput = $service.StandardOutput.ReadToEndAsync()
            $serviceErrors = $service.StandardError.ReadToEndAsync()
            $to = $service.StandardInput.BaseStream
            $sending = [Diagnostics.Stopwatch]::StartNew()
            $first = [Text.Encoding]::ASCII.GetBytes("yalfan-photos 1`n")
            try { $to.Write($first, 0, $first.Length) } catch [IO.IOException] { $broken = $true }
        }
        if (-not $broken) {
            try {
                $to.Write($line, 0, $line.Length)
                $to.Write($photo.Tar, 0, $photo.Tar.Length)
            }
            catch [IO.IOException] { $broken = $true }
        }
        # This photo and the rest are not known to have arrived; the stack's own count says which did.
        if ($broken) { $left = @($withBackup | Select-Object -Skip $i); break }
        $sent += $line.Length + $photo.Tar.Length
        $sentCount++
        if ($sentCount % 100 -eq 0 -or $sent - $progress -ge 50MB) {
            $progress = $sent
            Write-Host "Photos: $sentCount of $($withBackup.Count) sent, $(Format-Megabytes $sent) ($(Format-Seconds $sending))..."
        }
    }

    $givenBack = 0
    $refusedThere = @()
    if ($service) {
        if (-not $broken) {
            $end = [Text.Encoding]::ASCII.GetBytes("end`n")
            try { $to.Write($end, 0, $end.Length) } catch [IO.IOException] { $broken = $true }
        }
        try { $to.Close() } catch [IO.IOException] { $broken = $true }
        $service.WaitForExit()
        $sending.Stop()
        $said = ($serviceOutput.Result + "`n" + $serviceErrors.Result).Trim()
        $counts = [regex]::Match($said, 'Photos given back: (\d+); refused: (\d+)')
        $now = [regex]::Match($said, 'Photos in use with no folder now: (\d+)')
        if (-not $counts.Success -or -not $now.Success) {
            $lines = Get-Lines $said
            if ($lines.Length -gt 800) { $lines = $lines.Substring(0, 800) + ' ...' }
            throw "The photos' service stopped without saying what it did (exit $($service.ExitCode)): $lines"
        }
        $givenBack = [int]$counts.Groups[1].Value
        $refusedThere = @([regex]::Matches($said, 'Photo refused ([0-9a-f-]{36}): ([^\r\n<]*)') | ForEach-Object { "$($_.Groups[1].Value) ($($_.Groups[2].Value.Trim()))" })
        $stillMissing = [int]$now.Groups[1].Value
        $stoppedEarly = [regex]::Match($said, "The photos' stream ended early: ([^;\r\n<]*)")
        Write-Host "Photos: $givenBack given back, $(Format-Megabytes $sent) sent in $(Format-Seconds $sending)."
        if ($stoppedEarly.Success) { Write-Host "Photos: the stream was cut off ($($stoppedEarly.Groups[1].Value.Trim())); those given back stay, and a run with -Photos sends the rest." }
    }
    else {
        $stillMissing = $missing.Count
        Write-Host 'Photos: none sent.'
    }

    if ($stillMissing -eq 0) {
        Write-Host "Photos: every photo the database uses is in place ($(Format-Seconds $step))."
        return [pscustomobject]@{ AllThere = $true; Summary = "$givenBack photos given back" }
    }
    Write-Host "Photos still missing: $stillMissing, each a gap in the panel and the store:"
    if ($noBackup.Count -gt 0) { Write-Host "  - $($noBackup.Count) with no backup here: pull the backups (backup-pull.ps1), then run again with -Photos. $(Format-Ids $noBackup)" }
    if ($refusedHere.Count -gt 0) { Write-Host "  - $($refusedHere.Count) not sent: $(Format-Ids $refusedHere.ToArray())" }
    if ($refusedThere.Count -gt 0) { Write-Host "  - $($refusedThere.Count) refused by the stack: $(Format-Ids $refusedThere)" }
    if ($left.Count -gt 0) {
        $why = if ($gpgStopped) { 'not tried, since gpg failed three times in a row (a wrong passphrase, a prompt not answered, another key): run again with -Photos' }
        elseif ($broken) { 'not sent whole, since the stream to the stack broke off: run again with -Photos' }
        else { 'left for another run, past -PhotoLimitMB: run again with -Photos (on the server, the next day: its uploads are capped at 2 GB a day)' }
        Write-Host "  - $($left.Count) $why. $(Format-Ids $left)"
    }
    [pscustomobject]@{ AllThere = $false; Summary = "$givenBack photos given back, $stillMissing still missing" }
}

function New-RestoreEnv([string]$ReleaseTag) {
    # The throwaway stack's .env, made by deploy/new-env.sh, the script that makes the server's:
    # fresh passwords and keys. Its IBAN key is never used: the one typed here, in this process's
    # environment, comes first.
    New-Item -ItemType Directory -Path $workDir -Force | Out-Null
    $baseImage = (Select-String -LiteralPath (Join-Path $repoRoot 'deploy\db\Dockerfile') -Pattern '^FROM\s+(\S+)').Matches[0].Groups[1].Value
    $runAs = if ($onWindows) { @() } else { @('--user', "$((& id -u | Out-String).Trim()):$((& id -g | Out-String).Trim())") }
    $overrides = @(
        "YALFAN_TAG=$ReleaseTag",
        # Local names, as in the stack check, never the example's real hosts.
        'PANEL_HOST=panel.localhost',
        'APP_HOST=app.localhost',
        'STORE_HOST=store.localhost',
        'KAVENEGAR_API_KEY=restore-placeholder-not-a-key'
    )
    $made = Invoke-Native docker (@('run', '--rm', '-i', '--network', 'none', '--entrypoint', 'bash') + $runAs + @(
            '--volume', "$(Join-Path $repoRoot 'deploy'):/deploy:ro", '--volume', "${workDir}:/out",
            $baseImage, '/deploy/new-env.sh', '/deploy/.env.example', "/out/$Project.env")) $overrides
    if ($made.ExitCode -ne 0) { throw "deploy/new-env.sh did not make $envFile`: $($made.Output)" }
}

$total = [Diagnostics.Stopwatch]::StartNew()
$exitCode = 1
$madeStack = $false
$typedKey = $null
try {
    if ($Photos) {
        # The photos alone, into the database as it is (ADR 0075): no backup of the database is read.
        if ($remote) {
            $reach = Invoke-Server "sed -n 's/^YALFAN_TAG=//p' $Directory/.env"
            if ($reach.ExitCode -ne 0) { throw "ssh does not reach $Server, or $Directory/.env is not there (the agent: docs/server.md, step 4): $($reach.Output)" }
            $target = "${Server}:$Directory (release $($reach.Output.Trim()))"
        }
        else {
            if (-not (Test-Path -LiteralPath $envFile)) { throw "Here -Photos gives the photos to a stack kept by -Keep, and $Project has none: $envFile is not there." }
            $kept = @(Select-String -LiteralPath $envFile -Pattern '^YALFAN_TAG=(.+)$')
            $release = if ($kept.Count -gt 0) { $kept[0].Matches[0].Groups[1].Value.Trim() } else { 'unknown' }
            $target = "this machine, project $Project (release $release)"
        }
        Write-Host "Target $target`: the photos alone, the database as it is."
        $photoResult = Restore-Photos
        $total.Stop()
        if ($photoResult.AllThere) {
            Write-Host "Photos given back into $target in $(Format-Seconds $total): $($photoResult.Summary)."
            $exitCode = 0
        }
        else { Write-Host "Photos not all given back into $target in $(Format-Seconds $total): $($photoResult.Summary), named above." }
    }
    else {
        # The backup, checked before anything else is asked or started.
        if (-not $Backup) {
            $newest = @(Get-ChildItem -LiteralPath $Source -Filter 'yalfan-*.manifest' -ErrorAction SilentlyContinue |
                    Where-Object { $_.Name -cmatch '^yalfan-\d{8}T\d{6}Z\.manifest\z' } | Sort-Object Name)
            if ($newest.Count -eq 0) { throw "$Source holds no backup: copy them here with ./scripts/backup-pull.ps1." }
            $Backup = $newest[-1].BaseName
        }
        $manifestPath = Join-Path $Source "$Backup.manifest"
        $dumpPath = Join-Path $Source "$Backup.dump.gpg"
        if (-not (Test-Path -LiteralPath $manifestPath) -or -not (Test-Path -LiteralPath $dumpPath)) {
            throw "$Backup is not in $Source (its .manifest and .dump.gpg)."
        }
        $manifest = Read-Manifest $manifestPath
        if ($manifest['format'] -ne 'yalfan-backup 1' -or $manifest['name'] -ne $Backup -or $manifest['dump.sha256'] -cnotmatch '^[0-9a-f]{64}\z') {
            throw "$manifestPath is not the manifest of $Backup."
        }
        $rowKeys = @($manifest.Keys | Where-Object { $_ -like 'rows.*' })
        $stream = [IO.File]::OpenRead($dumpPath)
        try {
            $sha = [Security.Cryptography.SHA256]::Create()
            $fileSum = -join ($sha.ComputeHash($stream) | ForEach-Object { $_.ToString('x2') })
            $sha.Dispose()
        }
        finally { $stream.Dispose() }
        if ($fileSum -ne $manifest['file.sha256']) { throw "$dumpPath has SHA-256 $fileSum where its manifest says $($manifest['file.sha256']): copy it again." }
        Write-Host "Backup $Backup ($($manifest['created'])): release $($manifest['release']), $($rowKeys.Count) tables, encrypted for key $($manifest['key']); its file matches the manifest."

        if ($remote) {
            $reach = Invoke-Server "sed -n 's/^YALFAN_TAG=//p' $Directory/.env"
            if ($reach.ExitCode -ne 0) { throw "ssh does not reach $Server, or $Directory/.env is not there (the agent: docs/server.md, step 4): $($reach.Output)" }
            $target = "${Server}:$Directory (release $($reach.Output.Trim()))"
        }
        else {
            $release = if ($Tag) { $Tag } else { $manifest['release'] }
            if (-not $release -or $release -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,127}\z') { throw "The manifest names no release: pass -Tag." }
            foreach ($image in "yalfan/db:$release", "yalfan/api:$release") {
                if ((Invoke-Native docker @('image', 'inspect', '--format', '{{.Id}}', $image)).ExitCode -ne 0) {
                    throw "$image is not on this machine: pass -Tag with a release whose images are here (docker images yalfan/api), the backup's or a newer one."
                }
            }
            # The key is asked for before anything waits, so the rest runs unattended. Checked here, so a
            # mistyped one is found before the passphrase is asked for.
            if (-not $IbanKey) { $IbanKey = Read-Host -AsSecureString 'IBAN_ENCRYPTION_KEY the IBANs were written with (from the password manager)' }
            $pointer = [Runtime.InteropServices.Marshal]::SecureStringToGlobalAllocUnicode($IbanKey)
            try { $typedKey = [Runtime.InteropServices.Marshal]::PtrToStringUni($pointer).Trim() }
            finally { [Runtime.InteropServices.Marshal]::ZeroFreeGlobalAllocUnicode($pointer) }
            $keyBytes = $null
            try { $keyBytes = [Convert]::FromBase64String($typedKey) } catch [FormatException] { }
            if ($null -eq $keyBytes -or $keyBytes.Length -ne 32) { throw 'That is not an IBAN key: it is 32 bytes in base64, 44 characters ending in =.' }
            # Compose reads its variables from this process's environment before the .env.
            $env:IBAN_ENCRYPTION_KEY = $typedKey

            # A kept stack is used again, and refused below if it is not empty. Without one, anything
            # left of this project by a run that stopped half way goes first: its database's passwords
            # went with its .env.
            if (Test-Path -LiteralPath $envFile) {
                $kept = @(Select-String -LiteralPath $envFile -Pattern '^YALFAN_TAG=(.+)$')
                if ($kept.Count -gt 0) { $release = $kept[0].Matches[0].Groups[1].Value.Trim() }
                Write-Host "Using the kept stack $Project ($envFile)."
            }
            else {
                New-RestoreEnv $release
                $madeStack = $true
                $leftover = Invoke-Compose @('down', '--volumes', '--remove-orphans')
                if ($leftover.ExitCode -ne 0) { throw "What was left of $Project could not be removed: $(Get-Lines $leftover.Output)" }
            }
            $target = "this machine, project $Project (release $release)"
        }

        # The target first, so a full database is refused before the passphrase is asked for.
        $step = [Diagnostics.Stopwatch]::StartNew()
        $check = Invoke-Compose @('--profile', 'restore', 'run', '--rm', '-T', 'restore', '--check')
        if ($check.ExitCode -ne 0) {
            $hint = if ($check.Output -match 'not empty') {
                if ($remote) { ' Emptying the server''s database is your own step: docs/server.md, part 2, Restoring.' }
                else { " Remove the kept stack first: $removeKept" }
            }
            elseif ($check.Output -match 'no such service') { ' The release there is older than 3.3b: deploy a newer one first.' }
            else { '' }
            throw "$target cannot take a restore: $(Get-Lines $check.Output).$hint"
        }
        Write-Host "Target $target`: empty, with yalfan_app ($(Format-Seconds $step))."

        Write-Host "Decrypting $Backup here (gpg may ask for the private key's passphrase) and restoring it..."
        $restored = Restore-Stream $dumpPath $manifest['dump.sha256']
        if (-not $restored.Started) {
            throw "gpg could not decrypt $Backup (exit $($restored.GpgExit)), so nothing was sent: $($restored.GpgErrors)"
        }
        # The service decides: it restores only a dump whose SHA-256 is the manifest's, so its answer
        # says whether the database holds the backup, whatever gpg's exit. When it stopped early (ssh
        # refused, the agent's time ran out), gpg was stopped with it: its exit says nothing then, and
        # reporting it first would send the developer looking for a wrong passphrase (found by the review).
        if ($restored.ExitCode -ne 0) {
            $gpgNote = if ($restored.GpgExit -ne 0 -and -not $restored.Broken -and $restored.GpgErrors) { " gpg said: $($restored.GpgErrors)" } else { '' }
            throw "The restore failed (exit $($restored.ExitCode)), so nothing was restored: $(Get-Lines $restored.Output).$gpgNote"
        }
        if ($restored.GpgExit -ne 0) {
            Write-Host "Note: gpg ended with exit $($restored.GpgExit) after the whole dump had gone through and matched the manifest's SHA-256: $($restored.GpgErrors)"
        }
        $restoreTime = Format-Seconds $restored.Watch
        Write-Host "Restored $([Math]::Round($restored.Bytes / 1KB)) KB ($restoreTime from the first byte); the database now holds $Backup."

        # The rows of every table, as the manifest counted them from the dump. Before the migrations,
        # which may add rows of their own. One query, without double quotes, for Windows PowerShell.
        $step = [Diagnostics.Stopwatch]::StartNew()
        $count = "SELECT n.nspname || '.' || c.relname || '=' || (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', n.nspname, c.relname), false, true, '')))[1]::text " +
        "FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.relkind = 'r' AND n.nspname NOT IN ('pg_catalog', 'information_schema') ORDER BY 1"
        $live = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '--tuples-only', '--no-align', '-v', 'ON_ERROR_STOP=1', '--command', $count)
        if ($live.ExitCode -ne 0) { throw "The restored rows could not be counted: $(Get-Lines $live.Output)" }
        $held = @($live.Output -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^[^=\s]+=\d+$' } | Sort-Object)
        $counted = @($rowKeys | ForEach-Object { "$($_.Substring(5))=$($manifest[$_])" } | Sort-Object)
        $differ = @(Compare-Object $held $counted | ForEach-Object {
                "$($_.InputObject) ($(if ($_.SideIndicator -eq '<=') { 'restored' } else { 'manifest' }))"
            })
        if ($held.Count -eq 0 -or $differ.Count -gt 0) { throw "The restored rows are not the manifest's: $($differ -join ', ')" }
        $rows = ($counted | ForEach-Object { [long]($_ -split '=')[1] } | Measure-Object -Sum).Sum
        Write-Host "Rows: $($held.Count) tables, $rows rows, each as the manifest counted ($(Format-Seconds $step))."

        # The migrations: those newer than the backup are applied, by the migrate step alone.
        $step = [Diagnostics.Stopwatch]::StartNew()
        $migrate = Invoke-Compose @('run', '--rm', '-T', 'migrate')
        if ($migrate.ExitCode -ne 0) { throw "The migrations failed after the restore: $(Get-Lines $migrate.Output)" }
        Write-Host "Migrations: up to date ($(Format-Seconds $step))."

        # Every stored IBAN, read with the stack's key: the server's own, or the one typed here. Before
        # the server's API starts, so a wrong key never goes live, where it could not read an IBAN and
        # would seal a new one under itself (found by the review).
        $step = [Diagnostics.Stopwatch]::StartNew()
        $ibans = Invoke-Compose @('--profile', 'restore', 'run', '--rm', '-T', 'check-ibans')
        $summary = [regex]::Match($ibans.Output, 'IBANs read with the configured key: (\d+) of (\d+)')
        if ($ibans.ExitCode -ne 0 -or -not $summary.Success) {
            $lines = @($ibans.Output -split "`n" | Where-Object { $_ -match 'IBAN|Encryption|rror' }) -join ' | '
            $after = if ($remote) { " The database holds the backup, but the stack was not started: put the right IBAN_ENCRYPTION_KEY in $Directory/.env, run check-ibans again (docs/server.md, part 2), then docker compose up -d --wait." } else { '' }
            throw "The IBANs did not all read with the key, so it is not the one they were written with: $lines$after"
        }
        $read = [int]$summary.Groups[1].Value
        # None stored proves nothing about the key: any well-formed one reads none (found by the review).
        $proven = if ($read -gt 0) { 'the key is proven' } else { 'none is stored, so the key is NOT proven' }
        Write-Host "IBANs: $read of $($summary.Groups[2].Value) read with the key; $proven ($(Format-Seconds $step))."

        if ($remote) {
            $step = [Diagnostics.Stopwatch]::StartNew()
            $up = Invoke-Compose @('up', '--detach', '--wait', '--wait-timeout', '240')
            if ($up.ExitCode -ne 0) { throw "The database holds the backup, but the stack did not start: $(Get-Lines $up.Output)" }
            Write-Host "Stack: started ($(Format-Seconds $step))."
        }

        # The photos last, whatever their size: the database is whole first, and on the server the office
        # works while they go (ADR 0075).
        try { $photoResult = Restore-Photos }
        catch {
            $running = if ($remote) { ' and the stack runs' } else { '' }
            throw "The database holds $Backup$running, but its photos were not given back: $($_.Exception.Message)"
        }
        $total.Stop()
        if ($photoResult.AllThere) {
            Write-Host "Restored $Backup into $target in $(Format-Seconds $total): the restore itself $restoreTime; $proven; $($photoResult.Summary)."
            $exitCode = 0
        }
        else {
            Write-Host "Restored $Backup into $target in $(Format-Seconds $total), but not every photo: the restore itself $restoreTime; $proven; $($photoResult.Summary), named above."
        }
    }
}
catch {
    Write-Host "Restore failed: $($_.Exception.Message)"
}
finally {
    if ($typedKey) { Remove-Item Env:IBAN_ENCRYPTION_KEY -ErrorAction SilentlyContinue }
    # A stack this run made goes unless -Keep; a kept one it found stays as it was.
    if ($madeStack -and -not $Keep) {
        Invoke-Compose @('down', '--volumes', '--remove-orphans') | Out-Null
        if (Test-Path -LiteralPath $envFile) { Remove-Item -LiteralPath $envFile }
    }
    elseif (-not $remote -and (Test-Path -LiteralPath $envFile)) {
        Write-Host "The stack $Project is kept: docker compose --project-name $Project --file `"$composeFile`" --env-file `"$envFile`" exec db psql -U yalfan"
        Write-Host "Remove it with: $removeKept"
    }
}
exit $exitCode
