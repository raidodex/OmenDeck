<#
.SYNOPSIS
Repeatable read-only resource and self-audit benchmark logger for OmenDeck.

.DESCRIPTION
Records system metadata, binary size/SHA-256, OmenDeck --self-audit output, and optional
settled process footprint metrics (WorkingSet64, PrivateMemorySize64, HandleCount, Threads)
when OmenDeck is already running or launched transiently under --tray / GUI.
Does not fabricate comparison numbers or modify system settings.
#>
param(
    [int]$SettleSeconds = 10,
    [int]$SampleSeconds = 20,
    [string]$OutDir = ""
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe = Join-Path $root 'OmenDeck.exe'
if (-not (Test-Path $exe)) { throw "Missing $exe. Run .\build_omendeck.ps1 first." }

if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $root 'dist\benchmarks' }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$reportPath = Join-Path $OutDir "omendeck_bench_$stamp.txt"

$cs = Get-CimInstance Win32_ComputerSystem
$bb = Get-CimInstance Win32_BaseBoard
$cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name
$os = Get-CimInstance Win32_OperatingSystem
$exeInfo = Get-Item $exe
$exeHash = (Get-FileHash $exe -Algorithm SHA256).Hash

$pinfo = New-Object System.Diagnostics.ProcessStartInfo
$pinfo.FileName = $exe
$pinfo.Arguments = '--self-audit'
$pinfo.UseShellExecute = $false
$pinfo.RedirectStandardOutput = $true
$pinfo.RedirectStandardError = $true
$pinfo.CreateNoWindow = $true
$proc = [System.Diagnostics.Process]::Start($pinfo)
$auditOut = $proc.StandardOutput.ReadToEnd()
$proc.WaitForExit(30000) | Out-Null

$running = Get-Process -Name 'OmenDeck' -ErrorAction SilentlyContinue
$procSummary = @()
if ($running) {
    Start-Sleep -Seconds ([Math]::Max(1, $SettleSeconds))
    $samples = [Math]::Max(1, [Math]::Floor($SampleSeconds / 2))
    for ($i = 0; $i -lt $samples; $i++) {
        $p = Get-Process -Name 'OmenDeck' -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($p) {
            $procSummary += [pscustomobject]@{
                Sample = $i + 1
                WS_MB = [math]::Round($p.WorkingSet64 / 1MB, 2)
                Priv_MB = [math]::Round($p.PrivateMemorySize64 / 1MB, 2)
                Handles = $p.HandleCount
                Threads = $p.Threads.Count
                Cpu_s = [math]::Round($p.CPU, 3)
            }
        }
        Start-Sleep -Seconds 2
    }
}

$lines = @(
    "=== OMENDECK REPRODUCIBLE BENCHMARK LOG ==="
    "TimestampUtc:  $((Get-Date).ToUniversalTime().ToString('u'))"
    "System:        $($cs.Manufacturer) $($cs.Model) (Board $($bb.Product))"
    "CPU:           $cpu"
    "OS:            $($os.Caption) (Build $($os.BuildNumber))"
    "Executable:    $($exeInfo.Name) ($($exeInfo.Length) B)"
    "SHA256:        $exeHash"
    ""
    "--- SELF-AUDIT OUTPUT ---"
    $auditOut.TrimEnd()
    ""
    "--- LIVE PROCESS SAMPLES (if running prior to script) ---"
)
if ($procSummary.Count -gt 0) {
    $lines += ($procSummary | Format-Table -AutoSize | Out-String).TrimEnd()
} else {
    $lines += "OmenDeck process not active during footprint sampling window (launch OmenDeck.exe --tray or GUI first to record WS/Private/CPU)."
}

$lines | Set-Content -Path $reportPath -Encoding UTF8
Write-Host "Benchmark log saved: $reportPath"
