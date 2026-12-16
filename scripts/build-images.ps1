<#
.SYNOPSIS
    Builds the production images and, with -Save, the file that is shipped to the server.

.DESCRIPTION
    Four images with one tag (ADR 0008):
      yalfan/api    src/Yalfan.Api/Dockerfile, run as the migrate step and as the API
      yalfan/db     deploy/db: PostgreSQL 18 that creates the API's role on its first start
      yalfan/proxy  deploy/proxy: Caddy with the built panel and the workers' and contractors' app
      yalfan/store  deploy/store: the store's server, Next.js (ADR 0062)
    The store's is built and checked with the others, but not shipped until the store goes public
    (11.7): the server runs no store until then (deploy/compose.yml, its profile), so the file
    holds the other three, and a release sends nothing it does not run.
    The tag is the commit, so the tag in the server's .env says exactly what runs and rolling back
    is naming the previous one. A tree with uncommitted changes is refused unless -Tag names
    another tag, because its images are not that commit. A commit built again on fresh base images
    for the monthly rebuild is tagged with the commit and the build's date, <commit>-<yyyymmdd>
    (deploy.ps1 -Rebuild, ADR 0008 point 45).

    Each image carries the time it was built, as the label org.opencontainers.image.created (UTC),
    which the server check reads to say how old the running images are (ADR 0008 point 47).
    Docker's own creation time cannot say it: a build whose base images had not changed comes
    whole from the cache, with the creation time of the first.

    With -Save the base images are pulled fresh first, for their security fixes, and the images the
    server runs are written with docker save, gzipped, to artifacts/images/yalfan-<tag>.tar.gz. The base
    images' layers are inside it, so the server loads it with `docker load -i` and pulls nothing
    from Docker Hub, which can drop from an Iranian data centre.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII: Windows PowerShell
    reads a file without a byte order mark in the ANSI code page.

.PARAMETER Tag
    The tag to build; the commit's first 12 characters by default.

.PARAMETER Save
    Also write the file to ship.

.EXAMPLE
    ./scripts/build-images.ps1 -Save
#>
[CmdletBinding()]
param(
    [string]$Tag,
    [switch]$Save
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot

function Invoke-Native {
    # Stops on a failed exit code. stderr is left alone: docker prints its progress there, and in
    # Windows PowerShell a redirected stderr line under 'Stop' would end the script.
    param([string]$Command, [string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "'$Command $($Arguments -join ' ')' failed with exit code $LASTEXITCODE." }
}

Push-Location -LiteralPath $repoRoot
try {
    $commit = (& git rev-parse HEAD).Trim()
    $dirty = [bool](& git status --porcelain)
    if (-not $Tag) {
        if ($dirty) {
            throw 'The tree has uncommitted changes, so its images would not be the commit their tag names. Commit first, or pass -Tag.'
        }
        $Tag = $commit.Substring(0, 12)
    }
    $revision = if ($dirty) { "$commit-dirty" } else { $commit }

    # linux/amd64 like the server; no provenance attestation, which only a registry reads and
    # which would make the shipped file bigger. A label changes only the image's small config, so
    # the layers still come from the cache and a deploy still lends them.
    $created = [DateTime]::UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
    $common = @('build', '--platform', 'linux/amd64', '--provenance=false',
        '--label', "org.opencontainers.image.revision=$revision",
        '--label', "org.opencontainers.image.created=$created")
    if ($Save) { $common += '--pull' }

    $images = @("yalfan/api:$Tag", "yalfan/db:$Tag", "yalfan/proxy:$Tag", "yalfan/store:$Tag")
    Invoke-Native docker ($common + @('--file', 'src/Yalfan.Api/Dockerfile', '--tag', $images[0], '.'))
    Invoke-Native docker ($common + @('--tag', $images[1], 'deploy/db'))
    Invoke-Native docker ($common + @('--file', 'deploy/proxy/Dockerfile', '--tag', $images[2], '.'))
    Invoke-Native docker ($common + @('--file', 'deploy/store/Dockerfile', '--tag', $images[3], '.'))
    Write-Host "Built $($images -join ', ')."
    # What the server runs, and so what is shipped: not the store's until 11.7 (above).
    $shipped = $images[0..2]

    if ($Save) {
        $directory = Join-Path $repoRoot 'artifacts\images'
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        $tar = Join-Path $directory "yalfan-$Tag.tar"
        $file = "$tar.gz"
        Invoke-Native docker (@('save', '--output', $tar) + $shipped)

        # .NET's gzip, because a PowerShell pipe would read docker's bytes as text.
        $source = [IO.File]::OpenRead($tar)
        try {
            $target = [IO.File]::Create($file)
            try {
                $gzip = New-Object IO.Compression.GZipStream($target, [IO.Compression.CompressionLevel]::Optimal)
                try { $source.CopyTo($gzip) } finally { $gzip.Dispose() }
            }
            finally { $target.Dispose() }
        }
        finally { $source.Dispose() }
        Remove-Item -LiteralPath $tar

        $megabytes = [Math]::Round((Get-Item -LiteralPath $file).Length / 1MB)
        Write-Host "Saved $file ($megabytes MiB). On the server: docker load -i $(Split-Path -Leaf $file), then YALFAN_TAG=$Tag in .env."
    }
}
finally {
    Pop-Location
}
