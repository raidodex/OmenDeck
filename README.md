<p align="center">
  <img src="assets/omendeck-banner.svg" alt="OmenDeck: Zero-WinRing0 HP OMEN and Victus Battery Optimizer and Utility Center" width="100%">
</p>

<p align="center">
  <a href="https://omendeck.vercel.app"><img src="https://img.shields.io/badge/Website-omendeck.vercel.app-ff9e2c?style=for-the-badge" alt="OmenDeck Website"></a>
  <a href="https://omendeck.vercel.app/studio"><img src="https://img.shields.io/badge/Built_by-Raido_Dex_Studio-0f172a?style=for-the-badge" alt="Built by Raido Dex Studio"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-88d67e?style=for-the-badge" alt="MIT License"></a>
  <a href="https://github.com/raidodex/OmenDeck/releases"><img src="https://img.shields.io/badge/EXE-379.0%20KB%20x64-ff9e2c?style=for-the-badge" alt="379.0 KB EXE"></a>
  <a href="https://github.com/raidodex/OmenDeck/releases"><img src="https://img.shields.io/badge/ZIP-183.8%20KB%20Portable-ffc069?style=for-the-badge" alt="183.8 KB Portable ZIP"></a>
  <img src="https://img.shields.io/badge/Kernel_Drivers-Zero_WinRing0-88d67e?style=for-the-badge" alt="Zero WinRing0 Kernel Drivers">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-c8925a?style=for-the-badge" alt="Windows 10/11 x64">
</p>

## 1. What OmenDeck Does

Gaming laptops often drain their battery far faster than expected on idle tasks. Discrete GPUs get woken out of sleep by monitoring polls, background OEM suites stay resident, panels stay locked at 144 Hz, and manual fan targets silently reset after two minutes because of HP firmware timeouts.

**OmenDeck** solves those problems in a single portable **`379.0 KB` executable** built on Windows `.NET Framework 4.x` with **zero kernel drivers** (no `WinRing0.sys`) for both **AMD Ryzen** and **Intel Core / Core Ultra** laptops. It monitors power rails without waking sleeping GPUs (`AMD ADL` Silicon + `Vari-Bright ABM` on AMD; native Windows `EMI PP0/PP1` Core/iGPU split + `Intel DPST FeatureTestControl` + `SpeedShift PERFEPP` on Intel), highlights **GPU MUX switching (`0x52`)** directly on Overview, includes **8 configurable AC/DC Automation Policies** (including universal Lid-Close Hibernate on DC) plus a **1-Click Max Battery Saver**, live **BIOS Optimizer / Fan Always On / Action Keys** controls with **Apply & Restart Later**, incremental **new-app iGPU/EcoQoS guard** (`DC` & tray), `Sleep Drain Audit` (`S0ix` vs Hibernate), `0x2B` charge limits, standalone **`--key-watcher` daemon** (`~0.6–1.4 MB` idle trimmed WS, XML task hardened for AC+DC & WMI auto-reconnect), `0x2F` `%`-vs-`RPMx100` LUT auto-scaling, persistent fan memory (`fan_state.ini`), instant **`3–7 ms` cached single-tap Quick Tray Flyout** + continuous `15s` background Power Lab logging (`~2.5 MB` WS in `--tray`), `>=93°C` failsafe, and 4-zone keyboard RGB (`0x20009`). Across HP OMEN, Victus, and non-HP laptops, unsupported hardware controls show `N/A` cleanly.

<p align="center">
  <img src="assets/omendeck-demo.gif" alt="OmenDeck interactive 6-tab walkthrough: Overview, Power Lab, Wakeup Guard, Thermals and Battery Health, Process Governor, and Keyboard RGB" width="100%">
</p>

<p align="center">
  <a href="https://youtu.be/umTy71kFJ2o"><img src="https://img.shields.io/badge/Watch_15s_Demo-YouTube-ff9e2c?style=for-the-badge&logo=youtube&logoColor=white" alt="Watch the 15-second OmenDeck walkthrough on YouTube"></a>
</p>

---

## 2. Product Screenshots

### Overview Commander
Live battery rate, non-APU `Other ~X.XW` drain readout, CPU Core (`RAPL`) vs whole APU silicon split, 3-bus `D3cold` guard, highlighted **`GPU MUX SWITCH (0x52)`** control (`Hybrid` / `Discrete`), dynamic RPM fan bounds, `Auto AC/DC Rules` toggle, **1-Click Max Battery Saver**, refresh rate & Vari-Bright toggles, Wi-Fi power mode, keyboard light toggle, and `EcoQoS` / End Task controls.

