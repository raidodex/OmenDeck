# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.3.x` | Yes (current: `v1.3.0`) |
| `<= 1.2.x` | No (upgrade to `v1.3.0`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) require Administrator rights.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). Because builds are currently unsigned (no commercial code-signing certificate), Windows SmartScreen may show "Unknown publisher" and heuristic/ML antivirus engines may occasionally produce false positives on small utilities that call WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`.

Current **v1.3.0** checksums and VirusTotal lookup links:

- **`OmenDeck-v1.3.0-win-x64.zip`** (`198,069` bytes)
  - SHA-256: `8A12F9F783C3B0DF7BD03769EFE0D7EFB4E94E8EFAD2157AE9EF4DBF3338C276`
  - VirusTotal: https://www.virustotal.com/gui/file/8a12f9f783c3b0df7bd03769efe0d7efb4e94e8efad2157ae9ef4dbf3338c276
- **`OmenDeck.exe`** (`411,648` bytes)
  - SHA-256: `71EF37E6D6ADA0A98B4B92E1D6C1B99E07F9C66E11E9FDCA29A68A8C83CFD178`
  - VirusTotal: https://www.virustotal.com/gui/file/71ef37e6d6ada0a98b4b92e1d6c1b99e07f9c66e11e9fdca29a68a8c83cfd178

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
