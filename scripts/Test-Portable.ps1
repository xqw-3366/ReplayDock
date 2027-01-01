param([Parameter(Mandatory=$true)][string]$ExePath, [Parameter(Mandatory=$true)][string]$WorkRoot, [switch]$MediaTests)
$ErrorActionPreference='Stop'
$ExePath=[IO.Path]::GetFullPath($ExePath)
$WorkRoot=[IO.Path]::GetFullPath($WorkRoot)
if(!(Test-Path -LiteralPath $ExePath)){throw 'Portable EXE not found.'}
$captureCheck=Join-Path $WorkRoot ([Guid]::NewGuid().ToString('N'))
$captureData=Join-Path $captureCheck 'data'
$captureClips=Join-Path $captureCheck 'clips'
New-Item -ItemType Directory -Path $captureData,$captureClips -Force | Out-Null
# This deliberately invalid device fails after loading the mixed-mode recorder
# but before opening a recording stream. A UI-only launch misses this failure.
@{MicrophoneDevice='ReplayDock-QA-intentionally-unavailable-device';RunAtStartup=$false} |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $captureData 'settings.json') -Encoding utf8
function Invoke-CaptureCheck([string]$Data,[string]$Clips,[string[]]$Extra){
    New-Item -ItemType Directory -Path $Data,$Clips -Force | Out-Null
    $captureStart=[System.Diagnostics.ProcessStartInfo]::new()
    $captureStart.FileName=$ExePath
    $captureStart.WorkingDirectory=$captureCheck
    $captureStart.UseShellExecute=$false
    $captureStart.Environment['DOTNET_ROOT']=Join-Path $captureCheck 'no-installed-runtime'
    $captureStart.Environment['DOTNET_ROOT_X64']=Join-Path $captureCheck 'no-installed-runtime'
    $captureStart.Environment['DOTNET_BUNDLE_EXTRACT_BASE_DIR']=Join-Path $captureCheck 'fresh-bundle-extraction'
    foreach($captureArg in (@('--startup','--data-dir',$Data,'--smoke-test',$Clips)+$Extra)){$captureStart.ArgumentList.Add($captureArg)}
    $captureProcess=[System.Diagnostics.Process]::Start($captureStart)
    if(!$captureProcess.WaitForExit(45000)){$captureProcess.Kill();throw 'Portable recording check timed out.'}
    if($captureProcess.ExitCode -ne 0){throw "Portable EXE exited with code $($captureProcess.ExitCode)."}
}
Invoke-CaptureCheck $captureData $captureClips @('--smoke-microphone','--smoke-no-audio')
$captureErrorPath=Join-Path $captureClips 'smoke-error.txt'
if(!(Test-Path -LiteralPath $captureErrorPath)){throw 'Portable check produced no result. Close any running ReplayDock instance and retry.'}
$captureError=Get-Content -LiteralPath $captureErrorPath -Raw
if($captureError -notmatch '所选麦克风不可用'){throw "Portable recorder failed to load: $captureError"}
if(@(Get-ChildItem -LiteralPath $captureClips -Filter '*.mp4').Count -gt 0){throw 'Unexpected media produced by the non-recording loader check.'}
Write-Output 'PASS: packaged recorder loads from single EXE with fresh extraction and unavailable runtime roots; no media recorded.'
if($MediaTests){
    $mediaData=Join-Path $captureCheck 'media-data'
    $mediaClips=Join-Path $captureCheck 'owned-window-clips'
    Invoke-CaptureCheck $mediaData $mediaClips @('--smoke-owned-window','--smoke-no-audio')
    $mediaResult=Join-Path $mediaClips 'smoke-result.json'
    if(!(Test-Path -LiteralPath $mediaResult)){throw "Owned-window recording failed. See $mediaClips"}
    $media=Get-Content -LiteralPath $mediaResult -Raw | ConvertFrom-Json
    if(!$media.Success -or !$media.OwnedWindow -or $media.SystemAudio -or $media.Before.VideoFrames -le 0 -or $media.After.Bytes -ne 0){throw 'Owned-window recording, two exports or cleanup failed.'}
    foreach($clip in @($media.First,$media.Second)){
        if(!(Test-Path -LiteralPath $clip.Path) -or (Get-Item -LiteralPath $clip.Path).Length -le 0){throw 'Exported clip is missing or empty.'}
    }
    Write-Output 'PASS: packaged EXE records only its own test window, exports two MP4 clips, then releases its buffer. Audio disabled.'
}
Write-Output "Verification directory: $captureCheck"
