param(
    [string]$Version = "beta",
    [switch]$IncludeGameDlls,
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$binDir = Join-Path $root "Bin\x64\Release"
$distRoot = Join-Path $root "dist"
$stageName = "SEToolbox-Studio-$Version-win-x64"
$stageDir = Join-Path $distRoot $stageName
$zipPath = Join-Path $distRoot "$stageName.zip"

if (-not $NoBuild) {
    $msbuild = "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
    if (-not (Test-Path $msbuild)) {
        $msbuild = (Get-Command msbuild -ErrorAction Stop).Source
    }
    Write-Host "Building SEToolbox.Studio (Release|x64)..." -ForegroundColor Cyan
    & $msbuild (Join-Path $root "SEToolbox.Studio\SEToolbox.Studio.csproj") /p:Configuration=Release /p:Platform=x64 /m /v:minimal
    if ($LASTEXITCODE -ne 0) {
        throw "MSBuild failed with exit code $LASTEXITCODE"
    }
}

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

if ($IncludeGameDlls) {
    Get-ChildItem $binDir -File |
        Where-Object { $_.Extension -ne ".xml" -and $_.Name -notmatch "^SEToolbox(Update)?\.exe" } |
        Copy-Item -Destination $stageDir
} else {
    $allowedPatterns = @(
        "SEToolbox.Studio.exe",
        "SEToolbox.Studio.exe.config",
        "SEToolbox.Studio.pdb",
        "SEToolbox.Core.dll",
        "SEToolbox.Core.pdb",
        "SEToolbox.ImageLibrary.dll",
        "SEToolbox.ImageLibrary.pdb",
        "SEToolbox.ImageShaders.dll",
        "SEToolbox.ImageShaders.pdb",
        "Wpf.Ui.dll",
        "HelixToolkit.Wpf.dll",
        "System.Buffers.dll",
        "System.Collections.Immutable.dll",
        "System.ComponentModel.Annotations.dll",
        "System.Memory.dll",
        "System.Numerics.Vectors.dll",
        "System.Runtime.CompilerServices.Unsafe.dll"
    )
    foreach ($name in $allowedPatterns) {
        $src = Join-Path $binDir $name
        if (Test-Path $src) {
            Copy-Item $src -Destination $stageDir
        }
    }
}

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

$readme = @"
SEToolbox Studio ($Version) - Windows x64
========================================

Requirements:
- Windows 10 / 11 (64-bit)
- .NET Framework 4.8 (pre-installed on Windows 10/11)
- Space Engineers installed locally (Steam/local install; no game DLLs are bundled)

How to Run:
1. Extract the entire zip to a folder (do not run directly from inside the zip).
2. Launch SEToolbox.Studio.exe.
3. If Windows SmartScreen appears, click "More info" -> "Run anyway".
4. If Space Engineers is in a custom location, open Settings in the app and set the Bin64/Content paths.
"@
Set-Content -Path (Join-Path $stageDir "README.txt") -Value $readme -Encoding UTF8

Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -Force

$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$shaFile = "$zipPath.sha256"
Set-Content -Path $shaFile -Value "$hash  $(Split-Path -Leaf $zipPath)" -Encoding ASCII

$zipSizeMb = [math]::Round((Get-Item $zipPath).Length / 1MB, 2)
$fileCount = (Get-ChildItem $stageDir -File).Count
Write-Host "Packaged $fileCount files -> $zipPath ($zipSizeMb MB)" -ForegroundColor Green
Write-Host "SHA256: $hash -> $shaFile" -ForegroundColor Gray
