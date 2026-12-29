<#
.SYNOPSIS
    Runs the production stack from its images on this machine and checks it from outside.

.DESCRIPTION
    Task 3.1b's "done when" as a script (ADR 0008), run by check.ps1 (its "stack" step) and by
    CI's stack job:
      - builds the four images with build-images.ps1, tagged "check";
      - with -Ship, saves them to the file that goes to the server, removes them and loads that
        file back, so the stack runs from exactly what is shipped (CI does this every push);
      - starts deploy/compose.yml as the project yalfan-check, with secrets made fresh for the run,
        the host names panel.localhost, app.localhost and store.localhost, and the proxy on
        127.0.0.1 only;
      - checks it from outside, through the published ports, with curl trusting Caddy's own root
        certificate, so TLS is really verified: both sites alike, the panel's and the workers' and
        contractors' app's (task 10.4d, ADR 0052), each forwarding only its own door to the API,
        each with its manifest and icons, each in Chrome under the policy and installable; the
        store's site (task 11.2b, ADR 0062), its pages each with a policy and a nonce of their own,
        kept from search engines until 11.7c, in Chrome at a phone's width, and its server, which
        reaches the API and nothing else and holds only so much memory; a name no site has, which
        gets no page; the
        developer's personal site's names (task 3.10, ADR 0078), with nothing behind them and then a
        stand-in for that site's gateway, which gets the visit as it came and reaches nothing of
        Yalfan's; then
        the login limit per IP at the panel, from outside and from inside, and the database's guards;
      - checks that the image encrypts for the expected key, then takes two backups the way the
        server's timer does (task 3.3, ADR 0045), with a key pair made for the run, and opens the
        newest: its hashes, its tables and the rows it counted, rows that read like the dump's own
        format included, must match the manifest and the database; and the photos with it (task
        11.4e, ADR 0074), one of them made and kept by the API itself: each backed up once,
        encrypted, the one being made left out, opening to the files the API wrote; one taken off
        kept while the oldest backup kept names it, then removed; one in use whose folder is lost
        never let go, and said; one made for another key made again; one the backup cannot read
        failing the run by its name;
      - restores that backup with scripts/restore.ps1 into a second stack, empty (task 3.3b, ADR
        0045 point 36): a wrong plaintext hash refused, the rows, the migrations and a contractor's
        IBAN read with its key; a full database refused; another key reads no IBAN; and the photos
        the restored database uses given back (task 11.4l, ADR 0075), as the API made them, never
        one taken off; then, with -Photos, a photo lost while the database is whole given back
        alone, a tar that is not its manifest's refused before it is sent, no more sent than
        -PhotoLimitMB, a photo with no backup named, each run sending only what is still missing;
      - runs what scripts/deploy.ps1 runs on the server, its survey and its start, in a container
        whose docker only answers (task 3.10c, ADR 0086): a deploy started while another has the
        server's turn, Yalfan's or the personal site's, is refused with its name and changes
        nothing; the turn comes back as the first ends, passes or is killed; the log says each;
        and which images a release needs and which the running one lends, with the store in one of
        them alone (task 11.2d, ADR 0062 point 18);
      - stops it and removes its volumes, secrets and backups, unless -Keep (the backups, their key
        and the restore's stack go even then).
    One line per check, "ok" or "FAIL"; the exit code is 1 when any failed, and then the services'
    logs are in artifacts/check/stack-compose.log.

    Why panel.localhost, app.localhost and store.localhost and not localhost: a browser keeps HSTS per host for
    every port, so after https://localhost it would force every local development server (Vite on
    5173 and 5174, the API on 5080) onto https. Chrome and curl send *.localhost to this machine
    all the same.

    The SMS key is a placeholder: nobody can log in to this stack, and no check needs to. The burst
    of logins uses code tries, not code requests, so nothing is sent to the SMS provider.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Ship
    Save the images to the shipped file, remove them and load the file back before starting.

.PARAMETER Keep
    Leave the stack running for a look at https://panel.localhost:<HttpsPort>/,
    https://app.localhost:<HttpsPort>/ and https://store.localhost:<HttpsPort>/.

.PARAMETER Server
    Check the stack deployed on the server instead (task 3.1c, ADR 0008 point 27): the host name in
    ~/.ssh/config. Nothing is built, started or stopped. The checks from outside go to
    https://<PanelHost>, https://<AppHost> and https://<StoreHost> with their real certificates,
    verified against this machine's trust store;
    the checks from inside run through ssh, in the application's directory. The store's are left
    out, with a note, where the release there has none, one from before 11.2d (ADR 0062). More are the
    server's own: each site's certificate is publicly trusted and not about to expire, the API logs each
    visitor's own IPv4 address, and the server listens only on 22, 80 and 443 (probed from outside
    too, unless this network opens even a closed port of the server, 47811). And six read the machine as yalfan, without sudo (task
    3.2, ADR 0008 point 42): ssh takes keys only; fail2ban, ufw and apt's daily timers run and
    start on boot; the ssh jail and the daily updates are configured; swap; the application's
    directory and .env modes; only yalfan logs in and sits in docker and sudo. And five read the
    nightly backup (task 3.3, ADR 0045 point 21): the timer and the last run since boot, the
    installed units against the repository's, the newest backup's age and hash, the key it was made
    for, and the modes; and two the photos' (task 11.4e, ADR 0074): the newest backup took them
    too, every photo made before it has its own, made for the expected key, the folder 700 and each
    file 600; and no photo the database uses has lost its folder. And one reads the release (task 3.9, ADR 0008 point 47): the tag the
    services run, one for all, its ASP.NET Core runtime, and how long ago its images were built,
    "WARN" past -MaxImageAge days, the monthly rebuild being due; a warning, not a failure,
    because the base images age while nothing here changes (ADR 0001). And two read the disk
    (task 3.9b, ADR 0008 point 54): how full each filesystem is that holds the system, Docker's data
    and the application's directory, with Docker's images and volumes, "WARN" past -MaxDiskUse
    percent; and the releases whose images the server holds, "WARN" when one older than the last
    three of the deploy's history is still there. And one reads the memory (task 11.2d, ADR 0062
    point 21): what is still free for a new need, and what each service holds, "WARN" below
    -MinFreeMemory. The burst of
    logins is sent from inside, under a made-up address new at every run, so it shuts nobody out of
    the panel and the check can be run again at once; from this machine goes one wrong code and
    no code request, and that one must not be refused (task 3.9c, ADR 0008 points 57 to 60).

.PARAMETER PanelHost
    With -Server: the panel's host name; panel.yalfan.ir by default.

.PARAMETER AppHost
    With -Server: the workers' and contractors' app's host name; app.yalfan.ir by default.

.PARAMETER StoreHost
    With -Server: the store's host name; yalfan.ir by default.

.PARAMETER Directory
    With -Server: the application's directory on the server; /opt/yalfan by default.

.PARAMETER MaxImageAge
    With -Server: the days after which the images the server runs are reported WARN, the monthly
    rebuild being due (ADR 0008 point 47); 40 by default, 0 to see the warning.

.PARAMETER MaxDiskUse
    With -Server: the percent of a filesystem used past which the disk is reported WARN (ADR 0008
    point 54); 80 by default, 0 to see the warning.

.PARAMETER MinFreeMemory
    With -Server: the MiB of memory still available below which it is reported WARN (ADR 0062 point
    21); 1024 by default, a large number to see the warning.

.EXAMPLE
    ./scripts/stack-check.ps1 -Keep

.EXAMPLE
    ./scripts/stack-check.ps1 -Server yalfan
#>
[CmdletBinding()]
param(
    [switch]$Ship,
    [switch]$Keep,
    [int]$HttpPort = 8480,
    [int]$HttpsPort = 8443,
    [string]$Server,
    [string]$PanelHost = 'panel.yalfan.ir',
    [string]$AppHost = 'app.yalfan.ir',
    [string]$StoreHost = 'yalfan.ir',
    [string]$Directory = '/opt/yalfan',
    [ValidateRange(0, 3650)]
    [int]$MaxImageAge = 40,
    [ValidateRange(0, 100)]
    [int]$MaxDiskUse = 80,
    [ValidateRange(0, 1048576)]
    [int]$MinFreeMemory = 1024
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$checkDir = Join-Path $repoRoot 'artifacts\check'
$workDir = Join-Path $checkDir 'stack'
$composeFile = Join-Path $repoRoot 'deploy\compose.yml'
$envFile = Join-Path $workDir 'stack.env'
$rootCertificate = Join-Path $workDir 'caddy-root.crt'
$project = 'yalfan-check'
$remote = [bool]$Server
if ($remote -and $Server -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') { throw "-Server must be a host name from ~/.ssh/config, not '$Server'." }
if ($remote -and $Directory -notmatch '^/[A-Za-z0-9._/-]+$') { throw "-Directory must be an absolute path of plain characters, not '$Directory'." }
# The hosts are written into a shell script run on the server, so they too keep to a plain shape.
foreach ($given in @{ PanelHost = $PanelHost; AppHost = $AppHost; StoreHost = $StoreHost }.GetEnumerator()) {
    if ($remote -and $given.Value -notmatch '^[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$') {
        throw "-$($given.Key) must be a host name, not '$($given.Value)'."
    }
}
$panelHost = if ($remote) { $PanelHost } else { 'panel.localhost' }
$appHost = if ($remote) { $AppHost } else { 'app.localhost' }
$httpsBase = if ($remote) { "https://$panelHost" } else { "https://${panelHost}:$HttpsPort" }
# The two sites (deploy/proxy/Caddyfile, ADR 0052): each app's host, its folder under web/, its
# door to the API, the other app's door, which it must not forward, and a client-side route of its
# own.
$sites = @(
    [pscustomobject]@{ Name = 'panel'; Host = $panelHost; Folder = 'panel'; Door = '/panel/'; OtherDoor = '/app/'; Route = '/contractors' },
    [pscustomobject]@{ Name = 'app'; Host = $appHost; Folder = 'contractor'; Door = '/app/'; OtherDoor = '/panel/'; Route = '/work' }
)
# The store's site (deploy/proxy/Caddyfile, ADR 0062): no app's files and no door of the API, so it
# is checked apart. Not on a server whose release has none (Invoke-Checks reads it there).
$storeHost = if ($remote) { $StoreHost } else { 'store.localhost' }
$storeSite = [pscustomobject]@{ Name = 'store'; Host = $storeHost; Folder = 'store'; Door = ''; OtherDoor = ''; Route = '/fa' }
$storeRuns = $true
# The same name with www. before it, which leads to the store's (ADR 0097).
$wwwHost = "www.$storeHost"
# A name under the store's that no site has and no DNS record gives, so it is led to the proxy by hand.
$strangerHost = "no-such-site.$storeHost"
# The names of the developer's personal site (deploy/proxy/Caddyfile, ADR 0078), another project
# behind this proxy. Two here, so the list in one setting is proven; on the server they are read
# from the running proxy (Invoke-ServerChecks).
$personalHosts = @('personal.localhost', 'www.personal.localhost')
$tag = 'check'
# Every image build-images.ps1 builds and ships.
$images = @("yalfan/api:$tag", "yalfan/db:$tag", "yalfan/proxy:$tag", "yalfan/store:$tag")
$onWindows = $env:OS -eq 'Windows_NT'
$curl = if ($onWindows) { 'curl.exe' } else { 'curl' }
$results = [System.Collections.Generic.List[bool]]::new()
$warnings = 0
# The restore's checks (task 3.3b) restore into a second stack of their own.
$restoreProject = 'yalfan-check-restore'
# The photos the backup checks put in, for the restore's checks of them (task 11.4l).
$checkPhotos = $null
# A contractor's IBAN, sealed beforehand the way the API seals one (ADR 0019) with a key used for
# nothing else: the restore's checks read it back with this key, and the stack's own key, made fresh
# for the run, must not read it. Sealed beforehand because Windows PowerShell has no AES-GCM. Not a
# secret: the IBAN is the SWIFT registry's Iranian example, and the key opens nothing but it.
$checkIbanKey = 'zJPMDMIS78moDahe8xW2NnUzeo+QxetI6IHw9amWzIg='
$checkIbanSealed = 'v1:E0mWoFrofDhV7k1lLRhdV9k3dbACaas5DkkFFrNCRpkhBab5ogwIwffEAU3YLfNCfTSrCeoU'

function Invoke-Native {
    # Runs a command and returns its exit code and everything it printed, stderr included. Input,
    # when given, goes to its standard input one line each; keep it ASCII, because Windows
    # PowerShell sends it in ASCII.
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
    # word (found in 3.9b, scripts/deploy.ps1). -i, since PowerShell ends each line it sends with a CR.
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Command -replace "`r", '')))
    $ran = Invoke-Native ssh @('-o', 'BatchMode=yes', $Server, 'f=$(mktemp) && base64 -di > $f && bash $f; c=$?; rm -f $f; exit $c') -InputLines @($encoded)
    # For a line of .env it cannot read, compose prints that line, and the key on it: not repeated here
    # (found by the review of 11.2d).
    $ran.Output = $ran.Output -replace '(?m)(\.env: line \d+: ).*$', '$1(not shown, it may hold a key)'
    $ran
}

function Invoke-Compose([string[]]$Arguments) {
    if ($remote) {
        # Each argument single-quoted for the server's shell, so a format or a script stays one word.
        $words = @($Arguments | ForEach-Object { "'" + $_.Replace("'", "'\''") + "'" })
        return Invoke-Server "cd $Directory && docker compose $($words -join ' ')"
    }
    Invoke-Native docker (@('compose', '--project-name', $project, '--file', $composeFile, '--env-file', $envFile) + $Arguments)
}

function Add-Result([string]$Name, [bool]$Passed, [string]$Detail) {
    $results.Add($Passed)
    if ($Passed) { Write-Host "ok    $Name" }
    else { Write-Host "FAIL  $Name`: $($Detail -replace '\s*\n\s*', ' | ')" }
}

function Add-Warning([string]$Name, [string]$Detail) {
    # A check that passed with something to do soon: counted as passed, so the run still exits 0,
    # and named in the last line.
    $results.Add($true)
    $script:warnings++
    Write-Host "WARN  $Name`: $Detail"
}

function ConvertFrom-ImageTime([string]$Text) {
    # A label's time (2026-12-14T13:42:03Z) or Docker's own (nanoseconds, which .NET does not
    # read), as UTC; $null when it is neither.
    if ($Text -notmatch '^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(\.\d+)?Z$') { return $null }
    $styles = [Globalization.DateTimeStyles]::AssumeUniversal -bor [Globalization.DateTimeStyles]::AdjustToUniversal
    [DateTime]::ParseExact($Matches[1], "yyyy-MM-dd'T'HH:mm:ss", [Globalization.CultureInfo]::InvariantCulture, $styles)
}

function Invoke-Http {
    # One request through the published ports; returns the status, the headers (lower-case names)
    # and the body. curl verifies the certificate against Caddy's root, or on the server against
    # this machine's trust store, over IPv4, so the address the API logs can be compared.
    param([string]$Url, [string]$Method = 'GET', [string]$Body, [hashtable]$Headers = @{})
    $headerFile = Join-Path $workDir 'response-headers.txt'
    $bodyFile = Join-Path $workDir 'response-body.txt'
    foreach ($file in $headerFile, $bodyFile) { if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file } }
    $arguments = @('--silent', '--show-error', '--max-time', '15', '--request', $Method,
        '--dump-header', $headerFile, '--output', $bodyFile, '--write-out', '%{http_code}')
    if ($remote) {
        $arguments += '--ipv4'
        # Schannel checks revocation; a list it cannot fetch from here is not a broken certificate.
        if ($onWindows) { $arguments += '--ssl-revoke-best-effort' }
        if (([Uri]$Url).Host -eq $strangerHost) {
            # Without the panel's address curl finds no such name, and the check says so.
            $address = try { [Net.Dns]::GetHostAddresses($panelHost) | Where-Object { $_.AddressFamily -eq 'InterNetwork' } | Select-Object -First 1 } catch { }
            if ($address) { $arguments += @('--resolve', "${strangerHost}:443:$address", '--resolve', "${strangerHost}:80:$address") }
        }
    }
    else {
        foreach ($name in @(@($sites) + $storeSite | ForEach-Object { $_.Host }) + $wwwHost + $personalHosts + $strangerHost) {
            $arguments += @('--resolve', "${name}:${HttpsPort}:127.0.0.1", '--resolve', "${name}:${HttpPort}:127.0.0.1")
        }
        $arguments += @('--cacert', $rootCertificate)
        # Windows' curl asks Schannel for a revocation check, which a local root cannot answer.
        if ($onWindows) { $arguments += '--ssl-no-revoke' }
    }
    foreach ($name in $Headers.Keys) { $arguments += @('--header', "${name}: $($Headers[$name])") }
    if ($Body) {
        $request = Join-Path $workDir 'request-body.json'
        [IO.File]::WriteAllText($request, $Body)
        $arguments += @('--header', 'Content-Type: application/json', '--data-binary', "@$request")
    }
    $run = Invoke-Native $curl ($arguments + $Url)
    $response = [pscustomobject]@{ Status = 0; Headers = @{}; Body = ''; Error = '' }
    if ($run.ExitCode -ne 0) {
        $response.Error = "curl failed ($($run.ExitCode)): $($run.Output)"
        return $response
    }
    $response.Status = [int]($run.Output.Trim())
    foreach ($line in [IO.File]::ReadAllLines($headerFile)) {
        if ($line -match '^([A-Za-z0-9-]+):\s*(.*)$') { $response.Headers[$Matches[1].ToLowerInvariant()] = $Matches[2].Trim() }
    }
    if (Test-Path -LiteralPath $bodyFile) { $response.Body = [IO.File]::ReadAllText($bodyFile) }
    return $response
}

function Get-SiteBase($Site, [string]$Scheme) {
    # A site's address, with the published port here and none on the server.
    $port = if ($remote) { '' } elseif ($Scheme -eq 'https') { ":$HttpsPort" } else { ":$HttpPort" }
    "${Scheme}://$($Site.Host)$port"
}

function Test-SecurityHeaders {
    # The proxy's headers (deploy/proxy/Caddyfile) on one response of a site, and the API's own
    # no-store on its answers (ADR 0025), which the proxy must leave alone.
    param($Site, [string]$Path, [int]$Expected, [string]$Method = 'GET', [string]$Body)
    $response = Invoke-Http "$(Get-SiteBase $Site 'https')$Path" -Method $Method -Body $Body
    $name = "$($Site.Host): $Method $Path answers $Expected with the security headers"
    if ($response.Error) { Add-Result $name $false $response.Error; return $response }
    $h = $response.Headers
    $missing = [System.Collections.Generic.List[string]]::new()
    if ($response.Status -ne $Expected) { $missing.Add("status $($response.Status)") }
    $hsts = if ($h.ContainsKey('strict-transport-security')) { $h['strict-transport-security'] } else { '' }
    if ($hsts -notmatch 'max-age=(\d+)' -or [long]$Matches[1] -lt 31536000) { $missing.Add("Strict-Transport-Security '$hsts'") }
    if ($h['x-content-type-options'] -ne 'nosniff') { $missing.Add('X-Content-Type-Options') }
    # The store's own, without which its cart's forms fail for a visitor with no script (ADR 0098).
    $referrer = if (@($storeHost, $wwwHost) -contains $Site.Host) { 'same-origin' } else { 'no-referrer' }
    if ($h['referrer-policy'] -ne $referrer) { $missing.Add("Referrer-Policy '$($h['referrer-policy'])'") }
    $csp = if ($h.ContainsKey('content-security-policy')) { $h['content-security-policy'] } else { '' }
    foreach ($directive in "default-src 'self'", "script-src 'self'", "style-src 'self'", "frame-ancestors 'none'") {
        if (-not $csp.Contains($directive)) { $missing.Add("Content-Security-Policy without $directive") }
    }
    if ($h.ContainsKey('server')) { $missing.Add("Server: $($h['server'])") }
    if ($Site.Door -and $Path.StartsWith($Site.Door) -and $h['cache-control'] -ne 'no-store') { $missing.Add("Cache-Control '$($h['cache-control'])'") }
    Add-Result $name ($missing.Count -eq 0) ($missing -join ', ')
    return $response
}

