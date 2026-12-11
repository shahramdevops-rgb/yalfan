<#
.SYNOPSIS
    Makes the server's .env, once, with secrets made on the server (docs/server.md, step 13).

.DESCRIPTION
    Runs deploy/new-env.sh on the server (ADR 0008 point 41). The script and deploy/.env.example
    travel on ssh's standard input; the server writes <Directory>/.env with mode 600, its four
    secrets made there from /dev/urandom. They are never printed, never on this machine and never
    in a conversation (ADR 0008 point 25). An existing .env is never replaced: it holds the
    passwords the database knows and the only key that reads the stored IBANs.

    What this machine sends, on ssh's standard input rather than its command line (so it is not
    in the server's process list): the owner accounts' lines (OWNER_*, DEVELOPER_*) and the late
    summary's numbers (LATE_SUMMARY_TO, ADR 0057) from the repository's own .env, copied without
    being shown, because the real numbers live only in the two .env files and user-secrets (ADR
    0026); PANEL_HOST; and, with -SmsLogUntil, the two lines
    that write login codes to the API's log until Kavenegar's key comes (ADR 0044 point 16).

    Afterwards: the first deploy writes YALFAN_TAG (scripts/deploy.ps1); Kavenegar's key is
    written into the server's .env by hand when it comes (docs/server.md).

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Server
    The host name in ~/.ssh/config; yalfan by default.

.PARAMETER Directory
    The application's directory on the server, which must exist; /opt/yalfan by default.

.PARAMETER PanelHost
    The panel's host name; panel.yalfan.ir by default.

.PARAMETER SmsLogUntil
    A UTC time such as 2027-01-07T00:00:00Z: until then the API writes each login code to its log
    instead of sending it (SMS_PROVIDER=Log). The API refuses a time more than 30 days ahead.
    Leave it out once Kavenegar's key is there.

.EXAMPLE
    ./scripts/new-env.ps1 -SmsLogUntil 2027-01-07T00:00:00Z
#>
[CmdletBinding()]
param(
    [string]$Server = 'yalfan',
    [string]$Directory = '/opt/yalfan',
    [string]$PanelHost = 'panel.yalfan.ir',
    [string]$SmsLogUntil
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot

# Every value below reaches a remote shell or the server's .env, so each is held to a plain shape.
if ($Server -cnotmatch '^[A-Za-z0-9][A-Za-z0-9._-]*\z') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($Directory -cnotmatch '^/[A-Za-z0-9._/-]+\z') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }
if ($PanelHost -cnotmatch '^[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+\z') {
    throw "-PanelHost must be a host name, not '$PanelHost'."
}
if ($SmsLogUntil -and $SmsLogUntil -cnotmatch '^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z\z') {
    throw "-SmsLogUntil must be a UTC time such as 2027-01-07T00:00:00Z, not '$SmsLogUntil'."
}

# The owner accounts and the late summary's numbers, from this repository's .env. Never written to the screen.
$localEnv = Join-Path $repoRoot '.env'
if (-not (Test-Path -LiteralPath $localEnv)) { throw "No .env in $repoRoot to take the owner accounts from." }
$owners = @([IO.File]::ReadAllLines($localEnv, [Text.Encoding]::UTF8) |
        ForEach-Object { $_.TrimStart([char]0xFEFF).TrimEnd([char]13) } |
        Where-Object { $_ -cmatch '^((OWNER|DEVELOPER)_[A-Z0-9_]*|LATE_SUMMARY_TO)=\S' })
foreach ($required in 'OWNER_FULL_NAME', 'OWNER_MOBILE') {
    if (-not ($owners | Where-Object { $_.StartsWith("$required=") })) { throw "$required is empty in $localEnv; the panel would have no owner to log in." }
}
$lines = @("PANEL_HOST=$PanelHost") + $owners
if ($SmsLogUntil) { $lines += @('SMS_PROVIDER=Log', "SMS_LOG_UNTIL=$SmsLogUntil") }

# Everything travels on ssh's standard input: the script, the example, then the lines above for
# the script's own input. The server takes the first two by their exact byte counts into a
# temporary directory. Not inside the command, because Git's ssh.exe, which runs when this is
# started from Git Bash (where the agent is), garbles a command longer than about 8,000
# characters (found 1405/09/18) and takes quotes and braces out of it, so the command holds none.
function Get-FileBytes([string]$Path) {
    $text = [IO.File]::ReadAllText((Join-Path $repoRoot $Path)) -replace "`r", ''
    , [Text.UTF8Encoding]::new($false).GetBytes($text)
}
$script = Get-FileBytes 'deploy/new-env.sh'
$example = Get-FileBytes 'deploy/.env.example'
$command = ('test -d @DIR@ || exit 3; t=$(mktemp -d); head -c @SCRIPT@ > $t/new-env.sh; ' +
    'head -c @EXAMPLE@ > $t/example; bash $t/new-env.sh $t/example @DIR@/.env; r=$?; rm -rf $t; exit $r'
).Replace('@DIR@', $Directory).Replace('@SCRIPT@', [string]$script.Length).Replace('@EXAMPLE@', [string]$example.Length)

# Started by hand rather than piped, because Windows PowerShell would send the Persian names in
# ASCII; this way they leave as UTF-8.
$ssh = (Get-Command ssh -CommandType Application | Select-Object -First 1).Source
$start = New-Object Diagnostics.ProcessStartInfo
$start.FileName = $ssh
$start.Arguments = "-o BatchMode=yes $Server `"$command`""
$start.UseShellExecute = $false
$start.RedirectStandardInput = $true
# Windows PowerShell builds the child's input writer from the console's input encoding and writes
# its byte order mark at once: on a console in UTF-8 (code page 65001, or Windows' "Use Unicode
# UTF-8" setting) three bytes would precede the script and shift every count (found by the review,
# then seen). So the console's encoding is UTF-8 without a mark while the process starts.
$consoleEncoding = $null
try { $consoleEncoding = [Console]::InputEncoding; [Console]::InputEncoding = [Text.UTF8Encoding]::new($false) }
catch { $consoleEncoding = $null }
try { $process = [Diagnostics.Process]::Start($start) }
finally { if ($consoleEncoding) { try { [Console]::InputEncoding = $consoleEncoding } catch { } } }
$given = [Text.UTF8Encoding]::new($false).GetBytes(($lines -join "`n") + "`n")
# The server may stop reading early (no directory, or ssh refused); its exit code says why.
try {
    foreach ($bytes in $script, $example, $given) { $process.StandardInput.BaseStream.Write($bytes, 0, $bytes.Length) }
    $process.StandardInput.Close()
}
catch [IO.IOException] { }
catch [Management.Automation.MethodInvocationException] { }
$process.WaitForExit()
if ($process.ExitCode -eq 3) { throw "$Directory does not exist on $Server (docs/server.md, step 11)." }
if ($process.ExitCode -ne 0) { throw "new-env.sh failed on $Server with exit code $($process.ExitCode); nothing was replaced." }
Write-Host "Next: ./scripts/deploy.ps1 (docs/server.md, step 14)."
