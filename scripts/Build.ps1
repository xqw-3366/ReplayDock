param([string]$DotnetPath='dotnet', [switch]$MediaTests)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$project=Split-Path $PSScriptRoot -Parent
Push-Location $project
try {
    & $DotnetPath restore src/ReplayDock.App --locked-mode -p:Platform=x64
    if($LASTEXITCODE -ne 0){throw 'Restore failed'}
    & $DotnetPath build src/ReplayDock.App -c Release -p:Platform=x64 --no-restore
    if($LASTEXITCODE -ne 0){throw 'Build failed'}
    & $DotnetPath restore tests/ReplayDock.Tests --locked-mode
    if($LASTEXITCODE -ne 0){throw 'Test restore failed'}
    & $DotnetPath run --project tests/ReplayDock.Tests -c Release --no-restore
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
    & $DotnetPath restore tests/ReplayDock.AppTests --locked-mode -p:Platform=x64
    if($LASTEXITCODE -ne 0){throw 'UI test restore failed'}
    $extra=@(); if($MediaTests){$extra+= '--library-media'}
    & $DotnetPath run --project tests/ReplayDock.AppTests -c Release -p:Platform=x64 --no-restore -- $project (Join-Path $project 'artifacts/qa') @extra
    if($LASTEXITCODE -ne 0){throw 'UI tests failed'}
} finally {Pop-Location}
