# Software Factory bootstrap for Windows. Run as the intended user.
[CmdletBinding()]
param(
    [switch]$Yes,
    [switch]$PrerequisitesOnly,
    [switch]$NoAutostart,
    [switch]$AllowPages,
    [switch]$Help
)
$ErrorActionPreference = 'Stop'
if ($Help) {
    Write-Output 'Usage: .\install.ps1 [-Yes] [-PrerequisitesOnly] [-NoAutostart] [-AllowPages]'
    exit 0
}
if ($env:OS -ne 'Windows_NT') { throw 'Use install.sh on macOS and Linux.' }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
function Confirm-FactoryChange([string]$Message) {
    if ($Yes) { return }
    $answer = Read-Host "$Message [y/N]"
    if ($answer -notmatch '^(y|yes)$') { throw 'Cancelled by user.' }
}
function Test-FactoryDocker {
    $docker = Get-Command docker.exe -ErrorAction SilentlyContinue
    if (-not $docker) { return $false }
    try {
        & $docker.Source compose version 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { return $false }
        & $docker.Source info 2>$null | Out-Null
        return $LASTEXITCODE -eq 0
    } catch { return $false }
}
function Invoke-FactoryWsl([string[]]$Arguments) {
    $process = Start-Process -FilePath 'wsl.exe' -ArgumentList $Arguments -Verb RunAs -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "WSL setup failed with exit code $($process.ExitCode)." }
}
$dockerBin = Join-Path $env:ProgramFiles 'Docker\Docker\resources\bin'
if (Test-Path $dockerBin) { $env:PATH = "$dockerBin;$env:PATH" }
if (-not (Test-FactoryDocker)) {
    $desktop = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
    if (-not (Test-Path $desktop)) {
        $winget = Get-Command winget.exe -ErrorAction SilentlyContinue
        if (-not $winget) { throw 'Windows App Installer is required. Install it from https://aka.ms/getwinget and rerun.' }
        $wsl = Get-Command wsl.exe -ErrorAction SilentlyContinue
        $wslVersion = ''
        if ($wsl) {
            try { $wslVersion = (& $wsl.Source --version 2>$null | Out-String) } catch { $wslVersion = '' }
        }
        $match = [regex]::Match($wslVersion, '\b(\d+\.\d+\.\d+(?:\.\d+)?)\b')
        $current = if ($match.Success) { [version]$match.Value } else { [version]'0.0' }
        if ($current -lt [version]'2.1.5') {
            if (-not $wsl) { throw 'Install WSL using Windows optional features, then rerun.' }
            Confirm-FactoryChange 'Install or update WSL 2? Windows will request administrator approval and may need a restart.'
            if ($current -eq [version]'0.0') { Invoke-FactoryWsl @('--install', '--no-distribution') }
            else { Invoke-FactoryWsl @('--update') }
            Write-Output 'Restart Windows if requested, then rerun install.ps1.'
            exit 3010
        }
        Confirm-FactoryChange 'Install Docker Desktop using Windows Package Manager? Review the vendor terms when prompted.'
        & $winget.Source install --id Docker.DockerDesktop --exact --source winget
        if ($LASTEXITCODE -ne 0) { throw "Docker Desktop installation failed with exit code $LASTEXITCODE." }
        $env:PATH = "$dockerBin;$env:PATH"
    }
    if (-not (Test-FactoryDocker)) {
        if (-not (Test-Path $desktop)) { throw 'Docker Desktop was not found. Check the installation and rerun.' }
        Confirm-FactoryChange 'Start Docker Desktop? Review its terms in the application.'
        Start-Process -FilePath $desktop
        for ($i = 0; $i -lt 120 -and -not (Test-FactoryDocker); $i++) { Start-Sleep -Seconds 5 }
    }
}
if (-not (Test-FactoryDocker)) { throw 'Docker and Compose are not ready. Check Docker Desktop and rerun.' }
Write-Output 'Docker and Compose are ready.'
if ($PrerequisitesOnly) { exit 0 }

$bundle = $PSScriptRoot
$temporary = $null
try {
    if (-not (Test-Path (Join-Path $bundle 'client\Factory.Local.exe'))) {
        $machine = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
        $arch = switch ($machine.ToUpperInvariant()) {
            'AMD64' { 'x64' }
            'ARM64' { 'arm64' }
            default { throw 'Only x64 and ARM64 are supported.' }
        }
        $release = Invoke-RestMethod -Uri 'https://api.github.com/repos/KeyserDSoze/Rystem.SoftwareFactory/releases?per_page=30' -Headers @{ 'User-Agent' = 'SoftwareFactory-Installer' }
        $tag = ($release | Where-Object { -not $_.draft -and $_.tag_name -match '^factory-local-v[0-9][a-zA-Z0-9.-]*$' } | Select-Object -First 1).tag_name
        if (-not $tag) { throw 'No local release found. Download the bundle from the releases page.' }
        $temporary = Join-Path ([IO.Path]::GetTempPath()) ('factory-install-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $temporary | Out-Null
        $asset = "software-factory-local-win-$arch.zip"
        $base = "https://github.com/KeyserDSoze/Rystem.SoftwareFactory/releases/download/$tag"
        $archive = Join-Path $temporary $asset
        Invoke-WebRequest -UseBasicParsing -Uri "$base/$asset" -OutFile $archive
        $sums = Join-Path $temporary 'SHA256SUMS'
        Invoke-WebRequest -UseBasicParsing -Uri "$base/SHA256SUMS" -OutFile $sums
        $line = Get-Content $sums | Where-Object { $_ -match ('^[a-fA-F0-9]{64}\s+\*?' + [regex]::Escape($asset) + '$') } | Select-Object -First 1
        if (-not $line) { throw 'Checksum not found.' }
        $expected = ($line -split '\s+')[0]
        if ((Get-FileHash -Algorithm SHA256 $archive).Hash -ne $expected) { throw 'Archive checksum does not match.' }
        $bundle = Join-Path $temporary 'bundle'
        Expand-Archive -Path $archive -DestinationPath $bundle
    }
    $client = Join-Path $bundle 'client\Factory.Local.exe'
    if (-not (Test-Path $client)) { throw 'The downloaded client is missing.' }
    $clientArgs = @('install')
    if ($NoAutostart) { $clientArgs += '--no-autostart' }
    if ($AllowPages) { $clientArgs += '--allow-pages' }
    & $client @clientArgs
    if ($LASTEXITCODE -ne 0) { throw "Client installation failed with exit code $LASTEXITCODE." }
} finally {
    if ($temporary -and (Test-Path $temporary)) { Remove-Item -Recurse -Force $temporary }
}
exit 0
