# OmenDeck v1.4.3 Release Notes

**Release Version:** `1.4.3` (`FileVersion` / `ProductVersion`: `1.4.3.0`)  
**Repository:** https://github.com/raidodex/OmenDeck  
**Website:** https://omendeck.vercel.app

---

## 1. What Changed in v1.4.3

1. **PID-Reuse Safe Executable Resolution (`HardwareProbe.TryGetProcessExeSafe`, `SystemControls.ResolveExePathForApp`):**
   - Validates cached `_pidExeCache` paths and caller-supplied `hintPath` filenames against `ProcessName` / `appName` before use, evicting stale entries so recycled Windows PIDs cannot cause `[iGPU]` pin toggles to target the wrong executable.
2. **Undo-Unpin `WrittenGpuPreferences` Sync (`RollbackVault.TryRestoreGpuPrefEntry`):**
   - Updates `WrittenGpuPreferences[exePath]` after restoring or deleting a registry value so a subsequent `RollbackAllToBaseline()` still restores the original baseline (both previously existing values and originally absent entries) after undoing an unpin.
3. **Timeout-Enforcing Subprocess Capture & Process-Tree Cleanup (`SystemControls.RunCaptureWithTimeout`, `KillProcessTree`):**
   - Replaced synchronous `StandardOutput.ReadToEnd()` before `WaitForExit` in `SystemRollbackBackend.RunCapture`, `SleepAuditStore.RunPowerCfgText`, and `KeyWatcherHost.QueryTaskXml` with async stdout/stderr draining and `taskkill.exe /T /F /PID` process-tree cleanup on timeout (`Kill()` fallback).

---

## 2. Release Package & SHA-256 Checksums

- **`OmenDeck-v1.4.3-win-x64.zip`** (`223,049` bytes / `217.8 KB`)
  - SHA-256: `570DDB660E7E756CE5F3D0DD34991C8227578BEFD8D1C2888B84FFBB6B6DEB04`
- **`OmenDeck.exe`** (`440,320` bytes / `430.0 KB`, `FileVersion` / `ProductVersion`: `1.4.3.0`)
  - SHA-256: `2A9F3B900C0CF0E450F409B2E6986F5B5D607476D83083758D6E58AA15FF728C`

`SHA256SUMS.txt` alongside the release matches both artifacts byte-for-byte.

---

## 3. Verification & Known Limitations

- **Unit & Mocked Regression Tests (`tests/OmenDeckTests.cs`):** `144 passed, 0 failed` under `.NET Framework 4.x` (`csc /warn:4`, 0 warnings), including new `5A` (stale `hintPath` rejection), `5B`/`5B2` (undo-unpin → full-rollback sync for both existing and originally absent entries), and `5C` (timeout, heavy stderr >16 KB drain, and descendant process-tree termination).
- **Hardware & OS Scope:** Live WMI hardware testing covers **`HP OMEN 16-xd0xxx` (`8BCD`)**; other HP/Victus boards rely on dynamic runtime probes. `DEVPKEY_Device_PowerData` reports generic PnP `D3` state and does not prove `D3cold` or `0 W` draw.
- **SmartScreen / Unsigned Binary:** `OmenDeck.exe` is unsigned (`no Authenticode certificate`); verify SHA-256 checksums against `SHA256SUMS.txt` or build directly from source via `build_omendeck.ps1`.
