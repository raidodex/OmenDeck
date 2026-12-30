<p align="center">
  <img src="assets/omendeck-banner.svg" alt="OmenDeck: Zero-WinRing0 HP OMEN and Victus Battery Optimizer and Utility Center" width="100%">
</p>

<p align="center">
  <a href="https://omendeck.vercel.app"><img src="https://img.shields.io/badge/Website-omendeck.vercel.app-ff9e2c?style=for-the-badge" alt="OmenDeck Website"></a>
  <a href="https://getstreamlite.vercel.app"><img src="https://img.shields.io/badge/Companion-StreamLite-22d3ee?style=for-the-badge" alt="StreamLite Companion Player"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-88d67e?style=for-the-badge" alt="MIT License"></a>
  <a href="https://github.com/raidodex/OmenDeck/releases"><img src="https://img.shields.io/badge/EXE-430.0%20KB%20x64-ff9e2c?style=for-the-badge" alt="430.0 KB EXE"></a>
  <a href="https://github.com/raidodex/OmenDeck/releases"><img src="https://img.shields.io/badge/ZIP-v1.4.3%20Portable-ffc069?style=for-the-badge" alt="v1.4.3 Portable ZIP"></a>
  <img src="https://img.shields.io/badge/Kernel_Drivers-Zero_WinRing0-88d67e?style=for-the-badge" alt="Zero WinRing0 Kernel Drivers">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-c8925a?style=for-the-badge" alt="Windows 10/11 x64">
</p>

## 1. What OmenDeck Does

Gaming laptops often drain their battery far faster than expected on idle tasks. Discrete GPUs get woken out of sleep by monitoring polls, background OEM suites stay resident, panels stay locked at 144 Hz, and manual fan targets silently reset after two minutes because of HP firmware timeouts.

**OmenDeck** solves those problems in a single portable **`430.0 KB` executable** (`v1.4.3`) built on Windows `.NET Framework 4.x` with **zero kernel drivers** (no `WinRing0.sys`) for **AMD Ryzen** (`hardware verified`) and **Intel Core / Core Ultra** (`runtime auto-detected, pending community board logs`) laptops. It monitors power rails without waking sleeping GPUs (`AMD ADL` Silicon + `Vari-Bright ABM` on AMD; native Windows `EMI PP0/PP1` Core/iGPU split + `Intel DPST FeatureTestControl` + `SpeedShift PERFEPP` on Intel), highlights **GPU MUX switching (`0x52`)** directly on Overview, includes an **interactive 5-point draggable Custom Fan Curve Studio** (`Edit Curve` -> `Quiet / Balanced / Cool / Custom` with `3°C` hysteresis persisted in `fan_curve.ini`), **per-app `[iGPU]` pin pills** (`UserGpuPreferences` + `RollbackVault` + `GPU Holds` sort), **universal Modern Standby (`S0ix`) `Sleep Blockers & Last Wake` diagnostics** (`powercfg /requests` + `/lastwake`), **8 configurable AC/DC Automation Policies** (including Lid-Close Hibernate on DC) plus **1-Click Max Battery Saver**, **`Adaptive Opt`** & BIOS toggles (`Fan Always On`, `Action Key Mode`) with **Apply & Restart Later**, `Sleep Drain Audit`, `0x2B` charge limits, standalone **`--key-watcher` daemon**, `0x2F` `%`-vs-`RPMx100` LUT auto-scaling, persistent fan memory (`fan_state.ini`), instant **`3–7 ms` single-tap Quick Tray Flyout** + continuous `15s` background Power Lab logging, `>=93°C` failsafe, and 4-zone keyboard RGB (`0x20009`). Across HP OMEN, Victus, and non-HP laptops, unsupported hardware controls show `N/A` cleanly.

<p align="center">
  <img src="assets/omendeck-demo.gif" alt="OmenDeck interactive 6-tab walkthrough: Overview, Power Lab, Wakeup Guard, Thermals and Battery Health, Process Governor, and Keyboard RGB" width="100%">
