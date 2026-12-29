# Changelog

All notable changes to **OmenDeck** are documented in this file.
Releases are published at https://github.com/raidodex/OmenDeck/releases.

## [1.4.3] - 2026-12-29

Reliability, PID-reuse safety, GPU rollback sync, and subprocess-tree timeout cleanup release.

- **PID-Reuse Safe Executable Resolution (`HardwareProbe.TryGetProcessExeSafe`, `SystemControls.ResolveExePathForApp`):** Validates cached `_pidExeCache` paths and caller-supplied `hintPath` filenames against `ProcessName`/`appName` before use, evicting stale entries so recycled Windows PIDs never cause `[iGPU]` pin toggles to target the wrong executable.
- **Undo-Unpin `WrittenGpuPreferences` Sync (`RollbackVault.TryRestoreGpuPrefEntry`):** Updates `WrittenGpuPreferences[exePath]` after restoring or deleting a registry value so a subsequent `RollbackAllToBaseline()` still restores the original baseline (both existing values and originally absent entries) after undoing an unpin.
- **Timeout-Enforcing Subprocess Capture with Tree Termination (`SystemControls.RunCaptureWithTimeout`, `KillProcessTree`):** Replaced synchronous `StandardOutput.ReadToEnd()` before `WaitForExit` in `SystemRollbackBackend.RunCapture`, `SleepAuditStore.RunPowerCfgText`, and `KeyWatcherHost.QueryTaskXml` with async stdout/stderr draining and `taskkill.exe /T /F /PID` process-tree cleanup on timeout (`p.Kill()` fallback).
- **Regression Coverage (`tests/OmenDeckTests.cs`):** Expanded unit + mock rollback + real subprocess suite to **`144 passed, 0 failed`** (`5A`, `5B`, `5B2`, `5C`).

## [1.4.2] - 2026-12-27

Security, privilege-boundary, multi-entry GPU rollback, telemetry sampling, BIOS recovery, and privacy release.

- **Main UI Hardware Sampling Fix (`HardwareProbe.Collect`):** Cleared erroneous `s.IsLightweightTraySample = true` in `HardwareProbe.Collect()`, keeping lightweight tray mode scoped strictly to `CollectInstantTraySeed()` and `CollectTrayHoverSnapshot()` so main-UI `OmenDeckAnalytics` power attribution, thermal alerts, fan-curve state, regression tracking, and CSV flush intervals run normally.
- **Multi-Entry `UserGpuPreferences` Rollback (`RollbackVault`):** Extended `IRollbackBackend` and `RollbackVault` (`OrigGpuPreferences` + `WrittenGpuPreferences`) to record pre-modification baseline values (or absent state) for every `UserGpuPreferences` entry modified by `PinShellsToIGpu()`, `GuardNewAppsOnBattery()`, and `ToggleExeIGpuPin()`, persist `OrigGpuPref` lines in `rollback_baseline.ini`, restore multi-entry undo batches, delete previously absent entries on rollback, and avoid overwriting unrelated or independently user-modified entries.
- **OMEN Hub Service Privilege Enforcement (`_btnToggleOmen`):** Added `PrivilegeOp.ManageBackgroundServices` (`Administrator`) to `PrivilegeBoundary.Rules`; updated `ToggleOmenHubBackground` / `ToggleOmenHubBackgroundWith` to return explicit status booleans/messages and abort before flag/task/service mutations when non-admin; locked `_btnToggleOmen` for non-admin sessions with accurate `LockedClick` messaging and zero false success footers; gated overlay status badges and Resume thermal writes in `OmenDeck.cs` and initial `KeyboardRgbView` controls in `OmenDeckViews.cs`.
- **Hardened Elevated Scheduled Tasks (`ScheduledTaskSecurity`):** Added `ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath` / `ValidateElevatedTaskExecutablePathWith` requiring `OmenDeck.exe` in an Administrator-protected `Program Files` directory free of reparse points and non-admin write ACEs; blocked `OmenDeckElevated` and `OmenDeckKeyWatcher` creation, repair, and `/run` launch from `Downloads`, `Desktop`, `Temp`, `AppData`, `Scoop`, or UNC paths, and disabled elevated task install buttons in the UI when running from portable paths.
- **Conditional BIOS Thermal & Fan Recovery (`BiosThermalRecovery`):** Replaced unconditional `SafeRestoreAutoFans()` calls on `ProcessExit` and `UnhandledException` with `HpWmiBios.RecoverOnExit()`, restoring fan latches and previously captured in-session BIOS thermal modes only when OmenDeck actually applied an override, skipping blind `Balanced (1)` writes, detecting independent external user resets (`0x26 == 0`), and handling incomplete initialization or WMI exceptions safely.
- **Benchmark Log Privacy (`scripts/benchmark_omendeck.ps1`):** Emits relative executable filename (`OmenDeck.exe`) rather than local filesystem paths containing usernames (`dist/benchmarks/`), with isolated C# unit and mocked regression coverage expanded to `130` checks (`tests/OmenDeckTests.cs`).