function Invoke-SiteChecks($Site) {
    # One site, as every site is built (deploy/proxy/Caddyfile, its app_site; ADR 0052).
    $base = Get-SiteBase $Site 'https'

    # The headers on every kind of response: the app, a built file, a client-side route, a missing
    # built file (an error Caddy writes itself), the API's refusal of a caller who is not logged
    # in, by GET and by POST, and its validation error, all at the site's own door. The last asks
    # for a code for a malformed number, so nothing is sent, but it spends one of the five code
    # requests the connection has at that door in ten minutes: only here, because on the server they
    # are of whoever logs in from this connection (ADR 0008 point 58; found by 3.9c's review).
    $index = Test-SecurityHeaders $Site '/' 200
    $asset = [regex]::Match($index.Body, '/assets/[^"]+\.js').Value
    if ($asset) {
        $built = Test-SecurityHeaders $Site $asset 200
        Add-Result "$($Site.Host): a built file is cached for a year" (
            [string]$built.Headers['cache-control'] -match 'immutable') ([string]$built.Headers['cache-control'])
    }
    else { Add-Result "$($Site.Host): index.html names a built script" $false $index.Body }
    $route = Test-SecurityHeaders $Site $Site.Route 200
    Add-Result "$($Site.Host): a client-side route gets the app, never cached" (
        $route.Body -match '<div id="root">' -and $route.Headers['cache-control'] -eq 'no-cache') ([string]$route.Headers['cache-control'])
    Test-SecurityHeaders $Site '/assets/missing-00000000.js' 404 | Out-Null
    Test-SecurityHeaders $Site "$($Site.Door)auth/me" 401 | Out-Null
    Test-SecurityHeaders $Site "$($Site.Door)auth/refresh" 401 -Method POST | Out-Null
    if (-not $remote) {
        Test-SecurityHeaders $Site "$($Site.Door)auth/otp" 400 -Method POST -Body '{"mobileNumber":"123"}' | Out-Null
    }

    # Only its own door reaches the API: here the other app's door is no more than a client-side
    # route, which gets this app's page, never an answer of the API (ADR 0052 point 8).
    $other = Invoke-Http "$base$($Site.OtherDoor)auth/me"
    Add-Result "$($Site.Host): $($Site.OtherDoor)* is not forwarded to the API" (
        $other.Status -eq 200 -and $other.Body -match '<div id="root">' -and $other.Headers['cache-control'] -eq 'no-cache') (
        "$($other.Status) '$([string]$other.Headers['cache-control'])' $($other.Error)")
    # Nor the store's customers' door, which only the store's server reaches, from inside (ADR 0099).
    $customers = Invoke-Http "$base/customer/me"
    Add-Result "$($Site.Host): /customer/* is not forwarded to the API" (
        $customers.Status -eq 200 -and $customers.Body -match '<div id="root">') "$($customers.Status) $($customers.Error)"

    # Installing it (ADR 0052): the manifest served as one, and each icon it names, with the
    # iPhone's, as a picture. /apple-touch-icon.png starts with the letters of /app but is the
    # app's own file, not the API's.
    $manifest = Invoke-Http "$base/manifest.webmanifest"
    $type = [string]$manifest.Headers['content-type']
    $icons = @()
    if ($manifest.Status -eq 200) {
        try { $icons = @((ConvertFrom-Json $manifest.Body).icons | ForEach-Object { [string]$_.src }) } catch { $icons = @() }
    }
    Add-Result "$($Site.Host): the manifest is served as one, never cached, naming its icons" (
        $manifest.Status -eq 200 -and $type -match '^application/manifest\+json' -and
        $manifest.Headers['cache-control'] -eq 'no-cache' -and $icons.Count -ge 3) (
        "$($manifest.Status) '$type' '$([string]$manifest.Headers['cache-control'])', $($icons.Count) icons $($manifest.Error)")
    # And it is this app's own: the two apps' pages, login forms and manifests look alike to every
    # other check here, so the other app's build at this host, or the two hosts swapped, shows only
    # by the manifest, which names the app (found by the review of 10.4d). Read as the body is.
    $ownFile = Join-Path $repoRoot "web/$($Site.Folder)/public/manifest.webmanifest"
    Add-Result "$($Site.Host): it serves the $($Site.Name)'s own manifest, as web/$($Site.Folder) holds it" (
        $manifest.Status -eq 200 -and $manifest.Body -ceq [IO.File]::ReadAllText($ownFile)) (
        "the manifest served differs from web/$($Site.Folder)/public/manifest.webmanifest")
    $pictures = @($icons) + '/apple-touch-icon.png'
    $wrong = @($pictures | Where-Object {
            $picture = Invoke-Http "$base$_"
            -not ($picture.Status -eq 200 -and [string]$picture.Headers['content-type'] -eq 'image/png')
        })
    Add-Result "$($Site.Host): each of its $($pictures.Count) icons is a picture" ($wrong.Count -eq 0) "not a PNG: $($wrong -join ', ')"

    # Plain HTTP is redirected to HTTPS, path and query kept.
    $plain = Invoke-Http "$(Get-SiteBase $Site 'http')$($Site.Route)?page=2"
    $location = if ($plain.Headers.ContainsKey('location')) { $plain.Headers['location'] } else { '' }
    Add-Result "$($Site.Host): plain HTTP redirects to HTTPS" (
        @(301, 308) -contains $plain.Status -and $location -eq "https://$($Site.Host)$($Site.Route)?page=2") "$($plain.Status) '$location' $($plain.Error)"
}

function Invoke-StoreChecks {
    # The store's site (deploy/proxy/Caddyfile, ADR 0062): everything to the store's server, which
    # sends each page with a Content-Security-Policy of its own and a nonce made for it; the proxy's
    # other headers on every answer, and the panel's policy on any that comes without one.
    $site = $storeSite
    $base = Get-SiteBase $site 'https'

    # A page: its policy allows its scripts by the nonce alone, every script of the page carries it,
    # and the next visit gets another.
    $page = Test-SecurityHeaders $site '/fa' 200
    $policy = [string]$page.Headers['content-security-policy']
    $nonce = if ($policy -match "script-src 'self' 'nonce-([A-Za-z0-9+/]+={0,2})'(;|$)") { $Matches[1] } else { '' }
    $scripts = @([regex]::Matches($page.Body, '<script\b[^>]*>') | ForEach-Object { $_.Value })
    $bare = @($scripts | Where-Object { -not $nonce -or $_ -notmatch ('\snonce="' + [regex]::Escape($nonce) + '"') })
    Add-Result "${storeHost}: every script of a page carries the nonce of its policy, which allows nothing else" (
        $nonce -and $scripts.Count -gt 0 -and $bare.Count -eq 0 -and $policy -notmatch 'unsafe-|strict-dynamic') (
        "policy '$policy'; $($bare.Count) of $($scripts.Count) scripts without its nonce")
    $again = Invoke-Http "$base/fa"
    $second = if ([string]$again.Headers['content-security-policy'] -match "'nonce-([A-Za-z0-9+/]+={0,2})'") { $Matches[1] } else { '' }
    Add-Result "${storeHost}: each page gets a nonce of its own" ($nonce -and $second -and $second -ne $nonce) "'$nonce', then '$second'"

    # Each language in its address, with its direction (ADR 0061 point 4); / to Persian, not for good.
    foreach ($locale in 'fa', 'ar', 'en') {
        $answer = if ($locale -eq 'fa') { $page } else { Invoke-Http "$base/$locale" }
        $dir = if ($locale -eq 'en') { 'ltr' } else { 'rtl' }
        $html = [regex]::Match($answer.Body, '<html\b[^>]*>').Value
        Add-Result "${storeHost}: /$locale is drawn in its language, $dir" (
            $answer.Status -eq 200 -and $html -match "\slang=""$locale""" -and $html -match "\sdir=""$dir""") "$($answer.Status) $html $($answer.Error)"
    }
    $root = Invoke-Http "$base/"
    $location = [string]$root.Headers['location']
    Add-Result "${storeHost}: / goes to /fa, and no browser keeps it" ($root.Status -eq 307 -and $location -match '^(https://[^/]+)?/fa$') "$($root.Status) '$location' $($root.Error)"

    # A built file, with the panel's policy from the proxy, kept a year by the store's own header; a
    # missing one; and a page that does not exist, kept from search engines. Its words and frame are
    # not read here: the server sends that page as Next.js's bare shell, drawn by its scripts (found
    # here, 1405/09/25; the root layout sits under the language's segment), which 11.2c takes up.
    $asset = [regex]::Match($page.Body, '/_next/static/[^"?]+\.js').Value
    if ($asset) {
        $built = Test-SecurityHeaders $site $asset 200
        Add-Result "${storeHost}: a built file is cached for a year" ([string]$built.Headers['cache-control'] -match 'immutable') ([string]$built.Headers['cache-control'])
    }
    else { Add-Result "${storeHost}: the page names a built script" $false $page.Error }
    Test-SecurityHeaders $site '/_next/static/chunks/missing-00000000.js' 404 | Out-Null
    $missing = Test-SecurityHeaders $site '/fa/no-such-page' 404
    $robots = [regex]::Match($missing.Body, '<meta name="robots"[^>]*>').Value
    Add-Result "${storeHost}: a page that does not exist is kept from search engines" (
        $robots -match 'content="[^"]*noindex') "$($missing.Status) '$robots'"

    # Neither the store's own /health nor the API's door: at this host /store/... is one more address
    # of the store, a page that does not exist, never the API's JSON.
    $health = Invoke-Http "$base/health"
    $door = Invoke-Http "$base/store/fa/catalog"
    $type = [string]$door.Headers['content-type']
    $customers = Invoke-Http "$base/customer/me"
    $customersType = [string]$customers.Headers['content-type']
    Add-Result "${storeHost}: neither its /health nor the API's /store and /customer doors are reached from outside" (
        $health.Status -eq 404 -and $health.Body -notmatch 'Healthy' -and $door.Status -eq 404 -and $type -match '^text/html' -and
        $customers.Status -eq 404 -and $customersType -match '^text/html') (
        "/health $($health.Status); /store/fa/catalog $($door.Status) '$type'; /customer/me $($customers.Status) '$customersType'")

    # The bags' photos are the API's at this host too (ADR 0068): one there is none of is the API's
    # refusal, kept by no browser, never the store's page that does not exist.
    $photo = Test-SecurityHeaders $site '/photos/00000000-0000-4000-8000-000000000000/360.avif' 404
    $type = [string]$photo.Headers['content-type']
    Add-Result "${storeHost}: /photos/* is forwarded to the API" (
        $photo.Headers['cache-control'] -eq 'no-store' -and $type -notmatch '^text/html') (
        "$($photo.Status) '$type' '$([string]$photo.Headers['cache-control'])'")

    # Kept from search engines until the store goes public (11.7c; ADR 0062 point 20), which takes this
    # check out with the proxy's line: every kind of answer says so, a page, a built file, a photo, a page
    # that does not exist; and robots.txt lets a search engine in to read it, since one kept out would
    # list the address all the same.
    $rules = Invoke-Http "$base/robots.txt"
    $answers = [ordered]@{ '/fa' = $page; 'a built file' = $(if ($asset) { $built }); 'a missing page' = $missing; 'a photo' = $photo; '/robots.txt' = $rules }
    $open = @($answers.Keys | Where-Object { -not $answers[$_] -or [string]$answers[$_].Headers['x-robots-tag'] -ne 'noindex' })
    Add-Result "${storeHost}: every answer keeps it from search engines until it goes public" (
        $open.Count -eq 0 -and $rules.Status -eq 200 -and $rules.Body -notmatch '(?im)^\s*Disallow:\s*/') (
        "without X-Robots-Tag noindex: $($open -join ', '); robots.txt: $($rules.Status) $($rules.Body)")

    # Compressed by the proxy, which the store's server leaves to it (next.config.ts).
    $packed = Invoke-Http "$base/fa" -Headers @{ 'Accept-Encoding' = 'zstd' }
    Add-Result "${storeHost}: the proxy compresses its pages" ([string]$packed.Headers['content-encoding'] -eq 'zstd') (
        "Content-Encoding '$([string]$packed.Headers['content-encoding'])' $($packed.Error)")

    # Plain HTTP is redirected to HTTPS, path and query kept.
    $plain = Invoke-Http "$(Get-SiteBase $site 'http')/fa?page=2"
    $location = [string]$plain.Headers['location']
    Add-Result "${storeHost}: plain HTTP redirects to HTTPS" (
        @(301, 308) -contains $plain.Status -and $location -eq "https://$storeHost/fa?page=2") "$($plain.Status) '$location' $($plain.Error)"

    # The name with www. before it leads to the store's one address, path and query kept (ADR 0097), with a
    # certificate of its own: on the server, a DNS record of its own too (docs/server.md, step 12).
    $www = Test-SecurityHeaders ([pscustomobject]@{ Host = $wwwHost; Door = '' }) '/fa?page=2' 301
    $location = [string]$www.Headers['location']
    Add-Result "${wwwHost}: leads to the store's one address" ($location -eq "https://$storeHost/fa?page=2") "$($www.Status) '$location' $($www.Error)"

    # One visitor who opens page after page is told to wait, and no other is (ADR 0097). Asked from inside, as
    # the proxy would hand them on, so this machine's own visits below are not the ones refused. And while that
    # address is kept waiting, a visitor who writes it on his own request through the proxy is not, since Caddy
    # puts his own in its place: in the same moment, from the store's container, because the address gets four
    # pages a second back and one asked a moment later passes either way (found by the review). Here only: on the
    # server it would draw some hundred pages for nothing.
    if (-not $remote) {
        $asked = Invoke-Compose @('exec', '-T', 'store', 'node', '-e', @'
const https = require('node:https');
const forged = () => new Promise((ok) => https.get({
  host: 'proxy', port: 443, servername: process.argv[1], rejectUnauthorized: false, path: '/fa/contact',
  headers: { host: process.argv[1], 'x-forwarded-for': '198.51.100.7' },
}, (answer) => answer.resume().on('end', () => ok(answer.statusCode))).on('error', (error) => ok(error.message)));
const page = (address) => fetch('http://127.0.0.1:3000/fa/contact', { headers: { 'x-forwarded-for': address } });
(async () => {
  const seen = {};
  let wait = '';
  for (let tried = 0; tried < 400 && !wait; tried += 20) {
    for (const answer of await Promise.all(Array.from({ length: 20 }, () => page('198.51.100.7')))) {
      seen[answer.status] = (seen[answer.status] ?? 0) + 1;
      if (answer.status === 429) wait = answer.headers.get('retry-after');
      await answer.arrayBuffer();
    }
  }
  const others = new Set();
  let kept = 0;
  for (let round = 0; round < 5; round++) {
    const own = Array.from({ length: 40 }, () => page('198.51.100.7'));
    others.add(await forged());
    for (const answer of await Promise.all(own)) {
      if (answer.status === 429) kept++;
      await answer.arrayBuffer();
    }
  }
  console.log([seen[200] >= 240, Number(wait) >= 1, (await page('198.51.100.8')).status, kept > 100, 'forged', ...others].join(' '));
})();
'@, $storeHost)
        Add-Result "${storeHost}: a visitor who opens too many pages waits, no other does, and none can pass for another" (
            $asked.Output.Trim() -eq 'true true 200 true forged 200') $asked.Output
    }

    # From inside: the store's server reads the API's door by the API's name on their own network,
    # which the API answers (AllowedHosts), and reaches nothing else: no route out of the stack, and
    # not even the database's name. Node.js, since the image has no other tool.
    $read = Invoke-Compose @('exec', '-T', 'store', 'node', '-e',
        "fetch('http://api:8080/store/fa/catalog').then((r) => console.log(r.status), (e) => console.log(e.cause?.code ?? e.message))")
    Add-Result "the store's server reads the API's /store door" ($read.Output.Trim() -eq '200') $read.Output
    # And its customers' door (ADR 0099): shut to one with no login, and a number that is none refused, so no SMS is sent.
    $customers = Invoke-Compose @('exec', '-T', 'store', 'node', '-e', @'
const ask = (path, init) => fetch('http://api:8080/customer/' + path, init).then((r) => r.status, (e) => e.cause?.code ?? e.message);
(async () => console.log(await ask('me'), await ask('auth/otp', {
  method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ mobileNumber: '123' }),
})))();
'@)
    Add-Result "the store's server reaches the API's /customer door, shut to whoever is not logged in" ($customers.Output.Trim() -eq '401 400') $customers.Output
    $lookup = Invoke-Compose @('exec', '-T', 'store', 'node', '-e', "require('node:dns').lookup('db', (e) => console.log(e ? e.code : 'found'))")
    $way = Get-DefaultGateway 'store'
    Add-Result "the store's server has no way out of the stack and cannot find the database" (
        $way -eq '' -and $lookup.Output.Trim() -match '^(ENOTFOUND|EAI_AGAIN)$') "default route via '$way'; db: $($lookup.Output)"

    # What it holds in memory, asked of the kernel once it has drawn the pages above, and the most it
    # may, with no swap to grow into past it (compose.yml, mem_limit and memswap_limit; ADR 0062 point 21).
    $memory = Invoke-Compose @('exec', '-T', 'store', 'cat', '/sys/fs/cgroup/memory.max', '/sys/fs/cgroup/memory.swap.max', '/sys/fs/cgroup/memory.current')
    $bytes = @($memory.Output -split '\s+' | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [long]$_ })
    $holds = if ($bytes.Count -eq 3) { "$([Math]::Round($bytes[2] / 1MB)) MB now" } else { 'not read' }
    Add-Result "the store's server may hold 512 MB of memory at most, and no swap ($holds)" (
        $bytes.Count -eq 3 -and $bytes[0] -eq 512MB -and $bytes[1] -eq 0) $memory.Output
}

function Invoke-StrangerCheck {
    # A name that leads to this server and is no site's gets nothing: Caddy has no certificate for it, and
    # over plain HTTP no page and no redirect into a site. It was the bare domain until the store came to
    # live there (11.2d); a made-up name now, led to the proxy by hand (Invoke-Http). Over HTTPS it must
    # be the proxy that refuses, curl's error 35, a handshake that failed: no answer at all, or a
    # certificate this machine does not trust, is not that (found by the review).
    $secure = Invoke-Http "$(if ($remote) { "https://$strangerHost" } else { "https://${strangerHost}:$HttpsPort" })/"
    $plain = Invoke-Http "$(if ($remote) { "http://$strangerHost" } else { "http://${strangerHost}:$HttpPort" })/"
    $location = [string]$plain.Headers['location']
    $led = if ($location -match '^https?://([^/:]+)') { $Matches[1] } else { '' }
    $ours = @($sites | ForEach-Object { $_.Host }) + $storeHost
    Add-Result "a name no site has ($strangerHost) gets no site" (
        $secure.Error -match '^curl failed \(35\)' -and $plain.Status -ne 0 -and $plain.Body -notmatch '<html|<div id="root">' -and $ours -notcontains $led) (
        "https: $($secure.Status) $($secure.Error); http: $($plain.Status) '$location' $($plain.Error)")
}