<p align="center">
  <img src="assets/screenshots/overview.png" alt="OmenDeck Overview Commander" width="100%">
</p>

### Power Lab (`1m / 15m / 1h` & A/B Comparator)
True time-anchored `4,000`-sample ring buffer (`-60s..NOW`, `-15m..NOW`, `-60m..NOW`) with restart/sleep gap breaks, live `Samples · span / window` readout, clean-idle regression baseline, AC vs Battery profile buckets, `Pin A` vs `Live Delta B` wattage savings benchmarker, and CSV export.

<p align="center">
  <img src="assets/screenshots/power-lab.png" alt="OmenDeck Power Analytics Lab" width="100%">
</p>

### Wakeup Detective (3-Bus `D3cold` Guard)
Timestamps and PIDs of `D3 -> D0` and `D3hot` transitions, repeat GPU wakeup callers, `C1/C2/C3` package sleep residency, Windows timer tick resolution, and USB/PCIe devices staying awake in `D0`.

<p align="center">
  <img src="assets/screenshots/wakeup-detective.png" alt="OmenDeck Wakeup Detective" width="100%">
</p>

### Thermals, Battery Health & AC/DC Automation Lab
CPU Die, iGPU, SoC, dual-NVMe SMART (`IOCTL`), dGPU, and BIOS Skin/Ambient/PCH/VRM thermal slopes, parsed `powercfg /batteryreport` capacity history + **`S0ix` vs Hibernate `Sleep Drain Audit`**, hardware `0x2B` Battery Charge Mode (`Normal (Auto)`, `80% Limit`, `Hold Charge`), **HP BIOS Adaptive Battery Extender/Optimizer toggle** (`Restart Now` / `Apply & Restart Later`), **8-rule configurable AC/DC Automation Policy toggles** (including universal Lid-Close Hibernate on battery), and multi-rate runtime projections.

<p align="center">
  <img src="assets/screenshots/thermals-battery.png" alt="OmenDeck Thermals and Battery Health Lab" width="100%">
</p>

### Process Governor, BIOS Toggles & Rollback Vault
Explicit Standard User vs Administrator boundary, Adaptive Battery Governor (`<15% Eco / >45% Balanced`), bulk `Eco Apps/Web`, 1-click Undo / Rollback All, `Key Daemon: ON/OFF` toggle (`--key-watcher`, `~0.4 MB` idle trimmed WS), **BIOS `Fan Always On` & `Action Key Mode` toggles** (`Apply & Restart Later` + header `Reboot Queued` pill), and serial-redacted `--diag` export (including the `DiagLog` ring buffer).

<p align="center">
  <img src="assets/screenshots/process-governor.png" alt="OmenDeck Process Governor and Rollback Vault" width="100%">
</p>

### 4-Zone Keyboard RGB Studio (`0x20009`)
Click-to-select 4-zone backlit preview, `All 4 Zones` or individual `Z1` to `Z4` editing, `R / G / B` sliders, Windows Color Picker, master backlight power toggle, 8 instant mood presets, `0x02` readback verification, and saved `rgb_colors.ini` profiles.

<p align="center">
  <img src="assets/screenshots/keyboard-rgb.png" alt="OmenDeck 4-Zone Keyboard RGB Studio" width="100%">
</p>

---

## 3. Download and Installation

