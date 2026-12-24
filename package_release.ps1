$ErrorActionPreference = "Stop"

$dir = $PSScriptRoot
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dir "build_omendeck.ps1")
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

$dist = Join-Path $dir "dist"
$stage = Join-Path $dist "stage"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$exe = Join-Path $dir "OmenDeck.exe"
Copy-Item $exe $stage
Copy-Item (Join-Path $dir "README.md") $stage
Copy-Item (Join-Path $dir "LICENSE") $stage
Copy-Item (Join-Path $dir "CONTRIBUTING.md") $stage
New-Item -ItemType Directory -Force -Path (Join-Path $stage "assets") | Out-Null
Copy-Item (Join-Path $dir "assets\OmenDeck.ico") (Join-Path $stage "assets\")

$ver = "1.2.8"
$zipName = "OmenDeck-v$ver-win-x64.zip"
$zip = Join-Path $dist $zipName
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path "$stage\*" -DestinationPath $zip -Force
Remove-Item -Recurse -Force $stage

$sha = (Get-FileHash $zip -Algorithm SHA256).Hash
$exeSha = (Get-FileHash $exe -Algorithm SHA256).Hash
@(
    "$sha  $zipName",
    "$exeSha  OmenDeck.exe"
) | Set-Content (Join-Path $dist "SHA256SUMS.txt")

Write-Host ("Packaged OK: {0} ({1:N1} KB)" -f $zip, ((Get-Item $zip).Length / 1KB))
Write-Host ("ZIP SHA256:  {0}" -f $sha)
Write-Host ("EXE SHA256:  {0}" -f $exeSha)