function Invoke-PersonalSiteChecks {
    # The door for the developer's personal site (ADR 0078). First as the server is before that site
    # comes: its names answer a bare 502, with nothing of Yalfan's. Then with a stand-in for its
    # gateway, joined as that project joins, which answers with what reached it; it is named api and
    # store as well, the worst that project could do by mistake.
    $bases = @($personalHosts | ForEach-Object { "https://${_}:$HttpsPort" })
    $answers = @($bases | ForEach-Object { Invoke-Http "$_/panel/auth/me" })
    $empty = @($answers | Where-Object {
            $_.Status -eq 502 -and $_.Body -eq '502 Bad Gateway' -and $_.Headers['x-content-type-options'] -eq 'nosniff' -and
            -not $_.Headers.ContainsKey('strict-transport-security') }).Count
    Add-Result "$($personalHosts -join ' and '): a bare 502 while the personal site is not there" ($empty -eq $bases.Count) (
        (@($answers | ForEach-Object { "$($_.Status) '$($_.Body)' $($_.Error)" }) -join '; '))

    $standIn = "$project-personalsite"
    $network = "${project}_personal-front"
    $config = Join-Path $workDir 'personalsite.caddy'
    [IO.File]::WriteAllText($config, @'
{
	admin off
	persist_config off
}
:8080 {
	header Content-Security-Policy "default-src 'none'"
	header Strict-Transport-Security "max-age=60"
	respond "{host}|{header.X-Forwarded-For}|{header.X-Forwarded-Proto}|{uri}"
}
'@.Replace("`r", ''))
    Invoke-Native docker @('rm', '--force', $standIn) | Out-Null
    try {
        $run = Invoke-Native docker @('run', '--detach', '--name', $standIn, '--network', $network,
            '--network-alias', 'personalsite', '--network-alias', 'api', '--network-alias', 'store', '--volume', "${config}:/personalsite.caddy:ro",
            "yalfan/proxy:$tag", 'caddy', 'run', '--config', '/personalsite.caddy', '--adapter', 'caddyfile')
        $visit = $null
        for ($i = 0; $i -lt 20 -and $run.ExitCode -eq 0; $i++) {
            $visit = Invoke-Http "$($bases[1])/panel/auth/me?page=2" -Headers @{ 'X-Forwarded-For' = '203.0.113.7' }
            if ($visit.Status -eq 200) { break }
            Start-Sleep -Milliseconds 500
        }
        # The host as the visitor wrote it, one address, which is not the one he claimed, https,
        # and the whole path: a door of the API is one more of that site's addresses there.
        $body = if ($visit) { $visit.Body } else { '' }
        $seen = @($body -split '\|')
        Add-Result "$($personalHosts[1]): every visit goes to the personal site's gateway, with its visitor's own address" (
            $seen.Count -eq 4 -and $seen[0] -eq $personalHosts[1] -and $seen[1] -match '^\d+\.\d+\.\d+\.\d+$' -and
            $seen[1] -ne '203.0.113.7' -and $seen[2] -eq 'https' -and $seen[3] -eq '/panel/auth/me?page=2') (
            "'$body' $(if ($visit) { $visit.Error }) $(if ($run.ExitCode -ne 0) { $run.Output })")
        $headers = if ($visit) { $visit.Headers } else { @{} }
        Add-Result "$($personalHosts[1]): its answers keep their own headers, none of Yalfan's added" (
            $headers['content-security-policy'] -eq "default-src 'none'" -and $headers['strict-transport-security'] -eq 'max-age=60' -and
            -not $headers.ContainsKey('referrer-policy')) (
            "CSP '$($headers['content-security-policy'])', HSTS '$($headers['strict-transport-security'])', Referrer-Policy '$($headers['referrer-policy'])'")
        $plain = Invoke-Http "http://$($personalHosts[0]):$HttpPort/a?b=1"
        $location = [string]$plain.Headers['location']
        Add-Result "$($personalHosts[0]): plain HTTP redirects to HTTPS" (
            @(301, 308) -contains $plain.Status -and $location -eq "https://$($personalHosts[0])/a?b=1") "$($plain.Status) '$location' $($plain.Error)"

        # From that project's side: no way out through this network, and no name of Yalfan's but the
        # proxy's, whose sites any visitor reaches. Nor the machine itself: on an internal network it
        # holds the first address and answers there, unless the network is isolated, when Docker
        # gives that address to a container. So it must be a container's, or answer nothing.
        $taken = (Invoke-Native docker @('network', 'inspect', '--format', '{{range .Containers}}{{.IPv4Address}} {{end}}', $network)).Output
        $first = (Select-String -LiteralPath $composeFile -Pattern '^\s+- subnet: (\d+\.\d+\.\d+)\.0/24').Matches[0].Groups[1].Value + '.1'
        $ping = if ($taken -match "(^|\s)$([regex]::Escape($first))/") { '' } else { "ping -c 1 -W 1 $first >/dev/null 2>&1 && echo reaches=$first; " }
        $probe = Invoke-Native docker @('exec', $standIn, 'sh', '-c',
            "for n in yalfan-api yalfan-store db migrate; do getent hosts `$n >/dev/null && echo found=`$n; done; ip route | grep default; ${ping}echo done")
        Add-Result "the personal site's network has no way out, not even to the server itself, and finds neither the API, the database nor the store" (
            $taken.Trim() -and $probe.ExitCode -eq 0 -and $probe.Output.Trim() -eq 'done') "$($probe.Output); on the network: $taken"
        Test-ProxyNames
    }
    finally {
        Invoke-Native docker @('rm', '--force', $standIn) | Out-Null
        Remove-Item -LiteralPath $config
    }
}

function Invoke-MemoryCheck {
    # The server's memory, its limit (docs/ARCHITECTURE.md 13.1; ADR 0062 point 21): what the kernel
    # counts as still available, the swap in use, and what each container holds, the personal site's
    # among them. Below -MinFreeMemory it says WARN, while there is still room: past it a need of a
    # moment, a photo being made or the nightly backup, goes to swap and everything slows down.
    $read = Invoke-Server @'
set -euo pipefail
awk '/^(MemTotal|MemAvailable|SwapTotal|SwapFree):/ { print "mem|" $1 int($2 / 1024) }' /proc/meminfo
docker stats --no-stream --format 'holds|{{.Name}} {{.MemUsage}}' | sed 's# / .*##'
'@
    $mib = @{}
    foreach ($match in [regex]::Matches($read.Output, '(?m)^mem\|(\w+):(\d+)\s*$')) { $mib[$match.Groups[1].Value] = [int]$match.Groups[2].Value }
    if ($read.ExitCode -ne 0 -or $mib.Count -ne 4) {
        Add-Result "the server's memory" $false "could not read it: $($read.Output)"
        return
    }
    $holds = @([regex]::Matches($read.Output, '(?m)^holds\|(.+?)\s*$') | ForEach-Object { $_.Groups[1].Value }) -join ', '
    $name = "the server's memory: $($mib.MemAvailable) of $($mib.MemTotal) MiB available, $($mib.SwapTotal - $mib.SwapFree) of $($mib.SwapTotal) MiB of swap used; $holds"
    if ($mib.MemAvailable -lt $MinFreeMemory) {
        Add-Warning $name "below $MinFreeMemory MiB: see which container grew, and whether the server needs the 8 GB planned with the store (docs/ARCHITECTURE.md 13.1)"
    }
    else { Add-Result "$name; WARN below $MinFreeMemory" $true '' }
}

function Test-ProxyNames {
    # Whom the proxy's names lead to, now that it shares a network with another project (ADR 0078
    # point 5). Each service of Yalfan's is called by a name of Yalfan's alone, because Docker gives
    # a container its compose name on every network it joins: with a plain api, the panel's logins
    # went to the other project's api whenever Yalfan's was down. And each of those names has one
    # address, not on the shared network. The store's only where the release has it. The names are read from the
    # proxy as it runs, not from this checkout, which may not be the release the server runs.
    $running = Invoke-Compose @('exec', '-T', 'proxy', 'cat', '/etc/caddy/Caddyfile')
    $names = @([regex]::Matches($running.Output, '(?m)^\s*reverse_proxy (\S+):\d+') |
            ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique | Where-Object { $_ -ne 'personalsite' })
    $shared = (Select-String -LiteralPath $composeFile -Pattern '^\s+- subnet: (\d+\.\d+\.\d+)\.0/24').Matches[0].Groups[1].Value
    $wrong = @(foreach ($name in $names) {
            if ($name -notlike 'yalfan-*') { "$name is not a name of Yalfan's alone"; continue }
            if (-not $storeRuns -and $name -eq 'yalfan-store') { continue }
            $lookup = Invoke-Compose @('exec', '-T', 'proxy', 'nslookup', '-type=a', "$name.", '127.0.0.11')
            $found = @([regex]::Matches(($lookup.Output -replace '(?s)^.*?\n\s*\n', ''), '(?m)^Address(?: \d+)?:\s*(\d+\.\d+\.\d+\.\d+)') |
                    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
            if ($found.Count -ne 1 -or $found[0].StartsWith("$shared.")) { "$name leads to '$($found -join ', ')'" }
        })
    Add-Result "the proxy's names for Yalfan's services lead to Yalfan's alone" ($names.Count -gt 0 -and $wrong.Count -eq 0) (
        "names: $($names -join ', '); $($wrong -join '; ')")

    # Who is on the shared network: the proxy, and one container at most, the other project's
    # gateway, which bears none of those names (Docker answers a name from the first network that has
    # it, so a second bearer would stay unseen above). And the server itself is not on it.
    $network = if ($remote) { 'yalfan_personal-front' } else { "${project}_personal-front" }
    $format = '{{index .Options `com.docker.network.bridge.gateway_mode_ipv4`}}|{{range .Containers}}{{.Name}} {{end}}'
    $inspect = "docker network inspect --format '$format' $network"
    $read = if ($remote) { Invoke-Server $inspect } else { Invoke-Native docker @('network', 'inspect', '--format', $format, $network) }
    $fields = @($read.Output.Trim() -split '\|')
    $joined = @(if ($fields.Count -eq 2) { $fields[1].Trim() -split '\s+' | Where-Object { $_ } })
    $others = @($joined | Where-Object { $_ -cnotmatch '^yalfan(-check)?-proxy-1$' })
    $bears = @(foreach ($other in $others) {
            $format = "{{range (index .NetworkSettings.Networks ``$network``).DNSNames}}{{.}} {{end}}"
            $called = if ($remote) { Invoke-Server "docker inspect --format '$format' '$other'" } else { Invoke-Native docker @('inspect', '--format', $format, $other) }
            if ($called.ExitCode -ne 0) { "$other not read" }
            $called.Output -split '\s+' | Where-Object { $names -ccontains $_ }
        })
    Add-Result 'only the proxy and one gateway are on the network shared with the personal site, isolated from the server' (
        $fields[0] -eq 'isolated' -and $joined.Count - $others.Count -eq 1 -and $others.Count -le 1 -and $bears.Count -eq 0) (
        "'$($read.Output)'; Yalfan's names borne by another: '$($bears -join ', ')'")
}

function Invoke-InsideLogins([string]$Client, [int[]]$Numbers) {
    # Tries of a wrong code sent to the API from inside the proxy's network, as Caddy forwards them,
    # under a client address of our choosing: the API believes the proxy's network, and nobody else
    # can do this. Returns the status of each try, 0 for one with no answer, and all that was
    # printed; the image's wget prints no more of a refusal than its status line. The bodies go in
    # base64, because Windows PowerShell mangles a native argument's double quotes. To api, not to
    # Caddy's yalfan-api, so that the check still reads a release from before 3.10 after a rollback.
    $bodies = @($Numbers | ForEach-Object {
            [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes(('{{"mobileNumber":"0912000{0:D4}","code":"000000"}}' -f $_)))
        })
    $run = Invoke-Compose @('exec', '-T', 'proxy', 'sh', '-c', (
            "for body in $($bodies -join ' '); do echo try; echo `$body | base64 -d > /tmp/login.json; " +
            "wget -q -S -O /dev/null -T 5 --header 'Host: $panelHost' --header 'Content-Type: application/json' " +
            "--header 'X-Forwarded-For: $Client' --post-file /tmp/login.json http://api:8080/panel/auth/login 2>&1; done; true"))
    $statuses = @($run.Output -split '(?m)^try\s*$' | Select-Object -Skip 1 | ForEach-Object {
            if ($_ -match 'HTTP/1\.1 (\d{3})') { [int]$Matches[1] } else { 0 }
        })
    [pscustomobject]@{ Statuses = $statuses; Output = $run.Output }
}

function Get-LoginAddresses {
    # The client addresses in the API's log, from its two lines that carry one: a code that does
    # not work (SessionEndpoints) and a refused try (LoginRateLimits). On the server only those lines
    # of the last minute come back (codes stay there, as in Get-LoggedErrors); here the whole log is
    # read, the stack being new, because Docker's clock may lag this machine's after a sleep, and its
    # lines picked with the same words, so that the server's grep is itself checked on every push.
    $refusal = 'login code that does not work was sent at the|Too many login requests to'
    $logged = if ($remote) {
        (Invoke-Server ("cd $Directory && docker compose logs --no-color --no-log-prefix --since 1m api | " +
                "grep -E '$refusal' || true")).Output
    }
    else {
        @((Invoke-Compose @('logs', '--no-color', '--no-log-prefix', 'api')).Output -split "`n" | Where-Object { $_ -cmatch $refusal }) -join "`n"
    }
    [regex]::Matches($logged, '(?:login code that does not work was sent at the \S+ door|Too many login requests to \S+) from "?([0-9A-Fa-f:.]+?)"?(?:;|\s|$)') |
        ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
}

function Get-DefaultGateway([string]$Service) {
    # A service's way out: the gateway of its default route, from /proc/net/route, which every image
    # can print; '' when it has none. The kernel writes the address in hex, its bytes reversed.
    $table = Invoke-Compose @('exec', '-T', $Service, 'cat', '/proc/net/route')
    foreach ($line in $table.Output -split "`n") {
        $fields = @($line.Trim() -split '\s+')
        if ($fields.Count -ge 3 -and $fields[1] -eq '00000000' -and $fields[2] -match '^[0-9A-Fa-f]{8}$') {
            $hex = $fields[2]
            return (@(3, 2, 1, 0) | ForEach-Object { [Convert]::ToInt32($hex.Substring($_ * 2, 2), 16) }) -join '.'
        }
    }
    ''
}

function Get-StoreErrors {
    # The store's server's errors: Next.js's ("Error: ...", after its mark) and the catalog's
    # (src/catalog/catalog.ts, src/app/[locale]/layout.tsx). On the server those of the last day, and
    # none from before the API had been up for half a minute: a page somebody asked for while a deploy was
    # replacing the API says nothing of today, and would fail this check for a day (found by the review).
    if (-not $storeRuns) { return }
    $since = @(if ($remote) {
            $day = [DateTime]::UtcNow.AddDays(-1)
            $up = ConvertFrom-ImageTime (Invoke-Server "cd $Directory && docker inspect --format '{{.State.StartedAt}}' `$(docker compose ps --quiet api)").Output.Trim()
            $from = if ($up -and $up.AddSeconds(30) -gt $day) { $up.AddSeconds(30) } else { $day }
            '--since', $from.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
        })
    $lines = @((Invoke-Compose (@('logs', '--no-color', '--no-log-prefix') + $since + 'store')).Output -split "`n")
    $lines | Where-Object { $_ -match '(^|\s)Error: |could not be (read|renewed)' } | ForEach-Object { "store: $_" }
}

function Invoke-Checks {
    # The migrate step ran as the table owner and exited cleanly; the API waited for it.
    $states = (Invoke-Compose @('ps', '--all', '--format', '{{.Service}} {{.ExitCode}}')).Output -split "`n"
    $migrate = @($states | Where-Object { $_ -match '^migrate ' })
    Add-Result 'the migrate step ran and exited 0' ($migrate.Count -eq 1 -and $migrate[0] -eq 'migrate 0') ($states -join ', ')

    # Only the proxy publishes a port: Docker opens a published port whatever ufw says. A port
    # the image only exposes is listed with 0.
    $ports = (Invoke-Compose @('ps', '--format', '{{.Service}}={{range .Publishers}} {{.PublishedPort}}{{end}}')).Output -split "`n"
    $publishing = @($ports | Where-Object { $_ -match '=.*\b[1-9]' } | ForEach-Object { ($_ -split '=')[0] })
    Add-Result 'only the proxy publishes ports' ($publishing.Count -eq 1 -and $publishing[0] -eq 'proxy') ($ports -join ', ')

    # No service may fetch its image: yalfan/... names a Docker Hub namespace that is not the
    # workshop's, so a missing image must stop the deploy (compose.yml). The configuration holds
    # the secrets, so only the counts are printed.
    $services = @((Invoke-Compose @('config', '--services')).Output -split "`n" | Where-Object { $_.Trim() })
    $never = if ($remote) {
        # Counted there: the server's configuration holds its real keys, which stay on it.
        [int]((Invoke-Server "cd $Directory && docker compose config | grep -cE '^\s+pull_policy: never\s*$'").Output.Trim())
    }
    else { [regex]::Matches((Invoke-Compose @('config')).Output, '(?m)^\s+pull_policy: never\s*$').Count }
    # Whether the server's release has a store: one from before 11.2d, before the release that brings it
    # or after a rollback past it, runs none. Read from the server's compose, so one that has it and does
    # not run it still fails below. This checkout's always has one, so a compose.yml that no longer starts
    # it fails here (found by the review: it was let pass with the note, its checks skipped).
    $script:storeRuns = -not $remote -or @($services | ForEach-Object { $_.Trim() }) -contains 'store'
    if (-not $storeRuns) { Write-Host 'note  this release has no store (it is from before 11.2d), so the store is not checked' }
    Add-Result 'no service pulls its image from a registry' ($services.Count -gt 0 -and $never -eq $services.Count) (
        "$never of $($services.Count) services have pull_policy: never")

    # Caddy, the only process facing the internet, the API and the store's server run as users of
    # their own.
    foreach ($service in @('proxy', 'api') + @(if ($storeRuns) { 'store' })) {
        $id = Invoke-Compose @('exec', '-T', $service, 'id', '-u')
        Add-Result "$service does not run as root" ($id.ExitCode -eq 0 -and $id.Output.Trim() -match '^[1-9]\d*$') $id.Output
    }

    # Both sites alike: the panel's and the app's (ADR 0052).
    foreach ($site in $sites) { Invoke-SiteChecks $site }
    if ($storeRuns) { Invoke-StoreChecks }
    Invoke-StrangerCheck
    if (-not $remote) { Invoke-PersonalSiteChecks }

    # The bags' photos (ADR 0067): the panel's host asks the API for them, whose refusal of a photo
    # there is none of is kept by no browser, and the app's host, which shows none, does not. And the
    # API can make one where it runs: it makes a picture of its own into a photo and removes it.
    $photo = '/photos/00000000-0000-4000-8000-000000000000/360.jpg'
    $missing = Test-SecurityHeaders $sites[0] $photo 404
    Add-Result "$($panelHost): a missing photo is not cached" (
        $missing.Headers['cache-control'] -eq 'no-store') ([string]$missing.Headers['cache-control'])
    $elsewhere = Invoke-Http "https://$appHost$(if ($remote) { '' } else { ":$HttpsPort" })$photo"
    Add-Result "$($appHost): /photos/* is not forwarded to the API" (
        $elsewhere.Status -eq 200 -and $elsewhere.Body -match '<div id="root">') "$($elsewhere.Status) $($elsewhere.Error)"
    $made = Invoke-Compose @('exec', '-T', 'api', 'dotnet', 'Yalfan.Api.dll', 'check-photos')
    Add-Result 'the API can make a photo and keep it' (
        $made.ExitCode -eq 0 -and $made.Output -match 'Photos can be made and kept here') $made.Output

    # Caddy and the API still go out by the proxy's network, the only one of theirs that leads out:
    # Caddy for Let's Encrypt, the API for the SMS provider. Each is on internal networks too (the
    # store's, ADR 0062), which must never become its way out.
    $subnet = (Select-String -LiteralPath $composeFile -Pattern '^x-proxy-subnet: &proxy-subnet (\d+\.\d+\.\d+)\.0/24').Matches[0].Groups[1].Value
    $ways = @('proxy', 'api' | ForEach-Object { "$_ via '$(Get-DefaultGateway $_)'" })
    Add-Result "the proxy and the API go out by the proxy's network ($subnet.1)" (
        @($ways | Where-Object { $_ -notmatch "via '$([regex]::Escape("$subnet.1"))'$" }).Count -eq 0) ($ways -join ', ')

    # A burst of logins from one IP: ten code tries pass the limit (each one refused as a wrong
    # code), the eleventh is a 429; and a client cannot get counted under another IP by sending
    # X-Forwarded-For itself, because Caddy replaces it. From outside only here: on the server it
    # would shut this machine's whole connection, the office's one day, out of the panel's login for
    # ten minutes (ADR 0008 point 57), so there one try goes from outside (Invoke-ServerChecks).
    if (-not $remote) {
        $statuses = @(1..10 | ForEach-Object {
                (Invoke-Http "$httpsBase/panel/auth/login" -Method POST `
                    -Body ('{{"mobileNumber":"0912000{0:D4}","code":"000000"}}' -f (100 + $_))).Status
            })
        $within = @($statuses | Where-Object { $_ -ge 400 -and $_ -lt 500 -and $_ -ne 429 }).Count -eq 10
        $refused = Invoke-Http "$httpsBase/panel/auth/login" -Method POST -Body '{"mobileNumber":"09120000111","code":"000000"}'
        Add-Result 'a burst of logins from one IP is refused after ten tries' (
            $within -and $refused.Status -eq 429 -and $refused.Body -match '"request\.too_many"' -and $refused.Headers.ContainsKey('retry-after')) (
            "tries: $($statuses -join ' '); then $($refused.Status) $($refused.Body)")
        $spoofed = Invoke-Http "$httpsBase/panel/auth/login" -Method POST `
            -Body '{"mobileNumber":"09120000112","code":"000000"}' -Headers @{ 'X-Forwarded-For' = '203.0.113.7' }
        Add-Result 'a client cannot choose its IP with X-Forwarded-For' ($spoofed.Status -eq 429) "$($spoofed.Status) $($spoofed.Body)"
    }

    # The same burst from inside, under an address nobody has: from 198.18.0.0/15, kept for
    # measuring networks (RFC 2544), and drawn anew at every run, so a run does not meet the tries of
    # the one before. Run on this machine's stack too, not only on the server, so that what checks
    # the server is itself run on every push.
    $burst = Invoke-InsideLogins "198.18.$(Get-Random -Maximum 256).$(Get-Random -Maximum 256)" @(101..111)
    $tries = @($burst.Statuses)
    Add-Result 'a burst of logins under one client IP is refused after ten tries' (
        $tries.Count -eq 11 -and $tries[10] -eq 429 -and
        @($tries[0..9] | Where-Object { $_ -ge 400 -and $_ -lt 500 -and $_ -ne 429 }).Count -eq 10) (
        "tries: $($tries -join ' ')$(if ($tries.Count -ne 11 -or $tries -contains 0) { "; $($burst.Output)" })")

    # All of the above pass just as well if the API does not believe Caddy at all, counting every
    # visitor as the proxy, so that one stranger's ten tries lock the whole office out. So: a
    # login from the same place, naming another client, is counted under that client and gets
    # through to the wrong-code answer. Were Proxy:KnownNetworks wrong, it would be counted under
    # the proxy's own address, spent just above, and refused with a 429.
    $client = "198.19.$(Get-Random -Maximum 256).$(Get-Random -Maximum 256)"
    $direct = Invoke-InsideLogins $client @(113)
    $answer = @($direct.Statuses)
    Add-Result 'the API counts logins by the client IP Caddy forwards' (
        $answer.Count -eq 1 -and $answer[0] -ge 400 -and $answer[0] -lt 500 -and $answer[0] -ne 429) $direct.Output

    # And that try is in the log with that address, read the way the server's check reads this
    # machine's own: the log's words changed once (10.2) and that check went on without them,
    # passing on the burst's refusals alone (found in 3.9c).
    $addresses = @(Get-LoginAddresses)
    Add-Result 'a wrong login code is logged with the client IP Caddy forwards' ($addresses -contains $client) (
        "sent as $client; logged: $($addresses -join ', ')")

    # The API's role owns nothing, so it cannot drop the audit (ADR 0008 point 4). Inside a
    # transaction that is rolled back, because on the server this runs against the real database:
    # were the guard ever broken, the check must not be what deletes the audit (found by the
    # review of 3.1c).
    $drop = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan_app', '--dbname', 'yalfan',
        '-v', 'ON_ERROR_STOP=1', '--command', 'BEGIN; DROP TABLE audit_entries; ROLLBACK;')
    Add-Result 'yalfan_app cannot drop a table' ($drop.ExitCode -ne 0 -and $drop.Output -match 'must be owner of table audit_entries') $drop.Output

    # The proxy is not on the database's network: it cannot even resolve its name.
    $reach = Invoke-Compose @('exec', '-T', 'proxy', 'wget', '-q', '-T', '3', '-O', '/dev/null', 'http://db:5432/')
    Add-Result 'the proxy cannot reach the database' ($reach.ExitCode -ne 0 -and $reach.Output -match 'bad address') $reach.Output

    # Each app in a browser, under the proxy's Content-Security-Policy, and Chrome's own verdict on
    # installing it (ADR 0052).
    $playwright = Join-Path $repoRoot 'web\node_modules\@playwright\test'
    foreach ($site in $sites) {
        $name = "$($site.Host): the app comes up in Chrome under its Content-Security-Policy, and Chrome would install it"
        if (Test-Path -LiteralPath $playwright) {
            $browser = Invoke-Native node @((Join-Path $repoRoot 'web\scripts\stack-browser.mjs'), "$(Get-SiteBase $site 'https')/", $site.Name, $site.Door)
            Add-Result $name ($browser.ExitCode -eq 0) $browser.Output
        }
        else { Add-Result $name $false 'needs npm ci in web' }
    }
    if ($storeRuns) {
        # The store at a phone's width, in its language, its menu opened by its own script (ADR 0062), and a bag taken out of a cart (ADR 0098).
        $name = "${storeHost}: a page comes up in Chrome under its policy, its menu opens and its cart changes"
        if (Test-Path -LiteralPath $playwright) {
            $browser = Invoke-Native node @((Join-Path $repoRoot 'web\scripts\stack-browser.mjs'), "$(Get-SiteBase $storeSite 'https')/fa", 'store')
            Add-Result $name ($browser.ExitCode -eq 0) $browser.Output
        }
        else { Add-Result $name $false 'needs npm ci in web' }
    }

    # And with the store's server down, Caddy's own error, which is kept from search engines as well
    # (ADR 0062 point 20). Here only: on the server it is stopped for no check.
    if (-not $remote) {
        Invoke-Compose @('kill', 'store') | Out-Null
        $down = Test-SecurityHeaders $storeSite '/fa' 502
        Add-Result "${storeHost}: an answer while its server is down is kept from search engines too" (
            [string]$down.Headers['x-robots-tag'] -eq 'noindex') "$($down.Status) '$([string]$down.Headers['x-robots-tag'])' $($down.Error)"
        Invoke-Compose @('start', 'store') | Out-Null
        $back = 0
        for ($try = 0; $try -lt 60 -and $back -ne 200; $try++) {
            Start-Sleep -Milliseconds 500
            $back = (Invoke-Http "$(Get-SiteBase $storeSite 'https')/fa").Status
        }
        Add-Result "${storeHost}: the page is back once its server is" ($back -eq 200) "$back"
    }

    # Nothing above may have made the API, the migrate step or the store's server log an error.
    $errors = @(@(Get-LoggedErrors 'migrate') + @(Get-LoggedErrors 'api') + @(Get-StoreErrors) | Select-Object -First 5)
    $named = if (-not $storeRuns) { 'the API and the migrate step' } else { "the API, the migrate step and the store's server" }
    Add-Result "$named logged no error" ($errors.Count -eq 0) ($errors -join "`n")
}

function ConvertTo-ShellCommand([string]$Script) {
    # A bash script as one plain argument: in base64, because Windows PowerShell mangles the
    # double quotes of a native command's arguments.
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($Script -replace "`r", '')))
    "echo $encoded | base64 -d | bash"
}

function Get-ExpectedBackupKey {
    # The fingerprint of the key the backups must be encrypted for, kept beside its public half and
    # changed in the same commit as a new key pair (ADR 0045 point 5).
    $file = Join-Path $repoRoot 'deploy\db\backup-key.fingerprint'
    if (-not (Test-Path -LiteralPath $file)) { return '' }
    ([IO.File]::ReadAllText($file)).Trim()
}

function Read-Manifest([string]$Path) {
    $manifest = @{}
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        if ($line -match '^([a-z][A-Za-z0-9._]*)=(.*)$') { $manifest[$Matches[1]] = $Matches[2] }
    }
    $manifest
}

function Invoke-BackupChecks {
    # The nightly backup (ADR 0045), run the way the server's timer runs it, but with a key pair
    # made for this run in place of the public key baked into the image, so the check can open what
    # it wrote. Both halves are deleted with the stack.
    $backupDir = Join-Path $workDir 'backups'
    $keyDir = Join-Path $workDir 'backup-key'
    foreach ($dir in $backupDir, $keyDir) {
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
        New-Item -ItemType Directory -Path $dir | Out-Null
    }
    # The backup writes as the directory's owner, as on the server. Docker Desktop shows a Windows
    # folder to containers as writable by uid 1000 alone (seen 1405/09/18: root without its
    # capabilities and any other uid were refused), so that is the owner there.
    $owner = if ($onWindows) { @('--user', '1000:1000') } else { $runAs }

    # The key baked into the image is the one the developer holds the private half of: one public
    # key, able to encrypt, whose fingerprint is the expected one. The backups below use the run's
    # own key, so without this a wrong export, or a test key, would be shipped unseen and every
    # night's backup made for a key nobody holds (found by the review).
    $expected = Get-ExpectedBackupKey
    $baked = Invoke-Native docker @('run', '--rm', '--network', 'none', '--entrypoint', 'gpg', "yalfan/db:$tag",
        '--batch', '--with-colons', '--show-keys', '/etc/yalfan/backup-key.asc')
    $bakedKey = [regex]::Match($baked.Output, '(?m)^fpr:{9}([0-9A-F]{40}):').Groups[1].Value
    $publicOnly = [regex]::Matches($baked.Output, '(?m)^pub:').Count -eq 1 -and $baked.Output -notmatch '(?m)^(sec|ssb):'
    $encrypts = $baked.Output -match '(?m)^pub:(?:[^:]*:){10}[^:]*E'
    Add-Result 'the image encrypts for the expected key (deploy/db/backup-key.fingerprint), a public key only' (
        $baked.ExitCode -eq 0 -and $expected -and $bakedKey -eq $expected -and $publicOnly -and $encrypts) (
        "baked: '$bakedKey', expected: '$expected', one public key only: $publicOnly, can encrypt: $encrypts")

    # Rows that read like the dump's own format: a newline, a tab, a lone \. and a trailing
    # backslash inside values, a NULL, and a row that looks like a table's COPY header, so the
    # rows the backup counts are proven against them on every push (found by the review). And a
    # contractor with an IBAN sealed for the restore's checks (Invoke-RestoreChecks). The SQL has no
    # double quote, for Windows PowerShell's sake.
    $seed = "CREATE TABLE backup_check_rows (a text, b text); INSERT INTO backup_check_rows VALUES " +
    "(E'two\nlines', E'a\ttab'), (E'\\.', E'ends with \\'), ('COPY public.x (a) FROM stdin;', 'last FROM stdin;'), (NULL, ''); " +
    "INSERT INTO contractors (id, created_at, full_name, iban, is_active, mobile_number) " +
    "VALUES ('5e3a0c1e-3b3b-4000-8000-000000000001', now(), 'Stack Check', '$checkIbanSealed', true, '09120000777')"
    $seeded = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-v', 'ON_ERROR_STOP=1', '--command', $seed)
    if ($seeded.ExitCode -ne 0) { Add-Result 'rows that read like the dump format are added' $false $seeded.Output; return }

    $makeKey = 'export GNUPGHOME="$(mktemp -d)"; ' +
    'gpg --batch --quiet --pinentry-mode loopback --passphrase "" --quick-gen-key "Stack check" default default never && ' +
    'gpg --armor --export > /out/public.asc && ' +
    'gpg --armor --pinentry-mode loopback --passphrase "" --export-secret-keys > /out/secret.asc'
    $made = Invoke-Native docker (@('run', '--rm', '--network', 'none', '--entrypoint', 'bash') + $owner +
        @('--volume', "${keyDir}:/out", "yalfan/db:$tag", '-c', (ConvertTo-ShellCommand $makeKey)))
    if ($made.ExitCode -ne 0) { Add-Result 'a throwaway key pair for the backup is made' $false $made.Output; return }

    # The photos (ADR 0074). R, a real one the API makes and keeps (check-photos --keep), so its files
    # have the owner and the modes the API really gives them, which the backup, another user, must read
    # (found by the review); A, D and E, and one being made, written by the API's own container. What a
    # missing folder means is read from the night's dump: R and A have rows in use, on a model and a bag
    # of their own, D one on the store's first page, the other table that holds photos (ADR 0087), and
    # E none.
    $keptPhoto = Invoke-Compose @('exec', '-T', 'api', 'dotnet', 'Yalfan.Api.dll', 'check-photos', '--keep')
    $photoR = [regex]::Match($keptPhoto.Output, 'copies of ([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})').Groups[1].Value
    if ($keptPhoto.ExitCode -ne 0 -or -not $photoR) { Add-Result 'the API makes a photo and keeps it' $false $keptPhoto.Output; return }
    $photoA = '019b4f00-0000-7000-8000-00000000000a'
    $photoD = '019b4f00-0000-7000-8000-00000000000d'
    $photoE = '019b4f00-0000-7000-8000-00000000000e'
    $photoF = '019b4f00-0000-7000-8000-00000000000f'
    $making = '019b4f00-0000-7000-8000-00000000000c.making'
    $makePhotos = "set -e; for id in $photoA $photoD $photoE; do mkdir /photos/`$id.making; " +
    "printf 'original %s' `$id > /photos/`$id.making/original.jpg; printf 'small' > /photos/`$id.making/360.jpg; " +
    "printf 'smaller' > /photos/`$id.making/360.avif; mv /photos/`$id.making /photos/`$id; done; " +
    "mkdir /photos/$making; printf 'half' > /photos/$making/original.jpg"
    $photosMade = Invoke-Compose @('exec', '-T', 'api', 'bash', '-c', (ConvertTo-ShellCommand $makePhotos))
    $model = '019b4f00-0000-7000-8000-0000000000f1'
    $bag = '019b4f00-0000-7000-8000-0000000000f2'
    $photoRows = "INSERT INTO products (id, created_at, is_active, is_in_store, number) VALUES ('$model', now(), true, false, 9001); " +
    "INSERT INTO product_patterns (id, product_id, number, created_at) VALUES ('$bag', '$model', 1, now()); " +
    "INSERT INTO product_photos (id, product_id, pattern_id, position, width, height, colours, added_at) " +
    "SELECT photo.id::uuid, '$model', '$bag', photo.n, 1, 1, '{}', now() FROM (VALUES ('$photoR', 0), ('$photoA', 1)) AS photo (id, n); " +
    "INSERT INTO store_page_photos (id, place, width, height, added_at) VALUES ('$photoD', 'Top', 1, 1, now())"
    $rowsMade = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-v', 'ON_ERROR_STOP=1', '--command', $photoRows)
    if ($photosMade.ExitCode -ne 0 -or $rowsMade.ExitCode -ne 0) { Add-Result 'photos and their rows are put in' $false "$($photosMade.Output) $($rowsMade.Output)"; return }
    # The restore's checks give back the ones the restored database uses (task 11.4l).
    $script:checkPhotos = @{ R = $photoR; D = $photoD; Model = $model; Bag = $bag }
    $photoDir = Join-Path $backupDir 'photos'
    $listPhotos = { (@(Get-ChildItem -LiteralPath $photoDir -Force -ErrorAction SilentlyContinue | ForEach-Object { $_.Name } | Sort-Object)) -join ',' }
    $expectPhotos = { param([string[]]$Names) (@($Names + 'status' | Sort-Object)) -join ',' }
    $backupOf = { param([string]$Id) @("$Id.manifest", "$Id.tar.gpg") }
    $readText = { param([string]$Name) $path = Join-Path $photoDir $Name; if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllText($path) } else { '' } }

    $run = @('--profile', 'backup', 'run', '--rm', '-T') + $owner +
    @('--volume', "$(Join-Path $keyDir 'public.asc'):/etc/yalfan/backup-key.asc:ro")
    $first = Invoke-Compose ($run + 'backup')
    $manifests = @(Get-ChildItem -LiteralPath $backupDir -Filter 'yalfan-*.manifest')
    $dumps = @(Get-ChildItem -LiteralPath $backupDir -Filter 'yalfan-*.dump.gpg')
    # The mode is read on Linux, so CI checks it on every push; Windows has no such mode to read.
    $modes = if ($onWindows) { 'not checked on Windows' }
    else { (@($manifests + $dumps | ForEach-Object { (& stat -c '%a' $_.FullName | Out-String).Trim() }) | Select-Object -Unique) -join ',' }
    $modeName = if ($onWindows) { 'its mode not checked on Windows' } else { 'both mode 600' }
    Add-Result "a backup writes an encrypted dump and its manifest, $modeName" (
        $first.ExitCode -eq 0 -and $first.Output -match 'backup yalfan-\d{8}T\d{6}Z: ' -and $manifests.Count -eq 1 -and $dumps.Count -eq 1 -and
        ($onWindows -or $modes -eq '600')) ("exit $($first.ExitCode), $($manifests.Count) manifest(s), $($dumps.Count) dump(s), mode $modes; $($first.Output)")
    if ($manifests.Count -ne 1) { return }

    # Each photo once, beside its manifest, the one being made left out.
    $photoModes = if ($onWindows) { 'not checked on Windows' }
    else { ((& stat -c '%a' $photoDir | Out-String).Trim()) + ' ' + ((@(Get-ChildItem -LiteralPath $photoDir | ForEach-Object { (& stat -c '%a' $_.FullName | Out-String).Trim() }) | Select-Object -Unique) -join ',') }
    $photoModeName = if ($onWindows) { 'its modes not checked on Windows' } else { 'the folder 700 and each file 600' }
    $files = & $listPhotos
    Add-Result "a backup encrypts each photo beside its manifest, the one being made left out, $photoModeName" (
        $first.Output -match 'photos: 4 new, 0 made again, 4 held, 0 taken off and kept while a backup here names them, 0 removed, 0 in use with no folder' -and
        $files -eq (& $expectPhotos (@($photoR, $photoA, $photoD, $photoE) | ForEach-Object { & $backupOf $_ })) -and
        ($onWindows -or $photoModes -eq '700 600')) ("files: $files; modes: $photoModes; $($first.Output)")

    # Each opens with the private half to the tar its manifest names, holding the files the API wrote.
    $openPhotos = 'export GNUPGHOME="$(mktemp -d)"; set -euo pipefail; gpg --batch --quiet --import /key/secret.asc; ' +
    "for id in $photoR $photoA $photoD $photoE; do " +
    'gpg --batch --quiet --decrypt "/backups/photos/$id.tar.gpg" > "/tmp/$id.tar"; ' +
    'echo "$id.tar=$(sha256sum "/tmp/$id.tar" | cut -c1-64)"; mkdir "/tmp/$id"; tar -xf "/tmp/$id.tar" -C "/tmp/$id"; ' +
    'if [ "$(cd "/tmp/$id/$id" && sha256sum * | sort)" = "$(cd "/photos/$id" && sha256sum * | sort)" ]; then echo "$id.same=yes"; else echo "$id.same=no"; fi; ' +
    'echo "$id.files=$(find "/tmp/$id/$id" -type f | wc -l)"; done'
    $openedPhotos = Invoke-Native docker (@('run', '--rm', '--network', 'none', '--entrypoint', 'bash') + $owner + @(
            '--volume', "${keyDir}:/key:ro", '--volume', "${backupDir}:/backups:ro", '--volume', "${project}_photos:/photos:ro",
            "yalfan/db:$tag", '-c', (ConvertTo-ShellCommand $openPhotos)))
    $databaseKey = (Read-Manifest $manifests[0].FullName)['key']
    $photoProblems = @(foreach ($id in $photoR, $photoA, $photoD, $photoE) {
            $path = Join-Path $photoDir "$id.manifest"
            if (-not (Test-Path -LiteralPath $path)) { "$id has no manifest"; continue }
            $photo = Read-Manifest $path
            $sum = (Get-FileHash -LiteralPath (Join-Path $photoDir "$id.tar.gpg") -Algorithm SHA256).Hash.ToLowerInvariant()
            $tarSum = [regex]::Match($openedPhotos.Output, "(?m)^$id\.tar=([0-9a-f]{64})").Groups[1].Value
            $count = [regex]::Match($openedPhotos.Output, "(?m)^$id\.files=(\d+)").Groups[1].Value
            if ($photo['photo'] -ne $id -or -not $count -or $photo['files'] -ne $count -or $photo['key'] -ne $databaseKey) { "$id's manifest: photo '$($photo['photo'])', files '$($photo['files'])' of $count, key '$($photo['key'])'" }
            if ($sum -ne $photo['file.sha256'] -or (Get-Item -LiteralPath (Join-Path $photoDir "$id.tar.gpg")).Length -ne [long]$photo['file.bytes']) { "$id's file $sum vs $($photo['file.sha256'])" }
            if ($tarSum -ne $photo['tar.sha256']) { "$id's tar '$tarSum' vs $($photo['tar.sha256'])" }
            if ($openedPhotos.Output -notmatch "(?m)^$id\.same=yes") { "$id does not hold the files the API wrote" }
        })
    Add-Result "each photo's backup opens with the private key to the photo's own files, the API's own photo among them, as its manifest says" (
        $openedPhotos.ExitCode -eq 0 -and $photoProblems.Count -eq 0) ("$($photoProblems -join '; '); $($openedPhotos.Output)")
    $before = & $readText "$photoR.manifest"

    # A taken off as the API takes one off, its files first and then its row; D's folder lost while
    # its row is in use; E's gone with no row.
    $gone = Invoke-Compose @('exec', '-T', 'api', 'rm', '-rf', "/photos/$photoA", "/photos/$photoD", "/photos/$photoE")
    $marked = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-v', 'ON_ERROR_STOP=1',
        '--command', "UPDATE product_photos SET removed_at = now() WHERE id = '$photoA'")
    if ($gone.ExitCode -ne 0 -or $marked.ExitCode -ne 0) { Add-Result 'photos are taken off and lost' $false "$($gone.Output) $($marked.Output)"; return }

    # A second one, keeping two. Names are by the second, and two runs once fell in the same one, the
    # second refused for a taken name (seen 1405/09/19, with the images cached), so the clock is let
    # past it first. No photo is made again; A and E keep their backups, marked, while the database's
    # backups kept, the first made before their mark, may name them; D, in use, is never marked, and
    # said in the status the server check reads.
    Start-Sleep -Milliseconds 1100
    $second = Invoke-Compose ($run + @('-e', 'BACKUP_KEEP=2', 'backup'))
    $files = & $listPhotos
    $status = Read-Manifest (Join-Path $photoDir 'status')
    Add-Result 'the next backup makes no photo again, keeps those taken off while a backup here may name them, and never lets go of one in use whose folder is lost' (
        $second.ExitCode -eq 0 -and
        $second.Output -match 'photos: 0 new, 0 made again, 1 held, 2 taken off and kept while a backup here names them, 0 removed, 1 in use with no folder \(0 of them with no backup here\)' -and
        $before -and (& $readText "$photoR.manifest") -eq $before -and $status['missing'] -eq '1' -and $status['missing.ids'] -eq $photoD -and
        $files -eq (& $expectPhotos ((@($photoR, $photoA, $photoD, $photoE) | ForEach-Object { & $backupOf $_ }) + "$photoA.gone" + "$photoE.gone"))) (
        "files: $files; $($second.Output)")

    # A third, keeping two: the first is deleted, manifest and dump. The oldest kept is the second,
    # made before A and E were marked, so their backups stay: a run that read the newest instead would
    # let them go while the second still names them (found by the review).
    Start-Sleep -Milliseconds 1100
    $third = Invoke-Compose ($run + @('-e', 'BACKUP_KEEP=2', 'backup'))
    $secondName = [regex]::Match($second.Output, 'backup (yalfan-\d{8}T\d{6}Z): ').Groups[1].Value
    $newest = [regex]::Match($third.Output, 'backup (yalfan-\d{8}T\d{6}Z): ').Groups[1].Value
    $left = @(Get-ChildItem -LiteralPath $backupDir -Filter 'yalfan-*' | ForEach-Object { $_.Name } | Sort-Object)
    Add-Result 'a backup keeps only the newest BACKUP_KEEP' (
        $third.ExitCode -eq 0 -and $newest -and $secondName -and $newest -ne $secondName -and
        ($left -join ',') -eq "$secondName.dump.gpg,$secondName.manifest,$newest.dump.gpg,$newest.manifest") ("left: $($left -join ', '); $($third.Output)")
    Add-Result 'a photo taken off keeps its backup while the oldest backup kept here was made before it went' (
        $third.Output -match 'photos: 0 new, 0 made again, 1 held, 2 taken off and kept while a backup here names them, 0 removed, 1 in use with no folder' -and
        (& $listPhotos) -eq $files) ("files: $(& $listPhotos); $($third.Output)")
    if (-not $newest -or -not (Test-Path -LiteralPath (Join-Path $backupDir "$newest.manifest"))) { return }

    # It opens with the private half, and the manifest describes what is inside: the encrypted
    # file's hash, the plaintext dump's hash, and a dump pg_restore reads.
    $manifest = Read-Manifest (Join-Path $backupDir "$newest.manifest")
    $fileSum = (Get-FileHash -LiteralPath (Join-Path $backupDir "$newest.dump.gpg") -Algorithm SHA256).Hash.ToLowerInvariant()
    $open = 'export GNUPGHOME="$(mktemp -d)"; set -euo pipefail; gpg --batch --quiet --import /key/secret.asc; ' +
    "gpg --batch --quiet --decrypt /backups/$newest.dump.gpg > /tmp/dump; " +
    'echo "dump=$(sha256sum /tmp/dump | cut -c1-64)"; echo "tables=$(pg_restore --list /tmp/dump | grep -c " TABLE DATA ")"'
    $opened = Invoke-Native docker (@('run', '--rm', '--network', 'none', '--entrypoint', 'bash') + $owner + @(
            '--volume', "${keyDir}:/key:ro", '--volume', "${backupDir}:/backups:ro", "yalfan/db:$tag", '-c', (ConvertTo-ShellCommand $open)))
    $dumpSum = [regex]::Match($opened.Output, '(?m)^dump=([0-9a-f]{64})').Groups[1].Value
    $dataTables = [regex]::Match($opened.Output, '(?m)^tables=(\d+)').Groups[1].Value
    $rowKeys = @($manifest.Keys | Where-Object { $_ -like 'rows.*' })
    Add-Result 'the backup opens with the private key and matches its manifest' (
        $opened.ExitCode -eq 0 -and $fileSum -eq $manifest['file.sha256'] -and $dumpSum -eq $manifest['dump.sha256'] -and
        [int]"0$dataTables" -eq $rowKeys.Count -and $rowKeys.Count -gt 0 -and $manifest['release'] -eq $tag -and $manifest['migration']) (
        "file $fileSum vs $($manifest['file.sha256']); dump $dumpSum vs $($manifest['dump.sha256']); $dataTables tables vs $($rowKeys.Count) counted; release '$($manifest['release'])', migration '$($manifest['migration'])'; $($opened.Output)")

    # The rows it counted from the dump are the rows the database holds, table by table (nothing
    # writes to this stack now). One query, without double quotes, for Windows PowerShell's sake.
    $count = "SELECT n.nspname || '.' || c.relname || '=' || (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', n.nspname, c.relname), false, true, '')))[1]::text " +
    "FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.relkind = 'r' AND n.nspname NOT IN ('pg_catalog', 'information_schema') ORDER BY 1"
    $live = Invoke-Compose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-At', '-v', 'ON_ERROR_STOP=1', '--command', $count)
    $held = @($live.Output -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Sort-Object)
    $counted = @($rowKeys | ForEach-Object { "$($_.Substring(5))=$($manifest[$_])" } | Sort-Object)
    # The outer @() keeps an if's result an array, which Windows PowerShell's strict mode needs for .Count.
    $differ = @(if ($held.Count -eq 0 -or $counted.Count -eq 0) { 'nothing to compare' }
        else { Compare-Object $held $counted | ForEach-Object { "$($_.InputObject) ($(if ($_.SideIndicator -eq '<=') { 'database' } else { 'manifest' }))" } })
    Add-Result "the manifest counts each table's rows as the database holds them ($($counted.Count) tables)" (
        $live.ExitCode -eq 0 -and $held.Count -gt 0 -and $differ.Count -eq 0) ("$($live.Output) differ: $($differ -join ', ')")


    # A fourth, keeping one: no database backup kept was made before A and E went, so their backups go,
    # manifest, file and mark (ADR 0074); D's stays. And R's, its manifest now saying another key (as
    # after a new key pair), is made again for this one, and the old one never names the new file.
    $other = (& $readText "$photoR.manifest") -replace '(?m)^key=.*$', 'key=0000000000000000000000000000000000000000'
    [IO.File]::WriteAllText((Join-Path $photoDir "$photoR.manifest"), $other)
    Start-Sleep -Milliseconds 1100
    $fourth = Invoke-Compose ($run + @('-e', 'BACKUP_KEEP=1', 'backup'))
    $remade = Read-Manifest (Join-Path $photoDir "$photoR.manifest")
    $remadeSum = if (Test-Path -LiteralPath (Join-Path $photoDir "$photoR.tar.gpg")) { (Get-FileHash -LiteralPath (Join-Path $photoDir "$photoR.tar.gpg") -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
    Add-Result 'a photo taken off loses its backup once no backup kept here was made before it went, and one made for another key is made again' (
        $fourth.ExitCode -eq 0 -and
        $fourth.Output -match 'photos: 0 new, 1 made again, 1 held, 0 taken off and kept while a backup here names them, 2 removed, 1 in use with no folder' -and
        $remade['key'] -eq $databaseKey -and $remadeSum -eq $remade['file.sha256'] -and
        (& $listPhotos) -eq (& $expectPhotos (@($photoR, $photoD) | ForEach-Object { & $backupOf $_ }))) ("files: $(& $listPhotos); $($fourth.Output)")

    # A fifth: a photo the backup cannot read fails the run by its name (ADR 0074 point 10), the
    # night's dump in place all the same; a run that took it for one taken off would pass unseen
    # (found by the review). Then it goes.
    $unreadable = Invoke-Compose @('exec', '-T', 'api', 'bash', '-c', (ConvertTo-ShellCommand (
                "set -e; mkdir /photos/$photoF; printf 'secret' > /photos/$photoF/original.jpg; chmod 600 /photos/$photoF/original.jpg")))
    if ($unreadable.ExitCode -ne 0) { Add-Result 'a photo nobody else may read is put in' $false $unreadable.Output; return }
    Start-Sleep -Milliseconds 1100
    $fifth = Invoke-Compose ($run + @('-e', 'BACKUP_KEEP=1', 'backup'))
    $fifthName = [regex]::Match($fifth.Output, 'backup (yalfan-\d{8}T\d{6}Z): ').Groups[1].Value
    Add-Result 'a photo the backup cannot read fails the run by its name, the night''s dump in place' (
        $fifth.ExitCode -ne 0 -and $fifth.Output -match "the photo $photoF could not be backed up" -and $fifthName -and
        (Test-Path -LiteralPath (Join-Path $backupDir "$fifthName.manifest")) -and -not (Test-Path -LiteralPath (Join-Path $photoDir "$photoF.manifest"))) (
        "exit $($fifth.ExitCode); files: $(& $listPhotos); $($fifth.Output)")
    Invoke-Compose @('exec', '-T', 'api', 'rm', '-rf', "/photos/$photoF") | Out-Null
}

function Find-Gpg {
    # On Linux on the path; on Windows Git's own, beside git.
    $command = Get-Command gpg -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) {
        $beside = Join-Path (Split-Path -Parent (Split-Path -Parent $git.Source)) 'usr\bin\gpg.exe'
        if (Test-Path -LiteralPath $beside) { return $beside }
    }
    ''
}

