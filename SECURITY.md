# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.2.x` | Yes (current: `v1.2.5`) |
| `<= 1.1.x` | No (upgrade to `v1.2.5`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) require Administrator rights.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). Because builds are currently unsigned (no commercial code-signing certificate), Windows SmartScreen may show "Unknown publisher" and heuristic/ML antivirus engines may occasionally produce false positives on small utilities that call WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`.

Current **v1.2.5** checksums and VirusTotal lookup links:

- **`OmenDeck-v1.2.5-win-x64.zip`** (`181,048` bytes)
  - SHA-256: `3DB04AD5CFB1E0240325D9DFB1FCF99DC6208C1987B0526ED61FECBC625D72E5`
  - VirusTotal: https://www.virustotal.com/gui/file/3db04ad5cfb1e0240325d9dfb1fcf99dc6208c1987b0526ed61fecbc625d72e5
- **`OmenDeck.exe`** (`365,568` bytes)
  - SHA-256: `F07EAEB2E93BFF940FA8FB95F9BA1380CF314DFC691076F6D9BE7263F80DC285`
  - VirusTotal: https://www.virustotal.com/gui/file/f07eaeb2e93bff940fa8fb95f9ba1380cf314dfc691076f6d9be7263f80dc285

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