### Package Sizes & SHA-256 Checksums (v1.2.8)
| File | Size | SHA-256 | VirusTotal |
| --- | --- | --- | --- |
| `OmenDeck-v1.2.8-win-x64.zip` (portable download archive) | **`183.8 KB`** (`188,258 bytes`) | `B9D5ED0643C5524BEEB936AE3818147307E8A9BF82944664171FC23212E04291` | [Inspect / submit SHA-256 on VirusTotal](https://www.virustotal.com/gui/file/b9d5ed0643c5524beeb936ae3818147307e8a9bf82944664171fc23212e04291) |
| `OmenDeck.exe` (extracted standalone executable) | **`379.0 KB`** (`388,096 bytes`) | `9DC23E15D2D6B8BE2CA92040C25CEE07B643C868E6EA0EA638993CA0914ED867` | [Inspect / submit SHA-256 on VirusTotal](https://www.virustotal.com/gui/file/9dc23e15d2d6b8be2ca92040c25cee07b643c868e6ea0ea638993ca0914ed867) |

See [SECURITY.md](SECURITY.md) for full false-positive transparency and private vulnerability reporting, and [CHANGELOG.md](CHANGELOG.md) for release history (`v1.0.0` to `v1.2.8`).

### Install via Scoop (1 Command)
```powershell
scoop install https://raw.githubusercontent.com/raidodex/OmenDeck/main/scoop/omendeck.json
```

*(A ready-to-submit Microsoft `winget` manifest v1.10.0 is also in [`packaging/winget/`](packaging/winget/).)*

### Install & Run Manually
1. Download `OmenDeck-v1.2.8-win-x64.zip` from [omendeck.vercel.app](https://omendeck.vercel.app) or [GitHub Releases](https://github.com/raidodex/OmenDeck/releases).
2. Verify the archive hash in PowerShell:
   ```powershell
   (Get-FileHash .\OmenDeck-v1.2.8-win-x64.zip -Algorithm SHA256).Hash
   ```
3. Extract to any folder you own and launch `OmenDeck.exe`. No installer, background service, or reboot is required.
4. Click **Unlock BIOS Fans** in the top bar only when you want administrator-gated fan, thermal, charge-mode, MUX, BIOS WMI, or RGB controls.

### Security & Permissions Note
- **Unsigned open-source binary:** Windows SmartScreen may display an "Unknown publisher" prompt because v1.2.8 is not EV code-signed. You can inspect all 5 C# source files in this repo and compile `OmenDeck.exe` yourself using the built-in Windows `.NET Framework 4.x` compiler (`csc.exe`).
- **No kernel driver:** Does not ship, extract, or load `WinRing0.sys` or any custom `.sys` driver. Works with Microsoft Defender, Secure Boot, and HVCI Memory Integrity enabled.
- **No silent persistence:** OmenDeck runs only while opened. Creating the optional no-UAC desktop shortcut (`OmenDeckElevated`) is explicit and strictly locked to `--elevated-ui`.

### Build From Source
Windows 10 and 11 include `.NET Framework 4.x` (`csc.exe`) out of the box, with no Visual Studio or NuGet dependencies:

```powershell
# Compile OmenDeck.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build_omendeck.ps1

# Build + package dist\OmenDeck-v1.2.8-win-x64.zip + dist\SHA256SUMS.txt
powershell -NoProfile -ExecutionPolicy Bypass -File .\package_release.ps1
```

---

## 4. Supported Hardware

OmenDeck probes HP WMI capabilities dynamically at runtime instead of hardcoding a single laptop layout. Below is the exact verification status:

| Laptop / Board | Status | Verified Capabilities |
| --- | --- | --- |
| **HP OMEN 16-xd0xxx** (Baseboard **`8BCD`**, AMD APU + RTX 4050, Hybrid/RTD3) | **Hardware Verified** | 2 fans (`1500-6500 RPM` via `0x2F`), `0x27 -> 0x2E` (4B) Max Fan & manual RPM latch, `0x1A` Eco/Balanced/Perf (`rc=0`), 3-bus `D3cold` guard, `0x2B` Battery Charge Mode (`Auto` / `Inhibit`), `0x52` MUX Switch (`Hybrid,Discrete`, `0x20008/0x28` mask `0x06`), `hpqBEvnt` OMEN Key (`0x1D / 0x21A5`), `0x20009` 4-zone RGB (`Type 0x07` + `0x02` readback), dual-NVMe SMART, AMD Vari-Bright ABM |
| Other **HP OMEN** (15 / 16 / 17 / Transcend), **HP Victus** (15 / 16), & consumer Windows 10/11 laptops (Intel or AMD) | **Auto-Detected & Honest Fallbacks** | Dynamic 1-fan vs 2-fan (`0x10`), OEM fan LUT bounds (`0x2F`), V1/V0 thermal byte fallback (`0x1A`), universal BIOS WMI probes (`Adaptive Battery Extender/Optimizer`, `Fan Always On`, `Action Key Mode`, showing `N/A` if unsupported), `IsPwrHibernateAllowed()` check, universal new-app iGPU/EcoQoS guard, and `UMA` / non-RGB fallbacks |

> **Help expand the matrix:** Run `.\OmenDeck.exe --diag` (serial numbers are redacted automatically) and submit the board ID and result via [GitHub Issues](https://github.com/raidodex/OmenDeck/issues).

---

## 5. Features and Benefits

| Feature | User Benefit | Implementation Detail |
| --- | --- | --- |
| **Silent GPU Sleep Guard** | Prevents idle discrete GPUs from burning power during monitoring ticks | Checks `CM_Get_DevNode_PropertyW` across GPU, PCIe Root Port, and NV HDAUDIO before calling NVML (`D3cold` gate) |
| **Honest Power Telemetry** | Shows whether battery drain comes from CPU cores, iGPU/SoC, or the rest of the laptop | Separates Windows `RAPL` CPU package watts from AMD ADL whole-APU silicon watts alongside ACPI battery rate |
| **Sustained Fan Curves & Persistent Floors** | `Eco` (`1800 RPM`), `Balanced` (`2400 RPM`), `Perf` (`3600 RPM`), and `Max Fan` stay locked and auto-restore across restarts | Sends documented `0x10 (128B)` EC heartbeat + `0x27 -> 0x2E` (4B) floor curves with 3°C hysteresis, `12s` keepalive, saved `fan_state.ini` memory (never persists `0 RPM`), `--tray` silent startup, fixed tray watchdog, and `0x26`/`0x2D` readback |
| **AC / DC Automation & 1-Click Saver** | Automatically applies battery savings on unplug and puts lid close in Hibernate to prevent sleep burn | 8 individual toggle rules in `Thermals & Batt` (`power_prefs.ini`): refresh rate, `PowerSetActiveOverlayScheme`, Eco/Bal thermal, Kbd RGB off, `5s/2s` poll, auto new-app iGPU/EcoQoS guard (`DC` + `30s` tray), `>=95%` alert, and **Lid Close -> Hibernate on Battery** (`IsPwrHibernateAllowed()`); `UltraBattery` sets `LATENCYHINTPERF=0` + ensures `MemoryCompression` |
| **Highlighted GPU MUX & BIOS Toggles** | Queue MUX, Adaptive Battery Extender/Optimizer, Fan Always On & Action Keys and reboot once | Highlighted `0x52` MUX card (`Hybrid`/`Discrete`), universal `HP_BIOSSetting` / `HP_BIOSSettingInterface` probes (`N/A` if missing/locked), unified 3-button `Restart Now` / `Apply & Restart Later` dialog, and header `Reboot Queued` pill |
| **Hardware Charge Limiting** | Slows long-term lithium wear when plugged in for long desk sessions | Uses HP's `Command=0x01/0x02, CommandType=0x2B` (`hpqBIOSInt4`) for `Normal (Auto)`, `80% Limit` (software hysteresis `>=80%` inhibit / `<=75%` auto), and `Hold Charge` |
| **4-Zone Keyboard RGB** | Set per-zone colors or presets without keeping an OEM lighting daemon running | Read-modify-write `0x20009 / 0x03` updating bytes `25..36` only, `0x02` readback check, and persisted `%LocalAppData%\OmenDeck\rgb_colors.ini` |
| **Before/After Savings Lab** | Proves exact wattage gained from any tweak or browser throttle | Time-anchored `4,000`-sample ring buffer (`1m/15m/1h`) with gap breaks, incremental 45-tick CSV append, clean-idle regression baseline, `Pin A` vs `Live Delta B`, profile buckets, and CSV export |
| **Panel & Radio Controls** | Drops display and wireless idle draw in one click | `ChangeDisplaySettingsExW` refresh switching, brightness slider, AMD Vari-Bright (`DalABMConfig`), Wi-Fi radio power mode, and `PowerModes.Resume` recovery |
| **Zero-Polling Tray & Quick Flyout** | Hover tray for live Temp/Watts; single-tap for instant Mini Flyout above taskbar | Refreshes tray tooltip (`°C` + `W`) on hover (`11–16 ms`), opens pre-warmed Mini Flyout (`~3–7 ms`), and records lightweight `15s` Power Lab samples in background |
| **Keyboard Shortcuts** | Instant access while gaming or unplugged | Global hotkeys `Ctrl+Alt+O` (toggle window), `Ctrl+Alt+M` (Max Fan), `Ctrl+Alt+R` (refresh rate); in-app `1-6` tabs, `F5` refresh, `Esc` tray, `Ctrl+D` diagnostics |

---

## 6. Architecture and Engineering Details

<p align="center">
  <img src="assets/omendeck-architecture.svg" alt="OmenDeck Privilege-Separated Zero-WinRing0 Architecture" width="100%">
</p>

### Key Engineering Choices
- **Serialized EC Bus (`_wmiLock`):** Enforces an `8ms` spacing pacer between `root\wmi:hpqBIntM` calls, caches unsupported read opcodes (`rc = 3 / 5`), performs 1x reconnect retry on transient COM failure, and filters sentinel tach bytes (`0xFF` / `0xFE`) in `SanitizeRpmByte()`.
- **Multi-Board Resilience:** Automatically reads fan count (`0x10`) and OEM LUT bounds (`0x2F`), falls back between Modern V1 (`0x50/0x30/0x31`) and Legacy V0 (`0x02/0x00/0x01`) thermal bytes on `0x1A`, and disables RGB controls cleanly on single-zone or unsupported boards.
- **Headless CLI Modes:**
  ```powershell
  .\OmenDeck.exe --self-audit      # 3-tick sensor benchmark, 0x2B probe & legacy driver check
  .\OmenDeck.exe --snapshot        # Single hardware, silicon split & 3-bus telemetry dump
  .\OmenDeck.exe --test-controls   # Live fan, thermal, 0x2B & RGB capability check (Admin)
  .\OmenDeck.exe --diag            # Saves a serial-redacted diagnostic .txt report (includes DiagLog)
  .\OmenDeck.exe --key-watcher     # Ultra-low-memory (~0.4 MB WS) OMEN Key listener daemon
  ```

---

## 7. Benchmarks and Verification

### Measured OmenDeck Footprint & Performance (`HP OMEN 16-xd0xxx / 8BCD`, Windows 11 x64, AC, Admin)
| Metric | Measured Result | How To Reproduce |
| --- | --- | --- |
| Download Archive Size | **`183.8 KB`** (`188,258 bytes ZIP`) | `(Get-Item .\dist\OmenDeck-v1.2.8-win-x64.zip).Length` |
| Extracted Executable Size | **`379.0 KB`** (`388,096 bytes`) | `(Get-Item .\OmenDeck.exe).Length` |
| Active GUI Memory (5s post-launch, live polling) | **`59.45 MB` Working Set / `36.32 MB` Private** | Launch `OmenDeck.exe`, wait 5s, read `WorkingSet64` & `PrivateMemorySize64` (includes `.NET 4.x`, WinForms/GDI+, `System.Management`) |
| Tray Memory (`--tray` warm flyout, `--key-watcher`) | **`2.52–2.56 MB` WS (`--tray`), `~0.6–1.4 MB` WS (`--key-watcher`)** | Keeps `TrayFlyoutForm` pre-warmed (`3–7 ms` reopen) + `15s` background Power Lab logging; lazy tab construction + deferred GC/working-set trim |
| 3-Tick Headless Benchmark (`--self-audit`) | **`2,059 ms` total** (`750 ms` sleeps, `~1,309 ms` net compute) | `.\OmenDeck.exe --self-audit` |
| Legacy Kernel Drivers Loaded | **`None`** (`WinRing0` not installed or required) | Reported by `LegacyDrivers=` in `--self-audit` |

### Test Methodology
- All numbers above were captured directly on **`HP OMEN 16-xd0xxx` (`8BCD`)**, Windows 11 x64, `.NET Framework 4.x`, **plugged in on AC with Administrator privileges**.
- Active memory reflects the live GUI window open and polling every 2 seconds. Minimizing or closing to tray disposes secondary tabs (`Power Lab`, `Wakeup Guard`, `Thermals & Batt`, `Processes`, `Keyboard RGB`), records lightweight `15s` telemetry into `history_1h.csv`, and runs a deferred Gen2 GC + `SetProcessWorkingSetSize(-1,-1)` trim (`2.52–2.56 MB` `--tray` WS with pre-warmed `TrayFlyoutForm`).
- Live hardware controls (`--test-controls`) verify `rc=0` plus `0x26`/`0x2D` readback for fans and thermal modes, `0x02` readback for 4-zone RGB (`#FFFFFF -> #FF9E2C -> #FFFFFF`), and `0x01/0x2B` readback for charge mode (`Auto 0x00 -> write 0x05 / readback Inhibit 0x04 -> Auto 0x00`).

### Architecture & Resource Comparison (Qualified)
<p align="center">
  <img src="assets/omendeck-benchmarks.svg" alt="Footprint and Architecture Overview: OmenDeck vs Other Approaches" width="100%">
</p>

| Capability | OmenDeck v1.2.8 | HP OMEN Gaming Hub | Other Third-Party Utilities |
| --- | --- | --- | --- |
| **Disk Footprint** | **`379.0 KB` EXE** (`183.8 KB` ZIP) | Multi-hundred MB OEM suite (varies by installed modules and Store updates) | Varies widely (typically single-digit to tens of MB depending on runtime/framework) |
| **Active & Tray Memory** | **`59.45 MB` WS / `36.32 MB` Private** open; **`2.52 MB` WS** `--tray` (`~0.6–1.4 MB` WS `--key-watcher`) | Often several hundred MB across background helper processes (varies by enabled overlays/features) | Varies by UI stack, resident services, and background polling |
| **Defender & HVCI** | **Zero kernel drivers** (no `WinRing0.sys`) | HP-signed OEM services/drivers | Varies; some tools optionally or historically load `WinRing0.sys` / LHM drivers |
| **2-Min EC Fan Timeout** | **12s keepalive + 5s drift guard + `0x27->0x2E` (4B) latch + `>=93°C` failsafe** | OEM-managed profiles | Varies across versions and EC strategies |
| **dGPU `D3cold` Guard** | **3-bus SetupAPI/CM gate before NVML** | Periodic OEM telemetry | Varies by polling implementation |
| **Reversibility** | **`RollbackVault` + `0x2B` auto-restore + `--diag`** | Preset profile switching | Profile reset / manual restore |

*Note: Third-party memory and disk footprints depend heavily on version, OS build, enabled overlays/plugins, and hardware. Numbers shown for alternatives are representative order-of-magnitude observations, not controlled side-by-side benchmarks.*

---

## 8. Safety, Permissions and Rollback

| Operation | Privilege | Safety Guard |
| --- | --- | --- |
| Live Power, RAPL vs APU, C-States, NVMe SMART, 3-Bus `D3cold` Check, `EcoQoS`, Hz & Brightness | **Standard User** | Read-only hardware queries; display/EcoQoS changes captured in `RollbackVault` |
| BIOS Fan Curves (`0x2E`), Thermal Profiles (`0x1A`), Max Fan (`0x27`), MUX Switch (`0x52`), OMEN Key (`hpqBEvnt`), Charge Mode (`0x2B`), 4-Zone RGB (`0x20009`) | **Administrator** | Serialized `hpqBIntM`, themed MUX restart confirmation (`Restart Now` / `Later` / `Cancel`), `>=93°C` die / `>=58°C` BIOS skin failsafe, frozen/blind-sensor watchdog releasing manual/0-RPM caps to Auto Balanced |
| Windows DC PowerCfg Scheme, Wi-Fi Radio Power Keys, AMD Vari-Bright (`DalABMConfig`), Optional No-UAC Shortcut | **Administrator** | Scoped `OmenDeckElevated` scheduled task locked to `--elevated-ui` (no arbitrary CLI forwarding) |

- **Charge-Inhibit Crash Protection (`0x2B`):** Because HP firmware persists inhibit mode across app exit, OmenDeck writes `%LocalAppData%\OmenDeck\charge_inhibit.flag` whenever `Hold Charge` or `80% Limit` inhibits charging, and automatically sends `0x00` (Auto) on disable, clean exit, unhandled exception, process exit, and next startup.
- **1-Click Undo & Baseline Rollback:** `RollbackVault` records your initial refresh rate, brightness, AMD Vari-Bright level, modified `EcoQoS` PIDs, and DC power scheme so **Undo Last** and **Rollback All** revert edits immediately.

---

## 9. Contributing

Board compatibility reports (`.\OmenDeck.exe --diag`), BIOS fan LUT (`0x2F`) captures, and bug fixes are welcome via [GitHub Issues](https://github.com/raidodex/OmenDeck/issues) and pull requests. Please read [CONTRIBUTING.md](CONTRIBUTING.md) first.

---

## 10. Raido Dex Studio & Companion Software

**OmenDeck** is built by **[Raido Dex](https://github.com/raidodex)**, an independent Windows engineering studio focused on zero-driver, sub-400 KB hardware and media tools ([Studio Hub](https://omendeck.vercel.app/studio) &middot; [X `@raidodex`](https://x.com/raidodex)).

Looking for an ultra-low-wattage dual-engine streaming browser & PlayReady `SL3000` cinema player with 1-click `mpv` (`d3d11va`) handoff and iGPU DXGI LUID locking? Check out our companion app **[StreamLite](https://github.com/raidodex/StreamLite)** ([web overview](https://omendeck.vercel.app/streamlite)).

Released under the [MIT License](LICENSE).