function ConvertTo-GpgHome([string]$Gpg, [string]$Path) {
    # Git's gpg is an MSYS program: it takes D:\x and D:/x for relative paths in --homedir, and only
    # /d/x for the folder itself (as in restore.ps1).
    if ($Gpg -match '\\usr\\bin\\gpg\.exe\z' -and $Path -match '^([A-Za-z]):[\\/](.*)\z') {
        return '/' + $Matches[1].ToLowerInvariant() + '/' + ($Matches[2] -replace '\\', '/')
    }
    $Path
}

function Invoke-Restore([string]$Source, [string]$Name, [hashtable]$More = @{}) {
    # scripts/restore.ps1 itself, in this process, so the IBAN key goes to it as the developer's
    # would, unseen; its lines are kept for a failure's detail, and none of them reaches check.ps1,
    # which counts this script's own. Without a backup's name, the photos alone (-Photos in $More).
    $arguments = @{
        Source    = $Source
        Project   = $restoreProject
        GnuPgHome = (Join-Path $workDir 'gnupg')
    }
    if ($Name) {
        $arguments += @{
            Backup  = $Name
            Tag     = $tag
            IbanKey = (ConvertTo-SecureString $checkIbanKey -AsPlainText -Force)
            Keep    = $true
        }
    }
    $arguments += $More
    try {
        $lines = @(& (Join-Path $PSScriptRoot 'restore.ps1') @arguments *>&1 | ForEach-Object { "$_" })
        $code = $LASTEXITCODE
    }
    catch { $lines = @($_.Exception.Message); $code = 1 }
    [pscustomobject]@{ ExitCode = $code; Output = ($lines -join "`n") }
}

