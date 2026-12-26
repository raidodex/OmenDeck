# Contributing to OmenDeck

Thank you for helping keep HP OMEN and Victus hardware control lightweight, transparent, and driver-free.

## Design Constraints (Please Follow)

1. **Zero `WinRing0.sys` or Unsigned Kernel Drivers:**
   OmenDeck strictly uses documented HP WMI BIOS (`root\wmi` -> `hpqBIntM`), standard Windows Win32/IOCTL/SetupAPI/CM/PDH/PowrProf APIs, and optional AMD ADL user-mode telemetry (`atiadlxx.dll`). PRs introducing `WinRing0` or unsigned kernel drivers will not be accepted.
2. **3-Bus `D3` Sleep Discipline:**
   Always check `GetDevDState(dGpuInstanceId) == "D0"` via `CM_Get_DevNode_PropertyW` (`DEVPKEY_Device_PowerData`, which reports generic Windows `D3` vs `D0`) before querying dGPU clocks, temperatures, or WMI video controllers so Optimus / Advanced Optimus sleep is never disturbed.
3. **Self-Contained `.NET Framework 4.x` (`csc.exe`) Compilation:**
   Keep C# source compatible with the built-in Windows C# 5.0 compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) so anyone on Windows 10/11 can inspect and compile `OmenDeck.exe` in one command with zero Visual Studio or NuGet dependencies.
4. **Privilege Boundary & Reversibility:**
   Read-only telemetry, process EcoQoS, refresh rate, and brightness adjustments must work as Standard User. Administrator elevation is reserved cleanly for HP WMI BIOS writes and HKLM/powercfg system changes, and reversible mutations should push onto `RollbackVault`.

## Submitting Hardware Reports

If fans, thermal profiles, keyboard backlight readouts, or sensors behave differently on your HP OMEN or Victus board:

1. Click **Export Diag** in OmenDeck (or run `OmenDeck.exe --snapshot > diag.txt`).
2. Attach the sanitized desktop diagnostics report (your Windows username and serials are already omitted; double-check before posting).
3. Include your HP Board ID (`Win32_BaseBoard.Product`), CPU, dGPU, and BIOS version.
