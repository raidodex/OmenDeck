# OmenDeck v1.4.2 Release Notes

**Release Version:** `1.4.2` (`FileVersion` / `ProductVersion`: `1.4.2.0`, locally staged and awaiting authorization to commit/tag/publish)  
**Repository:** https://github.com/raidodex/OmenDeck  
**Website:** https://omendeck.vercel.app

---

## 1. What Changed in v1.4.2

1. **Main UI Hardware Sampling Restored (`HardwareProbe.Collect`):**
   - Fixed `s.IsLightweightTraySample` incorrectly defaulting to `true` inside `HardwareProbe.Collect(...)`.
   - Lightweight tray sampling remains strictly limited to `CollectInstantTraySeed()` and `CollectTrayHoverSnapshot()`, restoring full main-UI `OmenDeckAnalytics` power attribution, thermal alerts (`UnexpectedRiseAlert`, `ThrottlingDetected`), fan-curve evaluation, regression detection, and CSV flush intervals.
2. **Multi-Entry `UserGpuPreferences` Rollback (`RollbackVault`):**
   - Extended `IRollbackBackend` and `RollbackVault` (`OrigGpuPreferences`, `WrittenGpuPreferences`) to record pre-modification baseline values (including absent/`null` entries) for every executable entry modified by `PinShellsToIGpu()`, `GuardNewAppsOnBattery()`, and `ToggleExeIGpuPin()`.
   - Persisted `OrigGpuPref` records in `rollback_baseline.ini`, added multi-entry undo support for `PinShellsToIGpu()`, deletes previously absent entries on rollback, and skips entries modified independently by the user after OmenDeck wrote them.
3. **Administrative Privilege Enforcement (`_btnToggleOmen` & Related Controls):**
   - Added `PrivilegeOp.ManageBackgroundServices` (`Administrator`) to `PrivilegeBoundary.Rules`.
   - Refactored `SystemControls.ToggleOmenHubBackground` / `ToggleOmenHubBackgroundWith` to return explicit success booleans and status messages and block non-admin execution before creating flags, modifying OMEN scheduled tasks, or starting/stopping `HPOmenCap`.
   - Locked `_btnToggleOmen` in non-admin sessions with accurate `LockedClick` guidance and status-bar reporting without false success messages, gated battery-saver / DC automation overlay badges behind actual `SetPowerOverlay` return values, checked active overrides before `OnPowerModeChanged` resume thermal writes, and initialized `KeyboardRgbView` `_btnPower` / `_btnApply` as locked when non-admin.
4. **Hardened Elevated Scheduled Task Security (`ScheduledTaskSecurity`):**
   - Added `ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath` / `ValidateElevatedTaskExecutablePathWith`: enforces rooted local non-UNC `OmenDeck.exe` filename, rejects reparse-point chains (symlinks/junctions), rejects portable/user-writable paths (`Downloads`, `Desktop`, `Temp`, `AppData`, user profiles, `Scoop`), requires installation under `Program Files` / `Program Files (x86)`, and fails closed on NTFS ACL inspection if any non-admin/non-SYSTEM identity holds write/create/modify/take-ownership/change-permissions/full-control access.
   - Blocked `OmenDeckElevated` and `OmenDeckKeyWatcher` registration, auto-repair, and `/run` launch from untrusted portable locations and disabled scheduled-task install UI buttons unless running from a verified `Program Files` installation.
5. **Conditional BIOS Thermal & Fan Recovery (`BiosThermalRecovery`):**
   - Replaced unconditional `HpWmiBios.SafeRestoreAutoFans()` calls on `ProcessExit`, `UnhandledException`, and window closing with `HpWmiBios.RecoverOnExit()`.
   - Restores fan latches and prior captured in-session thermal modes only when OmenDeck actually applied an override, avoids forcing `Balanced (1)` when no prior mode was captured or only fans were overridden, detects independent external hardware resets (`0x26 == 0`), and handles incomplete initialization or WMI exceptions safely.
6. **Benchmark Log Privacy (`scripts/benchmark_omendeck.ps1`):**
   - Redacted local user paths from `dist/benchmarks/omendeck_bench_20261226_205530.txt` and updated `scripts/benchmark_omendeck.ps1` to log relative `OmenDeck.exe` filenames rather than local user directories.

---

## 2. Release Package & SHA-256 Checksums

- **`OmenDeck-v1.4.2-win-x64.zip`** (`222,037` bytes / `216.8 KB`)
  - SHA-256: `0A1C7220780F5207EAF231D19527033F890F6961AA61A126199DB1F71E0449BD`
- **`OmenDeck.exe`** (`439,296` bytes / `429.0 KB`, `FileVersion` / `ProductVersion`: `1.4.2.0`)
  - SHA-256: `03176BC66BB16E4A509D352A3C7342F431FDE958DD13D7AFC9AF0FF81088D9CD`

`SHA256SUMS.txt` in `dist/staged-v1.4.2/` matches both artifacts byte-for-byte.

---

## 3. Verification Summary & Known Limitations

- **Unit & Mocked Regression Tests (`tests/OmenDeckTests.cs`):** `130 passed, 0 failed` under `.NET Framework 4.x` (`csc /warn:4`, 0 warnings), covering fan-curve math, `AppUpdater` parsing, multi-entry `UserGpuPreferences` rollback, non-admin OMEN Hub enforcement, NTFS ACL/path validation (`ScheduledTaskSecurity`), and `BiosThermalRecovery` exit/crash/external-reset branches via mock backends (`zero host mutations`).
- **Live Hardware Verification (Non-Destructive):** Verified clean-extracted `OmenDeck.exe` (`--self-audit`, `--audit-ui`: `17 passed, 0 failed`, and `--snapshot`) on **HP OMEN 16-xd0xxx (`8BCD`)**, Windows 11 x64, Administrator. Destructive WMI control cycling (`--test-controls`) was not re-run in this release pass.
- **Hardware & OS Scope Limitations:** Live WMI hardware testing covers **`HP OMEN 16-xd0xxx` (`8BCD`)**; Intel Core / Core Ultra (`EMI`, `DPST`, `%`-scaled `0x2F`) and untested HP/Victus boards remain dependent on dynamic runtime probes and honest fallbacks rather than board-specific lab certification. `DEVPKEY_Device_PowerData` reports Windows PnP `D3` state without independently proving `D3cold` vs `D3hot` rail state or measuring `0 W` power consumption directly.
- **Scheduled Task Install Location:** Installing optional `OmenDeckElevated` and `OmenDeckKeyWatcher` elevated tasks requires Administrator rights and placing `OmenDeck.exe` in an Administrator-protected `Program Files` directory (`Downloads`, `Desktop`, `Temp`, and `Scoop` portable locations are intentionally blocked).
- **SmartScreen / Unsigned Binary:** `OmenDeck.exe` is unsigned (`no Authenticode certificate`) and may trigger Windows Defender SmartScreen warnings; verify SHA-256 checksums against `SHA256SUMS.txt` or build directly from source via `build_omendeck.ps1`.