## [1.4.1] - 2026-12-26

Security, rollback-verification, telemetry accuracy, and test-isolation maintenance release.

- **`RollbackVault` & OGH Prior-State Restoration (`IRollbackBackend`):**
  - Refactored `RollbackVault.RollbackAllToBaseline()` and `SystemControls.ToggleOmenHubBackground()` behind `IRollbackBackend` / `SystemRollbackBackend` (`RollbackAllToBaselineWith` and `ToggleOmenHubBackgroundWith`).
  - Restores captured `OrigExplorerPref` (`HKCU\Software\Microsoft\DirectX\UserGpuPreferences` — deleting added values cleanly via `OpenSubKey` when absent in baseline), Wi-Fi NIC keys (`LowPowerEnable`, `TxPowerLevel`, `UAPSDSupport`, `AMSDUTx`), and `OrigWifiPowerSaving` DC `powercfg` index.
  - Updated `pause_ogh.flag` to capture exact prior `Overlay=0|1;OverlayCustom=0|1;Svc=0|1` task/service state (preserving captured baseline across redundant pause calls) rather than assuming defaults or re-enabling disabled tasks/stopped services on rollback.
- **Hardened `AppUpdater` JSON Parser:** Replaced Regex GitHub API scraping with strict JSON string extraction (`ExtractJsonStringField`), HTTPS `github.com` release URL verification (`IsSafeGitHubReleaseUrl`), and numeric version tag comparison (`IsNewerVersionTag`).
- **Accurate PnP `D3` Telemetry Framing:** Updated UI cards, tooltips (`FormatTrayTooltip` -> `"dGPU D3"`), confirmation dialogs, and wakeup logs (`OmenDeck.cs`, `OmenDeckViews.cs`, `OmenDeckAnalytics.cs`) to report `3-Bus D3` / `D3 Sleep` instead of inferring `D3cold · 0 W` directly from `CM_Get_DevNode_PropertyW(DEVPKEY_Device_PowerData)`, which reports generic Windows `D3` without separating `D3hot` from `D3cold` or measuring power consumption independently.
- **Clean Auto-Pin Process Allowlist (`OmenDeckCore.cs`):** Removed hardcoded third-party editor/IDE process entry from `AutoPinProcessNames` and `PinShellsToIGpu()`, preserving standard Windows shell and media app pinning cleanly.
- **Segmented Toggle Highlight Fix (`OmenDeckWidgets.cs`, `OmenDeckViews.cs`, `OmenDeck.cs`):** Fixed `Live Trends | Fan Curve` (`_segThermView`) and sibling segmented bars (`_segCurvePower`, `_segCurvePreset`, `_segSort`, `_segPoll`, `_segProcSort`) updating `SelectedIndex` + calling `.Invalidate()` cleanly on click (`with ControlStyles.StandardDoubleClick` disabled so rapid toggle clicks are never swallowed).
- **Isolated Unit & Mocked Rollback Test Suite + Release Packaging:** Added `tests/OmenDeckTests.cs` (`74` non-mutating unit + `FakeRollbackBackend` integration + tray-tooltip/process-pin + `Live Trends / Fan Curve` toggle tests), local `.github/workflows/ci.yml` (`unverified on GitHub Actions until pushed`), `scripts/benchmark_omendeck.ps1`, and bundled `SECURITY.md` & `CHANGELOG.md` in release archives.

