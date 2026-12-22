$ErrorActionPreference = "Stop"

$dir = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { throw "Missing .NET 4.x csc.exe at $csc" }

Get-Process -Name "OmenDeck" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 250

$ico = Join-Path $dir "assets\OmenDeck.ico"
$manifest = Join-Path $dir "assets\app.manifest"
$outExe = Join-Path $dir "OmenDeck.exe"
$sources = @(
    (Join-Path $dir "OmenDeckCore.cs"),
    (Join-Path $dir "OmenDeckAnalytics.cs"),
    (Join-Path $dir "OmenDeckWidgets.cs"),
    (Join-Path $dir "OmenDeckViews.cs"),
    (Join-Path $dir "OmenDeck.cs")
)

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$outExe",
    "/win32icon:$ico",
    "/win32manifest:$manifest",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Management.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Xml.dll"
) + $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "OmenDeck build failed with exit code $LASTEXITCODE" }

$sz = (Get-Item $outExe).Length / 1KB
Write-Host ("Built OK: {0} ({1:N1} KB) with icon {2}" -f $outExe, $sz, $ico)
