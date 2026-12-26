# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.4.x` | Yes (current: `v1.4.0`) |
| `<= 1.3.x` | No (upgrade to `v1.4.0`) |

## Security Architecture

- **Zero kernel drivers:** OmenDeck does not install, extract, or load `WinRing0.sys` or any custom kernel driver. It operates strictly through standard Windows userspace APIs, HP's OEM WMI interface (`root\wmi:hpqBIntM`), `SetupAPI`/`CfgMgr32`, PDH counters, and `DeviceIoControl`.
- **Works with Defender, Secure Boot, and HVCI enabled:** No driver-blocklist bypasses or test-signing flags are required.
- **Explicit privilege boundary:** Read-only telemetry, display refresh switching, EcoQoS throttling, and `--diag` export work under standard permissions where allowed; HP WMI writes (fans, `0x52` MUX, `0x2B` charge mode, `0x20009` RGB) require Administrator rights.
- **Reversible actions & thermal failsafe:** Manual fan overrides auto-release at `>=93C` (with stale-sensor watchdog fallback), and `0x2B` charge-inhibit state restores Auto on clean exit, crash, and startup.

## Unsigned Binary & VirusTotal Transparency

Official releases are compiled directly from the public C# source in this repository using Windows' built-in `.NET Framework 4.x` `csc.exe` (`build_omendeck.ps1`). Because builds are currently unsigned (no commercial code-signing certificate), Windows SmartScreen may show "Unknown publisher" and heuristic/ML antivirus engines may occasionally produce false positives on small utilities that call WMI, `DeviceIoControl`, or `SetProcessWorkingSetSize`.

Current **v1.4.0** checksums and VirusTotal lookup links:

- **`OmenDeck-v1.4.0-win-x64.zip`** (`200,987` bytes)
  - SHA-256: `CB8A15E9AE6F27FC1B0B96506940829A47599AD2AC284A66832E7F08C443DE34`
  - VirusTotal: https://www.virustotal.com/gui/file/cb8a15e9ae6f27fc1b0b96506940829a47599ad2ac284a66832e7f08c443de34
- **`OmenDeck.exe`** (`419,328` bytes)
  - SHA-256: `B19D581AC1C4F568844D8A4F25363527FECED0F27CB38D08937AA11919E8A379`
  - VirusTotal: https://www.virustotal.com/gui/file/b19d581ac1c4f568844d8a4f25363527feced0f27cb38d08937aa11919e8a379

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
