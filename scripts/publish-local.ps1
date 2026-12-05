param(
    [string]$Version = "1.1.0",
    [string]$Configuration = "Release",
    [string[]]$Rids = @("win-x64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64")
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$Csproj = Join-Path $RepoRoot "src\DataLifecycleEngine.Cli\DataLifecycleEngine.Cli.csproj"
$OutRoot = Join-Path $RepoRoot "dist\publish"

foreach ($rid in $Rids) {
    $outDir = Join-Path $OutRoot $rid
    Write-Host "==> Publishing self-contained single-file for $rid ($Version)..." -ForegroundColor Cyan
    dotnet publish $Csproj `
        -c $Configuration `
        -r $rid `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:Version=$Version `
        -o $outDir
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $rid"
    }
}

Write-Host "`nAll targets published under $OutRoot" -ForegroundColor Green