## [1.4.0] - 2026-12-26

- **Dual AC vs. Battery Fan Curves (`CustomFanCurveStore` + Auto-Switch AC/DC):**
  - Expanded the 5-point fan curve engine (`fan_curve.ini`) to maintain independent **DC Battery** (`Quiet` whisper default with `0-RPM Idle < T1`) and **AC Charger** (`Balanced` default) curves, plus an **Auto-Switch Curve AC/DC** toggle that automatically swaps profiles when plugging in or unplugging the charger.
  - Added a `DC Battery | AC Charger` segmented editor switch in `Thermals & Batt` -> `Fan Curve` and legacy single-curve migration on first launch.
- **1-Click Clipboard Diagnostics (`ExportSanitizedDiagnostics`):**
  - Clicking `Export Diag` (header, tray menu, or `Ctrl+D`) now automatically copies the sanitized diagnostic report to your clipboard in addition to saving `OmenDeck_Diagnostics_*.txt`, ready to paste straight into compatibility issue `#1`.
- **On-Demand GitHub Release Check (`AppUpdater`):**
  - Added a non-blocking **Check Updates** button in `Thermals & Batt` (`Runtime Matrix`) and **Check Updates (v1.4.0)** item in the system tray menu querying `releases/latest` only when clicked (zero idle background network polling).
- **Packaging Sync:** Updated Scoop (`scoop/omendeck.json`) and WinGet (`packaging/winget/`) manifests to `v1.4.0`.

## [1.3.0] - 2026-12-25

- **Interactive 5-Point Custom Fan Curve Studio (`CustomFanCurveStore` + `Thermals & Batt`):**
  - Replaced the hardcoded `Smart Curve` table with a draggable 5-node `Temp °C -> Fan Duty` curve editor (`35–95°C`, `%` and `RPM` scales auto-adapted from `0x2F` LUT bounds) with live hardware probe dot, `3°C` downward hysteresis, monotonic neighbor clamping, `Quiet / Balanced / Cool / Custom` presets, optional `0-RPM Idle < T1 (<55°C)`, and persistent storage in `fan_curve.ini`.
  - Added a `Live Trends | Fan Curve` toggle in `Thermals & Batt` plus a 1-click `Edit Curve` shortcut button in Overview's `Fans & Thermal Profile` card.
- **Per-App `[iGPU]` Lock (`UserGpuPreferences`) & `GPU Holds` Sort (`Processes` & `Wakeup Guard`):**
  - Added a live `[+iGPU]` / `[iGPU]` pill beside `[EcoQoS]` and `[End Task]` on every unprotected process row (Overview & `Processes` tab) plus quick `+ Pin iGPU` badges on Repeat GPU Wake Offenders in `Wakeup Guard`.
  - Toggling `[iGPU]` sets/clears `GpuPreference=1` (`HKCU\Software\Microsoft\DirectX\UserGpuPreferences`) and pushes exact registry state recovery into `RollbackVault` (`Undo Last` / `Rollback All`) while preventing background `AutoEcoAppsOnDc` from re-pinning user-unpinned apps.
  - Added a 5th `GPU Holds` sort mode prioritizing processes actively holding the discrete GPU or pinned to iGPU.