function Remove-RestoreStack {
    # The restore checks' second stack and the gpg home holding the throwaway private half.
    $restoreEnv = Join-Path $repoRoot "artifacts\restore\$restoreProject.env"
    if (Test-Path -LiteralPath $restoreEnv) {
        Invoke-Native docker @('compose', '--project-name', $restoreProject, '--file', $composeFile, '--env-file', $restoreEnv,
            'down', '--volumes', '--remove-orphans') | Out-Null
        Remove-Item -LiteralPath $restoreEnv
    }
    $gnupg = Join-Path $workDir 'gnupg'
    if (Test-Path -LiteralPath $gnupg) {
        $gpg = Find-Gpg
        if ($gpg) {
            $gpgconf = Join-Path (Split-Path -Parent $gpg) $(if ($onWindows) { 'gpgconf.exe' } else { 'gpgconf' })
            if (Test-Path -LiteralPath $gpgconf) { Invoke-Native $gpgconf @('--homedir', (ConvertTo-GpgHome $gpg $gnupg), '--kill', 'gpg-agent') | Out-Null }
        }
        Remove-Item -LiteralPath $gnupg -Recurse -Force
    }
}

function Invoke-RestoreChecks {
    # The restore (task 3.3b, ADR 0045 points 24 to 37): the backup the checks above left, restored by
    # scripts/restore.ps1 into a second stack of the same images, empty, the way the developer
    # restores a copy pulled off the server. It is decrypted on this machine with the run's
    # private half, in a gpg home of its own, as the developer's own gpg decrypts with his.
    $backupDir = Join-Path $workDir 'backups'
    $manifests = @(Get-ChildItem -LiteralPath $backupDir -Filter 'yalfan-*.manifest' -ErrorAction SilentlyContinue | Sort-Object Name)
    if ($manifests.Count -eq 0) { Add-Result 'a backup is left to restore' $false 'the backup checks above made none'; return }
    $name = $manifests[-1].BaseName

    # Whatever a run stopped half way left, first.
    Remove-RestoreStack
    $gpg = Find-Gpg
    $gnupg = Join-Path $workDir 'gnupg'
    New-Item -ItemType Directory -Path $gnupg | Out-Null
    if (-not $onWindows) { & chmod 700 $gnupg }
    $imported = if ($gpg) { Invoke-Native $gpg @('--homedir', (ConvertTo-GpgHome $gpg $gnupg), '--batch', '--quiet', '--import', (Join-Path $workDir 'backup-key\secret.asc')) }
    else { [pscustomobject]@{ ExitCode = 1; Output = 'gpg was not found' } }
    if ($imported.ExitCode -ne 0) { Add-Result "this machine's gpg takes the run's private key" $false $imported.Output; return }

    # A dump that is not the one the manifest describes: the encrypted file is right, the plaintext's
    # SHA-256 is not, so only the restore service can tell. Nothing may be restored.
    $wrongDir = Join-Path $workDir 'backups-wrong'
    if (Test-Path -LiteralPath $wrongDir) { Remove-Item -LiteralPath $wrongDir -Recurse -Force }
    New-Item -ItemType Directory -Path $wrongDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $backupDir "$name.dump.gpg") -Destination $wrongDir
    $manifestLines = [IO.File]::ReadAllLines((Join-Path $backupDir "$name.manifest")) |
        ForEach-Object { if ($_ -like 'dump.sha256=*') { 'dump.sha256=' + ('0' * 64) } else { $_ } }
    [IO.File]::WriteAllLines((Join-Path $wrongDir "$name.manifest"), [string[]]$manifestLines)
    $wrong = Invoke-Restore $wrongDir $name
    Remove-Item -LiteralPath $wrongDir -Recurse -Force
    Add-Result "a restore refuses a dump whose SHA-256 is not the manifest's, and restores nothing" (
        $wrong.ExitCode -ne 0 -and $wrong.Output -match "SHA-256 is [0-9a-f]{64} where the manifest says 0{64}") ($wrong.Output)

    # The backup itself, into the same stack, still empty: the rows of every table as the manifest
    # counted them, the migrations, and the contractor's IBAN read with the key it was sealed with.
    $restored = Invoke-Restore $backupDir $name
    Add-Result 'restore.ps1 restores the backup into an empty stack: the rows as the manifest counted, the migrations, the IBAN read with its key' (
        $restored.ExitCode -eq 0 -and $restored.Output -match '(?m)^Rows: \d+ tables, \d+ rows, each as the manifest counted' -and
        $restored.Output -match '(?m)^IBANs: 1 of 1 read with the key' -and $restored.Output -match "(?m)^Restored $name into ") ($restored.Output)

    # Again into it, now full: refused before anything is decrypted.
    $again = Invoke-Restore $backupDir $name
    Add-Result 'a restore refuses a database that is not empty, before decrypting' (
        $again.ExitCode -ne 0 -and $again.Output -match 'is not empty' -and $again.Output -notmatch 'Decrypting') ($again.Output)

    if ($restored.ExitCode -eq 0 -and $script:checkPhotos) { Invoke-PhotoRestoreChecks $restored $backupDir }

    # The source stack's own key, made fresh for the run, is not the one the IBAN was sealed with.
    $otherKey = Invoke-Compose @('--profile', 'restore', 'run', '--rm', '-T', 'check-ibans')
    Add-Result 'check-ibans fails with a key the IBANs were not written with' (
        $otherKey.ExitCode -ne 0 -and $otherKey.Output -match 'IBANs read with the configured key: 0 of 1') ($otherKey.Output)
}

function Invoke-RestoreCompose([string[]]$Arguments) {
    # docker compose for the restore checks' second stack, kept by restore.ps1 -Keep.
    $restoreEnv = Join-Path $repoRoot "artifacts\restore\$restoreProject.env"
    Invoke-Native docker (@('compose', '--project-name', $restoreProject, '--file', $composeFile, '--env-file', $restoreEnv) + $Arguments)
}

