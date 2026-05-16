# Build EU_CompositeFloor (Core + App) using Visual Studio MSBuild.
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"

if (-not (Test-Path $vswhere)) {
    Write-Error "Visual Studio Installer (vswhere) not found."
}

$installPath = & $vswhere -latest -requires Microsoft.Component.MSBuild -property installationPath
$msbuild = Join-Path $installPath "MSBuild\Current\Bin\MSBuild.exe"

if (-not (Test-Path $msbuild)) {
    Write-Error "MSBuild not found under: $installPath"
}

$robotDll = Join-Path $root "lib\Interop.RobotOM.dll"
if (-not (Test-Path $robotDll)) {
    $src = "C:\Program Files\Autodesk\Robot Structural Analysis Professional 2027\Exe\Interop.RobotOM.dll"
    if (Test-Path $src) {
        New-Item -ItemType Directory -Force -Path (Join-Path $root "lib") | Out-Null
        Copy-Item $src $robotDll -Force
        Write-Host "Copied Interop.RobotOM.dll to lib\" -ForegroundColor Yellow
    }
    else {
        Write-Warning "Interop.RobotOM.dll not found. Build may fail on Robot types."
    }
}

Write-Host "Using MSBuild: $msbuild" -ForegroundColor Cyan
$core = Join-Path $root "src\EU_CompositeFloor.Core\EU_CompositeFloor.Core.csproj"
$app = Join-Path $root "src\EU_CompositeFloor.App\EU_CompositeFloor.App.csproj"

& $msbuild $core /p:Configuration=Debug /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $msbuild $app /p:Configuration=Debug /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Join-Path $root "src\EU_CompositeFloor.App\bin\Debug\EU_CompositeFloor.exe"
Write-Host ""
Write-Host "Build succeeded." -ForegroundColor Green
Write-Host "Run: $exe"