- **Universal Modern Standby (`S0ix`) Sleep Blockers & Last-Wake Diagnostics (`SleepAuditStore`):**
  - Added non-blocking async `powercfg /requests` + `powercfg /lastwake` auditing in `Wakeup Guard` (`Scan Sleep` button + automatic scan on tab open) to surface active `DISPLAY`, `SYSTEM`, `AWAYMODE`, and `EXECUTION` blockers alongside the hardware last-wake source on any Windows 10/11 laptop (no kernel drivers required).
- **Precision Instrument UI Polish & Clarity:**
  - Refined `ObsidianCard` header dividers, `6px` specular-highlighted `PillButton` / `SegmentedBar` controls with active bottom indicators, clean `SYSTEM` badges on protected rows, `Adaptive Opt` label clarity for HP BIOS Adaptive Battery Extender, and dotted gridlines on thermal trends and curve charts while keeping OmenDeck's signature dark obsidian + phosphor amber/mint palette.

## [1.2.8] - 2026-12-24

- **Continuous Background Tray Telemetry & Clean Chart Gap Breaks:**
  - Keeps a lightweight background recorder (`RecordTrayAnalyticsTickAsync`, `15s` interval) active whenever OmenDeck is running in `--tray` or minimized via `HideToTray()`, calling `HardwareProbe.CollectTrayHoverSnapshot(false)` (`~11 ms` on AMD ADL, D3cold-safe, populates `RefreshHz` + `ProfileTag` + dGPU/Root/HDA states + `OmenDeckAnalytics.Ingest()`) so `Power Lab` (`15m` / `1h`) and `Wakeup Guard` stay continuously populated instead of going blank while minimized (`2.52–2.56 MB` settled tray WS).
  - Protected full-session metrics from lightweight tray samples (`IsLightweightTraySample`): uses `-1` sentinel for unsampled PDH `C3%` (`ComputeWindowStats` averages only samples with `C3 >= 0`), skips `CpuUtil`-based false heat/idle regression alerts and attribution overwrites during tray ticks, and flushes `history_1h.csv` incrementally on every tray sample (`15s` durability across exits/reboots).
  - Replaced the `0.08 * windowSec` (`288s` on `1h`) `DrawTimeSeries` gap threshold in `PowerAnalyticsView` with a strict `12s` (`1m`) / `24s` (`15m` / `1h`) break so real sleep/restart gaps never draw diagonal bridge lines across missing intervals, and updated the chart coverage footer to sum only connected non-gap intervals.

## [1.2.7] - 2026-12-24

- **Instant Single-Tap Tray Flyout (`3 ms` cached reopen, zero `220 ms` click wait):**
  - Removed the `220 ms` `_trayClickTimer` delay on single-click, guarding double-click restore via `_suppressTrayClickUntilUtc` and taskbar click-dismiss bounce via `LastDeactivateUtc`.
  - Pre-builds and reuses one persistent `TrayFlyoutForm` instance (`EnsureTrayFlyoutBuilt()` + `Hide()` instead of recreating/disposing every tap), dropping cached flyout open latency to **`3 ms`** while keeping `--tray` working set trimmed (`2.56 MB` WS after 5s settle).
  - Eliminated hidden tray/flyout wakeup lag caused by process-wide `EcoQoS`: clears `SetEcoQoS(..., false)` immediately on flyout/deck interaction and re-arms `SetEcoQoS(..., true)` + `TrimMemory(true)` only when settled idle in tray.
  - Populated `_latest` during `RequestTrayHoverRefresh` in `--tray` mode and added a pure Win32/Registry `CollectInstantTraySeed()` fallback (`47 ms` cold) so single-tap flyout cards render live metrics on frame 1 instead of opening blank, while background `RefreshTrayFlyoutAsync` updates asynchronously with coalesced concurrency.
  - Removed `WmiMonitorBrightness` from `CollectTrayHoverSnapshot(true)`, cached `GetBacklightState` across taps (`UpdateCachedBacklight`), replaced blocking `Win32_ComputerSystem` / `Win32_BaseBoard` / `Win32_Processor` WMI startup queries in `EnsureSystemIdentity()` with sub-millisecond Registry lookups first, and skipped the 5.1s `Win32_PerfFormattedData_Counters_ThermalZoneInformation` fallback on tray/flyout paths (`ReadAcpiThermalFastC(false)`).
  - Switched interactive startup and `--tray` `Open Full Deck` (`RestoreFromTray()`) to non-blocking first render + deferred `550 ms` PDH delta refresh (`_startupDeltaTimer`) and offloaded tray dGPU D3 Explorer restart onto `ThreadPool`.
  - Added automated cached-reopen latency assertion to `--audit-ui` (`16 passed, 0 failed`; `TrayFlyoutCachedReopen: 3 ms`).

