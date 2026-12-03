[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$BaselineSetup,
    [Parameter(Mandatory=$true)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$BaselineSha256,
    [Parameter(Mandatory=$true)][string]$TargetSetup,
    [Parameter(Mandatory=$true)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$TargetSha256,
    [Parameter(Mandatory=$true)][string]$LabFixture,
    [switch]$DisposableWindowsProfile
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT -or !$DisposableWindowsProfile) {
    throw 'Run only in an explicitly approved disposable Windows test profile.'
}
if ($BaselineSha256 -ieq $TargetSha256) { throw 'Provide two different installer builds.' }

$Root = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\EITS'
$Programs = Join-Path ([Environment]::GetFolderPath('Programs')) 'Enterprise IT Simulator'
$Registry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\EITS'
if ((Test-Path -LiteralPath $Root) -or (Test-Path -LiteralPath $Programs) -or (Test-Path -LiteralPath $Registry)) {
    throw 'EITS state already exists. Use a clean disposable profile.'
}

function Invoke-Checked([string]$Program, [string]$Argument, [int]$Seconds) {
    $process = Start-Process -FilePath $Program -ArgumentList $Argument -PassThru
    try {
        if (!$process.WaitForExit($Seconds * 1000)) {
            $process.Kill()
            throw "Timed out running $Program"
        }
        if ($process.ExitCode -ne 0) { throw "Exit code $($process.ExitCode): $Program" }
    } finally {
        $process.Dispose()
    }
}

# NSIS may hand work to a child process, especially during uninstall.
# Windows Start-Process -Wait waits for the spawned process tree; the disposable
# runner should also enforce an outer time limit.
function Invoke-Nsis([string]$Program) {
    $process = Start-Process -FilePath $Program -ArgumentList '/S' -Wait -PassThru
    try {
        if ($process.ExitCode -ne 0) { throw "Exit code $($process.ExitCode): $Program" }
    } finally {
        $process.Dispose()
    }
}

function Get-Digest([string]$File) { (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash }
function Assert-InstallState {
    $metadata = Get-ItemProperty -LiteralPath $Registry
    if ($metadata.InstallLocation -ine $Root -or
        !(Test-Path -LiteralPath (Join-Path $Programs 'Enterprise IT Simulator.lnk') -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $Programs 'Uninstall.lnk') -PathType Leaf)) {
        throw 'Expected per-user metadata and shortcuts are missing.'
    }
}
function Assert-Fixture([string]$Fixture, [string]$Digest) {
    if ((Get-Digest $Fixture) -ine $Digest) { throw 'The saved lab fixture changed during the upgrade test.' }
}

$Staging = Join-Path ([IO.Path]::GetTempPath()) ('eits-upgrade-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $Staging
$installAttempted = $false
try {
    $old = Join-Path $Staging 'baseline.exe'
    $new = Join-Path $Staging 'target.exe'
    $lab = Join-Path $Staging 'saved-lab.eits.json'
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $BaselineSetup).Path -Destination $old
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $TargetSetup).Path -Destination $new
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $LabFixture).Path -Destination $lab
    if ((Get-Digest $old) -ine $BaselineSha256 -or (Get-Digest $new) -ine $TargetSha256) {
        throw 'Staged installers do not match their expected SHA-256 hashes.'
    }
    $labHash = Get-Digest $lab
    $exe = Join-Path $Root 'EITS.exe'
    $assembly = Join-Path $Root 'EITS.dll'

    $installAttempted = $true
    Invoke-Nsis $old
    Assert-InstallState
    Invoke-Checked $exe '--smoke' 45
    $baselineDll = Get-Digest $assembly
    Assert-Fixture $lab $labHash

    # Upgrade directly over the existing installation. Never uninstall baseline here.
    Invoke-Nsis $new
    Assert-InstallState
    if ((Get-Digest $assembly) -ieq $baselineDll) { throw 'The installed EITS assembly was not replaced.' }
    Invoke-Checked $exe '--smoke' 45
    Assert-Fixture $lab $labHash
} finally {
    try {
        if ($installAttempted) {
            $uninstall = Join-Path $Root 'Uninstall.exe'
            if (Test-Path -LiteralPath $uninstall -PathType Leaf) { Invoke-Nsis $uninstall }
        }
    } finally {
        Remove-Item -LiteralPath $Staging -Recurse -Force
    }
}
if ((Test-Path -LiteralPath (Join-Path $Root 'EITS.exe')) -or
    (Test-Path -LiteralPath $Registry) -or
    (Test-Path -LiteralPath (Join-Path $Programs 'Enterprise IT Simulator.lnk')) -or
    (Test-Path -LiteralPath (Join-Path $Programs 'Uninstall.lnk'))) {
    throw 'EITS left installed state after uninstall.'
}
Write-Output 'PASS baseline install, in-place upgrade, both WPF smoke runs, fixture byte preservation, and uninstall'
