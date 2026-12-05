param(
    [Parameter(Mandatory = $true)]
    [string[]]$TargetFiles
)

$ErrorActionPreference = "Stop"

$pfxBase64 = $env:WINDOWS_CERT_PFX_BASE64
$pfxPass = $env:WINDOWS_CERT_PASSWORD

if ([string]::IsNullOrWhiteSpace($pfxBase64) -or [string]::IsNullOrWhiteSpace($pfxPass)) {
    Write-Host "Skipping Authenticode signing (WINDOWS_CERT_PFX_BASE64 / WINDOWS_CERT_PASSWORD not configured)." -ForegroundColor Yellow
    exit 0
}

$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $signtool) {
    Write-Warning "signtool.exe not found; skipping Authenticode signing."
    exit 0
}

$tempPfx = Join-Path $env:RUNNER_TEMP "proofpurge-signing.pfx"
if (-not $env:RUNNER_TEMP) {
    $tempPfx = [System.IO.Path]::GetTempFileName() + ".pfx"
}

try {
    [IO.File]::WriteAllBytes($tempPfx, [Convert]::FromBase64String($pfxBase64))
    foreach ($file in $TargetFiles) {
        if (-not (Test-Path $file)) { continue }
        Write-Host "Signing $file..." -ForegroundColor Cyan
        & $signtool sign /f $tempPfx /p $pfxPass /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $file
        if ($LASTEXITCODE -ne 0) {
            throw "signtool failed for $file"
        }
    }
}
finally {
    if (Test-Path $tempPfx) { Remove-Item $tempPfx -Force -ErrorAction SilentlyContinue }
}