## [1.2.6] - 2026-12-24

- **Single-Tap System Tray Quick Flyout Popup (`TrayFlyoutForm`):**
  - Left-clicking (single-tap) OmenDeck's tray icon now opens a compact `348×308` Obsidian-themed Quick Flyout right above the taskbar corner (`PositionNearAnchor` across bottom, top, side, and overflow trays). Double-clicking still opens the full OmenDeck window cleanly.
  - Live `1.5s` cards display **`POWER & WATT`** (Battery `-W`, AC Charging `+W`, Silicon/Pkg W, voltage, ETA, `dGPU D3cold / Active W`) and **`THERMAL & FANS`** (`CPU °C`, active `GPU °C`, `NVMe SSD °C`, and `Fan RPMs`), with instant 1-tap controls (`Eco / Auto / Perf / Max Fan`, `60/144 Hz` toggle, `Kbd Light`, smart `dGPU: D3cold (Pin)` / `Sleep dGPU -> D3`, `Open Full Deck`, and `1-Click Max Battery Saver`).
  - Auto-dismisses on `Esc` or clicking away and triggers working-set trim back down when minimized in tray (`~0.63 MB` WS in `--tray` mode).
  - Added `--screenshot-flyout` preview support and flyout layout/render assertion to `--audit-ui` (`15 passed, 0 failed`).

## [1.2.5] - 2026-12-24

- **Live Tray Hover Tooltip (Temperature & Wattage):**
  - Moving/hovering over the `OmenDeck` tray icon dynamically displays live wattage (`BAT -X.XW` / `AC +X.XW` / Silicon `Si` / `Pkg` / `GPU` watts) and temperatures (`CPU °C` + active `GPU °C` or `dGPU D3 0W` + `SSD °C`) formatted cleanly within Win32/WinForms' 63-character multi-line `NotifyIcon.Text` limit.
  - Added isolated `HardwareProbe.CollectTrayHoverSnapshot()` (`~12 ms` on AMD ADL, `~48 ms` ACPI fallback without waking sleeping `D3cold` dGPUs, plus on-demand RAPL on AC Intel), updating on hover (`_tray.MouseMove` debounced), UI refresh ticks, `--tray` startup (`0.64 MB` WS after trim), and tray thermal watch ticks.
  - Expanded `--audit-ui` (`14 passed, 0 failed`) to validate live tray hover sampling and `NotifyIcon.Text` length across Battery, AC Charging, Active dGPU, and UMA modes.

## [1.2.4] - 2026-12-24

