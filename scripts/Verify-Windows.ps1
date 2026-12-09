param([Parameter(Mandatory=$true)][string]$SetupPath)
$ErrorActionPreference = 'Stop'
$Root = Join-Path $env:LOCALAPPDATA 'Programs\EITS'
if (Test-Path $Root) { throw "Use a clean Windows test account. This check will install and uninstall EITS." }
$SetupPath = (Resolve-Path -LiteralPath $SetupPath).Path
$process = Start-Process -FilePath $SetupPath -ArgumentList '/S' -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Installer exit code: $($process.ExitCode)" }
try {
    $exe = Join-Path $Root 'EITS.exe'
    if (-not (Test-Path $exe)) { throw 'Missing installed executable' }
    $stderr = [System.IO.Path]::GetTempFileName()
    try {
        $smoke = Start-Process -FilePath $exe -ArgumentList '--smoke' -RedirectStandardError $stderr -PassThru
        $timedOut = -not $smoke.WaitForExit(30000)
        if ($timedOut -and -not $smoke.HasExited) {
            try { $smoke.Kill() } catch { if (-not $smoke.HasExited) { throw } }
        }
        $null = $smoke.WaitForExit(5000)
        if ($timedOut -or $smoke.ExitCode -ne 0) {
            $diagnostics = Get-Content -LiteralPath $stderr -Raw
            if ($diagnostics) { Write-Output $diagnostics }
            if ($timedOut) { throw 'WPF startup smoke test timed out' }
            throw "WPF smoke test exit code: $($smoke.ExitCode)"
        }
    } finally {
        Remove-Item -LiteralPath $stderr -Force -ErrorAction SilentlyContinue
    }
} finally {
    $uninstall = Join-Path $Root 'Uninstall.exe'
    if (Test-Path $uninstall) {
        $result = Start-Process -FilePath $uninstall -ArgumentList '/S' -Wait -PassThru
        if ($result.ExitCode -ne 0) { throw "Uninstaller exit code: $($result.ExitCode)" }
    }
}
if (Test-Path (Join-Path $Root 'EITS.exe')) { throw 'Executable remains after uninstall' }
Write-Output 'PASS installer, WPF startup smoke, and uninstall'