</p>

<p align="center">
  <a href="https://youtu.be/umTy71kFJ2o"><img src="https://img.shields.io/badge/Watch_15s_Demo-YouTube-ff9e2c?style=for-the-badge&logo=youtube&logoColor=white" alt="Watch the 15-second OmenDeck walkthrough on YouTube"></a>
</p>

---

## 2. Product Screenshots

### Overview Commander
Live battery rate, non-APU `Other ~X.XW` drain readout, CPU Core (`RAPL`) vs whole APU silicon split, 3-bus `D3` sleep guard (`GPU`/`RootPort`/`HDA` via `DEVPKEY_Device_PowerData`), highlighted **`GPU MUX SWITCH (0x52)`** control (`Hybrid` / `Discrete`), dynamic RPM fan bounds, `Auto AC/DC Rules` toggle, **1-Click Max Battery Saver**, refresh rate & Vari-Bright toggles, Wi-Fi power mode, keyboard light toggle, and `EcoQoS` / End Task controls.

<p align="center">
  <img src="assets/screenshots/overview.png" alt="OmenDeck Overview Commander" width="100%">
</p>

### Power Lab (`1m / 15m / 1h` & A/B Comparator)
True time-anchored `4,000`-sample ring buffer (`-60s..NOW`, `-15m..NOW`, `-60m..NOW`) with restart/sleep gap breaks, live `Samples · span / window` readout, clean-idle regression baseline, AC vs Battery profile buckets, `Pin A` vs `Live Delta B` wattage savings benchmarker, and CSV export.

<p align="center">
  <img src="assets/screenshots/power-lab.png" alt="OmenDeck Power Analytics Lab" width="100%">
</p>

### Wakeup Detective & Sleep Blockers (3-Bus `D3` + `powercfg`)
Timestamps and PIDs of `D3 -> D0` GPU transitions and partial root-port wakeups, repeat GPU wakeup callers with 1-click `+ Pin iGPU` buttons, `C1/C2/C3` package sleep residency, Windows timer tick resolution, USB/PCIe devices staying awake in `D0`, and universal **Modern Standby (`S0ix`) Sleep Blockers & Last Wake** (`powercfg /requests` + `/lastwake`).

<p align="center">
  <img src="assets/screenshots/wakeup-detective.png" alt="OmenDeck Wakeup Detective" width="100%">
</p>

### Thermals, Interactive Fan Curve, Battery Health & Automation
CPU Die, iGPU, SoC, dual-NVMe SMART (`IOCTL`), dGPU, and BIOS Skin/Ambient/PCH/VRM thermal slopes, **toggleable 5-point draggable Custom Fan Curve Studio** (`Quiet / Balanced / Cool / Custom`, live probe dot, `fan_curve.ini`), parsed `powercfg /batteryreport` capacity history + **`S0ix` vs Hibernate `Sleep Drain Audit`**, hardware `0x2B` Battery Charge Mode (`Normal (Auto)`, `80% Limit`, `Hold Charge`), **HP BIOS `Adaptive Opt` (Adaptive Battery Extender) toggle** (`Restart Now` / `Apply & Restart Later`), **8-rule configurable AC/DC Automation Policy toggles**, and multi-rate runtime projections.

<p align="center">
  <img src="assets/screenshots/thermals-battery.png" alt="OmenDeck Thermals and Battery Health Lab" width="100%">
</p>

<p align="center">
  <img src="assets/screenshots/fan-curve.png" alt="OmenDeck 5-Point Custom Fan Curve Studio" width="100%">
</p>

