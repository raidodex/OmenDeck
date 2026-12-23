# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.1.x` | Yes (current: `v1.1.2`) |
| `1.0.x` | No (upgrade to `v1.1.2`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) require Administrator rights.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). Because builds are currently unsigned (no commercial code-signing certificate), Windows SmartScreen may show "Unknown publisher" and heuristic/ML antivirus engines may occasionally produce false positives on small utilities that call WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`.

Current **v1.1.2** checksums and VirusTotal scan pages:

- **`OmenDeck-v1.1.2-win-x64.zip`** (`157,311` bytes)
  - SHA-256: `2E21083995912AB15F07163B78F5E62EDE34B2B3227E80D74BC5867EA7B2322A`
  - VirusTotal (`1/41` flagged as `W32.Malware.9542A53B` by Bkav Pro at submission): https://www.virustotal.com/gui/file/2e21083995912ab15f07163b78f5e62ede34b2b3227e80d74bc5867ea7b2322a
- **`OmenDeck.exe`** (`306,176` bytes)
  - SHA-256: `F9B8E32800CED6E50056519508D8E6DD2F905D0B7C10A8C73F4AABAC0CB2E2DD`
  - VirusTotal (`3/70` flagged by Bkav Pro, SecureAge, and Symantec ML heuristic at submission): https://www.virustotal.com/gui/file/f9b8e32800ced6e50056519508d8e6dd2f905d0b7c10a8c73f4aabac0cb2e2dd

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
