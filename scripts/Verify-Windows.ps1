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
    # --smoke writes the failing check to stderr. Keep it so a failure says what broke.
    $smokeLog = Join-Path ([IO.Path]::GetTempPath()) ("eits-smoke-{0}.err" -f [guid]::NewGuid())
    try {
        $smoke = Start-Process -FilePath $exe -ArgumentList '--smoke' -PassThru -RedirectStandardError $smokeLog
        $null = $smoke.Handle  # keep the handle so ExitCode is still readable after exit
        $timedOut = -not $smoke.WaitForExit(30000)
        if ($timedOut) { $smoke.Kill(); $smoke.WaitForExit() }
        $detail = if (Test-Path -LiteralPath $smokeLog) { (Get-Content -LiteralPath $smokeLog -Raw) } else { $null }
        $detail = if ([string]::IsNullOrWhiteSpace($detail)) { '(no stderr output)' } else { $detail.Trim() }
        if ($timedOut) { throw "WPF startup smoke test timed out after 30 seconds.`n$detail" }
        if ($smoke.ExitCode -ne 0) { throw "WPF smoke test exit code: $($smoke.ExitCode)`n$detail" }
    } finally {
        Remove-Item -LiteralPath $smokeLog -ErrorAction SilentlyContinue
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