function Invoke-PhotoRestoreChecks($Restored, [string]$BackupDir) {
    # The photos given back (task 11.4l, ADR 0075). The restored database uses R, the API's own photo,
    # and D, the store's first page's (ADR 0087), whose folder was lost in the first stack; the backups here
    # hold R and D. (A, taken off, has no backup left by now: that a photo taken off never comes back is the
    # -Photos check's, with R.)
    $photoR = $script:checkPhotos.R
    $photoD = $script:checkPhotos.D
    $photoX = '019b4f00-0000-7000-8000-000000000011'
    $owner = if ($onWindows) { @('--user', '1000:1000') } else { $runAs }

    # Both in place as the API made them: R's files the first stack's own, byte for byte, with their
    # times to the second, the API's owner and modes; D's as they were written; nothing else.
    $compare = 'set -euo pipefail; ' +
    'echo "folders=$(ls -1 /restored | sort | paste -sd, -)"; ' +
    "list() { (cd `"`$1`" && stat -c '%n %s %Y %a %u' * && sha256sum *) | sort; }; " +
    "if [ `"`$(list /source/$photoR)`" = `"`$(list /restored/$photoR)`" ]; then echo same=yes; else echo same=no; fi; " +
    "echo `"d=`$(cat /restored/$photoD/original.jpg)|`$(cat /restored/$photoD/360.jpg)|`$(cat /restored/$photoD/360.avif)`"; " +
    'echo "files=$(stat -c "%u %a" /restored/*/* | sort -u | paste -sd, -)"; ' +
    'echo "folders.modes=$(stat -c "%u %a" /restored/* | sort -u | paste -sd, -)"; ' +
    "echo `"api=`$(stat -c '%u %a' /source/$photoR/original.jpg) `$(stat -c '%u %a' /source/$photoR)`""
    # What the restored stack's photos' volume holds, each value by its key; folders sorted here. A look
    # that fails has no folders= line, so no check below can take it for an empty volume.
    $look = {
        $ran = Invoke-Native docker (@('run', '--rm', '--network', 'none', '--entrypoint', 'bash') + $owner + @(
                '--volume', "${project}_photos:/source:ro", '--volume', "${restoreProject}_photos:/restored:ro",
                "yalfan/db:$tag", '-c', (ConvertTo-ShellCommand $compare)))
        $said = $ran.Output
        $values = @{ Output = $said; Seen = ($ran.ExitCode -eq 0 -and $said -match '(?m)^folders=') }
        foreach ($match in [regex]::Matches($said, '(?m)^([a-z.]+)=(.*)$')) { $values[$match.Groups[1].Value] = $match.Groups[2].Value.Trim() }
        $values['folders'] = (@("$($values['folders'])" -split ',' | Where-Object { $_ } | Sort-Object)) -join ','
        $values
    }
    $seen = & $look
    $api = "$($seen['api'])" -split ' '
    Add-Result 'a restore gives back the photos the restored database uses, as the API made them, with its owner and modes' (
        $Restored.Output -match '(?m)^Photos: 2 given back' -and $Restored.Output -match '(?m)^Photos: every photo the database uses is in place' -and
        $seen.Seen -and $seen['folders'] -eq ((@($photoR, $photoD) | Sort-Object) -join ',') -and $seen['same'] -eq 'yes' -and
        $seen['d'] -eq "original $photoD|small|smaller" -and $api.Count -eq 4 -and
        $seen['files'] -eq "$($api[0]) $($api[1])" -and $seen['folders.modes'] -eq "$($api[2]) $($api[3])") (
        "$($seen.Output); $($Restored.Output)")

    # Then in the restored stack, with its database whole: R taken off, D's folder lost, and X a photo in
    # use that no backup holds. Each run of -Photos sends only what is still missing.
    $changed = Invoke-RestoreCompose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-v', 'ON_ERROR_STOP=1', '--command',
        ("UPDATE product_photos SET removed_at = now() WHERE id = '$photoR'; " +
        "INSERT INTO product_photos (id, product_id, pattern_id, position, width, height, colours, added_at) " +
        "VALUES ('$photoX', '$($script:checkPhotos.Model)', '$($script:checkPhotos.Bag)', 3, 1, 1, '{}', now())"))
    $lost = Invoke-RestoreCompose @('--profile', 'restore', 'run', '--rm', '-T', '--no-deps', '--entrypoint', 'bash', 'restore-photos', '-c', "rm -rf /photos/$photoR /photos/$photoD")
    if ($changed.ExitCode -ne 0 -or $lost.ExitCode -ne 0) { Add-Result 'a photo is taken off and one lost in the restored stack' $false "$($changed.Output) $($lost.Output)"; return }
    $photosOnly = @{ Photos = $true }

    # Past -PhotoLimitMB (D's tar is 10 KB): nothing sent, D left for another run.
    $limited = Invoke-Restore $BackupDir '' ($photosOnly + @{ PhotoLimitMB = 0.005 })
    $seen = & $look
    Add-Result 'restore.ps1 -Photos sends no more than -PhotoLimitMB and says the rest wait for another run' (
        $limited.ExitCode -ne 0 -and $limited.Output -match '(?m)^Photos: none sent' -and
        $limited.Output -match "1 left for another run, past -PhotoLimitMB.*$photoD" -and $seen.Seen -and $seen['folders'] -eq '') (
        "$($seen.Output); $($limited.Output)")

    # A tar that is not its manifest's (the manifest's tar.sha256 changed): refused here, nothing sent.
    $wrongDir = Join-Path $workDir 'backups-wrong'
    if (Test-Path -LiteralPath $wrongDir) { Remove-Item -LiteralPath $wrongDir -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $wrongDir 'photos') | Out-Null
    Copy-Item -Path (Join-Path $BackupDir 'photos\*') -Destination (Join-Path $wrongDir 'photos')
    $wrongManifest = Join-Path $wrongDir "photos\$photoD.manifest"
    [IO.File]::WriteAllLines($wrongManifest, [string[]]([IO.File]::ReadAllLines($wrongManifest) |
                ForEach-Object { if ($_ -like 'tar.sha256=*') { 'tar.sha256=' + ('0' * 64) } else { $_ } }))
    $wrong = Invoke-Restore $wrongDir '' $photosOnly
    Remove-Item -LiteralPath $wrongDir -Recurse -Force
    $seen = & $look
    Add-Result "restore.ps1 -Photos refuses a photo whose tar is not its manifest's, before sending it" (
        $wrong.ExitCode -ne 0 -and $wrong.Output -match '(?m)^Photos: none sent' -and
        $wrong.Output -match "$photoD \(its tar's SHA-256 is [0-9a-f]{64} where its manifest says 0{64}\)" -and $seen.Seen -and $seen['folders'] -eq '') (
        "$($seen.Output); $($wrong.Output)")

    # The real backups: D given back, R never, though its backup is here; X named, with no backup.
    $photosBack = Invoke-Restore $BackupDir '' $photosOnly
    $seen = & $look
    Add-Result 'restore.ps1 -Photos gives back a photo lost while the database is whole, never one taken off, and names one with no backup' (
        $photosBack.ExitCode -ne 0 -and $photosBack.Output -match '(?m)^Photos: 2 the database uses have no folder, 1 of them with a backup' -and
        $photosBack.Output -match '(?m)^Photos: 1 given back' -and $photosBack.Output -match "1 with no backup here: .*$photoX" -and
        $seen.Seen -and $seen['folders'] -eq $photoD -and $seen['d'] -eq "original $photoD|small|smaller") ("$($seen.Output); $($photosBack.Output)")

    # Again: only X is missing, so nothing is sent; once its row is taken off, none is missing.
    $again = Invoke-Restore $BackupDir '' $photosOnly
    $removed = Invoke-RestoreCompose @('exec', '-T', 'db', 'psql', '--no-psqlrc', '--username', 'yalfan', '--dbname', 'yalfan', '-v', 'ON_ERROR_STOP=1', '--command',
        "UPDATE product_photos SET removed_at = now() WHERE id = '$photoX'")
    $none = Invoke-Restore $BackupDir '' $photosOnly
    Add-Result 'restore.ps1 -Photos sends again only the photos still missing, and passes once none is' (
        $again.ExitCode -ne 0 -and $again.Output -match '(?m)^Photos: 1 the database uses have no folder, 0 of them with a backup' -and
        $again.Output -match '(?m)^Photos: none sent' -and $removed.ExitCode -eq 0 -and
        $none.ExitCode -eq 0 -and $none.Output -match '(?m)^Photos: none the database uses lacks its folder') ("$($again.Output) | $($removed.Output) | $($none.Output)")
}

function Get-ScriptText([string]$File, [string]$Variable) {
    # The here-string a script gives a variable, read without running the script.
    $tree = [System.Management.Automation.Language.Parser]::ParseFile($File, [ref]$null, [ref]$null)
    $given = $tree.Find({
            param($node)
            $node -is [System.Management.Automation.Language.AssignmentStatementAst] -and "$($node.Left)" -eq "`$$Variable"
        }, $true)
    $text = if ($given) { $given.Find({ param($node) $node -is [System.Management.Automation.Language.StringConstantExpressionAst] }, $true) }
    if (-not $text) { throw "$File gives `$$Variable no text." }
    $text.Value -replace "`r", ''
}

function Invoke-TurnChecks {
    # One deploy at a time (task 3.10c, ADR 0086): the two scripts deploy.ps1 runs on the server, as they
    # are, in a container of the database's image (bash and flock are what they need) with a docker that
    # only answers, and waits in `compose up` while a file says so. The other project's deploy is a
    # stand-in that keeps the contract written in deploy/server-turn.sh with lines of its own, not with
    # ours, since that is how it will.
    $turnDir = Join-Path $workDir 'turn'
    if (Test-Path -LiteralPath $turnDir) { Remove-Item -LiteralPath $turnDir -Recurse -Force }
    New-Item -ItemType Directory -Path $turnDir | Out-Null
    $deploy = Join-Path $PSScriptRoot 'deploy.ps1'
    $turn = [IO.File]::ReadAllText((Join-Path $repoRoot 'deploy\server-turn.sh'))
    # "services: {}", the release's compose, in base64 as deploy.ps1 gives it.
    $given = "compose_new='c2VydmljZXM6IHt9Cg=='`n" + $turn + (Get-ScriptText $deploy 'imagesOf') + "`n"
    $files = @{
        'survey.sh' = $given + (Get-ScriptText $deploy 'survey')
        'start.sh'  = $given + (Get-ScriptText $deploy 'start')
        'docker'    = @'
#!/bin/bash
echo "$*" >> /tmp/docker.log
case "$*" in
    'compose up '*)
        touch /tmp/up
        while [ -e /tmp/hold ]; do sleep 0.1; done
        [ ! -e /tmp/broken ] ;;
    # What the release needs, the store too unless /tmp/storeless says it is one from before it; and what
    # is here: everything, until /tmp/held names it.
    *' config --images')
        cat > /dev/null
        if [ -e /tmp/unset ]; then echo 'required variable STORE_HOST is missing a value: Set it' >&2; exit 1; fi
        if [ -e /tmp/unread ]; then echo 'failed to read .env: line 3: unterminated quoted value "a-key' >&2; exit 1; fi
        for name in api db proxy store; do
            if [ "$name" = store ] && [ -e /tmp/storeless ]; then continue; fi
            echo "yalfan/$name:$YALFAN_TAG"
        done ;;
    # And in the release's compose as it is started: which services, and which containers there are.
    *' config --quiet') [ ! -e /tmp/unread ] || { echo 'failed to read .env: line 3: unterminated quoted value "a-key' >&2; exit 1; } ;;
    'compose config --services') printf '%s\n' migrate db api proxy; [ -e /tmp/storeless ] || echo store ;;
    'ps --all '*) [ ! -e /tmp/runs ] || cat /tmp/runs ;;
    'image inspect '*) [ ! -e /tmp/held ] || grep -qxF -- "${*: -1}" /tmp/held ;;
    'save '*)
        rm -rf /tmp/saved; mkdir -p /tmp/saved/blobs/sha256
        for image in "${@:2}"; do
            grep -qxF -- "$image" /tmp/held || { echo "no such image: $image" >&2; exit 1; }
            echo "$image" > "/tmp/saved/blobs/sha256/$(echo "$image" | sha256sum | cut -c1-64)"
        done
        tar -c -C /tmp/saved blobs ;;
esac
'@
        'try.sh'    = @'
#!/bin/bash
set -uo pipefail
export HOME=/tmp/home PATH="/tmp/bin:$PATH"
app=/tmp/app; lock="$HOME/server-turn/lock"; log="$HOME/server-turn/log"
mkdir -p "$HOME" "$app" /tmp/bin
install -m 755 /turn/docker /tmp/bin/docker
printf 'YALFAN_TAG=first\n' > "$app/.env"
echo 'services: { first: {} }' > "$app/compose.yml"
running() { sed -n 's/^YALFAN_TAG=//p' "$app/.env"; }
wait_for() { for _ in $(seq 1 100); do [ -e "$1" ] && return; sleep 0.1; done; echo "$1 never came"; }
begin() { rm -f /tmp/up; touch /tmp/hold; setsid bash /turn/start.sh "$1" "$app" > "/tmp/$1.out" 2>&1 & wait_for /tmp/up; }
one() { tr '\n' ' ' < "$1"; echo; }

# Ours while ours runs: refused at the look, refused at the start, nothing changed, the file sent kept.
sent=yalfan-second-0123456789ab.tar.gz
echo sent > "$app/$sent"
begin one
bash /turn/survey.sh second "$app" lend > /tmp/out 2>&1; echo "look=$? $(one /tmp/out)"
before="$(cat "$app/compose.yml"; wc -l < /tmp/docker.log)"
bash /turn/start.sh second "$app" "$sent" 0 > /tmp/out 2>&1; echo "start=$? $(one /tmp/out)"
[ "$before" = "$(cat "$app/compose.yml"; wc -l < /tmp/docker.log)" ] && echo "untouched=$(running)"
# The other project's, by the contract's own words: the turn is taken for it too.
flock --nonblock "$lock" true; echo "theirs=$?"
rm /tmp/hold; wait $!; echo "first=$? $(running)"
[ -f "$app/$sent" ] && echo "file=kept"
bash /turn/survey.sh one "$app" lend > /tmp/out 2>&1; echo "after=$? $(one /tmp/out)"

# Theirs while theirs runs, then ours once it has ended.
( exec 8<> "$lock"; flock --nonblock 8 && echo 'personalsite deploy v1.2.3, since 2026-12-25T10:20:03Z' > "$lock"
  touch /tmp/theirs; while [ -e /tmp/theirs ]; do sleep 0.1; done; : > "$lock" ) &
wait_for /tmp/theirs
bash /turn/start.sh third "$app" > /tmp/out 2>&1; echo "guest=$? $(running) $(one /tmp/out)"
rm /tmp/theirs; wait $!
bash /turn/start.sh third "$app" > /tmp/out 2>&1; echo "next=$? $(running)"

# One that fails gives the turn back; so does one killed or ended by a signal, and the next says so.
touch /tmp/broken
bash /turn/start.sh fourth "$app" > /tmp/out 2>&1; echo "broken=$?"
rm /tmp/broken
begin fifth
kill -KILL -- "-$!"; wait $! 2> /dev/null; rm /tmp/hold
bash /turn/start.sh sixth "$app" > /tmp/out 2>&1; echo "killed=$? $(running) $(one /tmp/out)"
begin seventh
kill -TERM -- "-$!"; wait $! 2> /dev/null; rm /tmp/hold
bash /turn/start.sh eighth "$app" > /tmp/out 2>&1; echo "ended=$? $(running) $(one /tmp/out)"
[ -s "$lock" ] || echo "name=gone"
sed 's/^/log: /' "$log"

# Which images (ADR 0062 point 18). A server that runs a release without the store, as before 11.2d: a
# release with it is missing there, whether nothing of it is held or all but the store's, and the running
# one lends what it has; a rollback to one without it asks for three. And a setting .env lacks is said at
# the look, before an upload.
printf 'YALFAN_TAG=old\n' > "$app/.env"
printf 'yalfan/%s\n' api:old db:old proxy:old > /tmp/held
look() { bash /turn/survey.sh "$1" "$app" lend 2>&1 | awk '/^[0-9a-f]+$/ && length($0) == 64 { n++; next } { print } END { print n + 0 " blobs" }' | tr '\n' ' '; echo; }
echo "new=$(look new)"
printf 'yalfan/%s\n' api:new db:new proxy:new >> /tmp/held
echo "partly=$(look new)"
bash /turn/start.sh new "$app" > /tmp/out 2>&1; echo "storeless start=$? $(running)"
touch /tmp/storeless; echo "back=$(look old)"; rm /tmp/storeless
echo yalfan/store:new >> /tmp/held; echo "all=$(look new)"
touch /tmp/unset; echo "unset=$(look new)"; rm /tmp/unset

# What a release does not run is stopped as it starts (the store, on the way back to one without it), and
# nothing else is, neither as that release starts nor as one with a store does. And a .env that compose
# cannot read is said without the line it cannot read, at the look and at the start.
printf '%s\n' 'c1 migrate' 'c2 db' 'c3 api' 'c4 proxy' 'c5 store' > /tmp/runs
gone() { : > /tmp/docker.log; bash /turn/start.sh "$1" "$app" > /tmp/out 2>&1; echo "$? $(running) $(grep -E '^(stop|rm|compose up) ' /tmp/docker.log | tr '\n' ';')"; }
echo "with a store=$(gone new)"
touch /tmp/storeless; echo "without=$(gone old)"; rm /tmp/storeless
touch /tmp/unread; echo "unread=$(look new)"
bash /turn/start.sh new "$app" > /tmp/out 2>&1; echo "unread start=$? $(running) $(one /tmp/out)"
'@
    }
    foreach ($name in $files.Keys) { [IO.File]::WriteAllText((Join-Path $turnDir $name), ($files[$name] -replace "`r", '') + "`n") }
    $ran = Invoke-Native docker @('run', '--rm', '--network', 'none', '--entrypoint', 'bash', '--volume', "${turnDir}:/turn:ro", "yalfan/db:$tag", '/turn/try.sh')
    Remove-Item -LiteralPath $turnDir -Recurse -Force
    $said = $ran.Output
    $time = '\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ'
    $taken = "Another deploy has this server's turn: yalfan deploy one, since $time\. Nothing was changed\."
    Add-Result 'a deploy started while another runs is refused by its name, before its upload and after, and changes nothing' (
        $said -match "(?m)^look=75 $taken" -and $said -match "(?m)^start=75 $taken" -and
        $said -match '(?m)^untouched=one$' -and $said -match '(?m)^file=kept$' -and
        $said -match '(?m)^first=0 one$' -and $said -match '(?m)^after=0 images-present') $said
    Add-Result "the server's turn holds between Yalfan and the personal site, both ways" (
        $said -match '(?m)^theirs=1$' -and
        $said -match '(?m)^guest=75 one Another deploy has this server''s turn: personalsite deploy v1\.2\.3, since' -and
        $said -match '(?m)^next=0 third$') $said
    $cut = 'NOTE: the deploy before this one was cut off.*: yalfan deploy'
    Add-Result 'a deploy that fails, is killed or is ended by a signal gives the turn back, and the next one says it was cut off' (
        $said -match '(?m)^broken=1$' -and $said -match "(?m)^killed=0 sixth $cut fifth, since $time\." -and
        $said -match "(?m)^ended=0 eighth $cut seventh, since $time\." -and
        $said -match '(?m)^name=gone$') $said
    $expected = @('yalfan deploy one: started', 'yalfan deploy one: done', 'yalfan deploy third: started', 'yalfan deploy third: done',
        'yalfan deploy fourth: started', 'yalfan deploy fourth: failed (exit 1)', 'yalfan deploy fifth: started',
        'yalfan deploy fifth, since TIME: cut off, it never said its end', 'yalfan deploy sixth: started', 'yalfan deploy sixth: done',
        'yalfan deploy seventh: started', 'yalfan deploy seventh, since TIME: cut off, it never said its end', 'yalfan deploy eighth: started', 'yalfan deploy eighth: done')
    $logged = @([regex]::Matches($said, "(?m)^log: $time (.*)$") | ForEach-Object { $_.Groups[1].Value.Trim() -replace $time, 'TIME' })
    Add-Result "each deploy's start and end is a line of the server's log" (($logged -join '|') -eq ($expected -join '|')) $said
    Add-Result 'a deploy asks for the images its release runs, the store only where it has one, borrows from a release without it, and names a missing setting first' (
        $said -match '(?m)^new=images-missing lend old 3 blobs' -and $said -match '(?m)^partly=images-missing lend old 3 blobs' -and
        $said -match '(?m)^storeless start=1 old$' -and $said -match '(?m)^back=images-present 0 blobs' -and
        $said -match '(?m)^all=images-present 0 blobs' -and $said -match '(?m)^unset=refused it has no STORE_HOST; add it') $said
    Add-Result 'a release that has no store stops the one the release before left running, and nothing else' (
        $said -match '(?m)^with a store=0 new compose up [^;]*;$' -and
        $said -match '(?m)^without=0 old stop c5;rm c5;compose up [^;]*;$') $said
    Add-Result 'a deploy whose .env cannot be read says so without the line, which may hold a key' (
        $said -match '(?m)^unread=refused compose cannot read it' -and $said -match '(?m)^unread start=4 old .*compose cannot read it' -and
        $said -notmatch 'a-key') $said
}

function Get-LoggedErrors([string]$Service) {
    # Serilog's errors ("[18:32:00 ERR] ...") and a native library's ("Error: ...") in one service's
    # log. One is expected: on a new database EF Core reads __EFMigrationsHistory before it has
    # made it, and logs that failed query as an error before going on.
    # On the server only the error lines come back, with the next three for the migrate step's
    # exception: while the log provider is on, the API's log holds login codes, which stay there.
    $pattern = '^(\[[0-9:]{8} (ERR|FTL)\]|Error: |Unhandled exception)'
    # The outer @() keeps one line an array: an if hands a one-line result on as a bare string,
    # and Windows PowerShell's strict mode refuses .Count on that (seen when the server's log
    # had no error line at all).
    $lines = @(if ($remote) {
            $context = if ($Service -eq 'migrate') { '-A3 ' } else { '' }
            (Invoke-Server "cd $Directory && docker compose logs --no-color --no-log-prefix $Service | grep -E $context'$pattern' || true").Output -split "`n"
        }
        else { (Invoke-Compose @('logs', '--no-color', '--no-log-prefix', $Service)).Output -split "`n" })
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '^(\[\d{2}:\d{2}:\d{2} (ERR|FTL)\]|Error: |Unhandled exception)') { continue }
        $next = if ($i + 1 -lt $lines.Count) { $lines[($i + 1)..([Math]::Min($i + 3, $lines.Count - 1))] -join ' ' } else { '' }
        if ($Service -eq 'migrate' -and $lines[$i] -match 'Failed executing DbCommand' -and $next -match 'FROM "__EFMigrationsHistory"') { continue }
        "${Service}: $($lines[$i])"
    }
}

