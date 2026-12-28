param([string]$Destination='')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$version=([xml](Get-Content -LiteralPath (Join-Path $project 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
if(!$Destination){$Destination=Join-Path (Split-Path $project -Parent) "ReplayDock-v$version-source.zip"}
$Destination=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $Destination){throw '源码包已存在，请选择新文件名。'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$file=[IO.File]::Open($Destination,[IO.FileMode]::CreateNew)
$archive=[IO.Compression.ZipArchive]::new($file,[IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem -LiteralPath $project -Recurse -File -Force |
        Where-Object {
            $relative=$_.FullName.Substring($project.Length+1)
            $relative -notmatch '(^|[\\/])(\.git|bin|obj|artifacts)([\\/]|$)' -and
            $_.Extension -notin @('.mp4','.partial','.zip','.log','.pdb') -and
            $_.Name -notin @('settings.json','errors.log') -and $_.Name -notlike '*.mp4.json' -and $_.FullName -ne $Destination
        } | ForEach-Object {
            $entry='ReplayDock/'+$_.FullName.Substring($project.Length+1).Replace('\','/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$_.FullName,$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
} finally {$archive.Dispose();$file.Dispose()}
Write-Output $Destination