- **Full Interactive Button, Persistence & Trait Audit (`--audit-ui`):**
  - Fixed `CollectProcesses` dropping `Eco ON` button highlights after 2 seconds (`RollbackVault.ModifiedEcoPids` now restores `Throttled` across ticks and clears properly when toggled off or bulk-applied).
  - Enforced `0x2B` **80% Limit** inside the lightweight `RunTrayThermalWatchTick()` / `HideToTray()` watchdog so charge inhibit still engages/releases at `>=80%` / `<=75%` when minimized to tray.
  - Raised `FanStateStore.Load` upper bound from `8500` to `10500` so `90%–100%` manual targets persist cleanly on `%`-scaled Intel OMEN boards, and fixed remaining `%`-scale strings/rings (`LatchMaxFanMode`, `RestoreSavedFanStateOnLaunch`, `HandleOmenKeyPressed`, `--test-controls`, `--self-audit`, `--snapshot`).
  - Added full `RollbackVault` capture and restore for `OrigPerfEpp` and `OrigIntelDpst`, non-clipping `PaintAttributionCard` footer layout, `ValueCommitted` flush + scoped `InvalidateBrightnessCache()` on brightness drags, and `ClearWakeHistory()` reset on Clear.
  - Wired missing `LockedClick` feedback handlers (`_segHz`, `_chkAutoThermal`, `KeyboardRgbView` `_btnPower`/`_btnApply`, `_pillAdmin`, `_pillPwr` Hz toggle), preserved RGB zone colors on `"Off"` preset + verified hardware return codes, enforced Admin & exit-code checks in `KeyWatcherHost.RemoveTask`, and added automated headless 6-tab UI verification (`--audit-ui`).

## [1.2.3] - 2026-12-24

- **Pure-Userspace Intel Platform Support (Zero WinRing0, Unified EXE):**
  - Added Intel Energy Meter PDH sub-domain counters (`\Energy Meter(RAPL_Package0_PP0)\Power` CPU Cores and `\Energy Meter(RAPL_Package0_PP1)\Power` Intel Iris Xe / Arc iGPU) in `PdhSampler`, surfacing Package vs Cores vs Intel iGPU split in Overview, `--self-audit`, and `--snapshot`.
  - Added cached Intel display driver subkey discovery (`GetIntelDispKey()`) plus **Intel DPST (`FeatureTestControl` bit `0x10`)** and **`powercfg` SpeedShift Energy Performance Preference (`PERFEPP` `0–100%`)** DC tuning (`SetIntelDpst` / `SetDcPerfEpp`), morphing the Overview efficiency strip seamlessly between AMD Vari-Bright (`ABM`) and Intel `DPST + PERFEPP` (also integrated into `1-Click Max Battery Saver` and `RollbackVault`).
  - Upgraded `ProbeFanTableBounds(0x2F)` to inspect `0..100` entries and detect percentage (`0–100%`) vs `RPM / 100` (`10..85`) firmware LUT scales (`FanScaleIsPercent`, `FanLutSummary` logged in `--self-audit` / `--diag`), scaling `SleekSlider`, floor targets, and drift checks safely on Intel and legacy HP OMEN/Victus boards without affecting `RPMx100` boards (`8BCD`).
  - Updated `WakeupDetectiveView` and Overview C-State labels (`OSC3`) on Intel hybrid systems to transparently clarify Windows OS ACPI core sleep vs hardware MSR states.

## [1.2.2] - 2026-12-24

- **Fixed Random `--key-watcher` & In-App OMEN Key Dropouts:**
  - Replaced default `schtasks /create` CLI invocation in `KeyWatcherHost.InstallTask()` with unified XML task registration (`DisallowStartIfOnBatteries=false`, `StopIfGoingOnBatteries=false`, `StopOnIdleEnd=false`, `ExecutionTimeLimit=PT0S`, `RestartOnFailure=PT1M`) so Windows Task Scheduler no longer kills `--key-watcher` when unplugging AC or after 72 hours.
  - Added automatic XML self-repair (`EnsureHealthyTaskAndDaemon()`) on elevated launch to upgrade existing `OmenDeckKeyWatcher` tasks seamlessly.
  - Subscribed to `ManagementEventWatcher.Stopped` (`OmenKeyWatcher.OnWmiStopped`) and added sleep/resume wall-clock vs monotonic delta detection + `WaitHandle.WaitAny(15s)` supervision inside `--key-watcher` (avoiding stalled `SystemEvents` on blocking `[STAThread]`), plus in-app `HandleOmenKeyDropped` auto-reconnect.
  - Scoped daemon arbitration to `Local\OmenDeck_AdminKeyActive` so `--key-watcher` still stays active when OmenDeck is opened as a Standard User.
