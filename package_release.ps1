param(
    [string]$OutDir = "",
    [switch]$CopyExeToOutDir,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$dir = $PSScriptRoot
if (-not $SkipBuild) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dir "build_omendeck.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
}

$omCs = Get-Content -Raw (Join-Path $dir "OmenDeck.cs")
if ($omCs -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)(?:\.\d+)?"\)') {
    throw "Could not read AssemblyVersion from OmenDeck.cs"
}
$ver = $Matches[1]

$exe = Join-Path $dir "OmenDeck.exe"
$vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if (-not $vi.ProductVersion.StartsWith($ver)) {
    throw "OmenDeck.exe ProductVersion ($($vi.ProductVersion)) does not match source AssemblyVersion ($ver)."
}

$outRoot = if ([string]::IsNullOrWhiteSpace($OutDir)) { Join-Path $dir "dist" } elseif ([System.IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $dir $OutDir }
New-Item -ItemType Directory -Force -Path $outRoot | Out-Null

$stage = Join-Path $outRoot "_stage_tmp"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Copy-Item $exe $stage
Copy-Item (Join-Path $dir "README.md") $stage
Copy-Item (Join-Path $dir "LICENSE") $stage
Copy-Item (Join-Path $dir "CONTRIBUTING.md") $stage
Copy-Item (Join-Path $dir "SECURITY.md") $stage
Copy-Item (Join-Path $dir "CHANGELOG.md") $stage
New-Item -ItemType Directory -Force -Path (Join-Path $stage "assets") | Out-Null
Copy-Item (Join-Path $dir "assets\OmenDeck.ico") (Join-Path $stage "assets\")

$zipName = "OmenDeck-v$ver-win-x64.zip"
$zip = Join-Path $outRoot $zipName
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Remove-Item -Recurse -Force $stage

if ($CopyExeToOutDir) {
    Copy-Item $exe (Join-Path $outRoot "OmenDeck.exe") -Force
}

$sha = (Get-FileHash $zip -Algorithm SHA256).Hash
$exeSha = (Get-FileHash $exe -Algorithm SHA256).Hash
@(
    "$sha  $zipName",
    "$exeSha  OmenDeck.exe"
) | Set-Content (Join-Path $outRoot "SHA256SUMS.txt")

Write-Host ("Packaged OK: {0} ({1:N1} KB, {2} B)" -f $zip, ((Get-Item $zip).Length / 1KB), (Get-Item $zip).Length)
Write-Host ("ZIP SHA256:  {0}" -f $sha)
Write-Host ("EXE SHA256:  {0}" -f $exeSha)
