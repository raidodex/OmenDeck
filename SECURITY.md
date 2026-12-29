# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.4.x` | Yes (current target: `v1.4.3`; prior releases: `v1.4.2`, `v1.4.1`) |
| `<= 1.3.x` | No (upgrade to latest `1.4.x`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) and OMEN Hub background service/task toggling require Administrator rights.
- **Hardened elevated scheduled tasks:** Elevated tasks (`OmenDeckElevated`, `OmenDeckKeyWatcher`) refuse to register or auto-repair from user-writable portable locations (such as `Downloads`, `Desktop`, `Temp`, `AppData`, or `Scoop`). Installing or updating elevated tasks requires Administrator elevation **and** placing `OmenDeck.exe` in an Administrator-protected `Program Files` directory (e.g. `C:\Program Files\OmenDeck\OmenDeck.exe`) with no untrusted non-admin write ACEs or reparse points in the path chain.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), `RollbackVault` captures modified `UserGpuPreferences` entries prior to edits without overwriting independent user changes on rollback, `ProcessExit` / crash recovery restores fan/thermal state only when OmenDeck actually applied an override, and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). New or unsigned downloads may trigger Windows Defender SmartScreen warnings because SmartScreen depends on publisher and file-hash reputation (unsigned binaries cannot accumulate publisher certificate reputation), and heuristic/ML antivirus engines may occasionally flag small utilities calling WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`. Always verify the published SHA-256 checksum before running.

Current **v1.4.3** executable checksum (`see SHA256SUMS.txt alongside the release archive for the exact ZIP checksum`):

- **`OmenDeck.exe`** (`440,320` bytes)
  - SHA-256: `2A9F3B900C0CF0E450F409B2E6986F5B5D607476D83083758D6E58AA15FF728C`

If you prefer not to run prebuilt binaries, verify the hashes or compile from source locally:

```powershell
powershell -ExecutionPolicy Bypass -File .\build_omendeck.ps1
.\OmenDeck.exe --self-audit
```

## Reporting a Vulnerability

Please report security issues (privilege escalation, unsafe WMI writes, EC failsafe bypasses, or accidental secret leakage in `--diag`) privately via **GitHub Security Advisories**:

- https://github.com/raidodex/OmenDeck/security/advisories/new

Include:
1. OmenDeck version and commit hash (or binary SHA-256).
2. Laptop model and baseboard ID (from `--diag`).
3. Minimal reproduction steps and expected vs actual behavior.

Please do not open public issues for exploitable vulnerabilities before a fix is available.