- **Restored Tab UI Sync After Tray Minimize (`HideToTray` -> Restore):** Preserved `Power Lab` window (`1m`/`15m`/`1h`), `Thermals & Batt` selected charge mode highlight, and `Processes` `Adaptive Governor` toggle highlight across secondary tab disposal and reconstruction.

## [1.2.1] - 2026-12-24

- **Universal Hardware & Multi-Vendor Compatibility Fixes:** Added standard-user-safe `HasGamingWmiSchema()` (`hpqBIntM`) and `HasEventSchema()` (`hpqBEvnt`) capability probing, `FanControlSupported` and `ChargeModeSupported` gating (`N/A` on unsupported boards), word/token matching on `HP_BIOSSetting.PossibleValues` (`Enable`/`Enabled`), multi-vendor discrete GPU detection (NVIDIA + AMD RX/Pro + Intel Arc), universal PnP `IsUsbDeviceRemovable()` via `CM_Get_DevNode_PropertyW(DEVPKEY_Device_Capabilities)`, AMD ADL adapter `0..3` probing, dynamic panel Hz/Wh labels, and `DisplaySettingsChanged` live refresh updates.
- **Deep Memory & Binary Size Optimizations (Zero Packers / Zero WinRing0):**
  - Dropped `/reference:System.Xml.dll` and `/reference:System.Core.dll` from `build_omendeck.ps1`, replacing `XmlDocument` battery-report parsing with a lightweight string parser and `HashSet<T>` with built-in `List<T>`/`Dictionary<T,byte>` collections.
  - Deferred WinForms tab construction (`Power Lab`, `Wakeup Guard`, `Thermals & Batt`, `Processes`, `Keyboard RGB`) until clicked, deferred UI construction in `--tray` startup, disposed cached secondary tabs on `HideToTray()`, and added a `180ms` post-hide full Gen2 GC + `SetProcessWorkingSetSize(-1,-1)` trim (`Closed to Tray` Working Set dropped **`61.30 MB -> 0.47 MB`**; `--tray` dropped **`4.32 MB -> 0.51 MB` WS / `36.57 MB -> 29.75 MB` Private**, handles `491 -> 375`).
  - Consolidated duplicate font instances across widgets, views, and headers into shared static `Theme` fonts, converted `PowerSamplePoint` to a compact value-type `struct`, deferred `powercfg /batteryreport` until Tab 3 or `--diag`, and added a per-PID cache in `GuardNewAppsOnBattery()`.

## [1.2.0] - 2026-12-24

- **Universal Consumer Board BIOS & Fallback Guards (`root\HP\InstrumentedBIOS`):** Added unified WMI capability detection (`GetBiosEnumSetting` / `SetBiosEnumSetting`) checking `IsReadOnly`, setup password status, and return codes across HP OMEN, Victus, and consumer boards; unsupported or locked settings display `N/A` and explicitly inform the user instead of failing silently.
- **Adaptive Battery Extender / Optimizer Toggle (`Thermals & Batt`):** Live read/toggle of `Adaptive Battery Extender` / `Adaptive Battery Optimizer` directly inside Battery Health Lab, wired to the unified 3-button `Restart Now` / `Apply & Restart Later` / `Cancel` dialog.
- **BIOS `Fan Always On` & `Action Key Mode` Controls (`Processes`):** Added toggle pills in the Hardware Ribbon with 3-button restart deferral (`Apply & Restart Later`), queued alongside GPU MUX changes with a clickable **`Reboot Queued`** pill in the header bar.
- **Universal Lid-Close Hibernate on DC & Sleep Drain Audit:** Added `IsPwrHibernateAllowed()` kernel capability detection, 8th AC/DC policy toggle (`Lid Close -> Hibernate on Battery` to eliminate Modern Standby S0ix drain), and `powercfg /batteryreport` S0ix vs. Hibernate burn telemetry (`SLEEP DRAIN AUDIT`).
- **System-Wide App-Launch Spike & Memory Guards:** Added incremental `GuardNewAppsOnBattery()` (auto-pins newly launched non-game GUI/Electron/browser apps to iGPU and applies background-only `EcoQoS` while sparing the foreground window; also runs cleanly at a 30s interval in tray mode), DC `LATENCYHINTPERF = 0` in `UltraBattery`, and Windows kernel `MemoryCompression` + `PageCombining` assurance.

