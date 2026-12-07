param(
    [string]$Configuration = "Release",
    [string]$CarX2Dir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $buildArgs = @("build", "MapPerformanceAnalyser.sln", "-c", $Configuration, "-p:NuGetAudit=false")
    if (-not [string]::IsNullOrWhiteSpace($CarX2Dir)) {
        $buildArgs += "-p:CarX2Dir=$CarX2Dir"
    }

    Write-Host "==> Building solution ($Configuration)..." -ForegroundColor Cyan
    & dotnet @buildArgs
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    Write-Host "==> Running unit tests..." -ForegroundColor Cyan
    & dotnet run --project tests\MapPerformanceAnalyser.Tests\MapPerformanceAnalyser.Tests.csproj -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

    $distDir = Join-Path $root "dist"
    New-Item -ItemType Directory -Force -Path $distDir | Out-Null

    $modDll = Join-Path $root "src\MapPerformanceAnalyser.Mod\bin\$Configuration\net6.0\C2ML.MapPerformanceAnalyser.dll"
    if (-not (Test-Path $modDll)) {
        throw "Expected mod DLL not found at $modDll"
    }

    $destDll = Join-Path $distDir "C2ML.MapPerformanceAnalyser.dll"
    Copy-Item $modDll $destDll -Force

    $sizeKb = [Math]::Round((Get-Item $destDll).Length / 1024.0, 1)
    Write-Host "==> Release artifact ready: $destDll ($sizeKb KB)" -ForegroundColor Green
    Write-Host "    Upload this DLL at https://c2ml.l3g3nd.dev/dev to package as .c2m." -ForegroundColor Yellow
}
finally {
    Pop-Location
}
