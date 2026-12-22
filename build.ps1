param(
    [string]$ManagedDir = $env:PROBABLY_STOLEN_MANAGED,
    [string]$CscPath = $env:CSC,
    [switch]$NoZip,
    [switch]$KeepStage
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = ([xml](Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root 'manifest.xml'))).Manifest.ModVersion
$distRoot = Join-Path $root 'dist'
$modDir = Join-Path $distRoot 'watertower_fixhub'
$zipPath = Join-Path $distRoot ('watertower_fixhub-v' + $version + '.zip')

if (-not $CscPath) {
    $candidates = @(
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe'
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) { $CscPath = $candidate; break }
    }
}
if (-not $CscPath -or -not (Test-Path -LiteralPath $CscPath)) {
    throw '找不到 Roslyn csc.exe。请安装 Visual Studio 2022（含 C# 构建工具），或用 -CscPath 指定 csc.exe。'
}

if (-not $ManagedDir) {
    $candidates = @(
        'D:\steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed',
        'C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed',
        'C:\Program Files\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed'
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $candidate 'Assembly-CSharp.dll')) { $ManagedDir = $candidate; break }
    }
}
if (-not $ManagedDir -or -not (Test-Path -LiteralPath (Join-Path $ManagedDir 'Assembly-CSharp.dll'))) {
    throw '找不到游戏 Managed 目录。请用 -ManagedDir 指定 <游戏>_Data\Managed（里面应有 Assembly-CSharp.dll）。'
}

# Build in an ASCII-only staging path. Some Roslyn/console combinations on Windows
# mishandle non-ASCII workspace paths, so never pass the workspace path to csc.
$stage = Join-Path $env:TEMP 'wt-fixhub-build'
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src\WaterTowerFixHub.cs') -Destination (Join-Path $stage 'WaterTowerFixHub.cs')

$outDll = Join-Path $stage 'WaterTowerFixHub.dll'
$references = @(
    'mscorlib.dll',
    'netstandard.dll',
    'System.dll',
    'System.Core.dll',
    'Assembly-CSharp.dll',
    '0Harmony.dll',
    'UnityEngine.CoreModule.dll',
    'UnityEngine.UI.dll',
    'UnityEngine.TextRenderingModule.dll',
    'UnityEngine.IMGUIModule.dll'
)
$rsp = Join-Path $stage 'build.rsp'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('/nostdlib+')
$lines.Add('/target:library')
$lines.Add('/optimize+')
$lines.Add('/debug-')
$lines.Add('/deterministic+')
$lines.Add('/langversion:latest')
$lines.Add('/out:"' + $outDll + '"')
foreach ($name in $references) {
    $refPath = Join-Path $ManagedDir $name
    if (-not (Test-Path -LiteralPath $refPath)) { throw ('缺少引用程序集: ' + $refPath) }
    $lines.Add('/r:"' + $refPath + '"')
}
$lines.Add('"' + (Join-Path $stage 'WaterTowerFixHub.cs') + '"')
[System.IO.File]::WriteAllLines($rsp, $lines, (New-Object System.Text.ASCIIEncoding))

Write-Host ('Compiler: ' + $CscPath)
Write-Host ('Managed:  ' + $ManagedDir)
Write-Host ('Stage:    ' + $stage)
& $CscPath '/noconfig' ('@' + $rsp)
if ($LASTEXITCODE -ne 0) { throw ('csc failed with exit code ' + $LASTEXITCODE) }
if (-not (Test-Path -LiteralPath $outDll)) { throw '编译完成但没有找到输出 DLL' }

if (Test-Path -LiteralPath $modDir) { Remove-Item -LiteralPath $modDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $modDir | Out-Null
Copy-Item -LiteralPath $outDll -Destination (Join-Path $modDir 'WaterTowerFixHub.dll')
Copy-Item -LiteralPath (Join-Path $root 'manifest.xml') -Destination (Join-Path $modDir 'manifest.xml')
Copy-Item -LiteralPath (Join-Path $root 'payload') -Destination (Join-Path $modDir 'payload') -Recurse

if (-not $NoZip) {
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    Compress-Archive -LiteralPath $modDir -DestinationPath $zipPath
}
if (-not $KeepStage) { Remove-Item -LiteralPath $stage -Recurse -Force }

Write-Host ''
Write-Host ('Built: ' + (Join-Path $modDir 'WaterTowerFixHub.dll'))
Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $modDir 'WaterTowerFixHub.dll') | Format-List
if (-not $NoZip) { Write-Host ('Zip:   ' + $zipPath) }