## [1.1.2] - 2026-12-23

- Fixed Power Lab `15m Window` vs `1h Window` chart scaling by replacing stretched sparklines with timestamp-anchored `DrawTimeSeries(...)` axes (`-60s..NOW`, `-15m..NOW`, `-60m..NOW`), gap breaks across restarts/sleeps, and live span/sample readout.
- Raised Power Lab `MaxHistorySamples` from `1,800` to `4,000` so a full 60-minute window at 1s polling stays in memory.
- Added standalone `--key-watcher` background daemon (`~0.4 MB` idle trimmed working set) with `--install-key-watcher` / `--remove-key-watcher` CLI flags and UI `Key Daemon: ON/OFF` toggle so the physical OMEN Key can wake OmenDeck even after exit.
- Added `DiagLog` ring buffer (`--self-audit` and `--diag`), restarted `OmenKeyWatcher` cleanly on `PowerModes.Resume`, and guarded GDI+ paint paths (`_hdr.Paint`, `ObsidianCard.OnPaint`, `PaintKeyboardDeck`) against disposed/zero-size bounds.
- Verified HP `0x2B` battery charge mode readback on board `8BCD` (`0x05` write latches `0x04` Inhibit, `0x00` restores Auto) and mapped both `0x04` and `0x05` cleanly.

## [1.1.1] - 2026-12-23

- Synced live `FullMWh` and battery health % directly to live `sbs.MaxCapacity` instead of retaining stale `BattHealth.FullMWh` values after EC recalibration.

## [1.1.0] - 2026-12-23

- Added configurable 7-rule AC/DC automation panel inside `Thermals & Batt` (refresh rate, Windows Best Efficiency overlay, Eco thermal profile, Kbd RGB off, 5s DC polling, EcoQoS apps/iGPU pin, and AC-drop alert).
- Highlighted the `0x52` GPU MUX switch prominently on Overview.
- Added 1-Click Max Battery Saver for rapid unplug tuning.

## [1.0.5] - 2026-12-22

- Added `0x10` (128B) EC fan heartbeat, persistent fan memory across ticks, `--tray` startup mode, and tray watchdog fixes so thermal curves and the `>=93C` failsafe remain active while minimized.

## [1.0.4] - 2026-12-22

- Added thermal profile RPM floors with auto-synced target slider, EC wake recovery, and compact CPU power readout.

## [1.0.3] - 2026-12-22

- Fixed manual RPM and Max Fan EC latch ordering (`0x27=1 -> 0x2E 4B`) so boards like `8BCD` reliably track fan targets.

## [1.0.2] - 2026-12-22

- Added `0x52` GPU MUX switch with themed restart prompt and physical OMEN Key (`hpqBEvnt`) listener.

## [1.0.1] - 2026-12-22

- Fixed sustained fan lock dropouts with keepalive/drift guard tightening and background conflict handling.

## [1.0.0] - 2026-12-22

- Initial open-source release: zero-WinRing0 battery optimizer and control utility for HP OMEN and Victus laptops.
- Included 3-bus `D3cold` discrete GPU sleep guard, RAPL vs APU silicon power split, Wakeup Detective, Power Lab with A/B comparator and CSV export, dynamic `0x2F` fan curves with `>=93C` failsafe, `0x2B` charge modes, 4-zone RGB Studio (`0x20009`), EcoQoS process controls, and `RollbackVault`.
