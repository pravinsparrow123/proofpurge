param(
    [string]$Version = $env:PROOFPURGE_VERSION,
    [string]$Repo = $(if ($env:PROOFPURGE_REPO) { $env:PROOFPURGE_REPO } else { "pravinsparrow123/proofpurge" })
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($Version)) {
    $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/latest" -Headers @{ "User-Agent" = "ProofPurge-Installer" }
    $Version = $release.tag_name
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    throw "Could not determine ProofPurge release version."
}

$ArchiveName = "proofpurge-$Version-win-x64.zip"
$BaseUrl = "https://github.com/$Repo/releases/download/$Version"
$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("proofpurge-install-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $TempDir | Out-Null

try {
    $ZipPath = Join-Path $TempDir $ArchiveName
    $ChecksumsPath = Join-Path $TempDir "checksums.txt"

    Write-Host "Downloading ProofPurge $Version (win-x64)..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri "$BaseUrl/$ArchiveName" -OutFile $ZipPath -UseBasicParsing
    Invoke-WebRequest -Uri "$BaseUrl/checksums.txt" -OutFile $ChecksumsPath -UseBasicParsing

    $expectedLine = Get-Content $ChecksumsPath | Where-Object { $_ -match "\s$([regex]::Escape($ArchiveName))$" } | Select-Object -First 1
    if (-not $expectedLine) {
        throw "Checksum for $ArchiveName not found in checksums.txt."
    }

    $expectedHash = ($expectedLine -split '\s+')[0].Trim().ToLowerInvariant()
    $actualHash = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($expectedHash -ne $actualHash) {
        throw "SHA-256 verification failed! Expected $expectedHash, got $actualHash."
    }
    Write-Host "SHA-256 verified ($actualHash)." -ForegroundColor Green

    $InstallDir = Join-Path $env:LOCALAPPDATA "Programs\ProofPurge"
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    Expand-Archive -Path $ZipPath -DestinationPath $InstallDir -Force

    # Add to User PATH if missing
    $userPath = [Environment]::GetEnvironmentVariable("Path", "User")
    $segments = @()
    if ($userPath) { $segments = $userPath -split ';' | Where-Object { $_ } }
    if ($segments -notcontains $InstallDir) {
        $newPath = (($segments + $InstallDir) -join ';')
        [Environment]::SetEnvironmentVariable("Path", $newPath, "User")
        $env:Path = "$env:Path;$InstallDir"
        Write-Host "Added '$InstallDir' to User PATH." -ForegroundColor Yellow
    }

    $exePath = Join-Path $InstallDir "proofpurge.exe"
    Write-Host "`nProofPurge installed to $exePath" -ForegroundColor Green
    & $exePath --version
}
finally {
    if (Test-Path $TempDir) { Remove-Item $TempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
