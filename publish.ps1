#requires -Version 5.1
param(
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'

$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }

$out = Join-Path $PSScriptRoot 'dist'
$project = Join-Path $PSScriptRoot 'src\Tabby.Dock.csproj'

$args = @(
    'publish', $project,
    '-c', 'Release',
    '-r', 'win-x64',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:PublishReadyToRun=true',
    '-p:DebugType=None',
    '-o', $out
)

if ($SelfContained) {
    $args += '--self-contained', 'true'
} else {
    $args += '--self-contained', 'false'
}

& $dotnet @args
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE" }

Write-Host "Published to $out"
