<#
.SYNOPSIS
    Asks a service's models the assistant's questions, and says how many each got right.

.DESCRIPTION
    How the model of the how-to's assistant is chosen (task 3.11, ADR 0092): the same questions, in the
    words people use (scripts/assistant-questions.json, each with the pieces of the how-to that answer
    it, or none), asked through the API's own code, so what is tried is what the panel would show.

    It costs a few hundred to a few thousand Toman of the service's credit for each model. Set a ceiling on the
    key at the service first.

    The key is asked for unseen, given to the trial alone and forgotten: it is never shown, written to a
    file or put in a command line. Run it yourself, from a PowerShell window; never send a key in a chat.

    Each model's answers go to artifacts/assistant/<service>-<model>.json (not in git), with the time and the
    tokens of each. Nothing is sent but the how-to and the questions of that file; no database is needed.

    Works in Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.

.PARAMETER Service
    parsinx (Gemma 4 26B and Qwen4 35B, on its own cards in Iran) or hibana (gpt-oss-20b, the same).

.PARAMETER Model
    One model by the name the service gives it, in place of the service's list here.

.PARAMETER ReasoningEffort
    How long a model that thinks before it answers may think, sent only when given. For one that ends with no
    answer, its tokens used up by thinking; whatever chose the model is what the server is set to.

.EXAMPLE
    ./scripts/assistant-trial.ps1 -Service parsinx

.EXAMPLE
    ./scripts/assistant-trial.ps1 -Service hibana -ReasoningEffort low
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('parsinx', 'hibana')]
    [string]$Service,
    [string]$Model,
    [ValidateSet('low', 'medium', 'high')]
    [string]$ReasoningEffort
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# Prices in Toman for a million tokens, in and out, as the services wrote them on 1405/10/06: only for the line
# that says what the trial and a question cost.
$services = @{
    parsinx = @{
        Url = 'https://parsinx.ir/api/ai/v1'
        Models = [ordered]@{
            'gemma-4-26b-a4b-qat' = @(6000, 50000)
            'qwen4-35b-a3b' = @(6000, 80000)
        }
    }
    hibana = @{
        Url = 'https://api-ai.hibanacloud.ir/v1'
        Models = [ordered]@{
            'openai/gpt-oss-20b' = @(62000, 198000)
        }
    }
}

$chosen = $services[$Service]
$models = if ($Model) { @($Model) } else { @($chosen.Models.Keys) }
$questions = Join-Path $PSScriptRoot 'assistant-questions.json'
$out = Join-Path $root 'artifacts/assistant'
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host 'Building the API...'
$api = Join-Path $root 'src/Yalfan.Api'
& dotnet build $api --verbosity quiet --nologo
if ($LASTEXITCODE -ne 0) {
    throw 'The API did not build.'
}

$typed = Read-Host -AsSecureString "The $Service key (not shown as you type or paste it)"
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($typed)
$failed = $false
$before = @{}
$names = 'ASPNETCORE_ENVIRONMENT', 'Assistant__Url', 'Assistant__ApiKey', 'Assistant__Model', 'Assistant__ReasoningEffort'
foreach ($name in $names) {
    $before[$name] = [Environment]::GetEnvironmentVariable($name)
}

try {
    $key = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer).Trim()
    if (-not $key) {
        throw 'No key was typed.'
    }

    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Assistant__Url = $chosen.Url
    $env:Assistant__ApiKey = $key
    $env:Assistant__ReasoningEffort = $ReasoningEffort

    foreach ($each in $models) {
        $effort = if ($ReasoningEffort) { "-$ReasoningEffort" } else { '' }
        $report = Join-Path $out ("$Service-$each$effort.json" -replace '[/\\:]', '-')
        if (Test-Path $report) {
            Remove-Item $report
        }

        Write-Host ''
        Write-Host "Asking $each (a minute or two)..."
        $env:Assistant__Model = $each
        & dotnet run --project $api --no-build --no-launch-profile -- try-assistant $questions $report
        if ($LASTEXITCODE -ne 0) {
            $failed = $true
        }

        if (-not (Test-Path $report)) {
            continue
        }

        $results = (Get-Content -Raw -Encoding UTF8 $report | ConvertFrom-Json).results
        $price = $chosen.Models[$each]
        if ($price -and $results) {
            $in = ($results | Measure-Object -Property inputTokens -Sum).Sum
            $answered = ($results | Measure-Object -Property outputTokens -Sum).Sum
            $cost = ($in * $price[0] + $answered * $price[1]) / 1000000
            Write-Host ('  about {0:N0} Toman in all, {1:N0} for a question' -f $cost, ($cost / @($results).Count))
        }

        Write-Host "  $report"
    }
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    $key = $null
    foreach ($name in $names) {
        [Environment]::SetEnvironmentVariable($name, $before[$name])
    }
}

if ($failed) {
    exit 1
}