### Process Governor, Per-App `[iGPU]` Lock & Rollback Vault
Explicit Standard User vs Administrator boundary, Adaptive Battery Governor (`<15% Eco / >45% Balanced`), bulk `Eco Apps/Web`, **per-process `[+iGPU]` / `[iGPU]` lock (`UserGpuPreferences`) & `GPU Holds` sort**, 1-click Undo / Rollback All, `Key Daemon: ON/OFF` toggle, **BIOS `Fan Always On` & `Action Key Mode` toggles**, and serial-redacted `--diag` export.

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

### Package Sizes & SHA-256 Checksums (`v1.4.3`)
| File | Size | Verification |
| --- | --- | --- |
| `OmenDeck-v1.4.3-win-x64.zip` (portable download archive) | See `SHA256SUMS.txt` | Published in `SHA256SUMS.txt` alongside release asset |
| `OmenDeck.exe` (extracted standalone executable) | **`430.0 KB`** (`440,320 B`) | `2A9F3B900C0CF0E450F409B2E6986F5B5D607476D83083758D6E58AA15FF728C` & [Security Policy](SECURITY.md) |

See [SECURITY.md](SECURITY.md) for SmartScreen transparency and private vulnerability reporting, and [CHANGELOG.md](CHANGELOG.md) for release history (`v1.0.0` to `v1.4.3`).

### Install via Scoop (Canonical Bucket)
```powershell
scoop bucket add raidodex https://github.com/raidodex/scoop-bucket
scoop install raidodex/omendeck
```

