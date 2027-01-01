param(
    [string]$DotnetPath='dotnet',
    [string]$OutputRoot=''
)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$project=Split-Path $PSScriptRoot -Parent
if(!$OutputRoot){$OutputRoot=Join-Path $project 'artifacts-single-file'}
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$version=([xml](Get-Content -LiteralPath (Join-Path $project 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$name="ReplayDock-v$version-win-x64"
$dest=Join-Path $OutputRoot $name
$exe=Join-Path $dest 'ReplayDock.exe'
$zip=Join-Path $OutputRoot "$name-single-exe.zip"
if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath $zip)){throw '输出已存在。请使用新的 -OutputRoot。'}
New-Item -ItemType Directory -Path $dest -Force | Out-Null
Push-Location $project
try {
    & $DotnetPath restore src/ReplayDock.App --locked-mode -r win-x64 -p:Platform=x64 -p:SelfContained=true
    if($LASTEXITCODE -ne 0){throw 'Restore failed'}
    & $DotnetPath publish src/ReplayDock.App -c Release -p:Platform=x64 -r win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $dest
    if($LASTEXITCODE -ne 0){throw 'Publish failed'}
    Get-ChildItem -LiteralPath $dest -File | Where-Object { $_.Name -ne 'ReplayDock.exe' } | Remove-Item -Force
    if(!(Test-Path -LiteralPath $exe)){throw '单文件发布缺少 ReplayDock.exe'}
    & (Join-Path $PSScriptRoot 'Test-Portable.ps1') -ExePath $exe -WorkRoot (Join-Path $OutputRoot 'verification')
    Compress-Archive -LiteralPath $exe -DestinationPath $zip -CompressionLevel Optimal
    $hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $OutputRoot 'SHA256SUMS.txt'),"$hash  $name/ReplayDock.exe"+[Environment]::NewLine)
    Write-Output $exe
} finally {Pop-Location}