function Test-Port([string]$HostName, [int]$Port) {
    # Whether a TCP connection opens within four seconds; a port ufw drops just times out.
    $client = New-Object Net.Sockets.TcpClient
    try { return ($client.ConnectAsync($HostName, $Port).Wait(4000) -and $client.Connected) }
    catch { return $false }
    finally { $client.Dispose() }
}

function Invoke-ServerChecks {
    # The certificate Let's Encrypt issued, checked by this machine's own trust store, and far
    # enough from expiry: Caddy renews 30 days ahead, so fewer than 20 days left means renewal is
    # failing, and with HSTS an expired certificate locks every browser out with no way past it.
    # Each site's own: Caddy renews them apart, and the app's alone fails if its DNS record goes,
    # while the site checks above would pass until the day it expired (10.4f).
    # The personal site's names too, where the server serves it (ADR 0078), read from the proxy as
    # it runs: none before 3.10, and personal.localhost where .env names none.
    $given = Invoke-Compose @('exec', '-T', 'proxy', 'printenv', 'PERSONAL_HOSTS')
    $personal = @(if ($given.ExitCode -eq 0) {
            $given.Output -split '[,\s]+' | Where-Object { $_ -match '^[A-Za-z0-9.-]+$' -and $_ -notlike '*.localhost' }
        })
    foreach ($name in @($sites | ForEach-Object { $_.Host }) + @(if ($storeRuns) { $storeHost }) + $personal) {
        $label = "${name}: the certificate is publicly trusted"
        $client = New-Object Net.Sockets.TcpClient
        try {
            if (-not $client.ConnectAsync($name, 443).Wait(10000)) { throw "no connection to ${name}:443" }
            $tls = New-Object Net.Security.SslStream($client.GetStream(), $false)
            try {
                $tls.AuthenticateAsClient($name)
                $certificate = New-Object Security.Cryptography.X509Certificates.X509Certificate2($tls.RemoteCertificate)
                $daysLeft = [int][Math]::Floor(($certificate.NotAfter.ToUniversalTime() - [DateTime]::UtcNow).TotalDays)
                $issuer = $certificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $true)
                Add-Result "$label ($issuer, $daysLeft days left)" ($daysLeft -ge 20) "$daysLeft days left: is Caddy renewing?"
            }
            finally { $tls.Dispose() }
        }
        catch { Add-Result $label $false $_.Exception.Message }
        finally { $client.Dispose() }
    }

    # That site itself is its own project's to check; here, that its names lead to this server, since
    # one still on another host could answer well there while Caddy asks in vain for its certificate
    # here; that something answers; and that the proxy's own names still lead to Yalfan.
    Write-Host "note  the personal site's names on this server: $(if ($given.ExitCode -ne 0) { 'none, a release before 3.10' } elseif ($personal) { $personal -join ', ' } else { 'none in PERSONAL_HOSTS' })"
    foreach ($name in $personal) {
        $led = @(foreach ($one in $name, $panelHost) {
                try { @([Net.Dns]::GetHostAddresses($one) | ForEach-Object { $_.IPAddressToString } | Sort-Object) -join ' ' } catch { "no address for $one" }
            })
        Add-Result "${name}: its DNS record leads to this server" ($led[0] -eq $led[1]) "$name and $panelHost do not have the same address"
        $answer = Invoke-Http "https://$name/"
        Add-Result "${name}: the personal site answers" ($answer.Status -ge 200 -and $answer.Status -lt 500) "$($answer.Status) $($answer.Error)"
    }
    if ($given.ExitCode -eq 0) { Test-ProxyNames }

    # One wrong code from this machine, the only one a run sends from outside: after the burst
    # above it still gets the wrong-code answer, so whoever logs in from this connection, the
    # office's one day, is not shut out by the check (ADR 0008 point 58).
    $own = Invoke-Http "$httpsBase/panel/auth/login" -Method POST `
        -Body '{"mobileNumber":"09120000112","code":"000000"}' -Headers @{ 'X-Forwarded-For' = '203.0.113.7' }
    Add-Result 'the burst of logins leaves this machine free to log in' (
        $own.Status -ge 400 -and $own.Status -lt 500 -and $own.Status -ne 429) (
        "$($own.Status) $($own.Body) $($own.Error)$(if ($own.Status -eq 429) { ': were ten codes tried from this connection in the last ten minutes?' })")

    # The API logs each visitor's own address, not Docker's gateway or the proxy (ADR 0008 point
    # 23), nor the one a client claims: that try, sent with a forged X-Forwarded-For, was logged
    # with the address the server sees this machine's ssh connection come from. Someone else's
    # wrong code in the same minute is logged beside it, so the address is looked for among them.
    $seen = (Invoke-Server 'echo "${SSH_CLIENT%% *}"').Output.Trim()
    $addresses = @(Get-LoginAddresses)
    Add-Result "the API logs this machine's own IPv4 address" ($seen -and $addresses -contains $seen -and $addresses -notcontains '203.0.113.7') (
        "logged: $($addresses -join ', '); the server sees this machine as '$seen'")

    # IPv6 is checked once the panel has an AAAA record; until then no visitor reaches it over IPv6.
    $inet6 = (Invoke-Server 'ip -6 addr show scope global | grep -c inet6 || true').Output.Trim()
    Write-Host "note  the server has $inet6 public IPv6 address(es); the panel has no AAAA record, so IPv6 waits for one (ADR 0008)"

    # Only ssh, HTTP and HTTPS are open to the world. Docker opens a published port whatever ufw
    # says, so the database, the API, Docker's own API and Caddy's admin must not be. Decided by
    # the server's own listening sockets, beyond its loopback addresses, because that does not
    # depend on the network the check runs from.
    $sockets = @((Invoke-Server "ss -Htln | awk '{print `$4}'").Output -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $public = @($sockets | Where-Object { $_ -notmatch '^(127\.|\[::1\]|\[::ffff:127\.)' } |
            ForEach-Object { ($_ -split ':')[-1] } | Select-Object -Unique | Sort-Object { [int]$_ })
    $extra = @($public | Where-Object { @('22', '80', '443') -notcontains $_ })
    Add-Result 'the server listens only on 22, 80 and 443 beyond itself' ($extra.Count -eq 0 -and $public.Count -gt 0) (
        "listening on: $($public -join ', ')")

    # And from outside, unless this network fakes connections: from some, every TCP connection
    # seems to open, a box on the way answering for any address (seen 1405/09/18 from the
    # developer's home), and a probe proves nothing. The control is a port nothing on the server
    # listens on, by the sockets above, on the server itself: 192.0.2.1 was the control until
    # 3.2, when the same network faked the server's ports but not that unrouted address.
    # Were it ever to listen, the check of the sockets above fails first.
    $control = 47811
    if (Test-Port $panelHost $control) {
        Write-Host "note  this network opens every TCP connection, even to the server's closed port $control, so ports are not probed from here"
    }
    else {
        $open = @(22, 80, 443 | Where-Object { -not (Test-Port $panelHost $_) })
        Add-Result 'ports 22, 80 and 443 answer from outside' ($open.Count -eq 0) "closed: $($open -join ', ')"
        $exposed = @(5432, 5433, 8080, 2375, 2376, 2019 | Where-Object { Test-Port $panelHost $_ })
        Add-Result 'no other port answers from outside (5432, 5433, 8080, 2375, 2376, 2019)' ($exposed.Count -eq 0) "open: $($exposed -join ', ')"
    }
}

function Invoke-ReleaseCheck {
    # The release the server runs, read from its running services rather than from .env, which
    # holds the keys: one tag for all of them, the API's ASP.NET Core runtime (its base image's
    # ASPNET_VERSION), and how long ago the images were built, by the label build-images.ps1 sets
    # (Docker's own time for an image built before 3.9). Past -MaxImageAge days the monthly rebuild
    # is due (ADR 0008 points 45 to 50): a warning, since nothing here changed.
    $label = 'the release the server runs'
    $read = Invoke-Server ("cd $Directory`n" + @'
set -eu
for id in $(docker compose ps --quiet); do docker inspect --format '{{.Config.Image}}' "$id"; done | sort -u |
while read -r image; do
    printf 'image|%s|%s|%s\n' "$image" \
        "$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.created"}}' "$image")" \
        "$(docker image inspect --format '{{.Created}}' "$image")"
    case "$image" in
        yalfan/api:*) printf 'runtime|%s\n' "$(docker image inspect --format '{{range .Config.Env}}{{println .}}{{end}}' "$image" |
            sed -n 's/^ASPNET_VERSION=//p')" ;;
    esac
done
'@)
    $lines = @($read.Output -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    # Only whole lines: strict mode refuses an index past an array's end.
    $images = @($lines | Where-Object { $_ -like 'image|*' -and @($_ -split '\|').Count -eq 4 } | ForEach-Object {
            $fields = $_ -split '\|'
            $labelled = ConvertFrom-ImageTime $fields[2]
            [pscustomobject]@{
                Name = $fields[1]
                Tag = ($fields[1] -split ':')[-1]
                Built = if ($labelled) { $labelled } else { ConvertFrom-ImageTime $fields[3] }
                Labelled = [bool]$labelled
            }
        })
    $runtime = @($lines | Where-Object { $_ -like 'runtime|*' } | ForEach-Object { ($_ -split '\|')[1] }) -join ''
    $tags = @($images | ForEach-Object { $_.Tag } | Sort-Object -Unique)
    if ($read.ExitCode -ne 0 -or $images.Count -eq 0 -or @($images | Where-Object { -not $_.Built }).Count -gt 0) {
        Add-Result $label $false "could not read the running services' images: $($read.Output)"
        return
    }
    if ($tags.Count -ne 1) {
        Add-Result "$label`: one tag for every service" $false "the services run $($images.Name -join ', ')"
        return
    }
    $oldest = ($images | Sort-Object Built | Select-Object -First 1).Built
    $days = ([DateTime]::UtcNow - $oldest).TotalDays
    $whole = [int][Math]::Floor($days)
    $source = if (@($images | Where-Object { -not $_.Labelled }).Count -gt 0) { ', by Docker''s own time (built before 3.9)' } else { '' }
    $runtimeText = if ($runtime) { "ASP.NET Core $runtime" } else { 'ASP.NET Core not read' }
    $name = "the server runs $($tags[0]) ($runtimeText), its images built $whole day(s) ago$source"
    if ($days -gt $MaxImageAge) {
        Add-Warning $name "past $MaxImageAge days, the monthly rebuild is due: ./scripts/deploy.ps1 -Rebuild (docs/server.md, part 2)"
    }
    else { Add-Result "$name; the rebuild is due past $MaxImageAge" $true '' }
}

function Invoke-DiskCheck {
    # The server's disk (task 3.9b, ADR 0008 points 51 to 55): how full each filesystem is that
    # holds the system, Docker's data (the images and the database's volume) and the application's
    # directory (the backups), as df counts it: used against used and available, the blocks kept for
    # root left out. Past -MaxDiskUse percent it says WARN: a full disk stops PostgreSQL's writes, so
    # the warning comes while there is room to act; a warning, not a failure, as the images' age
    # (point 48). Then the releases whose images the server holds, against the last three of the
    # history the deploy keeps: an older one still held is a removal that failed, said here because
    # the deploy's own note scrolls past.
    $read = Invoke-Server (@'
set -euo pipefail
for path in / "$(docker info --format '{{.DockerRootDir}}')" /var/lib/containerd APPDIR; do
    if [ -e "$path" ]; then df -Pk "$path" | awk 'NR > 1 { print "disk|" $6 "|" $2 "|" $3 "|" $4 }'; fi
done
docker system df --format '{{.Type}}|{{.Size}}' | sed 's/^/docker|/'
docker image ls --format '{{.Repository}}:{{.Tag}}' | sed -nE 's#^yalfan/(api|db|proxy|store):([A-Za-z0-9._-]+)$#held|\2#p'
if [ -f APPDIR/releases ]; then
    tac APPDIR/releases | awk '/^[A-Za-z0-9._-]+$/ && !seen[$0]++ && n < 3 { print "kept|" $0; n++ }'
fi
'@ -replace 'APPDIR', $Directory)
    $lines = @($read.Output -split "`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    $disks = @($lines | Where-Object { $_ -match '^disk\|(/\S*)\|(\d+)\|(\d+)\|(\d+)$' } | ForEach-Object {
            $fields = $_ -split '\|'
            $used = [double]$fields[3]
            $free = [double]$fields[4]
            [pscustomobject]@{
                Mount = $fields[1]
                Size = [double]$fields[2]
                Used = $used
                # As df rounds it: up, so 80.1 is 81.
                Percent = if ($used + $free -gt 0) { [int][Math]::Ceiling($used * 100 / ($used + $free)) } else { 0 }
            }
        } | Sort-Object Mount -Unique)
    # A filesystem's line that does not read is a failure, not one disk fewer (found by the review).
    $unread = @($lines | Where-Object { $_ -like 'disk|*' -and $_ -notmatch '^disk\|(/\S*)\|(\d+)\|(\d+)\|(\d+)$' })
    if ($read.ExitCode -ne 0 -or $disks.Count -eq 0 -or $unread.Count -gt 0) {
        Add-Result "the server's disk" $false "could not read it: $($read.Output)"
        return
    }
    $docker = @{}
    foreach ($line in $lines) { if ($line -match '^docker\|([^|]+)\|(\S+)$') { $docker[$Matches[1]] = $Matches[2] } }
    $gib = { param($kib) [Math]::Round($kib / 1MB, 1).ToString([Globalization.CultureInfo]::InvariantCulture) }
    $each = @($disks | ForEach-Object { "$($_.Mount) $(& $gib $_.Used) of $(& $gib $_.Size) GiB used ($($_.Percent)%)" }) -join '; '
    $inDocker = @(foreach ($type in 'Images', 'Local Volumes') { if ($docker.ContainsKey($type)) { "$($type.ToLowerInvariant()) $($docker[$type])" } }) -join ', '
    $name = "the server's disk: $each$(if ($inDocker) { "; Docker's $inDocker" })"
    $full = @($disks | Where-Object { $_.Percent -gt $MaxDiskUse })
    if ($full.Count -gt 0) {
        Add-Warning $name "past $MaxDiskUse%: see what grew (docker system df, du -sh $Directory/backups) before it fills (docs/server.md, part 2)"
    }
    else { Add-Result "$name; WARN past $MaxDiskUse%" $true '' }

    $held = @($lines | Where-Object { $_ -like 'held|*' } | ForEach-Object { ($_ -split '\|')[1] } | Sort-Object -Unique)
    $kept = @($lines | Where-Object { $_ -like 'kept|*' } | ForEach-Object { ($_ -split '\|')[1] })
    if ($kept.Count -lt 3) {
        Write-Host "note  the server holds the images of $($held.Count) release(s) ($($held -join ', ')); the deploy's history ($Directory/releases) names $($kept.Count) of the 3 it needs before it removes any"
        return
    }
    $older = @($held | Where-Object { $kept -notcontains $_ })
    if ($older.Count -gt 0) {
        Add-Warning "the server holds the images of releases older than the last three ($($kept -join ', '), the running one first)" (
            "still held: $($older -join ', '); the deploy said why it could not remove them; docker image rm them once nothing uses them")
    }
    else { Add-Result "the server holds the images of the last three releases only: $($kept -join ', '), the running one first" $true '' }
}

