#requires -Version 5.1
param(
    [switch]$SelfContained,
    [switch]$NoRun,
    [switch]$BuildInstallerOnly
)

$ErrorActionPreference = 'Stop'

$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }

$project = Join-Path $PSScriptRoot 'src\Tabby.Dock.csproj'
$stageDir = Join-Path $PSScriptRoot 'dist\app'
$setupExe = Join-Path $PSScriptRoot 'dist\TabbySetup.exe'
$issFile = Join-Path $PSScriptRoot 'installer\Tabby.iss'

if (Test-Path $stageDir) {
    Remove-Item $stageDir -Recurse -Force
}

Write-Host "Publishing Tabby application files..."
$pubArgs = @(
    'publish', $project,
    '-c', 'Release',
    '-r', 'win-x64',
    '-p:PublishSingleFile=false',
    '-p:PublishReadyToRun=true',
    '-p:DebugType=None',
    '-o', $stageDir
)
if ($SelfContained) {
    $pubArgs += '--self-contained', 'true'
} else {
    $pubArgs += '--self-contained', 'false'
}

& $dotnet @pubArgs
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE" }

$isccCandidates = @(
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
)
$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    throw "Inno Setup 6 (ISCC.exe) not found."
}

Write-Host "Building Windows installer ($setupExe)..."
& $iscc $issFile
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed with exit code $LASTEXITCODE" }

if ($BuildInstallerOnly) {
    Write-Host "Built installer at $setupExe"
    exit 0
}

Write-Host "Installing Tabby..."
$proc = Start-Process -FilePath $setupExe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
if ($proc.ExitCode -ne 0) { throw "Installer exited with code $($proc.ExitCode)" }

$installedExe = Join-Path $env:LOCALAPPDATA 'Programs\Tabby\Tabby.Dock.exe'
if (-not (Test-Path $installedExe)) {
    throw "Expected installed executable not found at $installedExe"
}
Write-Host "Installed to $installedExe"

if (-not $NoRun) {
    Write-Host "Launching Tabby..."
    Start-Process -FilePath $installedExe
}
