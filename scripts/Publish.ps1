param(
    [string]$DotnetPath='dotnet',
    [string]$OutputRoot='',
    [switch]$SkipTests
)
$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$project=Split-Path $PSScriptRoot -Parent
if(!$OutputRoot){$OutputRoot=Join-Path $project 'artifacts'}
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$version=([xml](Get-Content -LiteralPath (Join-Path $project 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
$name="ReplayDock-v$version-win-x64"
$dest=Join-Path $OutputRoot $name
$zip="$dest.zip"
if((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath $zip)){
    throw '输出已存在。请先手动移走旧产物，或使用新的 -OutputRoot。'
}
Push-Location $project
try {
    if(!$SkipTests){& (Join-Path $PSScriptRoot 'Build.ps1') -DotnetPath $DotnetPath}
    & $DotnetPath restore src/ReplayDock.App --locked-mode -r win-x64 -p:Platform=x64 -p:SelfContained=true
    if($LASTEXITCODE -ne 0){throw 'Publish restore failed'}
    & $DotnetPath publish src/ReplayDock.App -c Release -p:Platform=x64 -r win-x64 --self-contained true --no-restore -p:DebugType=none -p:DebugSymbols=false -o $dest
    if($LASTEXITCODE -ne 0){throw 'Publish failed'}
    Copy-Item -LiteralPath (Join-Path $project 'LICENSE'),(Join-Path $project 'NOTICE'),(Join-Path $project 'THIRD_PARTY_NOTICES.md') -Destination $dest
    Copy-Item -LiteralPath (Join-Path $project 'licenses') -Destination $dest -Recurse
    Copy-Item -LiteralPath (Join-Path $project 'docs') -Destination $dest -Recurse
    Copy-Item -LiteralPath (Join-Path $project 'docs/USER_GUIDE.zh-CN.md') -Destination (Join-Path $dest '先读我.md')
    # NuGet may copy native debug symbols regardless of DebugSymbols=false.
    Get-ChildItem -LiteralPath $dest -File -Filter '*.pdb' | Remove-Item -Force
    $required=@('ReplayDock.exe','ReplayDock.dll','ScreenRecorderLib.dll','coreclr.dll','PresentationFramework.dll',
        'licenses/ScreenRecorderLib-LICENSE.txt','licenses/dotnet-LICENSE.txt','licenses/dotnet-THIRD-PARTY-NOTICES.txt','licenses/windowsdesktop-LICENSE.txt')
    foreach($file in $required){if(!(Test-Path -LiteralPath (Join-Path $dest $file))){throw "发布内容缺失：$file"}}
    Compress-Archive -LiteralPath $dest -DestinationPath $zip -CompressionLevel Optimal
    $hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $OutputRoot 'SHA256SUMS.txt'),"$hash  $name.zip"+[Environment]::NewLine)
    Write-Output $zip
} finally {Pop-Location}