function Invoke-HostChecks {
    # The machine's own setup (docs/server.md, part 1; ADR 0008 point 42), so that a change made by
    # hand or by an update shows at the next check instead of waiting to be found. Read as yalfan,
    # without sudo; what only root can read (ufw's rules, root's key and password, sshd -T) is the
    # runbook's own check, done by hand in step 16.

    # ssh takes keys only. Read from this connection's own handshake: the server names the methods
    # it would take after the client's first, empty try, so no failed login is made for fail2ban
    # to count against this machine.
    $handshake = Invoke-Native ssh @('-v', '-o', 'BatchMode=yes', $Server, 'true')
    $offered = [regex]::Match($handshake.Output, 'Authentications that can continue: (\S+)')
    Add-Result 'ssh takes keys only, no password' ($offered.Success -and $offered.Groups[1].Value -eq 'publickey') (
        "offered: $(if ($offered.Success) { $offered.Groups[1].Value } else { 'nothing seen' })")

    $facts = @{}
    # One line per fact; the directory is a plain path (checked above), so it is written in.
    $probe = @'
echo "active=$(systemctl is-active fail2ban ufw apt-daily.timer apt-daily-upgrade.timer | paste -sd,)"
echo "enabled=$(systemctl is-enabled fail2ban ufw apt-daily.timer apt-daily-upgrade.timer | paste -sd,)"
echo "ufw=$(sed -n 's/^ENABLED=//p' /etc/ufw/ufw.conf)"
echo "jail=$(fail2ban-client -d 2>/dev/null | grep -c "'add', 'sshd'")"
echo "upgrades=$(apt-config dump APT::Periodic::Unattended-Upgrade | sed -n 's/.*"\(.*\)";/\1/p')"
echo "swap=$(swapon --show=NAME --noheadings | paste -sd,)"
echo "swappiness=$(cat /proc/sys/vm/swappiness)"
echo "directory=$(stat -c '%a %U' APPDIR)"
echo "env=$(stat -c '%a %U' APPDIR/.env)"
echo "docker=$(getent group docker | cut -d: -f4)"
echo "sudo=$(getent group sudo | cut -d: -f4)"
echo "logins=$(getent passwd | awk -F: '$7 !~ /(nologin|false|sync)$/ {print $1}' | sort | paste -sd,)"
echo "reboot=$(test -e /var/run/reboot-required && echo yes || echo no)"
echo "backuptimer=$(systemctl is-active yalfan-backup.timer),$(systemctl is-enabled yalfan-backup.timer 2>/dev/null)"
echo "backuprun=$(systemctl show --property=Result --value yalfan-backup.service),$(systemctl show --property=ExecMainStatus --value yalfan-backup.service),$(systemctl show --property=ExecMainStartTimestampMonotonic --value yalfan-backup.service)"
echo "backupunits=$(cat /etc/systemd/system/yalfan-backup.service /etc/systemd/system/yalfan-backup.timer 2>/dev/null | sha256sum | cut -c1-64)"
echo "backupdir=$(stat -c '%a %U' APPDIR/backups 2>/dev/null)"
newest="$(find APPDIR/backups -maxdepth 1 -type f -name 'yalfan-*.manifest' -printf '%f\n' 2>/dev/null | sort | tail -n 1)"
echo "backupnewest=$newest"
if [ -n "$newest" ]; then
    dump="APPDIR/backups/${newest%.manifest}.dump.gpg"
    echo "backupcount=$(find APPDIR/backups -maxdepth 1 -type f -name 'yalfan-*.manifest' | wc -l)"
    echo "backupage=$(( ($(date +%s) - $(stat -c %Y "APPDIR/backups/$newest")) / 60 ))"
    echo "backupsum=$(echo "$(sed -n 's/^file\.sha256=//p' "APPDIR/backups/$newest")  $dump" | sha256sum --check --status 2>/dev/null && echo ok || echo bad)"
    echo "backupkey=$(sed -n 's/^key=//p' "APPDIR/backups/$newest")"
    echo "backupmodes=$(stat -c '%a %U' "APPDIR/backups/$newest" "$dump" 2>/dev/null | sort -u | paste -sd,)"
fi
photos=APPDIR/backups/photos
echo "photodir=$(stat -c '%a %U' "$photos" 2>/dev/null)"
if [ -d "$photos" ]; then
    echo "photocount=$(find "$photos" -maxdepth 1 -type f -name '*.manifest' | wc -l)"
    echo "photomodes=$(find "$photos" -maxdepth 1 -type f \( -name '*.manifest' -o -name '*.tar.gpg' -o -name '*.gone' -o -name status \) -printf '%m %u\n' | sort -u | paste -sd,)"
    echo "photogone=$(find "$photos" -maxdepth 1 -type f -name '*.gone' | wc -l)"
    echo "photostatus=$(sed -n 's/^created=//p' "$photos/status" 2>/dev/null)"
    echo "photomissing=$(sed -n 's/^missing=//p' "$photos/status" 2>/dev/null)"
    echo "photomissingids=$(sed -n 's/^missing\.ids=//p' "$photos/status" 2>/dev/null)"
    echo "photokeys=$(find "$photos" -maxdepth 1 -type f -name '*.manifest' -exec sed -n 's/^key=//p' {} + | sort -u | paste -sd,)"
fi
# The photos made before the newest backup began, read from their volume by the backup's own
# service (yalfan sees no volume); each must have its own backup.
if [ -n "$newest" ]; then
    echo "backupcreated=$(sed -n 's/^created=//p' "APPDIR/backups/$newest")"
    since="$(date -u -d "$(sed -n 's/^created=//p' "APPDIR/backups/$newest")" +%s)"
    if made="$(cd APPDIR && docker compose --profile backup run --rm --no-deps -T --entrypoint find backup \
        /photos -mindepth 1 -maxdepth 1 -type d ! -newermt "@$since" -printf '%f\n' 2>/dev/null)"; then
        ids="$(printf '%s\n' "$made" | grep -E '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$' || true)"
        echo "photosmade=$(printf '%s' "$ids" | grep -c . || true)"
        missing=0
        for id in $ids; do [ -e "$photos/$id.manifest" ] || missing=$((missing + 1)); done
        echo "photosmissing=$missing"
    else
        echo "photosmade=unread"
    fi
fi
'@ -replace 'APPDIR', $Directory
    foreach ($line in (Invoke-Server $probe).Output -split "`n") {
        if ($line -match '^([a-z]+)=(.*)$') { $facts[$Matches[1]] = $Matches[2].Trim() }
    }
    function Get-Fact([string]$Name) { if ($facts.ContainsKey($Name)) { $facts[$Name] } else { '' } }

    # The daily install is started by apt's two timers; unattended-upgrades.service is only the
    # helper that lets an install finish at shutdown, so it proves nothing (found by the review).
    Add-Result "fail2ban, ufw and apt's daily timers run, and start on boot" (
        (Get-Fact 'active') -eq 'active,active,active,active' -and (Get-Fact 'enabled') -eq 'enabled,enabled,enabled,enabled' -and
        (Get-Fact 'ufw') -eq 'yes') (
        "fail2ban, ufw, apt-daily.timer, apt-daily-upgrade.timer active: $(Get-Fact 'active'); enabled: $(Get-Fact 'enabled'); ufw.conf ENABLED=$(Get-Fact 'ufw')")
    # Read from the configuration (fail2ban-client -d): that the jail runs needs root, step 16.
    Add-Result "fail2ban's ssh jail is configured, and security updates are set to install daily" (
        (Get-Fact 'jail') -eq '1' -and (Get-Fact 'upgrades') -eq '1') (
        "sshd jail: $(Get-Fact 'jail'); APT::Periodic::Unattended-Upgrade: $(Get-Fact 'upgrades')")
    Add-Result 'the swap file is on, with swappiness 10' ((Get-Fact 'swap') -eq '/swapfile' -and (Get-Fact 'swappiness') -eq '10') (
        "swap: $(Get-Fact 'swap'); swappiness: $(Get-Fact 'swappiness')")
    Add-Result "$Directory is 750 and its .env 600, both yalfan's" (
        (Get-Fact 'directory') -eq '750 yalfan' -and (Get-Fact 'env') -eq '600 yalfan') (
        "directory: $(Get-Fact 'directory'); .env: $(Get-Fact 'env')")
    # Each of these is root by another name, so each holds yalfan alone.
    Add-Result 'only yalfan can log in, and only yalfan is in docker and sudo' (
        (Get-Fact 'logins') -eq 'root,yalfan' -and (Get-Fact 'docker') -eq 'yalfan' -and (Get-Fact 'sudo') -eq 'yalfan') (
        "accounts with a shell: $(Get-Fact 'logins'); docker: $(Get-Fact 'docker'); sudo: $(Get-Fact 'sudo')")
    if ((Get-Fact 'reboot') -eq 'yes') {
        Write-Host 'note  the server waits for a reboot after its security updates; reboot it at a quiet hour (docs/server.md)'
    }

    # The nightly backup (ADR 0045; docs/server.md, step 15). A failed run, a timer turned off, or
    # a backup that stopped coming shows here, until alerts come with 14.3. The units are copied
    # by hand with sudo, so a change to them in the repository waits for that copy; the check says
    # so rather than letting the two drift apart.
    # systemd answers success,0 for a unit that has not run since boot, so a run that failed before
    # a reboot would read as a success (found by the review). A unit that has not run since boot
    # is said so, and the age of the newest backup below speaks for it.
    $runFacts = @((Get-Fact 'backuprun') -split ',')
    $ranSinceBoot = $runFacts.Count -eq 3 -and $runFacts[2] -ne '0' -and $runFacts[2] -ne ''
    $lastRun = if ($ranSinceBoot) { "result $($runFacts[0]), exit status $($runFacts[1])" } else { 'none since boot' }
    Add-Result "the nightly backup's timer runs and starts on boot, and its last run since boot succeeded" (
        (Get-Fact 'backuptimer') -eq 'active,enabled' -and $runFacts.Count -eq 3 -and
        (-not $ranSinceBoot -or ($runFacts[0] -eq 'success' -and $runFacts[1] -eq '0'))) (
        "yalfan-backup.timer: $(Get-Fact 'backuptimer'); last run: $lastRun (journalctl -q -u yalfan-backup)")
    if (-not $ranSinceBoot) { Write-Host 'note  the backup has not run since the server booted; the age of the newest backup is the check' }
    $units = New-Object IO.MemoryStream
    foreach ($name in 'yalfan-backup.service', 'yalfan-backup.timer') {
        $bytes = [IO.File]::ReadAllBytes((Join-Path $repoRoot "deploy\systemd\$name"))
        $units.Write($bytes, 0, $bytes.Length)
    }
    $sha = [Security.Cryptography.SHA256]::Create()
    $expected = (-join ($sha.ComputeHash($units.ToArray()) | ForEach-Object { $_.ToString('x2') }))
    $sha.Dispose()
    Add-Result "the installed backup units are the repository's (deploy/systemd)" ((Get-Fact 'backupunits') -eq $expected) (
        'they differ, or are not installed: copy them as docs/server.md, step 15, says')
    $age = Get-Fact 'backupage'
    $minutes = 0
    $dated = [int]::TryParse($age, [ref]$minutes) -and $minutes -ge 0
    Add-Result 'the newest backup is less than 26 hours old and matches its manifest' (
        (Get-Fact 'backupnewest') -and $dated -and $minutes -lt 26 * 60 -and (Get-Fact 'backupsum') -eq 'ok') (
        "newest: '$(Get-Fact 'backupnewest')', $age minutes old, hash $(Get-Fact 'backupsum')")
    # Each backup names the key it was made for; the expected one is in the repository.
    $expected = Get-ExpectedBackupKey
    Add-Result 'the newest backup is encrypted for the expected key (deploy/db/backup-key.fingerprint)' (
        $expected -and (Get-Fact 'backupkey') -eq $expected) ("newest made for '$(Get-Fact 'backupkey')', expected '$expected'")
    Add-Result "$Directory/backups is 700 and each backup 600, all yalfan's" (
        (Get-Fact 'backupdir') -eq '700 yalfan' -and (-not (Get-Fact 'backupnewest') -or (Get-Fact 'backupmodes') -eq '600 yalfan')) (
        "directory: '$(Get-Fact 'backupdir')'; newest backup's files: '$(Get-Fact 'backupmodes')'")
    if (Get-Fact 'backupnewest') {
        Write-Host "note  $(Get-Fact 'backupcount') backup(s) on the server, the newest $(Get-Fact 'backupnewest'); copy them here with ./scripts/backup-pull.ps1"
    }

    # The photos' (ADR 0074): taken by the same run, after the dump, whose status says it finished
    # them for the newest backup; a photo made before that backup began and still without its own is
    # one the night could not read. Their folder comes with the first backup of a release from 11.4e
    # on. After a new key pair, the photos are made again for it the next night.
    $photoKeys = Get-Fact 'photokeys'
    $photoModes = Get-Fact 'photomodes'
    Add-Result "the newest backup took the photos too, every photo made before it has its own, for the expected key; $Directory/backups/photos 700, its files 600, all yalfan's" (
        (Get-Fact 'photodir') -eq '700 yalfan' -and (Get-Fact 'photostatus') -and (Get-Fact 'photostatus') -eq (Get-Fact 'backupcreated') -and
        (Get-Fact 'photosmissing') -eq '0' -and (-not $photoKeys -or $photoKeys -eq $expected) -and (-not $photoModes -or $photoModes -eq '600 yalfan')) (
        "folder: '$(Get-Fact 'photodir')' (none before the first backup of a release from 11.4e: take one by hand, docs/server.md, part 2); " +
        "photos taken by the backup of '$(Get-Fact 'photostatus')', the newest made '$(Get-Fact 'backupcreated')'; " +
        "made before the newest backup: $(Get-Fact 'photosmade'), without a backup: '$(Get-Fact 'photosmissing')'; keys: '$photoKeys', expected '$expected'; files: '$photoModes'")
    # A photo the database still uses whose folder is gone shows a gap in the store: a volume lost, or
    # a removal stopped half way. Its backup is kept for good until it is given back (found by the review).
    Add-Result 'no photo the database uses has lost its folder' ((Get-Fact 'photomissing') -eq '0') (
        "$(Get-Fact 'photomissing') in use with no folder: $(Get-Fact 'photomissingids'); give them back from their backups (11.4l), or take them off in the panel")
    if (Get-Fact 'photodir') {
        Write-Host "note  $(Get-Fact 'photocount') photo(s) backed up on the server, $(Get-Fact 'photogone') of them taken off and kept while a backup names them; copied here with the backups"
    }
}

if ($remote) {
    New-Item -ItemType Directory -Path $workDir -Force | Out-Null
    $reach = Invoke-Server "cd $Directory && docker compose version"
    if ($reach.ExitCode -ne 0) {
        Add-Result "ssh reaches $Server and Docker answers in $Directory" $false $reach.Output
        exit 1
    }
    Invoke-Checks
    Invoke-ServerChecks
    Invoke-HostChecks
    Invoke-ReleaseCheck
    Invoke-DiskCheck
    Invoke-MemoryCheck
    $passed = @($results | Where-Object { $_ }).Count
    $warned = if ($warnings) { ", $warnings with a warning (WARN above)" } else { '' }
    Write-Host "$passed of $($results.Count) server checks passed$warned."
    if ($results -contains $false) {
        # Not copied here: while the log provider is on, the API's log holds login codes.
        Write-Host "The services' logs stay on the server: ssh $Server, then cd $Directory && docker compose logs --tail 200"
        exit 1
    }
    exit 0
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue) -or (Invoke-Native docker @('info', '--format', '{{.ServerVersion}}')).ExitCode -ne 0) {
    Add-Result 'Docker is running' $false 'start Docker and run again'
    exit 1
}

New-Item -ItemType Directory -Path $workDir -Force | Out-Null
$composeLog = Join-Path $checkDir 'stack-compose.log'
if (Test-Path -LiteralPath $composeLog) { Remove-Item -LiteralPath $composeLog }

# A stack left running by -Keep, or by a run stopped half way, is stopped with its own .env
# first, because deploy/new-env.sh never replaces one.
if (Test-Path -LiteralPath $envFile) {
    Invoke-Compose @('down', '--volumes', '--remove-orphans') | Out-Null
    Remove-Item -LiteralPath $envFile
}

# The .env is made by deploy/new-env.sh, the script that makes the server's (docs/server.md, step
# 13), so every push proves it still fills what the compose needs: fresh secrets every run, never
# a development key, deleted with the stack. It runs in the database image's base, which has bash
# and coreutils as the server does, and on Linux as this machine's user, so the file stays
# readable here. These lines replace the example's.
$overrides = @(
    "YALFAN_TAG=$tag",
    "PANEL_HOST=$panelHost",
    "APP_HOST=$appHost",
    "STORE_HOST=$storeHost",
    # The personal site's names, two as on the server (ADR 0078).
    "PERSONAL_HOSTS=$($personalHosts -join ', ')",
    'KAVENEGAR_API_KEY=stack-check-placeholder-not-a-key',
    # An owner account, so the API's start writes to the database as yalfan_app.
    'OWNER_FULL_NAME=Stack Check',
    'OWNER_MOBILE=09120000001',
    "HTTP_PUBLISH=127.0.0.1:$HttpPort",
    "HTTPS_PUBLISH=127.0.0.1:$HttpsPort",
    # Made, filled and deleted by the backup's checks (Invoke-BackupChecks).
    "BACKUP_DIR=$((Join-Path $workDir 'backups') -replace '\\', '/')"
)
$baseImage = (Select-String -LiteralPath (Join-Path $repoRoot 'deploy\db\Dockerfile') -Pattern '^FROM\s+(\S+)').Matches[0].Groups[1].Value
$runAs = if ($onWindows) { @() } else { @('--user', "$((& id -u | Out-String).Trim()):$((& id -g | Out-String).Trim())") }
$newEnv = @('run', '--rm', '-i', '--network', 'none', '--entrypoint', 'bash') + $runAs + @(
    '--volume', "$(Join-Path $repoRoot 'deploy'):/deploy:ro", '--volume', "${workDir}:/out",
    $baseImage, '/deploy/new-env.sh', '/deploy/.env.example', '/out/stack.env')
$made = Invoke-Native docker $newEnv $overrides
$written = @{}
if ($made.ExitCode -eq 0 -and (Test-Path -LiteralPath $envFile)) {
    foreach ($line in [IO.File]::ReadAllLines($envFile)) {
        if ($line -match '^([A-Z][A-Z0-9_]*)=(.*)$') { $written[$Matches[1]] = $Matches[2] }
    }
}
$lengths = @{ POSTGRES_PASSWORD = 48; YALFAN_APP_PASSWORD = 48; JWT_SIGNING_KEY = 64; IBAN_ENCRYPTION_KEY = 44 }
$wrong = @($lengths.Keys | Where-Object { -not $written.ContainsKey($_) -or $written[$_].Length -ne $lengths[$_] })
$wrong += @($overrides | Where-Object { $_ -match '^([A-Z0-9_]+)=(.*)$' -and $written[$Matches[1]] -cne $Matches[2] } |
        ForEach-Object { ($_ -split '=')[0] })
# The mode is read on Linux, so CI checks it on every push; Windows has no such mode to read.
$mode = if ($onWindows) { 'not checked on Windows' } elseif (Test-Path -LiteralPath $envFile) { (& stat -c '%a' $envFile | Out-String).Trim() } else { 'none' }
$modeName = if ($onWindows) { 'its mode not checked on Windows' } else { 'mode 600' }
Add-Result "deploy/new-env.sh writes the .env: fresh secrets, the given lines, $modeName" (
    $made.ExitCode -eq 0 -and $wrong.Count -eq 0 -and ($onWindows -or $mode -eq '600')) (
    "exit $($made.ExitCode), wrong or missing: $($wrong -join ', '), mode $mode; $($made.Output)")
if ($results -contains $false) {
    Write-Host "0 of 1 stack checks passed."
    exit 1
}

# And it never replaces one: the server's holds the passwords its database knows.
$before = (Get-FileHash -LiteralPath $envFile).Hash
$again = Invoke-Native docker $newEnv $overrides
Add-Result 'deploy/new-env.sh refuses to replace an existing .env' (
    $again.ExitCode -ne 0 -and (Get-FileHash -LiteralPath $envFile).Hash -eq $before) "exit $($again.ExitCode): $($again.Output)"

$started = $false
try {
    # A stack left by an earlier run with -Keep, or by one that was stopped half way.
    Invoke-Compose @('down', '--volumes', '--remove-orphans') | Out-Null

    $built = $true
    try { & (Join-Path $PSScriptRoot 'build-images.ps1') -Tag $tag -Save:$Ship }
    catch { $built = $false; $buildError = $_.Exception.Message }
    Add-Result 'the four images build' $built $(if (-not $built) { $buildError })

    if ($built -and $Ship) {
        $file = Join-Path $repoRoot "artifacts\images\yalfan-$tag.tar.gz"
        $removed = Invoke-Native docker (@('image', 'rm') + $images)
        $loaded = Invoke-Native docker @('load', '--input', $file)
        Remove-Item -LiteralPath $file
        $built = $removed.ExitCode -eq 0 -and $loaded.ExitCode -eq 0
        Add-Result 'the shipped file loads on its own' $built "$($removed.Output) $($loaded.Output)"
    }

    if ($built) {
        # The time each image was built, which the server check reads for its age (ADR 0008 point
        # 47). The label's name in the template's own backticks, since Windows PowerShell mangles
        # double quotes on their way to docker; and never through ConvertFrom-Json, which in
        # PowerShell 7 turns the time into a DateTime (it failed every CI run, task 3.9d).
        $format = '{{index .Config.Labels `org.opencontainers.image.created`}}'
        $undated = @(foreach ($image in $images) {
                $read = Invoke-Native docker @('image', 'inspect', '--format', $format, $image)
                if ($read.ExitCode -ne 0 -or -not (ConvertFrom-ImageTime $read.Output.Trim())) { "$image has '$($read.Output)'" }
            })
        Add-Result 'each image carries the time it was built (org.opencontainers.image.created)' (
            $undated.Count -eq 0) ($undated -join ', ')
    }

    if ($built) { Invoke-TurnChecks }

    if ($built) {
        $up = Invoke-Compose @('up', '--detach', '--wait', '--wait-timeout', '240')
        $started = $true
        Add-Result 'the stack starts from its images and turns healthy' ($up.ExitCode -eq 0) $up.Output
    }
    if ($started -and $up.ExitCode -eq 0) {
        # Caddy makes its local root when it starts; give it a moment. Read with cat, because
        # `compose cp` could take a Windows drive letter for a container's name.
        $root = $null
        for ($i = 0; $i -lt 20; $i++) {
            $root = Invoke-Compose @('exec', '-T', 'proxy', 'cat', '/data/caddy/pki/authorities/local/root.crt')
            if ($root.ExitCode -eq 0 -and $root.Output -match 'BEGIN CERTIFICATE') { break }
            Start-Sleep -Seconds 1
        }
        $issued = $root.ExitCode -eq 0 -and $root.Output -match 'BEGIN CERTIFICATE'
        Add-Result "Caddy made its own root for $panelHost" $issued $root.Output
        if ($issued) {
            [IO.File]::WriteAllText($rootCertificate, $root.Output.Trim() + "`n")
            Invoke-Checks
        }
        Invoke-BackupChecks
        Invoke-RestoreChecks
    }
}
finally {
    $failed = $results -contains $false
    if ($started -and $failed) {
        [IO.File]::WriteAllText($composeLog, (Invoke-Compose @('logs', '--no-color', '--timestamps')).Output)
        Write-Host "The services' logs: artifacts\check\stack-compose.log"
    }
    Invoke-Native docker @('rm', '--force', "$project-personalsite") | Out-Null
    if ($Keep -and $started) {
        Write-Host "The stack is running: https://${panelHost}:$HttpsPort/, https://${appHost}:$HttpsPort/ and https://${storeHost}:$HttpsPort/ (Caddy's own certificate, so the browser warns)."
        Write-Host "Stop it with: docker compose --project-name $project down --volumes"
    }
    else {
        Invoke-Compose @('down', '--volumes', '--remove-orphans') | Out-Null
        foreach ($file in $envFile, $rootCertificate) { if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file } }
    }
    # The backups, the throwaway key that opens them and the restore's stack never outlive the run,
    # -Keep or not.
    Remove-RestoreStack
    foreach ($dir in (Join-Path $workDir 'backups'), (Join-Path $workDir 'backup-key')) {
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    }
}

$passed = @($results | Where-Object { $_ }).Count
Write-Host "$passed of $($results.Count) stack checks passed."
if ($results -contains $false) { exit 1 }
exit 0
