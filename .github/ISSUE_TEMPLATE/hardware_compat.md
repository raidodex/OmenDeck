---
name: Hardware Compatibility Report (--diag)
about: Submit a verified or partial HP OMEN / Victus / Windows board report from OmenDeck --diag
title: "[Compat]: <Laptop Model> (<Board ID>)"
labels: compatibility
---

**Hardware & OS**
- Laptop Model:
- Board ID (from `OmenDeck --diag`):
- CPU / iGPU:
- Discrete GPU (if any):
- Windows Version (`winver` build):
- Privilege Mode tested: Administrator / Standard User

**What Worked vs. Limitations (`N/A` / Errors)**
- Fan control (`0x2E`/`0x2F` LUT scale):
- Charge limit (`0x2B` / `0x24`):
- GPU MUX (`0x52`):
- BIOS toggles (`Adaptive Opt` / `Fan Always On` / `Action Key`):
- 4-Zone RGB (`0x20009`):

**Sanitized Diagnostic Output**
Paste the contents of `OmenDeck_Diagnostics_*.txt` (generated via `--diag` or `Export Diag`; PCI serials are redacted automatically — verify before posting).
