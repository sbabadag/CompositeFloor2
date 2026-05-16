# Runs design-engine tests without .NET SDK (uses .NET Framework MSBuild or csc).
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$runnerProj = Join-Path $root "tools\DesignTestRunner\DesignTestRunner.csproj"
$outDir = Join-Path $root "tools\DesignTestRunner\bin\Release"
$exe = Join-Path $outDir "DesignTestRunner.exe"

function Find-MsBuild {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $msb = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
        if ($msb) { return $msb }
    }
    @(
        "${env:ProgramFiles}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe",
        "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
        "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}

Write-Host "Building design test runner..." -ForegroundColor Cyan
$msbuild = Find-MsBuild
if (-not $msbuild) {
    Write-Error "MSBuild not found. Install Visual Studio Build Tools or run from Developer Command Prompt."
}

& $msbuild $runnerProj /p:Configuration=Release /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
& $exe
exit $LASTEXITCODE