*(Manifest lives in [raidodex/scoop-bucket](https://github.com/raidodex/scoop-bucket) and mirrors [`scoop/omendeck.json`](scoop/omendeck.json). A Microsoft `winget` manifest is also in [`packaging/winget/`](packaging/winget/) and submitted to `microsoft/winget-pkgs`.)*

### Install & Run Manually
1. Download `OmenDeck-v1.4.3-win-x64.zip` from [omendeck.vercel.app](https://omendeck.vercel.app) or [GitHub Releases](https://github.com/raidodex/OmenDeck/releases).
2. Verify the archive hash in PowerShell against the published `SHA256SUMS.txt`:
   ```powershell
   (Get-FileHash .\OmenDeck-v1.4.3-win-x64.zip -Algorithm SHA256).Hash
   ```
3. Extract to any folder you own and launch `OmenDeck.exe`. No installer, background service, or reboot is required (for optional elevated scheduled tasks, install under `Program Files` as noted below).
4. Click **Unlock BIOS Fans** in the top bar only when you want administrator-gated fan, thermal, charge-mode, MUX, BIOS WMI, OMEN Hub service control, or RGB controls.

### Security & Permissions Note
- **Unsigned open-source binary:** New or unsigned downloads may trigger Windows Defender SmartScreen warnings. SmartScreen evaluates publisher and file-hash reputation, and unsigned executables cannot accumulate publisher certificate reputation (`v1.4.3` is not code-signed). Verify the published SHA-256 checksum or compile straight from source in one command using Windows' built-in `.NET Framework 4.x` compiler (`csc.exe`).
- **No kernel driver:** Does not ship, extract, or load `WinRing0.sys` or any custom `.sys` driver. Works with Microsoft Defender, Secure Boot, and HVCI Memory Integrity enabled.
- **No silent persistence:** OmenDeck runs only while opened. Creating the optional no-UAC desktop shortcut (`OmenDeckElevated`) or Key Watcher daemon (`OmenDeckKeyWatcher`) is explicit, strictly locked to `--elevated-ui` / `--key-watcher`, and requires both Administrator elevation and `OmenDeck.exe` to be installed in an Administrator-protected `Program Files` directory (e.g. `C:\Program Files\OmenDeck\OmenDeck.exe`); elevated task registration is automatically disabled for portable `Downloads`, `Desktop`, `Temp`, `AppData`, or `Scoop` locations.

### Build From Source
Windows 10 and 11 include `.NET Framework 4.x` (`csc.exe`) out of the box, with no Visual Studio or NuGet dependencies:

```powershell
# Compile OmenDeck.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build_omendeck.ps1

# Build + package OmenDeck-v1.4.3-win-x64.zip + SHA256SUMS.txt
powershell -NoProfile -ExecutionPolicy Bypass -File .\package_release.ps1
```

---

## 4. Supported Hardware

OmenDeck probes HP WMI capabilities dynamically at runtime instead of hardcoding a single laptop layout. Below is the exact verification status:

| Laptop / Board | Status | Verified Capabilities |
| --- | --- | --- |
| **HP OMEN 16-xd0xxx** (Baseboard **`8BCD`**, AMD APU + RTX 4050, Hybrid/RTD3) | **Hardware Verified** | 2 fans (`1500-6500 RPM` via `0x2F`), `0x27 -> 0x2E` (4B) Max Fan & manual RPM latch, `0x1A` Eco/Balanced/Perf (`rc=0`), 3-bus `D3` sleep guard (`GPU=D3 Root=D3 HDA=D3`), `0x2B` Battery Charge Mode (`Auto` / `Inhibit`), `0x52` MUX Switch (`Hybrid,Discrete`, `0x20008/0x28` mask `0x06`), `hpqBEvnt` OMEN Key (`0x1D / 0x21A5`), `0x20009` 4-zone RGB (`Type 0x07` + `0x02` readback), dual-NVMe SMART, AMD Vari-Bright ABM |
| Other **HP OMEN** (15 / 16 / 17 / Transcend), **HP Victus** (15 / 16), & consumer Windows 10/11 laptops (Intel or AMD) | **Auto-Detected & Honest Fallbacks** | Dynamic 1-fan vs 2-fan (`0x10`), OEM fan LUT bounds (`0x2F`), V1/V0 thermal byte fallback (`0x1A`), universal BIOS WMI probes (`Adaptive Battery Extender/Optimizer`, `Fan Always On`, `Action Key Mode`, showing `N/A` if unsupported), `IsPwrHibernateAllowed()` check, universal new-app iGPU/EcoQoS guard, and `UMA` / non-RGB fallbacks |

> **Help expand the matrix:** Run `.\OmenDeck.exe --diag` (serial numbers are redacted automatically) and submit the board ID and result via [GitHub Issues](https://github.com/raidodex/OmenDeck/issues).

---

## 5. Features and Benefits

| Feature | User Benefit | Implementation Detail |
| --- | --- | --- |
| **Silent GPU Sleep Guard** | Avoids waking sleeping discrete GPUs during monitoring ticks | Checks `CM_Get_DevNode_PropertyW` (`DEVPKEY_Device_PowerData`) across GPU, PCIe Root Port, and NV HDAUDIO for generic Windows `D3` state before skipping NVML *(Note: PnP `DEVPKEY_Device_PowerData` reports `D3` without separating `D3hot` vs `D3cold` rail cutoff natively)* |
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
| Download Archive Size | See `SHA256SUMS.txt` (`v1.4.3` portable ZIP) | `(Get-Item .\OmenDeck-v*.zip).Length` |
| Extracted Executable Size | **`430.0 KB`** (`440,320 bytes`, `v1.4.3`) | `(Get-Item .\OmenDeck.exe).Length` |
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

| Capability | OmenDeck v1.4.3 | HP OMEN Gaming Hub | Other Third-Party Utilities |
| --- | --- | --- | --- |
| **Disk Footprint** | **`430.0 KB` EXE** (`portable ZIP + docs/SECURITY`) | Multi-hundred MB OEM suite (varies by installed modules and Store updates) | Varies widely (typically single-digit to tens of MB depending on runtime/framework) |
| **Active & Tray Memory** | **`59.45 MB` WS / `36.32 MB` Private** open; **`2.52 MB` WS** `--tray` (`~0.6–1.4 MB` WS `--key-watcher`) | Often several hundred MB across background helper processes (varies by enabled overlays/features) | Varies by UI stack, resident services, and background polling |
| **Defender & HVCI** | **Zero kernel drivers** (no `WinRing0.sys`) | HP-signed OEM services/drivers | Varies; some tools optionally or historically load `WinRing0.sys` / LHM drivers |
| **2-Min EC Fan Timeout** | **12s keepalive + 5s drift guard + `0x27->0x2E` (4B) latch + `>=93°C` failsafe** | OEM-managed profiles | Varies across versions and EC strategies |
| **dGPU `D3` Guard** | **3-bus SetupAPI/CM `D3` gate before NVML** (`DEVPKEY_Device_PowerData`) | Periodic OEM telemetry | Varies by polling implementation |
| **Reversibility** | **`RollbackVault` + `0x2B` auto-restore + `--diag`** | Preset profile switching | Profile reset / manual restore |

*Note: Third-party memory and disk footprints depend heavily on version, OS build, enabled overlays/plugins, and hardware. Numbers shown for alternatives are representative order-of-magnitude observations, not controlled side-by-side benchmarks.*

---

## 8. Safety, Permissions and Rollback

| Operation | Privilege | Safety Guard |
| --- | --- | --- |
| Live Power, RAPL vs APU, C-States, NVMe SMART, 3-Bus `D3` Check, `EcoQoS`, Hz & Brightness | **Standard User** | Read-only hardware queries; display/EcoQoS changes captured in `RollbackVault` |
| BIOS Fan Curves (`0x2E`), Thermal Profiles (`0x1A`), Max Fan (`0x27`), MUX Switch (`0x52`), OMEN Key (`hpqBEvnt`), Charge Mode (`0x2B`), 4-Zone RGB (`0x20009`) | **Administrator** | Serialized `hpqBIntM`, themed MUX restart confirmation (`Restart Now` / `Later` / `Cancel`), `>=93°C` die / `>=58°C` BIOS skin failsafe, frozen/blind-sensor watchdog releasing manual/0-RPM caps to Auto Balanced |
| Windows DC PowerCfg Scheme, Wi-Fi Radio Power Keys, OMEN Hub Service Toggle, AMD Vari-Bright (`DalABMConfig`), Optional Scheduled Tasks | **Administrator** | Scoped `OmenDeckElevated` (`--elevated-ui`) / `OmenDeckKeyWatcher` (`--key-watcher`) tasks refuse user-writable portable paths (`Downloads`, `Desktop`, `Temp`, `Scoop`) and require a `Program Files` install protected against non-admin writes |

- **Charge-Inhibit Crash Protection (`0x2B`):** Because HP firmware persists inhibit mode across app exit, OmenDeck writes `%LocalAppData%\OmenDeck\charge_inhibit.flag` whenever `Hold Charge` or `80% Limit` inhibits charging, and automatically sends `0x00` (Auto) on disable, clean exit, unhandled exception, process exit, and next startup.
- **1-Click Undo & Baseline Rollback:** `RollbackVault` records your initial refresh rate, brightness, AMD Vari-Bright level, modified `EcoQoS` PIDs, and DC power scheme so **Undo Last** and **Rollback All** revert edits immediately.

---

## 9. Contributing

Board compatibility reports (`.\OmenDeck.exe --diag`), BIOS fan LUT (`0x2F`) captures, and bug fixes are welcome via [GitHub Issues](https://github.com/raidodex/OmenDeck/issues) and pull requests. Please read [CONTRIBUTING.md](CONTRIBUTING.md) first.

---

## 10. Companion App: StreamLite

Looking for a lightweight Windows application for navigating and organizing access to streaming websites with optional `mpv` handoff and iGPU DXGI LUID routing? Install **[StreamLite from the Microsoft Store](https://apps.microsoft.com/detail/9PLT2DMBKMH5)**, or explore the open-source portable build on **[GitHub](https://github.com/raidodex/StreamLite)** ([getstreamlite.vercel.app](https://getstreamlite.vercel.app)).

Released under the [MIT License](LICENSE).
