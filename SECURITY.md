# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.2.x` | Yes (current: `v1.2.8`) |
| `<= 1.1.x` | No (upgrade to `v1.2.8`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) require Administrator rights.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). Because builds are currently unsigned (no commercial code-signing certificate), Windows SmartScreen may show "Unknown publisher" and heuristic/ML antivirus engines may occasionally produce false positives on small utilities that call WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`.

Current **v1.2.8** checksums and VirusTotal lookup links:

- **`OmenDeck-v1.2.8-win-x64.zip`** (`188,258` bytes)
  - SHA-256: `B9D5ED0643C5524BEEB936AE3818147307E8A9BF82944664171FC23212E04291`
  - VirusTotal: https://www.virustotal.com/gui/file/b9d5ed0643c5524beeb936ae3818147307e8a9bf82944664171fc23212e04291
- **`OmenDeck.exe`** (`388,096` bytes)
  - SHA-256: `9DC23E15D2D6B8BE2CA92040C25CEE07B643C868E6EA0EA638993CA0914ED867`
  - VirusTotal: https://www.virustotal.com/gui/file/9dc23e15d2d6b8be2ca92040c25cee07b643c868e6ea0ea638993ca0914ed867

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
