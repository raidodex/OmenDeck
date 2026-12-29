using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace OmenDeck
{
    static class DiagLog
    {
        static readonly object _lock = new object();
        static readonly List<string> _entries = new List<string>();
        const int MaxEntries = 40;

        public static int Count { get { lock (_lock) return _entries.Count; } }

        public static void Record(string scope, string message)
        {
            string line = string.Format("[{0:HH:mm:ss}] [{1}] {2}", DateTime.UtcNow, scope ?? "App", (message ?? "").Replace('\r', ' ').Replace('\n', ' '));
            lock (_lock)
            {
                _entries.Add(line);
                if (_entries.Count > MaxEntries) _entries.RemoveAt(0);
            }
        }

        public static void Record(string scope, Exception ex)
        {
            if (ex == null) return;
            Record(scope, ex.GetType().Name + ": " + ex.Message);
        }

        public static string[] Snapshot()
        {
            lock (_lock) return _entries.ToArray();
        }
    }

    static class NativeWin32
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_BATTERY_STATE
        {
            [MarshalAs(UnmanagedType.U1)] public bool AcOnLine;
            [MarshalAs(UnmanagedType.U1)] public bool BatteryPresent;
            [MarshalAs(UnmanagedType.U1)] public bool Charging;
            [MarshalAs(UnmanagedType.U1)] public bool Discharging;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)] public byte[] Spare1;
            public byte Tag;
            public uint MaxCapacity;
            public uint RemainingCapacity;
            public int Rate;
            public uint EstimatedTime;
            public uint DefaultAlert1;
            public uint DefaultAlert2;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DEVPROPKEY { public Guid fmtid; public uint pid; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid InterfaceClassGuid; public uint Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        public struct PDH_FMT_COUNTERVALUE { [FieldOffset(0)] public uint CStatus; [FieldOffset(8)] public double doubleValue; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODEW
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int dmPositionX, dmPositionY;
            public uint dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NvmlProcessInfoV2 { public uint pid; public ulong usedGpuMemory; public uint gpuInstanceId; public uint computeInstanceId; }

        [StructLayout(LayoutKind.Sequential)]
        public struct IO_COUNTERS { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

        public const int ENUM_CURRENT_SETTINGS = -1;
        public const uint DM_DISPLAYFREQUENCY = 0x00400000;
        public const uint PDH_FMT_DOUBLE = 0x00000200;

        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
        [DllImport("powrprof.dll")] public static extern uint CallNtPowerInformation(int InfoLevel, IntPtr InBuf, int InLen, out SYSTEM_BATTERY_STATE OutBuf, int OutLen);
        [DllImport("powrprof.dll")] public static extern bool IsPwrHibernateAllowed();
        [DllImport("powrprof.dll")] public static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);
        [DllImport("powrprof.dll")] public static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint DcValueIndex);
        [DllImport("powrprof.dll")] public static extern uint PowerSetActiveOverlayScheme(Guid OverlaySchemeGuid);
        [DllImport("powrprof.dll")] public static extern uint PowerGetActualOverlayScheme(out Guid ActualOverlayGuid);
        [DllImport("kernel32.dll")] public static extern IntPtr LocalFree(IntPtr hMem);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] public static extern int CM_Locate_DevNodeW(out uint pdnDevInst, string pDeviceID, int ulFlags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] public static extern int CM_Get_DevNode_PropertyW(uint dnDevInst, ref DEVPROPKEY PropertyKey, out uint PropertyType, byte[] PropertyBuffer, ref uint PropertyBufferSize, int ulFlags);
        [DllImport("cfgmgr32.dll")] public static extern int CM_Get_Parent(out uint pdnDevInst, uint dnDevInst, int ulFlags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] public static extern int CM_Get_Device_IDW(uint dnDevInst, StringBuilder Buffer, int BufferLen, int ulFlags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr SetupDiGetClassDevsW(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, uint Flags);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiEnumDeviceInterfaces(IntPtr DevInfo, IntPtr DevInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA Data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr DevInfo, ref SP_DEVICE_INTERFACE_DATA Data, IntPtr Detail, uint DetailSize, out uint ReqSize, IntPtr DevInfoData);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DevInfo);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool DeviceIoControl(SafeFileHandle hDevice, uint dwIoControlCode, byte[] lpInBuffer, int nInBufferSize, byte[] lpOutBuffer, int nOutBufferSize, out int lpBytesReturned, IntPtr lpOverlapped);
        [DllImport("ntdll.dll")] public static extern int NtQueryTimerResolution(out uint min, out uint max, out uint cur);
        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS ioCounters);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetProcessInformation(IntPtr hProcess, int InfoClass, ref PROCESS_POWER_THROTTLING_STATE Info, int Size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr LoadLibraryW(string lpFileName);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] public static extern IntPtr GetProcAddress(IntPtr hModule, string procName);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool FreeLibrary(IntPtr hModule);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int ChangeDisplaySettingsExW(string lpszDeviceName, ref DEVMODEW lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string lpClassName, string lpWindowName);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint ExtractIconExW(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] public static extern uint PdhOpenQueryW(string szDataSource, IntPtr dwUserData, out IntPtr phQuery);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] public static extern uint PdhAddEnglishCounterW(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);
        [DllImport("pdh.dll")] public static extern uint PdhCollectQueryData(IntPtr hQuery);
        [DllImport("pdh.dll")] public static extern uint PdhGetFormattedCounterValue(IntPtr hCounter, uint dwFormat, out uint lpdwType, out PDH_FMT_COUNTERVALUE pValue);
        [DllImport("pdh.dll")] public static extern uint PdhCloseQuery(IntPtr hQuery);

        public static void WriteCrashLog(string tag, Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmenDeck");
                Directory.CreateDirectory(dir);
                string line = string.Format("[{0:u}] [{1}] {2}\n", DateTime.UtcNow, tag, ex != null ? ex.ToString() : "Unknown");
                File.AppendAllText(Path.Combine(dir, "omendeck_crash.log"), line);
            }
            catch { }
        }

        public static void TrimMemory(bool collectGc = true)
        {
            try
            {
                if (collectGc)
                {
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
                    GC.WaitForPendingFinalizers();
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
                }
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static void BringExistingWindowToFront(string title)
        {
            IntPtr h = FindWindowW(null, title);
            if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
        }

        public static bool SetEcoQoS(int pid, bool enable)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    var st = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = enable ? 1u : 0u };
                    return SetProcessInformation(p.Handle, 4, ref st, Marshal.SizeOf(st));
                }
            }
            catch { return false; }
        }
    }

    sealed class PdhSampler : IDisposable
    {
        IntPtr _query = IntPtr.Zero;
        IntPtr _cRaplPkg = IntPtr.Zero, _cRaplAlt = IntPtr.Zero, _cRaplPp0 = IntPtr.Zero, _cRaplPp1 = IntPtr.Zero, _cC1 = IntPtr.Zero, _cC2 = IntPtr.Zero, _cC3 = IntPtr.Zero;
        IntPtr _cUtil = IntPtr.Zero, _cFreq = IntPtr.Zero, _cPctMax = IntPtr.Zero, _cDiskR = IntPtr.Zero, _cDiskW = IntPtr.Zero;
        bool _primed = false;

        public void Open()
        {
            if (_query != IntPtr.Zero) return;
            if (NativeWin32.PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0) { _query = IntPtr.Zero; return; }
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Energy Meter(RAPL_Package0_PKG)\Power", IntPtr.Zero, out _cRaplPkg);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Energy Meter(EMI_Package)\Power", IntPtr.Zero, out _cRaplAlt);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Energy Meter(RAPL_Package0_PP0)\Power", IntPtr.Zero, out _cRaplPp0);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Energy Meter(RAPL_Package0_PP1)\Power", IntPtr.Zero, out _cRaplPp1);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% C1 Time", IntPtr.Zero, out _cC1);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% C2 Time", IntPtr.Zero, out _cC2);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% C3 Time", IntPtr.Zero, out _cC3);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% Processor Utility", IntPtr.Zero, out _cUtil);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\Processor Frequency", IntPtr.Zero, out _cFreq);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% of Maximum Frequency", IntPtr.Zero, out _cPctMax);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\PhysicalDisk(_Total)\Disk Read Bytes/sec", IntPtr.Zero, out _cDiskR);
            NativeWin32.PdhAddEnglishCounterW(_query, @"\PhysicalDisk(_Total)\Disk Write Bytes/sec", IntPtr.Zero, out _cDiskW);
            NativeWin32.PdhCollectQueryData(_query);
            _primed = true;
        }

        public void Close()
        {
            if (_query != IntPtr.Zero)
            {
                NativeWin32.PdhCloseQuery(_query);
                _query = IntPtr.Zero;
                _cRaplPkg = _cRaplAlt = _cRaplPp0 = _cRaplPp1 = _cC1 = _cC2 = _cC3 = _cUtil = _cFreq = _cPctMax = _cDiskR = _cDiskW = IntPtr.Zero;
                _primed = false;
            }
        }

        public void Dispose() { Close(); }

        static double ReadDouble(IntPtr h)
        {
            if (h == IntPtr.Zero) return double.NaN;
            uint t; NativeWin32.PDH_FMT_COUNTERVALUE v;
            return NativeWin32.PdhGetFormattedCounterValue(h, NativeWin32.PDH_FMT_DOUBLE, out t, out v) == 0 ? v.doubleValue : double.NaN;
        }

        public void Sample(TelemetrySnapshot s, bool waitIfFirst = false)
        {
            if (_query == IntPtr.Zero) Open();
            if (_query != IntPtr.Zero)
            {
                if (_primed && waitIfFirst) Thread.Sleep(350);
                NativeWin32.PdhCollectQueryData(_query);
                _primed = false;
            }
            double mw = ReadDouble(_cRaplPkg);
            if (double.IsNaN(mw)) mw = ReadDouble(_cRaplAlt);
            s.CpuPkgW = double.IsNaN(mw) ? double.NaN : mw / 1000.0;
            double pp0 = ReadDouble(_cRaplPp0);
            double pp1 = ReadDouble(_cRaplPp1);
            s.CpuCoresW = double.IsNaN(pp0) ? double.NaN : pp0 / 1000.0;
            s.IntelIGpuW = double.IsNaN(pp1) ? double.NaN : pp1 / 1000.0;
            s.C1Pct = ReadDouble(_cC1);
            s.C2Pct = ReadDouble(_cC2);
            s.C3Pct = ReadDouble(_cC3);
            s.CpuUtilPct = ReadDouble(_cUtil);
            s.CpuFreqMhz = ReadDouble(_cFreq);
            s.CpuPctMaxFreq = ReadDouble(_cPctMax);
            double dr = ReadDouble(_cDiskR), dw = ReadDouble(_cDiskW);
            s.DiskReadMBs = double.IsNaN(dr) ? 0 : dr / (1024.0 * 1024.0);
            s.DiskWriteMBs = double.IsNaN(dw) ? 0 : dw / (1024.0 * 1024.0);
        }
    }

    sealed class AmdAdlSampler : IDisposable
    {
        public delegate IntPtr ADL_MAIN_MALLOC(int size);
        static IntPtr Alloc(int sz) { return Marshal.AllocHGlobal(sz); }
        static readonly ADL_MAIN_MALLOC _allocCb = new ADL_MAIN_MALLOC(Alloc);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_Create(ADL_MAIN_MALLOC cb, int enumConnectedOnly, out IntPtr ctx);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_Destroy(IntPtr ctx);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_PmLog(IntPtr ctx, int idx, byte[] pmBuf);

        IntPtr _hDll = IntPtr.Zero, _ctx = IntPtr.Zero;
        D_Destroy _fnDestroy;
        D_PmLog _fnPmLog;
        int _adapterIdx = 0;
        readonly byte[] _pmBuf = new byte[4096];

        public bool Available { get; private set; }

        public void Open()
        {
            if (_ctx != IntPtr.Zero) return;
            const string path = @"C:\Windows\System32\atiadlxx.dll";
            if (!File.Exists(path)) { Available = false; return; }
            _hDll = NativeWin32.LoadLibraryW(path);
            if (_hDll == IntPtr.Zero) { Available = false; return; }
            IntPtr pCreate = NativeWin32.GetProcAddress(_hDll, "ADL2_Main_Control_Create");
            IntPtr pDestroy = NativeWin32.GetProcAddress(_hDll, "ADL2_Main_Control_Destroy");
            IntPtr pPmLog = NativeWin32.GetProcAddress(_hDll, "ADL2_New_QueryPMLogData_Get");
            if (pCreate == IntPtr.Zero || pDestroy == IntPtr.Zero || pPmLog == IntPtr.Zero) { Close(); return; }
            var fnCreate = (D_Create)Marshal.GetDelegateForFunctionPointer(pCreate, typeof(D_Create));
            _fnDestroy = (D_Destroy)Marshal.GetDelegateForFunctionPointer(pDestroy, typeof(D_Destroy));
            _fnPmLog = (D_PmLog)Marshal.GetDelegateForFunctionPointer(pPmLog, typeof(D_PmLog));
            if (fnCreate(_allocCb, 1, out _ctx) != 0) { _ctx = IntPtr.Zero; Close(); return; }
            _adapterIdx = 0;
            for (int idx = 0; idx < 4; idx++)
            {
                try
                {
                    Array.Clear(_pmBuf, 0, 1024);
                    if (_fnPmLog(_ctx, idx, _pmBuf) == 0 && (ReadSensor(23) >= 0 || ReadSensor(32) > 0 || ReadSensor(29) > 0))
                    { _adapterIdx = idx; break; }
                }
                catch { }
            }
            Available = true;
        }

        public void Close()
        {
            Available = false;
            if (_ctx != IntPtr.Zero && _fnDestroy != null) { try { _fnDestroy(_ctx); } catch { } _ctx = IntPtr.Zero; }
            _fnDestroy = null; _fnPmLog = null;
            if (_hDll != IntPtr.Zero) { NativeWin32.FreeLibrary(_hDll); _hDll = IntPtr.Zero; }
        }

        public void Dispose() { Close(); }

        public bool Sample(TelemetrySnapshot s)
        {
            if (_ctx == IntPtr.Zero) Open();
            if (_ctx == IntPtr.Zero || _fnPmLog == null) return false;
            try
            {
                Array.Clear(_pmBuf, 0, 1024);
                if (_fnPmLog(_ctx, _adapterIdx, _pmBuf) != 0) return false;
                s.IGpuClkMhz = ReadSensor(1);
                s.MemClkMhz = ReadSensor(2);
                s.SocClkMhz = ReadSensor(3);
                s.VcnClkMhz = ReadSensor(7);
                s.IGpuUtilPct = ReadSensor(19);
                s.FclkMhz = ReadSensor(21);
                s.ApuAsicW = ReadSensor(23);
                s.IGpuTempC = ReadSensor(28);
                s.SocTempC = ReadSensor(29);
                s.IGpuW = ReadSensor(30);
                s.CpuTempC = ReadSensor(32);
                return true;
            }
            catch { return false; }
        }

        int ReadSensor(int id)
        {
            int sup = BitConverter.ToInt32(_pmBuf, 4 + id * 8);
            int val = BitConverter.ToInt32(_pmBuf, 8 + id * 8);
            return sup != 0 ? val : -1;
        }
    }

    enum ProcSortMode { LiveCpu = 0, HighRam = 1, TotalCpu = 2, HighIo = 3, GpuHolds = 4 }

    sealed class ProcEntry
    {
        public string Name;
        public string ExePath;
        public int Pid;
        public double LiveCpuPct;
        public double CpuSec;
        public double RamMb;
        public double IoMBs;
        public int Threads;
        public bool HoldsRtx;
        public bool PinnedIGpu;
        public bool Protected;
        public bool Throttled;
    }

    sealed class DevicePowerEntry
    {
        public string Bus;
        public string Name;
        public string InstanceId;
        public string DState;
        public bool SuspiciousWake;
    }

    sealed class GpuWakeEvent
    {
        public DateTime StartUtc;
        public DateTime? EndUtc;
        public string Kind;
        public double PeakRtxW;
        public string Culprits;
        public string PreWakeTop;
        public int DurationSec { get { return (int)Math.Max(1, ((EndUtc ?? DateTime.UtcNow) - StartUtc).TotalSeconds); } }
    }

    sealed class OffenderSummary
    {
        public string AppName;
        public int WakeCount;
        public int TotalSec;
        public DateTime LastUtc;
    }

    struct PowerSamplePoint
    {
        public DateTime Utc;
        public float BatteryW;
        public float CpuPkgW;
        public float ApuAsicW;
        public float RtxW;
        public float C3Pct;
        public float BattPct;
        public short CpuTempC;
        public short IGpuTempC;
        public short SocTempC;
        public short NvmeTempC;
        public ushort VoltageMv;
        public bool AcOn;
        public string ProfileTag;
    }

    sealed class ProfileBucket
    {
        public string Name;
        public int Samples;
        public double SumBattW;
        public double MinW = 999;
        public double MaxW = 0;
        public double AvgW { get { return Samples > 0 ? SumBattW / Samples : 0; } }
    }

    sealed class AbSnapshot
    {
        public DateTime PinnedUtc;
        public string Label;
        public double BattW;
        public double CpuPkgW;
        public double ApuW;
        public double C3Pct;
        public double BurnPctHr;
        public string ProfileTag;
    }

    sealed class BatteryStaticHealth
    {
        public uint DesignMWh;
        public uint FullMWh;
        public uint CycleCount;
        public string Chemistry = "--";
        public string DeviceName = "--";
        public string SleepDrainSummary = "Sleep Audit: Checking...";
        public double HealthPct { get { return DesignMWh > 0 ? (100.0 * FullMWh / DesignMWh) : 0; } }
        public double WearPct { get { return DesignMWh > 0 ? Math.Max(0, 100.0 - HealthPct) : 0; } }
        public List<KeyValuePair<string, uint>> HistoryBars = new List<KeyValuePair<string, uint>>();
        public List<string> CalibrationLog = new List<string>();
    }

    sealed class TelemetrySnapshot
    {
        public DateTime TimestampUtc = DateTime.UtcNow;
        public bool IsAdmin;
        public bool AcOnLine, Charging, Discharging;
        public uint RemMWh, FullMWh, DesignMWh, EtaSeconds, VoltageMv;
        public double BattPct, BattWatts, AvgBattWatts;

        public double CpuPkgW = double.NaN, CpuCoresW = double.NaN, IntelIGpuW = double.NaN;
        public int ApuAsicW = -1, IGpuW = -1;
        public double C1Pct = double.NaN, C2Pct = double.NaN, C3Pct = double.NaN;
        public double CpuUtilPct, CpuFreqMhz, CpuPctMaxFreq;
        public double DiskReadMBs, DiskWriteMBs, NetRxKBs, NetTxKBs, TimerResMs;

        public int CpuTempC = -1, IGpuTempC = -1, SocTempC = -1, NvmeTempC = -1, RtxTempC = -1;
        public int BiosSkinC = -1, BiosAmbientC = -1, BiosPchC = -1, BiosVrmC = -1;
        public int IGpuClkMhz = -1, IGpuUtilPct = -1, VcnClkMhz = -1, MemClkMhz = -1, SocClkMhz = -1, FclkMhz = -1;

        public uint Width, Height, RefreshHz;
        public int BrightnessPct = -1, VariBrightLevel = -1;

        public string RtxDState = "Unknown", RootPortDState = "Unknown", NvHdaDState = "Unknown";
        public double RtxPowerW = double.NaN;
        public int RtxPState = -1;
        public string RtxHolders = "";
        public List<int> RtxHolderPids = new List<int>();
        public string UsbAwakeDevices = "";

        public string MuxMode = "Unknown";
        public int CpuFanRpm = -1, GpuFanRpm = -1, MaxFan = -1;
        public int FanCount = -1, MinFanSlider = 20, MaxFanSlider = 62;
        public string BacklightStatus = "Unknown";
        public bool BacklightSupported, BacklightOn;
        public string LegacyDriversDetected = "None";

        public double RamUsedGB, RamTotalGB, RamFreeGB;
        public string WifiPowerMode = "Unknown";
        public bool WifiSaveOn;
        public string DcBoostMode = "Unknown";
        public int DcCoalescingMs = -1, DcProcIrMs = -1, EnergySaverPct = -1, IntelPerfEppDc = -1;
        public bool OmenBgRunning, ExplorerPinnedIGpu;

        public string SystemModel = "Windows Laptop", BoardId = "", CpuModel = "", GpuShortName = "dGPU", WifiNicName = "Wi-Fi";
        public string ConflictingControllers = "";
        public bool RtxPresent = true, IsNvidiaGpu = false, IsAmdApu = false, IsIntelCpu = false, WifiSupportsVendorPower = true, VariBrightSupported = false, IntelDpstSupported = false, IntelDpstOn = false;
        public bool IsHpSystem = false, HasHpGamingWmi = false, FanControlSupported = false, FanScaleIsPercent = false, ChargeModeSupported = false, OmenKeySupported = false, OmenHubInstalled = false;
        public bool BatteryPresent = true, EnergyMeterSupported = false, BrightnessSupported = false, EcoQoSSupported = true;
        public bool IsLightweightTraySample = false;

        public List<ProcEntry> TopProcs = new List<ProcEntry>();
        public List<DevicePowerEntry> AwakeDevices = new List<DevicePowerEntry>();

        public string ProfileTag
        {
            get
            {
                if (AcOnLine) return "AC Wall (" + RefreshHz + "Hz)";
                return string.Format("BAT · {0}Hz · {1}", RefreshHz, DcBoostMode == "Disabled" ? "BoostOff" : DcBoostMode);
            }
        }
    }

    enum RequiredPerm { StandardUser, Administrator }

    enum PrivilegeOp
    {
        TelemetryCollection,
        ProcessMonitoring,
        SetUserProcessEcoQoS,
        KillUserProcess,
        DisplayRefreshBrightness,
        PinUserGpuPreference,
        BiosFanAndThermalControl,
        MachineWideRegistryWrite,
        PowerCfgSystemScheme,
        DeviceBusReset,
        InstallScheduledTask,
        ManageBackgroundServices
    }

    sealed class PrivilegeRule
    {
        public PrivilegeOp Op;
        public string Label;
        public RequiredPerm Permission;
        public string ScopeNote;
    }

    static class PrivilegeBoundary
    {
        public static readonly PrivilegeRule[] Rules = new[]
        {
            new PrivilegeRule { Op = PrivilegeOp.TelemetryCollection, Label = "Telemetry collection (IOCTL/ADL/PDH)", Permission = RequiredPerm.StandardUser, ScopeNote = "Read-only sensors & D-states" },
            new PrivilegeRule { Op = PrivilegeOp.ProcessMonitoring, Label = "Process monitoring & I/O counters", Permission = RequiredPerm.StandardUser, ScopeNote = "Process stats & attribution" },
            new PrivilegeRule { Op = PrivilegeOp.SetUserProcessEcoQoS, Label = "User-process EcoQoS throttling", Permission = RequiredPerm.StandardUser, ScopeNote = "ProcessPowerThrottling API" },
            new PrivilegeRule { Op = PrivilegeOp.DisplayRefreshBrightness, Label = "Refresh rate & Brightness", Permission = RequiredPerm.StandardUser, ScopeNote = "Per-session display / WMI" },
            new PrivilegeRule { Op = PrivilegeOp.PinUserGpuPreference, Label = "User iGPU app pinning", Permission = RequiredPerm.StandardUser, ScopeNote = "HKCU UserGpuPreferences" },
            new PrivilegeRule { Op = PrivilegeOp.BiosFanAndThermalControl, Label = "BIOS fan curves & thermal modes", Permission = RequiredPerm.Administrator, ScopeNote = "hpqBIntM WMI BIOS calls" },
            new PrivilegeRule { Op = PrivilegeOp.MachineWideRegistryWrite, Label = "Machine-wide HKLM adapter/ABM keys", Permission = RequiredPerm.Administrator, ScopeNote = "Vari-Bright & NIC HKLM" },
            new PrivilegeRule { Op = PrivilegeOp.PowerCfgSystemScheme, Label = "System AC/DC powercfg scheme edits", Permission = RequiredPerm.Administrator, ScopeNote = "CPU boost & coalescing" },
            new PrivilegeRule { Op = PrivilegeOp.DeviceBusReset, Label = "Wi-Fi adapter / bus reset", Permission = RequiredPerm.Administrator, ScopeNote = "Restart-NetAdapter" },
            new PrivilegeRule { Op = PrivilegeOp.InstallScheduledTask, Label = "Install narrow OmenDeckElevated task", Permission = RequiredPerm.Administrator, ScopeNote = "Path-validated --elevated-ui only" },
            new PrivilegeRule { Op = PrivilegeOp.ManageBackgroundServices, Label = "Pause/Resume OMEN Hub service & tasks", Permission = RequiredPerm.Administrator, ScopeNote = "sc.exe & OmenOverlay tasks" }
        };

        public static readonly List<string> AuditLog = new List<string>();

        public static bool Check(PrivilegeOp op, out string reason)
        {
            RequiredPerm req = RequiredPerm.Administrator;
            string label = op.ToString();
            for (int i = 0; i < Rules.Length; i++)
                if (Rules[i].Op == op) { req = Rules[i].Permission; label = Rules[i].Label; break; }
            if (req == RequiredPerm.StandardUser) { reason = "Allowed (Standard User)"; return true; }
            if (HpWmiBios.IsUserAdmin()) { reason = "Allowed (Administrator)"; return true; }
            reason = string.Format("Privilege boundary blocked '{0}': requires Administrator elevation.", label);
            RecordAudit("DENIED " + label + " (StandardUser)");
            return false;
        }

        public static void RecordAudit(string msg)
        {
            AuditLog.Insert(0, DateTime.Now.ToString("HH:mm:ss") + " " + msg);
            if (AuditLog.Count > 24) AuditLog.RemoveAt(AuditLog.Count - 1);
        }
    }

    sealed class RollbackEntry
    {
        public string TimeStr;
        public string Description;
        public Action Undo;
    }

    internal interface IRollbackBackend
    {
        bool IsUserAdmin { get; }
        bool SetRefreshRateRaw(uint hz);
        bool SetBrightnessRaw(int pct);
        bool DisableEcoQoS(int pid);
        bool FileExists(string path);
        string GetHkcuString(string subKey, string valueName);
        bool SetHkcuString(string subKey, string valueName, string value);
        bool DeleteHkcuValue(string subKey, string valueName);
        void SafeRestoreAutoFans();
        void SetVariBrightRaw(int val);
        void SetIntelDpst(bool enable, bool recordUndo);
        string GetWifiNicKey();
        bool SetHklmString(string subKey, string valueName, string value);
        bool RunHidden(string fileName, string args);
        bool SetOverlayScheme(Guid guid);
        string PauseFlagPath { get; }
        bool FlagExists(string path);
        string ReadFlagText(string path);
        bool WriteFlagText(string path, string content);
        bool DeleteFlagFile(string path);
        string GetCurrentUserSid();
        bool IsScheduledTaskEnabled(string taskName);
        bool DisableAndEndTask(string taskName);
        bool EnableTask(string taskName, bool runNow);
        bool IsServiceRunning(string serviceName);
        bool StopServiceAndKillOgh(string serviceName);
        bool StartService(string serviceName);
    }

    internal sealed class SystemRollbackBackend : IRollbackBackend
    {
        static string RunCapture(string fileName, string args)
        {
            int rc; bool timedOut;
            string stdout = SystemControls.RunCaptureWithTimeout(fileName, args, 3000, out rc, out timedOut);
            return (!timedOut && rc == 0) ? (stdout ?? "") : "";
        }

        public bool IsUserAdmin { get { return HpWmiBios.IsUserAdmin(); } }
        public bool SetRefreshRateRaw(uint hz) { return SystemControls.SetRefreshRateRaw(hz); }
        public bool SetBrightnessRaw(int pct) { return SystemControls.SetBrightnessRaw(pct); }
        public bool DisableEcoQoS(int pid) { try { return NativeWin32.SetEcoQoS(pid, false); } catch { return false; } }
        public bool FileExists(string path) { return !string.IsNullOrEmpty(path) && File.Exists(path); }
        public string GetHkcuString(string subKey, string valueName)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(subKey))
                {
                    if (k == null) return null;
                    object v = k.GetValue(valueName);
                    return v != null ? v.ToString() : null;
                }
            }
            catch { return null; }
        }
        public bool SetHkcuString(string subKey, string valueName, string value)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(subKey))
                {
                    if (k == null) return false;
                    k.SetValue(valueName, value, RegistryValueKind.String);
                    return true;
                }
            }
            catch { return false; }
        }
        public bool DeleteHkcuValue(string subKey, string valueName)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(subKey, true))
                {
                    if (k == null) return true;
                    k.DeleteValue(valueName, false);
                    return true;
                }
            }
            catch { return false; }
        }
        public void SafeRestoreAutoFans() { HpWmiBios.SafeRestoreAutoFans(); }
        public void SetVariBrightRaw(int val) { SystemControls.SetVariBrightRaw(val); }
        public void SetIntelDpst(bool enable, bool recordUndo) { SystemControls.SetIntelDpst(enable, recordUndo); }
        public string GetWifiNicKey() { return HardwareProbe.GetWifiNicKey(); }
        public bool SetHklmString(string subKey, string valueName, string value)
        {
            try
            {
                if (string.IsNullOrEmpty(subKey)) return false;
                using (var k = Registry.LocalMachine.OpenSubKey(subKey, true))
                {
                    if (k == null) return false;
                    k.SetValue(valueName, value, RegistryValueKind.String);
                    return true;
                }
            }
            catch { return false; }
        }
        public bool RunHidden(string fileName, string args) { return SystemControls.RunHidden(fileName, args); }
        public bool SetOverlayScheme(Guid guid) { try { return NativeWin32.PowerSetActiveOverlayScheme(guid) == 0; } catch { return false; } }
        public string PauseFlagPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OmenDeck\pause_ogh.flag"); } }
        public bool FlagExists(string path) { return File.Exists(path); }
        public string ReadFlagText(string path) { try { return File.Exists(path) ? File.ReadAllText(path) : null; } catch { return null; } }
        public bool WriteFlagText(string path, string content)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, content ?? "");
                return true;
            }
            catch { return false; }
        }
        public bool DeleteFlagFile(string path) { try { if (File.Exists(path)) File.Delete(path); return true; } catch { return false; } }
        public string GetCurrentUserSid() { try { return WindowsIdentity.GetCurrent().User != null ? WindowsIdentity.GetCurrent().User.Value : ""; } catch { return ""; } }
        public bool IsScheduledTaskEnabled(string taskName)
        {
            if (string.IsNullOrEmpty(taskName)) return false;
            string csv = RunCapture("schtasks.exe", "/query /tn \"" + taskName + "\" /fo CSV /nh");
            if (string.IsNullOrWhiteSpace(csv)) return false;
            return csv.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) < 0;
        }
        public bool DisableAndEndTask(string taskName)
        {
            if (string.IsNullOrEmpty(taskName)) return false;
            bool ok = false;
            try { ok = SystemControls.RunHidden("schtasks.exe", "/change /tn \"" + taskName + "\" /disable"); SystemControls.RunHidden("schtasks.exe", "/end /tn \"" + taskName + "\""); } catch { }
            return ok;
        }
        public bool EnableTask(string taskName, bool runNow)
        {
            if (string.IsNullOrEmpty(taskName)) return false;
            bool ok = false;
            try { ok = SystemControls.RunHidden("schtasks.exe", "/change /tn \"" + taskName + "\" /enable"); } catch { }
            if (runNow)
            {
                try { Process.Start(new ProcessStartInfo("schtasks.exe", "/run /tn \"" + taskName + "\"") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
            }
            return ok;
        }
        public bool IsServiceRunning(string serviceName)
        {
            if (string.IsNullOrEmpty(serviceName)) return false;
            string status = RunCapture("sc.exe", "query \"" + serviceName + "\"");
            return status.IndexOf("RUNNING", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        public bool StopServiceAndKillOgh(string serviceName)
        {
            bool ok = false;
            try { if (!string.IsNullOrEmpty(serviceName)) ok = SystemControls.RunHidden("sc.exe", "stop \"" + serviceName + "\""); } catch { }
            foreach (string name in new[] { "OverlayHelper", "OMENOverlay", "OmenCommandCenterBackground", "OmenCap", "HPOmenCap" })
                foreach (var p in Process.GetProcessesByName(name)) { try { p.Kill(); } catch { } finally { p.Dispose(); } }
            return ok;
        }
        public bool StartService(string serviceName)
        {
            try { return !string.IsNullOrEmpty(serviceName) && SystemControls.RunHidden("sc.exe", "start \"" + serviceName + "\""); }
            catch { return false; }
        }
    }

    static class RollbackVault
    {
        static readonly string VaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"OmenDeck\rollback_baseline.ini");

        public static bool HasInitialBaseline { get; internal set; }
        internal static bool PersistToDisk = true;
        public static uint OrigRefreshHz;
        public static int OrigBrightness = -1;
        public static int OrigVariBright = -1;
        public static int OrigIntelDpst = -1;
        public static string OrigWifiLpe, OrigWifiTx, OrigWifiUapsd, OrigWifiAmsdu;
        public static int OrigDcBoost = -1, OrigDcCoal = -1, OrigDcProcIr = -1, OrigEnergySaver = -1, OrigDcMaxCpu = -1, OrigDcAspm = -1, OrigPerfEpp = -1, OrigWifiPowerSaving = -1;
        public static string OrigExplorerPref, OrigOverlayDcGuid;
        public const string UserGpuPrefSubKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        internal static readonly Dictionary<string, string> OrigGpuPreferences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, string> WrittenGpuPreferences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<int> ModifiedEcoPids = new List<int>();
        public static readonly List<RollbackEntry> UndoStack = new List<RollbackEntry>();

        internal static void RecordGpuPrefBaseline(string exePath, string priorValue, string writtenValue)
        {
            if (string.IsNullOrEmpty(exePath)) return;
            bool isNew = !OrigGpuPreferences.ContainsKey(exePath);
            if (isNew)
            {
                OrigGpuPreferences[exePath] = priorValue;
                if (string.Equals(exePath, @"C:\Windows\explorer.exe", StringComparison.OrdinalIgnoreCase))
                    OrigExplorerPref = priorValue;
                SaveVaultFile();
            }
            WrittenGpuPreferences[exePath] = writtenValue;
        }

        internal static bool TryRestoreGpuPrefEntry(IRollbackBackend backend, string exePath, string priorValue)
        {
            if (backend == null || string.IsNullOrEmpty(exePath)) return false;
            string currentVal = backend.GetHkcuString(UserGpuPrefSubKey, exePath);
            string expectedWritten;
            if (WrittenGpuPreferences.TryGetValue(exePath, out expectedWritten))
            {
                if (!string.Equals(currentVal, expectedWritten, StringComparison.OrdinalIgnoreCase))
                    return false; // Preserve independent user/OS change made after OmenDeck wrote this entry
            }
            bool ok = !string.IsNullOrEmpty(priorValue)
                ? backend.SetHkcuString(UserGpuPrefSubKey, exePath, priorValue)
                : backend.DeleteHkcuValue(UserGpuPrefSubKey, exePath);
            if (ok) WrittenGpuPreferences[exePath] = priorValue;
            return ok;
        }

        public static void EnsureBaselineCaptured()
        {
            if (HasInitialBaseline) return;
            if (File.Exists(VaultPath) && LoadVaultFile()) { HasInitialBaseline = true; return; }
            CaptureCurrentAsCleanBaseline();
        }

        public static void CaptureCurrentAsCleanBaseline()
        {
            try
            {
                var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
                if (NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm)) OrigRefreshHz = dm.dmDisplayFrequency;

                try { using (var br = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (ManagementObject o in br.Get()) using (o) { OrigBrightness = Convert.ToInt32(o["CurrentBrightness"]); break; } } catch { }
                try { string dk = HardwareProbe.GetAmdDispKey(); if (dk != null) using (var k = Registry.LocalMachine.OpenSubKey(dk)) if (k != null && k.GetValue("DalABMConfig") != null) OrigVariBright = Convert.ToInt32(k.GetValue("DalABMConfig")); } catch { }
                try { string ik = HardwareProbe.GetIntelDispKey(); if (ik != null) using (var k = Registry.LocalMachine.OpenSubKey(ik)) if (k != null && k.GetValue("FeatureTestControl") != null) OrigIntelDpst = (Convert.ToInt32(k.GetValue("FeatureTestControl")) & 0x10) == 0 ? 1 : 0; } catch { }
                try
                {
                    string wk = HardwareProbe.GetWifiNicKey();
                    if (wk != null)
                        using (var k = Registry.LocalMachine.OpenSubKey(wk))
                            if (k != null) { OrigWifiLpe = Convert.ToString(k.GetValue("LowPowerEnable")); OrigWifiTx = Convert.ToString(k.GetValue("TxPowerLevel")); OrigWifiUapsd = Convert.ToString(k.GetValue("UAPSDSupport")); OrigWifiAmsdu = Convert.ToString(k.GetValue("AMSDUTx")); }
                }
                catch { }
                try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")) OrigExplorerPref = k != null ? Convert.ToString(k.GetValue(@"C:\Windows\explorer.exe")) : null; } catch { }

                IntPtr ps = IntPtr.Zero;
                try
                {
                    if (NativeWin32.PowerGetActiveScheme(IntPtr.Zero, out ps) == 0 && ps != IntPtr.Zero)
                    {
                        Guid sc = (Guid)Marshal.PtrToStructure(ps, typeof(Guid));
                        OrigDcCoal = ReadDc(sc, "2e601130-5351-4d9d-8e04-252966bad054", "c36f0eb4-2988-4a70-8eee-0884fc2c2433", -1);
                        OrigDcProcIr = ReadDc(sc, "2e601130-5351-4d9d-8e04-252966bad054", "c42b79aa-aa3a-484b-a98f-2cf32aa90a28", -1);
                        OrigDcBoost = ReadDc(sc, "54533251-82be-4824-96c1-47b60b740d00", "be337238-0d82-4146-a960-4f3749d470c7", -1);
                        OrigEnergySaver = ReadDc(sc, "de830923-a562-41af-a086-e3a2c6bad2da", "e69653ca-cf7f-4f05-aa73-cb833fa90ad4", -1);
                        OrigDcMaxCpu = ReadDc(sc, "54533251-82be-4824-96c1-47b60b740d00", "bc5038f7-23e0-4960-96da-33abaf5935ec", -1);
                        OrigPerfEpp = ReadDc(sc, "54533251-82be-4824-96c1-47b60b740d00", "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", -1);
                        OrigDcAspm = ReadDc(sc, "501a4d13-42af-4429-9fd1-a8218c268e20", "ee12f906-d277-404b-b6da-e5fa1a576df5", -1);
                        OrigWifiPowerSaving = ReadDc(sc, "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a", -1);
                    }
                }
                finally { if (ps != IntPtr.Zero) NativeWin32.LocalFree(ps); }
                try { Guid ov; if (NativeWin32.PowerGetActualOverlayScheme(out ov) == 0) OrigOverlayDcGuid = ov.ToString(); } catch { }

                SaveVaultFile();
                HasInitialBaseline = true;
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        static int ReadDc(Guid sc, string sub, string set, int def)
        { try { Guid gs = new Guid(sub), g = new Guid(set); uint v; if (NativeWin32.PowerReadDCValueIndex(IntPtr.Zero, ref sc, ref gs, ref g, out v) == 0) return (int)v; } catch { } return def; }

        internal static string SerializeVaultLines()
        {
            var sb = new StringBuilder();
            sb.AppendLine("OrigRefreshHz=" + OrigRefreshHz);
            sb.AppendLine("OrigBrightness=" + OrigBrightness);
            sb.AppendLine("OrigVariBright=" + OrigVariBright);
            sb.AppendLine("OrigIntelDpst=" + OrigIntelDpst);
            sb.AppendLine("OrigWifiLpe=" + (OrigWifiLpe ?? ""));
            sb.AppendLine("OrigWifiTx=" + (OrigWifiTx ?? ""));
            sb.AppendLine("OrigWifiUapsd=" + (OrigWifiUapsd ?? ""));
            sb.AppendLine("OrigWifiAmsdu=" + (OrigWifiAmsdu ?? ""));
            sb.AppendLine("OrigWifiPowerSaving=" + OrigWifiPowerSaving);
            sb.AppendLine("OrigDcBoost=" + OrigDcBoost);
            sb.AppendLine("OrigDcCoal=" + OrigDcCoal);
            sb.AppendLine("OrigDcProcIr=" + OrigDcProcIr);
            sb.AppendLine("OrigEnergySaver=" + OrigEnergySaver);
            sb.AppendLine("OrigDcMaxCpu=" + OrigDcMaxCpu);
            sb.AppendLine("OrigPerfEpp=" + OrigPerfEpp);
            sb.AppendLine("OrigDcAspm=" + OrigDcAspm);
            sb.AppendLine("OrigOverlayDcGuid=" + (OrigOverlayDcGuid ?? ""));
            sb.AppendLine("OrigExplorerPref=" + (OrigExplorerPref ?? ""));
            foreach (var kv in OrigGpuPreferences)
            {
                if (string.IsNullOrEmpty(kv.Key) || kv.Key.IndexOf('|') >= 0) continue;
                sb.AppendLine("OrigGpuPref=" + kv.Key + "|" + (kv.Value != null ? ("VAL:" + kv.Value) : "<ABSENT>"));
            }
            return sb.ToString();
        }

        static void SaveVaultFile()
        {
            if (!PersistToDisk) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(VaultPath));
                File.WriteAllText(VaultPath, SerializeVaultLines());
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        internal static bool ParseVaultLines(IEnumerable<string> lines)
        {
            if (lines == null) return false;
            OrigRefreshHz = 0;
            foreach (string line in lines)
            {
                if (string.IsNullOrEmpty(line)) continue;
                int eq = line.IndexOf('='); if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "OrigRefreshHz") uint.TryParse(v, out OrigRefreshHz);
                else if (k == "OrigBrightness") int.TryParse(v, out OrigBrightness);
                else if (k == "OrigVariBright") int.TryParse(v, out OrigVariBright);
                else if (k == "OrigIntelDpst") int.TryParse(v, out OrigIntelDpst);
                else if (k == "OrigWifiLpe") OrigWifiLpe = v;
                else if (k == "OrigWifiTx") OrigWifiTx = v;
                else if (k == "OrigWifiUapsd") OrigWifiUapsd = v;
                else if (k == "OrigWifiAmsdu") OrigWifiAmsdu = v;
                else if (k == "OrigWifiPowerSaving") int.TryParse(v, out OrigWifiPowerSaving);
                else if (k == "OrigDcBoost") int.TryParse(v, out OrigDcBoost);
                else if (k == "OrigDcCoal") int.TryParse(v, out OrigDcCoal);
                else if (k == "OrigDcProcIr") int.TryParse(v, out OrigDcProcIr);
                else if (k == "OrigEnergySaver") int.TryParse(v, out OrigEnergySaver);
                else if (k == "OrigDcMaxCpu") int.TryParse(v, out OrigDcMaxCpu);
                else if (k == "OrigPerfEpp") int.TryParse(v, out OrigPerfEpp);
                else if (k == "OrigDcAspm") int.TryParse(v, out OrigDcAspm);
                else if (k == "OrigOverlayDcGuid") OrigOverlayDcGuid = v;
                else if (k == "OrigExplorerPref") OrigExplorerPref = v;
                else if (k == "OrigGpuPref")
                {
                    int pipe = v.IndexOf('|');
                    if (pipe > 0)
                    {
                        string path = v.Substring(0, pipe);
                        string raw = v.Substring(pipe + 1);
                        if (raw == "<ABSENT>") OrigGpuPreferences[path] = null;
                        else if (raw.StartsWith("VAL:", StringComparison.Ordinal)) OrigGpuPreferences[path] = raw.Substring(4);
                    }
                }
            }
            return OrigRefreshHz > 0;
        }

        static bool LoadVaultFile()
        {
            try
            {
                return ParseVaultLines(File.ReadAllLines(VaultPath));
            }
            catch { return false; }
        }

        public static void PushUndo(string desc, Action undo)
        {
            UndoStack.Insert(0, new RollbackEntry { TimeStr = DateTime.Now.ToString("HH:mm:ss"), Description = desc, Undo = undo });
            if (UndoStack.Count > 25) UndoStack.RemoveAt(UndoStack.Count - 1);
        }

        public static bool UndoLast(out string msg)
        {
            if (UndoStack.Count == 0) { msg = "No reversible actions queued to undo."; return false; }
            var e = UndoStack[0]; UndoStack.RemoveAt(0);
            try { if (e.Undo != null) e.Undo(); msg = "Rolled back: " + e.Description; return true; }
            catch (Exception ex) { msg = "Rollback failed (" + e.Description + "): " + ex.Message; return false; }
        }

        public static bool RollbackAllToBaseline(out string msg)
        {
            return RollbackAllToBaselineWith(new SystemRollbackBackend(), out msg);
        }

        internal static bool RollbackAllToBaselineWith(IRollbackBackend backend, out string msg)
        {
            if (backend == null) { msg = "Rollback backend missing."; return false; }
            try
            {
                if (OrigRefreshHz >= 60) backend.SetRefreshRateRaw(OrigRefreshHz);
                if (OrigBrightness >= 5 && OrigBrightness <= 100) backend.SetBrightnessRaw(OrigBrightness);
                foreach (int pid in ModifiedEcoPids) backend.DisableEcoQoS(pid);
                ModifiedEcoPids.Clear();

                if (HasInitialBaseline || OrigGpuPreferences.Count > 0)
                {
                    foreach (var kv in new List<KeyValuePair<string, string>>(OrigGpuPreferences))
                        TryRestoreGpuPrefEntry(backend, kv.Key, kv.Value);
                    if (HasInitialBaseline && !OrigGpuPreferences.ContainsKey(@"C:\Windows\explorer.exe"))
                    {
                        if (!string.IsNullOrEmpty(OrigExplorerPref))
                            backend.SetHkcuString(UserGpuPrefSubKey, @"C:\Windows\explorer.exe", OrigExplorerPref);
                        else
                            backend.DeleteHkcuValue(UserGpuPrefSubKey, @"C:\Windows\explorer.exe");
                    }
                }

                if (backend.IsUserAdmin)
                {
                    backend.SafeRestoreAutoFans();
                    if (OrigVariBright >= 0 && OrigVariBright <= 4) backend.SetVariBrightRaw(OrigVariBright);
                    if (OrigIntelDpst == 0 || OrigIntelDpst == 1) backend.SetIntelDpst(OrigIntelDpst == 1, false);
                    string wk = backend.GetWifiNicKey();
                    if (!string.IsNullOrEmpty(wk))
                    {
                        if (!string.IsNullOrEmpty(OrigWifiLpe)) backend.SetHklmString(wk, "LowPowerEnable", OrigWifiLpe);
                        if (!string.IsNullOrEmpty(OrigWifiTx)) backend.SetHklmString(wk, "TxPowerLevel", OrigWifiTx);
                        if (!string.IsNullOrEmpty(OrigWifiUapsd)) backend.SetHklmString(wk, "UAPSDSupport", OrigWifiUapsd);
                        if (!string.IsNullOrEmpty(OrigWifiAmsdu)) backend.SetHklmString(wk, "AMSDUTx", OrigWifiAmsdu);
                    }
                    if (OrigWifiPowerSaving >= 0 && OrigWifiPowerSaving <= 3) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a " + OrigWifiPowerSaving);
                    if (OrigDcBoost >= 0) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR be337238-0d82-4146-a960-4f3749d470c7 " + OrigDcBoost);
                    if (OrigDcCoal >= 0) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c36f0eb4-2988-4a70-8eee-0884fc2c2433 " + OrigDcCoal);
                    if (OrigDcProcIr >= 0) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c42b79aa-aa3a-484b-a98f-2cf32aa90a28 " + OrigDcProcIr);
                    if (OrigEnergySaver >= 0) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT de830923-a562-41af-a086-e3a2c6bad2da e69653ca-cf7f-4f05-aa73-cb833fa90ad4 " + OrigEnergySaver);
                    if (OrigDcMaxCpu >= 5 && OrigDcMaxCpu <= 100) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR bc5038f7-23e0-4960-96da-33abaf5935ec " + OrigDcMaxCpu);
                    if (OrigPerfEpp >= 0 && OrigPerfEpp <= 100) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 " + OrigPerfEpp);
                    if (OrigDcAspm >= 0 && OrigDcAspm <= 2) backend.RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PCIEXPRESS ee12f906-d277-404b-b6da-e5fa1a576df5 " + OrigDcAspm);
                    if (!string.IsNullOrEmpty(OrigOverlayDcGuid)) { Guid ov; if (Guid.TryParse(OrigOverlayDcGuid, out ov)) backend.SetOverlayScheme(ov); }
                    if (backend.FlagExists(backend.PauseFlagPath)) SystemControls.ToggleOmenHubBackgroundWith(backend, false);
                    backend.RunHidden("powercfg", "/setactive SCHEME_CURRENT");
                }
                UndoStack.Clear();
                msg = backend.IsUserAdmin
                    ? "Full rollback applied (Refresh Hz, Brightness, EcoQoS, Explorer, Wi-Fi, BIOS Balanced, DC scheme)."
                    : "Standard rollback applied (Hz, Brightness, EcoQoS, Explorer GPU pref); elevate to rollback BIOS/HKLM.";
                return true;
            }
            catch (Exception ex) { msg = "Rollback error: " + ex.Message; return false; }
        }
    }

    internal interface IBiosRecoveryBackend
    {
        bool IsUserAdmin { get; }
        int GetMaxFan();
        bool SetMaxFan(bool on);
        bool SetManualFanRpmZero();
        bool SetThermalMode(int modeIdx);
    }

    internal sealed class SystemBiosRecoveryBackend : IBiosRecoveryBackend
    {
        public bool IsUserAdmin { get { return HpWmiBios.IsUserAdmin(); } }
        public int GetMaxFan() { return HpWmiBios.GetMaxFan(); }
        public bool SetMaxFan(bool on) { return HpWmiBios.SetMaxFan(on); }
        public bool SetManualFanRpmZero() { return HpWmiBios.ResetManualFanRpmRaw(); }
        public bool SetThermalMode(int modeIdx) { return HpWmiBios.SetThermalModeRaw(modeIdx); }
    }

    static class BiosThermalRecovery
    {
        static readonly object _lock = new object();
        internal static bool Initialized { get; private set; }
        internal static bool HasFanOverride { get; private set; }
        internal static bool LastOverrideWasMaxFan { get; private set; }
        internal static bool HasThermalOverride { get; private set; }
        internal static int? OriginalThermalMode { get; private set; }
        internal static int? LastAppliedThermalMode { get; private set; }
        internal static bool ExternalOverrideDetected { get; private set; }
        static int _exitRecoveryRan = 0;

        public static void MarkInitialized()
        {
            lock (_lock) Initialized = true;
        }

        public static void Reset()
        {
            lock (_lock)
            {
                Initialized = false;
                HasFanOverride = false;
                LastOverrideWasMaxFan = false;
                HasThermalOverride = false;
                OriginalThermalMode = null;
                LastAppliedThermalMode = null;
                ExternalOverrideDetected = false;
                Interlocked.Exchange(ref _exitRecoveryRan, 0);
            }
        }

        public static void RecordFanOverride(bool isMaxFan)
        {
            lock (_lock)
            {
                Initialized = true;
                HasFanOverride = true;
                LastOverrideWasMaxFan = isMaxFan;
                ExternalOverrideDetected = false;
                Interlocked.Exchange(ref _exitRecoveryRan, 0);
            }
        }

        public static void RecordThermalOverride(int? previousKnownMode, int appliedMode)
        {
            lock (_lock)
            {
                Initialized = true;
                if (!HasThermalOverride && previousKnownMode.HasValue && previousKnownMode.Value >= 0 && previousKnownMode.Value <= 2)
                    OriginalThermalMode = previousKnownMode.Value;
                HasThermalOverride = true;
                LastAppliedThermalMode = appliedMode;
                ExternalOverrideDetected = false;
                Interlocked.Exchange(ref _exitRecoveryRan, 0);
            }
        }

        public static void MarkIndependentUserChange()
        {
            lock (_lock)
            {
                ExternalOverrideDetected = true;
                HasFanOverride = false;
                LastOverrideWasMaxFan = false;
                HasThermalOverride = false;
                OriginalThermalMode = null;
            }
        }

        public static void ClearExplicitAutoReset()
        {
            lock (_lock)
            {
                HasFanOverride = false;
                LastOverrideWasMaxFan = false;
                HasThermalOverride = false;
                OriginalThermalMode = null;
                LastAppliedThermalMode = null;
                ExternalOverrideDetected = false;
            }
        }

        internal static bool RestoreOnExit(IBiosRecoveryBackend backend)
        {
            if (backend == null || !backend.IsUserAdmin) return false;
            if (Interlocked.Exchange(ref _exitRecoveryRan, 1) != 0) return false;
            bool needFan, wasMax, needThermal, extDetected;
            int? origMode;
            lock (_lock)
            {
                if (!Initialized || (!HasFanOverride && !HasThermalOverride)) return false;
                needFan = HasFanOverride;
                wasMax = LastOverrideWasMaxFan;
                needThermal = HasThermalOverride;
                origMode = OriginalThermalMode;
                extDetected = ExternalOverrideDetected;
            }
            if (extDetected) return false;

            try
            {
                if (needFan && wasMax)
                {
                    int hwMax = -1;
                    try { hwMax = backend.GetMaxFan(); } catch { }
                    if (hwMax == 0)
                    {
                        // Hardware latch already released independently by user/OEM software; preserve user's active state
                        MarkIndependentUserChange();
                        return false;
                    }
                }

                bool didWrite = false;
                if (needFan)
                {
                    try { if (backend.SetMaxFan(false)) didWrite = true; } catch { }
                    try { if (backend.SetManualFanRpmZero()) didWrite = true; } catch { }
                }
                if (needThermal && origMode.HasValue)
                {
                    try
                    {
                        Thread.Sleep(20);
                        if (backend.SetThermalMode(origMode.Value)) didWrite = true;
                    }
                    catch { }
                }
                lock (_lock)
                {
                    HasFanOverride = false;
                    LastOverrideWasMaxFan = false;
                    HasThermalOverride = false;
                    OriginalThermalMode = null;
                }
                return didWrite;
            }
            catch { return false; }
        }
    }

    static class HpWmiBios
    {
        static readonly byte[] Sign = new byte[] { (byte)'S', (byte)'E', (byte)'C', (byte)'U' };
        static readonly object _wmiLock = new object();
        static readonly Stopwatch _ecClock = Stopwatch.StartNew();
        static readonly List<ulong> _unsupportedOpcodes = new List<ulong>();
        static long _lastEcTickMs = -50;
        static ManagementClass _inCls;
        static ManagementObject _inst;
        static readonly Dictionary<string, bool> _schemaCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string[]> _biosTokenCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        static int _lastFanCount = 2;
        static bool? _chargeSupportedCache;

        public static bool HasWmiClassSchema(string className)
        {
            lock (_wmiLock)
            {
                bool cached;
                if (_schemaCache.TryGetValue(className, out cached)) return cached;
                bool found = false;
                try
                {
                    using (var mc = new ManagementClass(@"root\wmi:" + className))
                        found = mc.Properties.Count > 0;
                }
                catch { found = false; }
                _schemaCache[className] = found;
                return found;
            }
        }

        public static bool HasGamingWmiSchema() { return HasWmiClassSchema("hpqBIntM"); }
        public static bool HasEventWmiSchema() { return HasWmiClassSchema("hpqBEvnt"); }
        public static bool FanControlSupported { get; set; }
        public static bool ChargeModeSupported { get { return _chargeSupportedCache ?? HasGamingWmiSchema(); } }

        static readonly bool _isAdmin = ComputeIsAdmin();
        static bool ComputeIsAdmin()
        {
            try { using (var id = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }
        public static bool IsUserAdmin() { return _isAdmin; }

        public static void CloseCache()
        {
            lock (_wmiLock)
            {
                if (_inst != null) { try { _inst.Dispose(); } catch { } _inst = null; }
                if (_inCls != null) { try { _inCls.Dispose(); } catch { } _inCls = null; }
            }
        }

        public static void ResetOpcodeCache()
        {
            lock (_wmiLock) { _unsupportedOpcodes.Clear(); }
        }

        public static int SuppressedOpcodeCount
        {
            get { lock (_wmiLock) return _unsupportedOpcodes.Count; }
        }

        static bool IsWriteOpcode(uint command, uint commandType)
        {
            if (command == 0x20008 && (commandType == 0x1A || commandType == 0x27 || commandType == 0x2E)) return true;
            if (command == 0x20009 && (commandType == 0x03 || commandType == 0x05)) return true;
            if (command == 0x02 && (commandType == 0x2B || commandType == 0x52)) return true;
            return false;
        }

        static bool EnsureConnectedLocked()
        {
            string _;
            if (!PrivilegeBoundary.Check(PrivilegeOp.BiosFanAndThermalControl, out _)) return false;
            if (!HasGamingWmiSchema()) return false;
            if (_inst != null && _inCls != null) return true;
            try
            {
                _inCls = new ManagementClass(@"root\wmi:hpqBDataIn");
                using (var cls = new ManagementClass(@"root\wmi:hpqBIntM"))
                    foreach (ManagementObject m in cls.GetInstances()) { _inst = m; return true; }
            }
            catch (Exception ex)
            {
                DiagLog.Record("HpWmi.Connect", ex);
                if (_inst != null) { try { _inst.Dispose(); } catch { } _inst = null; }
                if (_inCls != null) { try { _inCls.Dispose(); } catch { } _inCls = null; }
            }
            return false;
        }

        public static bool Invoke(uint command, uint commandType, byte[] inputData, uint inputSize, int returnSize, out byte[] outBytes, out uint returnCode)
        {
            outBytes = null; returnCode = 0xFFFFFFFF;
            ulong opKey = ((ulong)command << 32) | (ulong)commandType;
            bool isWrite = IsWriteOpcode(command, commandType);

            lock (_wmiLock)
            {
                if (!isWrite && _unsupportedOpcodes.Contains(opKey))
                {
                    returnCode = 3;
                    return false;
                }

                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!EnsureConnectedLocked()) return false;
                    try
                    {
                        long elapsed = _ecClock.ElapsedMilliseconds - _lastEcTickMs;
                        if (elapsed >= 0 && elapsed < 8) Thread.Sleep((int)(8 - elapsed));

                        string methodName = returnSize == 0 ? "hpqBIOSInt0" : returnSize <= 4 ? "hpqBIOSInt4" : returnSize <= 128 ? "hpqBIOSInt128" : "hpqBIOSInt1024";
                        using (var inData = _inCls.CreateInstance())
                        using (var inParams = _inst.GetMethodParameters(methodName))
                        {
                            byte[] padded = new byte[Math.Max((int)inputSize, inputData != null ? inputData.Length : 0)];
                            if (inputData != null && inputData.Length > 0) Array.Copy(inputData, padded, Math.Min(inputData.Length, padded.Length));
                            inData["Sign"] = Sign; inData["Command"] = command; inData["CommandType"] = commandType; inData["Size"] = inputSize; inData["hpqBData"] = padded;
                            inParams["InData"] = inData;
                            using (var res = _inst.InvokeMethod(methodName, inParams, null))
                            {
                                _lastEcTickMs = _ecClock.ElapsedMilliseconds;
                                var outObj = res != null ? res["OutData"] as ManagementBaseObject : null;
                                if (outObj != null)
                                {
                                    object rcObj = outObj["rwReturnCode"];
                                    returnCode = rcObj != null ? Convert.ToUInt32(rcObj) : 0xFFFFFFFF;
                                    outBytes = outObj["Data"] as byte[];
                                    if (!isWrite && (returnCode == 3 || returnCode == 5) && !_unsupportedOpcodes.Contains(opKey)) _unsupportedOpcodes.Add(opKey);
                                    return returnCode == 0;
                                }
                            }
                        }
                        return false;
                    }
                    catch (Exception ex)
                    {
                        DiagLog.Record(string.Format("HpWmi.Invoke(0x{0:X},0x{1:X})", command, commandType), ex);
                        _lastEcTickMs = _ecClock.ElapsedMilliseconds;
                        if (_inst != null) { try { _inst.Dispose(); } catch { } _inst = null; }
                        if (_inCls != null) { try { _inCls.Dispose(); } catch { } _inCls = null; }
                    }
                }
            }
            return false;
        }

        public static uint LastReturnCode { get; private set; }
        public static bool WmiAvailable { get; private set; }
        public static bool PreferLegacyThermalBytes { get; private set; }
        public static bool FanScaleIsPercent { get; private set; }
        public static string FanLutSummary = "Default (20..62 RPMx100)";

        public static int GetFanCount()
        {
            byte[] d; uint rc;
            if (Invoke(0x20008, 0x10, new byte[4], 4, 128, out d, out rc) && d != null && d.Length >= 1 && d[0] >= 1 && d[0] <= 4)
            { WmiAvailable = true; FanControlSupported = true; _lastFanCount = d[0]; return d[0]; }
            return -1;
        }

        public static void ProbeFanTableBounds(out int minUnit, out int maxUnit)
        {
            minUnit = 20; maxUnit = 62;
            byte[] d; uint rc;
            if (Invoke(0x20008, 0x2F, new byte[4], 4, 128, out d, out rc) && d != null && d.Length >= 10 && d[0] >= 1 && d[0] <= 4)
            {
                WmiAvailable = true;
                int lo = 999, hi = 0;
                int maxIdx = (d[1] >= 4 && d[1] <= 42) ? Math.Min(d.Length, 4 + d[1] * 3) : d.Length;
                for (int i = 4; i < maxIdx; i++)
                {
                    int v = d[i];
                    if (v >= 10 && v <= 100) { if (v < lo) lo = v; if (v > hi) hi = v; }
                }
                // Duty-% firmware LUTs peak near 90..100%; RPM/100 LUTs peak <= 85 (8500 RPM).
                bool pctScale = (hi >= 90 && hi <= 100 && lo >= 10);
                FanScaleIsPercent = pctScale;
                if (lo <= 60 && hi >= lo + 6 && hi <= (pctScale ? 100 : 85)) { minUnit = lo; maxUnit = hi; }
                FanLutSummary = string.Format("hdr={0:X2}:{1:X2}:{2:X2}:{3:X2} min={4} max={5} scale={6}", d[0], d[1], d[2], d[3], minUnit, maxUnit, pctScale ? "%" : "RPMx100");
            }
        }

        static int SanitizeRpmByte(byte raw)
        {
            if (raw == 0xFF || raw == 0xFE) return -1;
            if (raw == 0) return 0;
            return raw <= 105 ? raw * 100 : -1;
        }

        public static bool GetFanRpms(int fanCount, out int cpuRpm, out int gpuRpm)
        {
            cpuRpm = -1; gpuRpm = -1; byte[] data; uint rc;
            if (Invoke(0x20008, 0x2D, new byte[4], 4, 128, out data, out rc) && data != null && data.Length >= 2)
            {
                WmiAvailable = true;
                FanControlSupported = true;
                cpuRpm = SanitizeRpmByte(data[0]);
                gpuRpm = (fanCount == 1) ? -1 : SanitizeRpmByte(data[1]);
                return true;
            }
            LastReturnCode = rc;
            return false;
        }
        public static int GetMaxFan() { byte[] d; uint rc; bool ok = Invoke(0x20008, 0x26, new byte[4], 4, 4, out d, out rc); LastReturnCode = rc; if (ok && d != null && d.Length >= 1) { WmiAvailable = true; FanControlSupported = true; return d[0]; } return -1; }
        public static int GetSensorTemp(byte idx) { byte[] d; uint rc; if (Invoke(0x20008, 0x23, new byte[] { idx, 0, 0, 0 }, 4, 4, out d, out rc) && d != null && d.Length >= 1 && d[0] >= 10 && d[0] <= 115) return d[0]; return -1; }
        public static bool SetMaxFan(bool on)
        {
            byte[] d; uint rc;
            bool ok = Invoke(0x20008, 0x27, new byte[] { (byte)(on ? 1 : 0), 0, 0, 0 }, 4, 4, out d, out rc);
            LastReturnCode = rc;
            return ok;
        }

        public static bool SetMaxFan(bool on, int maxUnit)
        {
            string _;
            return SetMaxFanVerified(on, maxUnit, out _);
        }

        static DateTime _lastFanHeartbeatUtc = DateTime.MinValue;
        public static void SendFanHeartbeat128()
        {
            // Documented HPWMI_FAN_COUNT_GET_QUERY (0x10, 128B). Unlocks 0x27/0x2E from cold-boot 0/0 lock on boards like 8BCD.
            if ((DateTime.UtcNow - _lastFanHeartbeatUtc).TotalSeconds < 2) return;
            byte[] d; uint rc;
            if (Invoke(0x20008, 0x10, new byte[4], 4, 128, out d, out rc))
                _lastFanHeartbeatUtc = DateTime.UtcNow;
        }

        public static bool SetMaxFanVerified(bool on, int maxUnit, out string detail)
        {
            bool ok2e, ok27; uint rc27;
            if (on)
            {
                // Send 0x10 (128B) EC heartbeat, arm 0x27=1 override, wait 20ms, THEN write 0x2E target ceiling (verified on 8BCD).
                int cap = FanScaleIsPercent ? 100 : 85;
                int target = Math.Max(10, Math.Min(cap, maxUnit));
                try { SendFanHeartbeat128(); } catch { }
                ok27 = SetMaxFan(true);
                rc27 = LastReturnCode;
                Thread.Sleep(20);
                ok2e = SetManualFanRpmRaw(target * 100, target * 100, 10, Math.Max(target, cap));
            }
            else
            {
                int cap = FanScaleIsPercent ? 100 : 85;
                ok27 = SetMaxFan(false);
                rc27 = LastReturnCode;
                ok2e = SetManualFanRpmRaw(0, 0, 10, cap);
            }
            if (!ok27 && !ok2e) LastReturnCode = rc27;
            Thread.Sleep(60);
            int maxState = GetMaxFan();
            if (on && maxState == 0)
            {
                SetMaxFan(true);
                Thread.Sleep(40);
                maxState = GetMaxFan();
            }
            else if (!on && maxState == 1)
            {
                SetMaxFan(false);
                SetManualFanRpmRaw(0, 0, 10, FanScaleIsPercent ? 100 : 85);
                Thread.Sleep(60);
                maxState = GetMaxFan();
            }
            int rCpu, rGpu; GetFanRpms(Math.Max(1, _lastFanCount), out rCpu, out rGpu);
            bool stateMatch = on ? (maxState != 0) : (maxState != 1);
            detail = string.Format("0x26={0}, RPM={1}/{2}{3}", maxState, rCpu, rGpu, stateMatch ? " (verified)" : " (EC pending)");
            if (on && (ok27 || ok2e)) BiosThermalRecovery.RecordFanOverride(true);
            return ok27 || ok2e;
        }

        static bool SetManualFanRpmRaw(int cpu, int gpu, int minUnit, int maxUnit)
        {
            byte[] buf = new byte[4];
            buf[0] = cpu <= 0 ? (byte)0 : (byte)Math.Max(minUnit, Math.Min(maxUnit, cpu / 100));
            buf[1] = (_lastFanCount == 1 || gpu <= 0) ? (byte)0 : (byte)Math.Max(minUnit, Math.Min(maxUnit, gpu / 100));
            byte[] d; uint rc;
            bool ok = Invoke(0x20008, 0x2E, buf, 4, 4, out d, out rc);
            LastReturnCode = rc;
            return ok;
        }

        // Handles both Modern V1 thermal bytes (0x30 Bal, 0x31 Perf, 0x50 Eco) and Legacy V0 fallback (0x00/0x01/0x02)
        public static bool SetThermalMode(int modeIdx)
        {
            string _;
            return SetThermalModeVerified(modeIdx, out _);
        }

        internal static bool SetThermalModeRaw(int modeIdx)
        {
            byte v1 = modeIdx == 0 ? (byte)0x50 : modeIdx == 2 ? (byte)0x31 : (byte)0x30;
            byte v0 = modeIdx == 0 ? (byte)0x02 : modeIdx == 2 ? (byte)0x01 : (byte)0x00;
            byte[] d; uint rc = 0xFFFFFFFF; bool ok = false;
            if (!PreferLegacyThermalBytes && Invoke(0x20008, 0x1A, new byte[] { 0xFF, v1, 0, 0 }, 4, 4, out d, out rc)) ok = true;
            else if (Invoke(0x20008, 0x1A, new byte[] { 0xFF, v0, 0, 0 }, 4, 4, out d, out rc)) { PreferLegacyThermalBytes = true; ok = true; }
            LastReturnCode = rc;
            return ok;
        }

        public static bool SetThermalModeVerified(int modeIdx, out string detail, int? priorKnownMode = null, bool trackOverride = true)
        {
            // Clear both 0x27=0 and 0x2E=[0,0] before 0x1A so EC exits manual RPM latch cleanly
            try { SetMaxFan(false); SetManualFanRpmRaw(0, 0, 10, 85); Thread.Sleep(20); } catch { }
            byte v1 = modeIdx == 0 ? (byte)0x50 : modeIdx == 2 ? (byte)0x31 : (byte)0x30;
            byte v0 = modeIdx == 0 ? (byte)0x02 : modeIdx == 2 ? (byte)0x01 : (byte)0x00;
            byte[] d; uint rc = 0xFFFFFFFF; bool ok = false; bool usedLegacy = false;
            if (!PreferLegacyThermalBytes)
            {
                if (Invoke(0x20008, 0x1A, new byte[] { 0xFF, v1, 0, 0 }, 4, 4, out d, out rc)) ok = true;
                else LastReturnCode = rc;
            }
            if (!ok && Invoke(0x20008, 0x1A, new byte[] { 0xFF, v0, 0, 0 }, 4, 4, out d, out rc))
            { PreferLegacyThermalBytes = true; usedLegacy = true; ok = true; }
            if (!ok) { LastReturnCode = rc; detail = "rc=" + rc; return false; }
            if (trackOverride) BiosThermalRecovery.RecordThermalOverride(priorKnownMode, modeIdx);

            Thread.Sleep(60);
            int maxState = GetMaxFan();
            if (maxState == 1)
            {
                try
                {
                    SetMaxFan(false);
                    SetManualFanRpmRaw(0, 0, 10, 85);
                    Thread.Sleep(20);
                    Invoke(0x20008, 0x1A, new byte[] { 0xFF, usedLegacy ? v0 : v1, 0, 0 }, 4, 4, out d, out rc);
                }
                catch { }
                Thread.Sleep(50);
                maxState = GetMaxFan();
            }
            int rCpu, rGpu; GetFanRpms(Math.Max(1, _lastFanCount), out rCpu, out rGpu);
            detail = string.Format("0x26={0}, RPM={1}/{2}{3}", maxState, rCpu, rGpu, maxState != 1 ? " (verified)" : " (latch stuck)");
            return true;
        }

        static readonly string ChargeInhibitFlagPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"OmenDeck\charge_inhibit.flag");

        static readonly string RgbColorsIniPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"OmenDeck\rgb_colors.ini");

        public static bool ChargeInhibitActive { get; private set; }

        // True HP standard charge mode via Command=0x01 (read) / 0x02 (write), CommandType=0x2B (hp-wmi HPWMI_BATTERY_CHARGE_MODE)
        // Verified on 8BCD: writing 0x04 is ignored (reads 0x00); writing 0x05 latches inhibit and reads back 0x04 (0x00 restores Auto).
        public static int GetBatteryChargeMode(out string label)
        {
            if (!HasGamingWmiSchema()) { _chargeSupportedCache = false; label = "N/A (Non-HP Gaming BIOS)"; return -1; }
            label = "Admin Required";
            if (!IsUserAdmin()) return -1;
            byte[] d; uint rc;
            if (Invoke(0x01, 0x2B, new byte[4], 4, 4, out d, out rc) && d != null && d.Length >= 1)
            {
                _chargeSupportedCache = true;
                int m = d[0];
                label = m == 0 ? "Auto (0x00)" : m == 1 ? "Charging (0x01)" : m == 2 ? "Force Disch (0x02)" : (m == 4 || m == 5) ? string.Format("Inhibit (0x{0:X2})", m) : string.Format("Mode (0x{0:X2})", m);
                return m;
            }
            _chargeSupportedCache = false;
            label = "Unsupported (rc=" + rc + ")";
            return -1;
        }

        public static bool ProbeChargeModeSupported()
        {
            if (_chargeSupportedCache.HasValue) return _chargeSupportedCache.Value;
            if (!HasGamingWmiSchema()) { _chargeSupportedCache = false; return false; }
            if (!IsUserAdmin()) return true;
            string _;
            GetBatteryChargeMode(out _);
            return _chargeSupportedCache ?? false;
        }

        public static bool SetBatteryChargeInhibit(bool inhibit, out string detail)
        {
            detail = "Admin Required";
            if (!IsUserAdmin()) return false;
            byte mode = inhibit ? (byte)0x05 : (byte)0x00;
            byte[] d; uint rc;
            bool ok = Invoke(0x02, 0x2B, new byte[] { 0x00, mode, 0x00, 0x00 }, 4, 4, out d, out rc);
            LastReturnCode = rc;
            if (!ok) { detail = "Write 0x2B failed (rc=" + rc + ")"; return false; }

            ChargeInhibitActive = inhibit;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ChargeInhibitFlagPath));
                if (inhibit) File.WriteAllText(ChargeInhibitFlagPath, DateTime.UtcNow.ToString("o"));
                else if (File.Exists(ChargeInhibitFlagPath)) File.Delete(ChargeInhibitFlagPath);
            }
            catch { }

            Thread.Sleep(80);
            string readLbl; int readVal = GetBatteryChargeMode(out readLbl);
            detail = readVal >= 0 ? readLbl : ("written (rc=" + rc + ")");
            return true;
        }

        public static void RecoverBatteryChargeOnStartOrExit()
        {
            if (!IsUserAdmin()) return;
            try
            {
                if (ChargeInhibitActive || File.Exists(ChargeInhibitFlagPath))
                {
                    string _;
                    SetBatteryChargeInhibit(false, out _);
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        // Read-only Battery Charge Mode capability probe (true 0x01/0x2B standard HP + 0x01/0x24 legacy)
        public static string ProbeBatteryChargeModeReadOnly()
        {
            if (!IsUserAdmin()) return "Admin Required";
            byte[] d; uint rc;
            string s2b = Invoke(0x01, 0x2B, new byte[4], 4, 4, out d, out rc) && d != null && d.Length >= 1
                ? string.Format("0x2B=OK(val=0x{0:X2})", d[0])
                : string.Format("0x2B=rc{0}", rc);
            string s24 = Invoke(0x01, 0x24, new byte[4], 4, 4, out d, out rc) && d != null && d.Length >= 1
                ? string.Format("0x24=OK(val=0x{0:X2})", d[0])
                : string.Format("0x24=rc{0}", rc);
            return s2b + " | " + s24;
        }

        public static readonly string[] AdaptiveOptNames = new[] { "Adaptive Battery Extender", "Adaptive Battery Optimizer" };
        public static readonly string[] AdaptiveOptStatusNames = new[] { "Adaptive Battery Extender Status", "Adaptive Battery Optimizer Status" };
        public static readonly string[] FanAlwaysOnNames = new[] { "Fan Always On", "Fan Always on while on AC Power" };
        public static readonly string[] ActionKeyNames = new[] { "Action Key Mode", "Action Keys Mode" };

        static void CacheBiosTokens(string settingName, ManagementObject m)
        {
            string enTok = null, disTok = null;
            var candidates = new List<string>();
            try
            {
                var pv = m["PossibleValues"] as string[];
                if (pv != null) candidates.AddRange(pv);
            }
            catch { }
            try
            {
                string vStr = Convert.ToString(m["Value"]) ?? "";
                foreach (string part in vStr.Split(',')) candidates.Add(part.Trim().TrimStart('*'));
            }
            catch { }
            foreach (string raw in candidates)
            {
                string t = (raw ?? "").Trim();
                if (string.IsNullOrEmpty(t)) continue;
                if (enTok == null && (t.Equals("Enable", StringComparison.OrdinalIgnoreCase) || t.Equals("Enabled", StringComparison.OrdinalIgnoreCase) || t.Equals("Activated", StringComparison.OrdinalIgnoreCase))) enTok = t;
                if (disTok == null && (t.Equals("Disable", StringComparison.OrdinalIgnoreCase) || t.Equals("Disabled", StringComparison.OrdinalIgnoreCase) || t.Equals("Not Activated", StringComparison.OrdinalIgnoreCase))) disTok = t;
            }
            if (enTok != null || disTok != null)
                _biosTokenCache[settingName] = new[] { enTok ?? "Enable", disTok ?? "Disable" };
        }

        public static void GetBiosEnumSetting(string[] candidates, out string matchedName, out bool supported, out bool readOnly, out bool enabled, out string rawCur)
        {
            matchedName = candidates != null && candidates.Length > 0 ? candidates[0] : "";
            supported = false; readOnly = true; enabled = false; rawCur = "";
            if (candidates == null || candidates.Length == 0) return;
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\HP\InstrumentedBIOS", "SELECT * FROM HP_BIOSSetting"))
                {
                    foreach (ManagementObject m in s.Get())
                    {
                        using (m)
                        {
                            string name = Convert.ToString(m["Name"]) ?? "";
                            if (!Array.Exists(candidates, c => name.Equals(c, StringComparison.OrdinalIgnoreCase))) continue;
                            matchedName = name;
                            supported = true;
                            CacheBiosTokens(name, m);
                            try { readOnly = Convert.ToInt32(m["IsReadOnly"]) != 0; } catch { readOnly = false; }
                            rawCur = Convert.ToString(m["CurrentValue"]) ?? "";
                            string val = Convert.ToString(m["Value"]) ?? "";
                            enabled = rawCur.Equals("Enable", StringComparison.OrdinalIgnoreCase)
                                   || rawCur.Equals("Enabled", StringComparison.OrdinalIgnoreCase)
                                   || rawCur.Equals("Activated", StringComparison.OrdinalIgnoreCase)
                                   || val.IndexOf("*Enable", StringComparison.OrdinalIgnoreCase) >= 0
                                   || val.IndexOf("*Activated", StringComparison.OrdinalIgnoreCase) >= 0;
                            break;
                        }
                    }
                }
            }
            catch { supported = false; }
        }

        public static bool SetBiosEnumSetting(string settingName, bool enable, out string detail)
        {
            string _;
            if (!PrivilegeBoundary.Check(PrivilegeOp.BiosFanAndThermalControl, out _)) { detail = "Admin Required"; return false; }
            if (string.IsNullOrEmpty(settingName)) { detail = "Not supported on this laptop's BIOS"; return false; }
            string[] toks;
            string targetVal = _biosTokenCache.TryGetValue(settingName, out toks)
                ? (enable ? toks[0] : toks[1])
                : (enable ? "Enable" : "Disable");
            try
            {
                using (var ps = new ManagementObjectSearcher(@"root\HP\InstrumentedBIOS", "SELECT * FROM HP_BIOSPassword"))
                {
                    foreach (ManagementObject pm in ps.Get()) using (pm)
                    {
                        int isSet = 0; try { isSet = Convert.ToInt32(pm["IsSet"]); } catch { }
                        if (isSet != 0) { detail = "Blocked: BIOS Setup Password is set on this laptop"; return false; }
                    }
                }
            }
            catch { }
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\HP\InstrumentedBIOS", "SELECT * FROM HP_BIOSSettingInterface"))
                {
                    foreach (ManagementObject inst in s.Get())
                    {
                        using (inst)
                        {
                            ManagementBaseObject inP = inst.GetMethodParameters("SetBIOSSetting");
                            inP["Name"] = settingName;
                            inP["Value"] = targetVal;
                            inP["Password"] = "";
                            ManagementBaseObject outP = inst.InvokeMethod("SetBIOSSetting", inP, null);
                            uint rc = outP != null && outP["Return"] != null ? Convert.ToUInt32(outP["Return"]) : 99u;
                            if (rc == 0)
                            {
                                detail = string.Format("Set -> {0} (reboot to apply firmware change)", targetVal);
                                return true;
                            }
                            detail = rc == 6 ? "Blocked: BIOS Setup password is required (rc=6)"
                                   : rc == 5 ? "Not supported / locked on this laptop's BIOS (rc=5)"
                                   : ("BIOS WMI returned rc=" + rc + " (unsupported on this board)");
                            return false;
                        }
                    }
                }
                detail = "HP BIOS WMI interface not present on this laptop";
                return false;
            }
            catch (Exception ex) { detail = "Unsupported on this laptop (" + ex.Message + ")"; return false; }
        }

        public static void GetAdaptiveBatteryExtender(out string matchedName, out bool supported, out bool readOnly, out bool enabled, out bool activated)
        {
            string dummyRaw;
            GetBiosEnumSetting(AdaptiveOptNames, out matchedName, out supported, out readOnly, out enabled, out dummyRaw);
            string dummyName; bool sSup, sRo, sEn;
            GetBiosEnumSetting(AdaptiveOptStatusNames, out dummyName, out sSup, out sRo, out sEn, out dummyRaw);
            activated = sSup && sEn;
        }

        public static bool SetAdaptiveBatteryExtender(string settingName, bool enable, out string detail)
        {
            return SetBiosEnumSetting(string.IsNullOrEmpty(settingName) ? "Adaptive Battery Extender" : settingName, enable, out detail);
        }

        // 4-Zone RGB Keyboard via 0x20009 (0x01 detect, 0x02 read 128B, 0x03 write 128B at offset 25..36)
        public static bool GetRgbZones(out Color[] zones, out int kbdType, out string status)
        {
            zones = new[] { Color.FromArgb(255, 158, 44), Color.FromArgb(255, 158, 44), Color.FromArgb(255, 158, 44), Color.FromArgb(255, 158, 44) };
            kbdType = 0; status = "Admin Required";
            if (!IsUserAdmin()) return false;
            byte[] d1; uint rc1;
            if (!Invoke(0x20009, 0x01, new byte[4], 4, 128, out d1, out rc1) || d1 == null || d1.Length < 1 || d1[0] == 0)
            { status = "Not detected via WMI (HyperX/non-RGB?)"; return false; }
            kbdType = d1[0];
            if (kbdType < 5)
            { status = "Single-zone backlight (Type " + kbdType + ")"; return false; }

            byte[] d2; uint rc2;
            if (!Invoke(0x20009, 0x02, new byte[4], 4, 128, out d2, out rc2) || d2 == null || d2.Length < 37)
            { status = "Color table read failed (rc=" + rc2 + ")"; return false; }

            for (int z = 0; z < 4; z++)
                zones[z] = Color.FromArgb(d2[25 + z * 3], d2[26 + z * 3], d2[27 + z * 3]);
            status = string.Format("4-Zone RGB Ready (Type 0x{0:X2})", kbdType);
            return true;
        }

        public static bool SetRgbZones(Color[] zones, out string detail)
        {
            detail = "Admin Required";
            if (!IsUserAdmin()) return false;
            if (zones == null || zones.Length < 4) { detail = "Invalid zones"; return false; }

            byte[] d2; uint rc2;
            if (!Invoke(0x20009, 0x02, new byte[4], 4, 128, out d2, out rc2) || d2 == null || d2.Length < 37)
            { detail = "Read 0x02 failed (rc=" + rc2 + ")"; return false; }

            byte[] payload = (byte[])d2.Clone();
            for (int z = 0; z < 4; z++)
            {
                payload[25 + z * 3] = zones[z].R;
                payload[26 + z * 3] = zones[z].G;
                payload[27 + z * 3] = zones[z].B;
            }
            byte[] d3; uint rc3;
            bool ok = Invoke(0x20009, 0x03, payload, 128, 4, out d3, out rc3);
            LastReturnCode = rc3;
            if (!ok) { detail = "Write 0x03 failed (rc=" + rc3 + ")"; return false; }

            SaveRgbColors(zones);
            Thread.Sleep(60);
            byte[] chk; uint rcc;
            if (Invoke(0x20009, 0x02, new byte[4], 4, 128, out chk, out rcc) && chk != null && chk.Length >= 37)
            {
                bool match = true;
                for (int z = 0; z < 4; z++)
                    if (chk[25 + z * 3] != zones[z].R || chk[26 + z * 3] != zones[z].G || chk[27 + z * 3] != zones[z].B) match = false;
                detail = match ? "Applied & verified via 0x02 readback" : "Sent (EC readback differs)";
            }
            else detail = "Sent (rc=0)";
            return true;
        }

        public static void SaveRgbColors(Color[] zones)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RgbColorsIniPath));
                var sb = new StringBuilder();
                for (int z = 0; z < 4 && z < zones.Length; z++)
                    sb.AppendLine(string.Format("Z{0}={1:X2}{2:X2}{3:X2}", z + 1, zones[z].R, zones[z].G, zones[z].B));
                File.WriteAllText(RgbColorsIniPath, sb.ToString());
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static Color[] LoadRgbColors()
        {
            try
            {
                if (!File.Exists(RgbColorsIniPath)) return null;
                var cols = new Color[4]; int found = 0;
                foreach (string line in File.ReadAllLines(RgbColorsIniPath))
                {
                    if (line.Length >= 9 && line[0] == 'Z' && line[2] == '=')
                    {
                        int zi = line[1] - '1';
                        if (zi >= 0 && zi < 4)
                        {
                            int rgb = Convert.ToInt32(line.Substring(3, 6), 16);
                            cols[zi] = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                            found++;
                        }
                    }
                }
                return found == 4 ? cols : null;
            }
            catch { return null; }
        }

        public static bool SetManualFanRpm(int cpu, int gpu, int minUnit, int maxUnit)
        {
            if (cpu > 0 || gpu > 0)
            {
                // Send 0x10 (128B) heartbeat + keep/arm 0x27=1 BEFORE writing 0x2E (never send 0x27=0 here or EC drops manual RPM targets).
                try { SendFanHeartbeat128(); SetMaxFan(true); Thread.Sleep(20); } catch { }
            }
            bool ok = SetManualFanRpmRaw(cpu, gpu, minUnit, maxUnit);
            if (ok && (cpu > 0 || gpu > 0)) BiosThermalRecovery.RecordFanOverride(false);
            return ok;
        }

        internal static bool ResetManualFanRpmRaw() { return SetManualFanRpmRaw(0, 0, 10, FanScaleIsPercent ? 100 : 85); }

        public static void RecoverOnExit()
        {
            BiosThermalRecovery.RestoreOnExit(new SystemBiosRecoveryBackend());
        }

        public static void SafeRestoreAutoFans()
        {
            if (!IsUserAdmin()) return;
            try
            {
                SetMaxFan(false);
                SetManualFanRpmRaw(0, 0, 12, 85);
                if (BiosThermalRecovery.HasThermalOverride && BiosThermalRecovery.OriginalThermalMode.HasValue)
                {
                    Thread.Sleep(20);
                    SetThermalModeRaw(BiosThermalRecovery.OriginalThermalMode.Value);
                }
                BiosThermalRecovery.ClearExplicitAutoReset();
            }
            catch { }
        }

        public static void WakeFanController(bool unusedExtended)
        {
            // Force a fresh 0x10 (128B) EC heartbeat + documented read-only queries (never touches 0x22, 0x29, or undocumented opcodes).
            _lastFanHeartbeatUtc = DateTime.MinValue;
            byte[] d; uint rc;
            uint[] safeReads = new uint[] { 0x10, 0x11, 0x26, 0x28, 0x2D, 0x2F };
            foreach (uint op in safeReads)
            {
                try { Invoke(0x20008, op, new byte[4], 4, 128, out d, out rc); } catch { }
            }
            _lastFanHeartbeatUtc = DateTime.UtcNow;
        }

        public static int GetGraphicsModeRaw()
        {
            byte[] d; uint rc;
            if (Invoke(1, 0x52, new byte[0], 0, 4, out d, out rc) && d != null && d.Length >= 1)
                return d[0] & 0x7F;
            return -1;
        }

        public static byte GetGraphicsSupportedMask()
        {
            if (!HasGamingWmiSchema()) return 0;
            byte[] d; uint rc;
            if (Invoke(0x20008, 0x28, new byte[4], 4, 128, out d, out rc) && d != null && d.Length > 7 && d[7] != 0)
                return d[7];
            if (Invoke(1, 0x52, new byte[0], 0, 4, out d, out rc))
                return 0x06; // Legacy Hybrid (0x02) + Discrete (0x04)
            return 0;
        }

        public static bool SetGraphicsMode(int mode, out string detail)
        {
            detail = "Admin Required";
            if (!IsUserAdmin()) return false;
            byte reqBit = mode == 0 ? (byte)0x02 : mode == 1 ? (byte)0x04 : mode == 2 ? (byte)0x08 : mode == 3 ? (byte)0x01 : (byte)0;
            if (reqBit == 0) { detail = "Invalid MUX mode"; return false; }
            byte mask = GetGraphicsSupportedMask();
            if (mask != 0 && (mask & reqBit) == 0) { detail = string.Format("Mode {0} unsupported (mask=0x{1:X2})", mode, mask); return false; }
            byte[] d; uint rc;
            bool ok = Invoke(2, 0x52, new byte[] { (byte)mode, 0, 0, 0 }, 4, 4, out d, out rc);
            LastReturnCode = rc;
            HardwareProbe.InvalidateSlowCaches();
            detail = ok ? ("0x52 write OK (rc=0, reboot required)") : ("0x52 write failed (rc=" + rc + ")");
            return ok;
        }

        public static string ProbeMuxReadOnly()
        {
            if (!IsUserAdmin()) return "Admin Required";
            int raw = GetGraphicsModeRaw();
            byte mask = GetGraphicsSupportedMask();
            var modes = new List<string>();
            if ((mask & 0x02) != 0) modes.Add("Hybrid");
            if ((mask & 0x04) != 0) modes.Add("Discrete");
            if ((mask & 0x08) != 0) modes.Add("Optimus");
            if ((mask & 0x01) != 0) modes.Add("UMA");
            return string.Format("Mode={0} ({1}) | Mask=0x{2:X2} [{3}]", raw, GetGraphicsModeName(), mask, modes.Count > 0 ? string.Join(",", modes) : "None");
        }

        public static string GetGraphicsModeName()
        {
            int m = GetGraphicsModeRaw();
            if (m < 0) return "Unknown";
            return m == 0 ? "Hybrid (iGPU+dGPU)" : m == 1 ? "Discrete (MUX)" : m == 2 ? "Optimus/DDS" : m == 3 ? "UMA (iGPU Only)" : ("Mode #" + m);
        }

        public static void GetBacklightState(out bool supported, out bool on, out string label)
        {
            supported = false; on = false; label = "N/A";
            byte[] d1, d4; uint rc1, rc4;
            if (Invoke(0x20009, 0x01, new byte[4], 4, 128, out d1, out rc1) && d1 != null && d1.Length >= 1 && d1[0] > 0)
            {
                supported = true;
                if (Invoke(0x20009, 0x04, new byte[4], 4, 128, out d4, out rc4) && d4 != null && d4.Length >= 1)
                {
                    on = (d4[0] & 0x80) != 0;
                    int lv = d4[0] & 0x7F;
                    label = on ? string.Format("ON ({0}%)", lv) : "OFF";
                    return;
                }
                label = "Supported (Type " + d1[0] + ")";
            }
        }

        public static string GetBacklightStatusText()
        {
            bool sup, on; string lbl;
            GetBacklightState(out sup, out on, out lbl);
            return lbl;
        }

        public static bool SetKeyboardBacklight(bool on)
        {
            bool sup, curOn; string _;
            GetBacklightState(out sup, out curOn, out _);
            if (!sup) return false;
            int lv = 100;
            byte[] d4; uint rc4;
            if (Invoke(0x20009, 0x04, new byte[4], 4, 128, out d4, out rc4) && d4 != null && d4.Length >= 1)
            {
                int curLv = d4[0] & 0x7F;
                if (curLv >= 10 && curLv <= 100) lv = curLv;
            }
            byte payload = (byte)((on ? 0x80 : 0x00) | (lv & 0x7F));
            byte[] d5; uint rc5;
            bool ok = Invoke(0x20009, 0x05, new byte[] { payload, 0, 0, 0 }, 4, 4, out d5, out rc5);
            LastReturnCode = rc5;
            return ok;
        }

        public static bool ToggleKeyboardBacklight(out bool supported, out bool nowOn)
        {
            string _;
            GetBacklightState(out supported, out nowOn, out _);
            if (!supported) return false;
            bool target = !nowOn;
            if (SetKeyboardBacklight(target)) { nowOn = target; return true; }
            return false;
        }
    }

    static class HardwareProbe
    {
        static string _rtxId, _rpId, _nvHdaId, _battDevPath, _amdDispSub, _intelDispSub, _wifiNicSub;
        static string _sysModel, _sysManufacturer, _boardId, _cpuModel, _gpuShortName, _wifiShortName;
        static bool _nvidiaProbed = false, _identityProbed = false, _rtxPresent = true, _isNvidiaGpu = false, _isHpSystem = false, _fanBoundsProbed = false, _fanCapProbed = false;
        static bool _omenHubInstalled = false, _omenHubProbed = false;
        static string _cachedMux, _cachedKbd, _cachedLegacyDrivers;
        static bool _cachedKbdSup, _cachedKbdOn;
        static int _cachedBrightness = -1, _cachedFanCount = -1, _minFanUnit = 20, _maxFanUnit = 62;
        static DateTime _lastSlowCheck = DateTime.MinValue;
        static DateTime _lastDeviceScan = DateTime.MinValue;
        static List<DevicePowerEntry> _cachedAwakeDevices = new List<DevicePowerEntry>();
        static readonly Dictionary<int, double> _prevProcCpu = new Dictionary<int, double>();
        static readonly Dictionary<int, ulong> _prevProcIo = new Dictionary<int, ulong>();
        static DateTime _prevProcTime = DateTime.MinValue;
        static long _prevNetBytesRx = -1, _prevNetBytesTx = -1;
        static DateTime _prevNetTime = DateTime.MinValue;

        public static readonly BatteryStaticHealth BattHealth = new BatteryStaticHealth();
        static bool _staticBattRead = false;

        public static string FindClassSubkey(ref string cache, string classGuidPath, string descMatch)
        {
            if (cache != null) return cache.Length > 0 ? cache : null;
            try
            {
                using (var rk = Registry.LocalMachine.OpenSubKey(classGuidPath))
                    if (rk != null)
                        foreach (string sub in rk.GetSubKeyNames())
                        {
                            if (sub.Length < 4 || !char.IsDigit(sub[0])) continue;
                            using (var sk = rk.OpenSubKey(sub))
                            {
                                string d = sk != null ? Convert.ToString(sk.GetValue("DriverDesc")) : "";
                                if (d.IndexOf(descMatch, StringComparison.OrdinalIgnoreCase) >= 0)
                                { cache = classGuidPath + "\\" + sub; return cache; }
                            }
                        }
            }
            catch { }
            cache = "";
            return null;
        }

        public static string GetAmdDispKey() { return FindClassSubkey(ref _amdDispSub, @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}", "AMD"); }
        public static string GetIntelDispKey() { return FindClassSubkey(ref _intelDispSub, @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}", "Intel"); }

        public static string GetWifiNicKey()
        {
            if (_wifiNicSub != null) return _wifiNicSub;
            try
            {
                using (var rk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}"))
                    if (rk != null)
                        foreach (string sub in rk.GetSubKeyNames())
                        {
                            if (sub.Length < 4 || !char.IsDigit(sub[0])) continue;
                            using (var sk = rk.OpenSubKey(sub))
                            {
                                string d = sk != null ? Convert.ToString(sk.GetValue("DriverDesc")) : "";
                                if (string.IsNullOrEmpty(d) || d.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("WAN", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                if (d.IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("Wireless", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("802.11", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    _wifiNicSub = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\" + sub;
                                    _wifiShortName = ShortenWifiName(d);
                                    return _wifiNicSub;
                                }
                            }
                        }
            }
            catch { }
            return null;
        }

        static string ShortenWifiName(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return "Wi-Fi";
            if (desc.IndexOf("MT7922", StringComparison.OrdinalIgnoreCase) >= 0) return "MT7922 Wi-Fi";
            if (desc.IndexOf("MT7921", StringComparison.OrdinalIgnoreCase) >= 0) return "MT7921 Wi-Fi";
            if (desc.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int ax = desc.IndexOf("AX", StringComparison.OrdinalIgnoreCase);
                if (ax >= 0 && ax + 5 <= desc.Length) return "Intel " + desc.Substring(ax, Math.Min(6, desc.Length - ax)).Trim();
                int be = desc.IndexOf("BE", StringComparison.OrdinalIgnoreCase);
                if (be >= 0 && be + 5 <= desc.Length) return "Intel " + desc.Substring(be, Math.Min(6, desc.Length - be)).Trim();
                return "Intel Wi-Fi";
            }
            if (desc.IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0) return "Realtek Wi-Fi";
            return desc.Length > 18 ? desc.Substring(0, 18) : desc;
        }

        static void EnsureSystemIdentity()
        {
            if (_identityProbed) return;
            _identityProbed = true;
            _sysModel = "Windows Laptop"; _sysManufacturer = ""; _boardId = ""; _cpuModel = ""; _isHpSystem = false;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                {
                    if (k != null)
                    {
                        _sysManufacturer = (Convert.ToString(k.GetValue("SystemManufacturer")) ?? "").Trim();
                        string pm = (Convert.ToString(k.GetValue("SystemProductName")) ?? "").Trim();
                        if (!string.IsNullOrEmpty(pm))
                            _sysModel = pm.Replace("OMEN by HP Gaming Laptop ", "OMEN ").Replace("Victus by HP Gaming Laptop ", "Victus ").Trim();
                        _boardId = (Convert.ToString(k.GetValue("BaseBoardProduct")) ?? "").Trim();
                    }
                }
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null) _cpuModel = (Convert.ToString(k.GetValue("ProcessorNameString")) ?? "").Trim();
                }
            }
            catch { }
            _isHpSystem = _sysManufacturer.IndexOf("HP", StringComparison.OrdinalIgnoreCase) >= 0
                       || _sysManufacturer.IndexOf("Hewlett", StringComparison.OrdinalIgnoreCase) >= 0;

            if (string.IsNullOrEmpty(_sysManufacturer) || _sysModel == "Windows Laptop")
            {
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                        foreach (ManagementObject o in s.Get()) using (o)
                        {
                            if (string.IsNullOrEmpty(_sysManufacturer))
                                _sysManufacturer = (Convert.ToString(o["Manufacturer"]) ?? "").Trim();
                            _isHpSystem = _sysManufacturer.IndexOf("HP", StringComparison.OrdinalIgnoreCase) >= 0 || _sysManufacturer.IndexOf("Hewlett", StringComparison.OrdinalIgnoreCase) >= 0;
                            string m = Convert.ToString(o["Model"]);
                            if (!string.IsNullOrEmpty(m) && _sysModel == "Windows Laptop")
                                _sysModel = m.Replace("OMEN by HP Gaming Laptop ", "OMEN ").Replace("Victus by HP Gaming Laptop ", "Victus ").Trim();
                            break;
                        }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(_boardId))
            {
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Product FROM Win32_BaseBoard"))
                        foreach (ManagementObject o in s.Get()) using (o) { _boardId = (Convert.ToString(o["Product"]) ?? "").Trim(); break; }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(_cpuModel))
            {
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                        foreach (ManagementObject o in s.Get()) using (o) { _cpuModel = (Convert.ToString(o["Name"]) ?? "").Trim(); break; }
                }
                catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
            }
        }

        public static bool IsOmenHubInstalled()
        {
            if (_omenHubProbed) return _omenHubInstalled;
            _omenHubProbed = true;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\HPOmenCap"))
                    if (k != null) { _omenHubInstalled = true; return true; }
            }
            catch { }
            foreach (string pn in new[] { "OmenCommandCenterBackground", "OmenCap", "HPOmenCap", "OverlayHelper" })
            {
                var ps = Process.GetProcessesByName(pn);
                bool any = ps.Length > 0;
                foreach (var p in ps) p.Dispose();
                if (any) { _omenHubInstalled = true; return true; }
            }
            return _omenHubInstalled;
        }

        public static bool IsUsbDeviceRemovable(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return false;
            uint dn;
            if (NativeWin32.CM_Locate_DevNodeW(out dn, instanceId, 0) != 0) return false;
            var pk = new NativeWin32.DEVPROPKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 17 };
            byte[] buf = new byte[64]; uint sz = 64, pt;
            if (NativeWin32.CM_Get_DevNode_PropertyW(dn, ref pk, out pt, buf, ref sz, 0) == 0 && sz >= 4)
                return (BitConverter.ToUInt32(buf, 0) & 0x04) != 0; // CM_DEVCAP_REMOVABLE
            return false;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlInit_v2();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlShutdown();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetPowerUsage(IntPtr device, out uint powerMw);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetPerformanceState(IntPtr device, out int pState);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetGraphicsRunningProcesses_v3(IntPtr device, ref uint infoCount, [Out] NativeWin32.NvmlProcessInfoV2[] infos);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_nvmlDeviceGetComputeRunningProcesses_v3(IntPtr device, ref uint infoCount, [Out] NativeWin32.NvmlProcessInfoV2[] infos);

        static string GetDevNodeParent(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            uint dn, pdn;
            if (NativeWin32.CM_Locate_DevNodeW(out dn, instanceId, 0) != 0) return null;
            if (NativeWin32.CM_Get_Parent(out pdn, dn, 0) != 0) return null;
            var sb = new StringBuilder(512);
            return NativeWin32.CM_Get_Device_IDW(pdn, sb, 512, 0) == 0 ? sb.ToString() : null;
        }

        static void EnsureNvidiaBusTree()
        {
            if (_nvidiaProbed) return;
            _nvidiaProbed = true;
            _gpuShortName = "dGPU";
            _isNvidiaGpu = false;
            try
            {
                var nvEntries = new List<KeyValuePair<string, string>>();
                var otherDisplay = new List<KeyValuePair<string, string>>();
                using (var pciKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI"))
                {
                    if (pciKey != null)
                        foreach (string devName in pciKey.GetSubKeyNames())
                        {
                            bool isNv = devName.StartsWith("VEN_10DE", StringComparison.OrdinalIgnoreCase);
                            bool isAmd = devName.StartsWith("VEN_1002", StringComparison.OrdinalIgnoreCase);
                            bool isIntel = devName.StartsWith("VEN_8086", StringComparison.OrdinalIgnoreCase);
                            if (!isNv && !isAmd && !isIntel) continue;
                            using (var devKey = pciKey.OpenSubKey(devName))
                                if (devKey != null)
                                    foreach (string inst in devKey.GetSubKeyNames())
                                    {
                                        string full = @"PCI\" + devName + "\\" + inst;
                                        uint dn;
                                        if (NativeWin32.CM_Locate_DevNodeW(out dn, full, 0) != 0) continue;
                                        using (var ik = devKey.OpenSubKey(inst))
                                        {
                                            string cls = ik != null ? (Convert.ToString(ik.GetValue("Class")) ?? "") : "";
                                            string cguid = ik != null ? (Convert.ToString(ik.GetValue("ClassGUID")) ?? "") : "";
                                            string desc = ik != null ? (Convert.ToString(ik.GetValue("DeviceDesc")) ?? "") : "";
                                            int sc = desc.IndexOf(';'); if (sc >= 0 && sc + 1 < desc.Length) desc = desc.Substring(sc + 1);
                                            bool isDisplay = cls.Equals("Display", StringComparison.OrdinalIgnoreCase) || cguid.Equals("{4d36e968-e325-11ce-bfc1-08002be10318}", StringComparison.OrdinalIgnoreCase) || (isNv && desc.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 && desc.IndexOf("Audio", StringComparison.OrdinalIgnoreCase) < 0);
                                            if (!isDisplay)
                                            {
                                                if (isNv) nvEntries.Add(new KeyValuePair<string, string>(full, desc));
                                                continue;
                                            }
                                            if (isNv && _rtxId == null)
                                            {
                                                _rtxId = full;
                                                _rpId = GetDevNodeParent(full);
                                                _isNvidiaGpu = true;
                                                int rtxIdx = desc.IndexOf("RTX ", StringComparison.OrdinalIgnoreCase);
                                                if (rtxIdx < 0) rtxIdx = desc.IndexOf("GTX ", StringComparison.OrdinalIgnoreCase);
                                                if (rtxIdx >= 0) _gpuShortName = desc.Substring(rtxIdx).Replace(" Laptop GPU", "").Trim();
                                                else _gpuShortName = string.IsNullOrEmpty(desc) ? "NVIDIA dGPU" : desc;
                                            }
                                            else if (!isNv)
                                            {
                                                otherDisplay.Add(new KeyValuePair<string, string>(full, desc));
                                            }
                                        }
                                    }
                        }
                }
                if (_rtxId == null && otherDisplay.Count > 0)
                {
                    foreach (var kv in otherDisplay)
                    {
                        string d = kv.Value ?? "";
                        bool explicitDiscrete = d.IndexOf("Radeon RX", StringComparison.OrdinalIgnoreCase) >= 0
                                             || d.IndexOf("Radeon Pro", StringComparison.OrdinalIgnoreCase) >= 0
                                             || d.IndexOf("FirePro", StringComparison.OrdinalIgnoreCase) >= 0
                                             || d.IndexOf("Arc ", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool obviouslyIntegrated = d.IndexOf("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) >= 0
                                                || d.IndexOf("Radeon 780M", StringComparison.OrdinalIgnoreCase) >= 0
                                                || d.IndexOf("Radeon 680M", StringComparison.OrdinalIgnoreCase) >= 0
                                                || d.IndexOf("UHD Graphics", StringComparison.OrdinalIgnoreCase) >= 0
                                                || d.IndexOf("Iris", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (explicitDiscrete || (otherDisplay.Count >= 2 && !obviouslyIntegrated))
                        {
                            _rtxId = kv.Key;
                            _rpId = GetDevNodeParent(kv.Key);
                            _isNvidiaGpu = false;
                            _gpuShortName = d.Replace("AMD ", "").Replace("Intel(R) ", "").Replace(" Graphics", "").Trim();
                            if (string.IsNullOrEmpty(_gpuShortName)) _gpuShortName = "dGPU";
                            break;
                        }
                    }
                }
                _rtxPresent = !string.IsNullOrEmpty(_rtxId);
                foreach (var kv in nvEntries)
                {
                    string par = GetDevNodeParent(kv.Key);
                    if (_nvHdaId == null && ((_rpId != null && string.Equals(par, _rpId, StringComparison.OrdinalIgnoreCase)) || kv.Value.IndexOf("Audio", StringComparison.OrdinalIgnoreCase) >= 0))
                        _nvHdaId = kv.Key;
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static string GetDevDState(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return "Unknown";
            uint dn;
            if (NativeWin32.CM_Locate_DevNodeW(out dn, instanceId, 0) != 0) return "Unknown";
            var pk = new NativeWin32.DEVPROPKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 32 };
            byte[] buf = new byte[128]; uint sz = 128, pt;
            if (NativeWin32.CM_Get_DevNode_PropertyW(dn, ref pk, out pt, buf, ref sz, 0) == 0 && sz >= 8)
            {
                int st = BitConverter.ToInt32(buf, 4);
                return st == 1 ? "D0" : st == 2 ? "D1" : st == 3 ? "D2" : st == 4 ? "D3" : ("D?" + st);
            }
            return "Unknown";
        }

        static void EnsureBattPath()
        {
            if (_battDevPath != null) return;
            try
            {
                Guid g = new Guid("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
                IntPtr h = NativeWin32.SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
                if (h != new IntPtr(-1))
                {
                    try
                    {
                        var did = new NativeWin32.SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf(typeof(NativeWin32.SP_DEVICE_INTERFACE_DATA)) };
                        if (NativeWin32.SetupDiEnumDeviceInterfaces(h, IntPtr.Zero, ref g, 0, ref did))
                        {
                            uint req = 0; NativeWin32.SetupDiGetDeviceInterfaceDetailW(h, ref did, IntPtr.Zero, 0, out req, IntPtr.Zero);
                            IntPtr b = Marshal.AllocHGlobal((int)req);
                            try
                            {
                                Marshal.WriteInt32(b, IntPtr.Size == 8 ? 8 : 6);
                                if (NativeWin32.SetupDiGetDeviceInterfaceDetailW(h, ref did, b, req, out req, IntPtr.Zero))
                                    _battDevPath = Marshal.PtrToStringUni(new IntPtr(b.ToInt64() + 4));
                            }
                            finally { Marshal.FreeHGlobal(b); }
                        }
                    }
                    finally { NativeWin32.SetupDiDestroyDeviceInfoList(h); }
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        static void ReadBatteryIoctl(out uint voltMv, out int rateMw, out uint capMwh)
        {
            voltMv = 0; rateMw = 0; capMwh = 0;
            try
            {
                EnsureBattPath();
                if (string.IsNullOrEmpty(_battDevPath)) return;
                using (var fh = NativeWin32.CreateFileW(_battDevPath, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (fh.IsInvalid) return;
                    byte[] tIn = new byte[4], tOut = new byte[4]; int ret;
                    if (!NativeWin32.DeviceIoControl(fh, 0x294040, tIn, 4, tOut, 4, out ret, IntPtr.Zero)) return;
                    uint tag = BitConverter.ToUInt32(tOut, 0);

                    if (!_staticBattRead)
                    {
                        byte[] qi = new byte[12]; BitConverter.GetBytes(tag).CopyTo(qi, 0); BitConverter.GetBytes(0u).CopyTo(qi, 4);
                        byte[] bi = new byte[36];
                        if (NativeWin32.DeviceIoControl(fh, 0x294044, qi, 12, bi, bi.Length, out ret, IntPtr.Zero) && ret >= 36)
                        {
                            BattHealth.Chemistry = Encoding.ASCII.GetString(bi, 8, 4).Trim('\0');
                            BattHealth.DesignMWh = BitConverter.ToUInt32(bi, 12);
                            BattHealth.FullMWh = BitConverter.ToUInt32(bi, 16);
                            BattHealth.CycleCount = BitConverter.ToUInt32(bi, 32);
                        }
                        byte[] sb = new byte[256];
                        BitConverter.GetBytes(6u).CopyTo(qi, 4);
                        if (NativeWin32.DeviceIoControl(fh, 0x294044, qi, 12, sb, 256, out ret, IntPtr.Zero) && ret > 1)
                            BattHealth.DeviceName = Encoding.Unicode.GetString(sb, 0, ret).TrimEnd('\0');
                        _staticBattRead = true;
                    }

                    byte[] wIn = new byte[20]; BitConverter.GetBytes(tag).CopyTo(wIn, 0);
                    byte[] sOut = new byte[16];
                    if (NativeWin32.DeviceIoControl(fh, 0x29404C, wIn, 20, sOut, 16, out ret, IntPtr.Zero))
                    { capMwh = BitConverter.ToUInt32(sOut, 4); voltMv = BitConverter.ToUInt32(sOut, 8); rateMw = BitConverter.ToInt32(sOut, 12); }
                }
            }
            catch { _battDevPath = null; }
        }

        static int ReadNvmeTempSafe()
        {
            int maxT = -1;
            for (int drv = 0; drv < 2; drv++)
            {
                try
                {
                    using (var h = NativeWin32.CreateFileW(@"\\.\PhysicalDrive" + drv, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        byte[] inB = new byte[12]; BitConverter.GetBytes(51).CopyTo(inB, 0);
                        byte[] outB = new byte[256]; int ret;
                        if (NativeWin32.DeviceIoControl(h, 0x002D1400, inB, 12, outB, outB.Length, out ret, IntPtr.Zero) && ret >= 32)
                        { short t0 = BitConverter.ToInt16(outB, 26); if (t0 > maxT && t0 < 120) maxT = t0; }
                    }
                }
                catch { }
            }
            return maxT;
        }

        static int ReadThermalZoneFallbackC()
        {
            try
            {
                int best = -1;
                using (var s = new ManagementObjectSearcher(@"root\cimv2", "SELECT HighPrecisionTemperature, Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
                    foreach (ManagementObject o in s.Get()) using (o)
                    {
                        int hp = 0;
                        try { hp = Convert.ToInt32(o["HighPrecisionTemperature"]); } catch { }
                        double c = hp >= 2000 ? (hp / 10.0 - 273.15) : (Convert.ToInt32(o["Temperature"]) - 273.15);
                        int ci = (int)Math.Round(c);
                        if (ci >= 15 && ci <= 110 && ci > best) best = ci;
                    }
                return best;
            }
            catch { return -1; }
        }

        public static List<DevicePowerEntry> ScanAwakeHardwareDevices()
        {
            var list = new List<DevicePowerEntry>();
            try
            {
                foreach (string cls in new[] { "USB", "PCI", "HDAUDIO" })
                {
                    using (var rk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + cls))
                    {
                        if (rk == null) continue;
                        foreach (string sub in rk.GetSubKeyNames())
                        {
                            if (cls == "USB" && !sub.StartsWith("VID_", StringComparison.OrdinalIgnoreCase) && !sub.StartsWith("ROOT_HUB", StringComparison.OrdinalIgnoreCase)) continue;
                            using (var dk = rk.OpenSubKey(sub))
                            {
                                if (dk == null) continue;
                                foreach (string inst in dk.GetSubKeyNames())
                                {
                                    string full = cls + "\\" + sub + "\\" + inst;
                                    string ds = GetDevDState(full);
                                    if (ds != "D0") continue;
                                    using (var ik = dk.OpenSubKey(inst))
                                    {
                                        string desc = ik != null ? Convert.ToString(ik.GetValue("DeviceDesc")) : sub;
                                        if (desc == null) desc = sub;
                                        int sc = desc.IndexOf(';'); if (sc >= 0 && sc + 1 < desc.Length) desc = desc.Substring(sc + 1);
                                        if (desc.Contains("host CPU bridge") || desc.Contains("ISA bridge") || desc.Contains("GPIO") || desc.Contains("Provisioning")) continue;
                                        string shortId = sub;
                                        int am = shortId.IndexOf("&SUBSYS", StringComparison.OrdinalIgnoreCase);
                                        if (am > 0) shortId = shortId.Substring(0, am);
                                        bool sus = (cls == "USB" && IsUsbDeviceRemovable(full))
                                                   || (!string.IsNullOrEmpty(_rpId) && full.Equals(_rpId, StringComparison.OrdinalIgnoreCase))
                                                   || (!string.IsNullOrEmpty(_nvHdaId) && full.Equals(_nvHdaId, StringComparison.OrdinalIgnoreCase))
                                                   || (!string.IsNullOrEmpty(_rtxId) && full.Equals(_rtxId, StringComparison.OrdinalIgnoreCase));
                                        list.Add(new DevicePowerEntry { Bus = cls, Name = desc + " (" + shortId + ")", InstanceId = full, DState = ds, SuspiciousWake = sus });
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return list;
        }

        static void QueryNvmlOnlyBecauseAlreadyD0(TelemetrySnapshot s)
        {
            const string nvmlPath = @"C:\Windows\System32\nvml.dll";
            if (!File.Exists(nvmlPath)) return;
            IntPtr h = NativeWin32.LoadLibraryW(nvmlPath);
            if (h == IntPtr.Zero) return;
            bool inited = false;
            try
            {
                IntPtr pInit = NativeWin32.GetProcAddress(h, "nvmlInit_v2"), pDev = NativeWin32.GetProcAddress(h, "nvmlDeviceGetHandleByIndex_v2");
                IntPtr pTmp = NativeWin32.GetProcAddress(h, "nvmlDeviceGetTemperature"), pPwr = NativeWin32.GetProcAddress(h, "nvmlDeviceGetPowerUsage");
                IntPtr pPst = NativeWin32.GetProcAddress(h, "nvmlDeviceGetPerformanceState"), pGfx = NativeWin32.GetProcAddress(h, "nvmlDeviceGetGraphicsRunningProcesses_v3");
                IntPtr pCmp = NativeWin32.GetProcAddress(h, "nvmlDeviceGetComputeRunningProcesses_v3");
                if (pInit == IntPtr.Zero || pDev == IntPtr.Zero) return;
                if (((D_nvmlInit_v2)Marshal.GetDelegateForFunctionPointer(pInit, typeof(D_nvmlInit_v2)))() != 0) return;
                inited = true;
                IntPtr gpu;
                if (((D_nvmlDeviceGetHandleByIndex_v2)Marshal.GetDelegateForFunctionPointer(pDev, typeof(D_nvmlDeviceGetHandleByIndex_v2)))(0, out gpu) != 0 || gpu == IntPtr.Zero) return;
                uint tmp; if (pTmp != IntPtr.Zero && ((D_nvmlDeviceGetTemperature)Marshal.GetDelegateForFunctionPointer(pTmp, typeof(D_nvmlDeviceGetTemperature)))(gpu, 0, out tmp) == 0) s.RtxTempC = (int)tmp;
                uint mw; if (pPwr != IntPtr.Zero && ((D_nvmlDeviceGetPowerUsage)Marshal.GetDelegateForFunctionPointer(pPwr, typeof(D_nvmlDeviceGetPowerUsage)))(gpu, out mw) == 0 && mw > 0 && mw <= 250000) s.RtxPowerW = mw / 1000.0;
                int pst; if (pPst != IntPtr.Zero && ((D_nvmlDeviceGetPerformanceState)Marshal.GetDelegateForFunctionPointer(pPst, typeof(D_nvmlDeviceGetPerformanceState)))(gpu, out pst) == 0) s.RtxPState = pst;
                var holders = new SortedDictionary<uint, string>();
                if (pGfx != IntPtr.Zero) { uint cnt = 16; var arr = new NativeWin32.NvmlProcessInfoV2[16]; if (((D_nvmlDeviceGetGraphicsRunningProcesses_v3)Marshal.GetDelegateForFunctionPointer(pGfx, typeof(D_nvmlDeviceGetGraphicsRunningProcesses_v3)))(gpu, ref cnt, arr) == 0) for (int i = 0; i < cnt && i < arr.Length; i++) { int pid = (int)arr[i].pid; holders[arr[i].pid] = SafeProcName(pid); if (!s.RtxHolderPids.Contains(pid)) s.RtxHolderPids.Add(pid); } }
                if (pCmp != IntPtr.Zero) { uint cnt = 16; var arr = new NativeWin32.NvmlProcessInfoV2[16]; if (((D_nvmlDeviceGetComputeRunningProcesses_v3)Marshal.GetDelegateForFunctionPointer(pCmp, typeof(D_nvmlDeviceGetComputeRunningProcesses_v3)))(gpu, ref cnt, arr) == 0) for (int i = 0; i < cnt && i < arr.Length; i++) { int pid = (int)arr[i].pid; holders[arr[i].pid] = SafeProcName(pid); if (!s.RtxHolderPids.Contains(pid)) s.RtxHolderPids.Add(pid); } }
                var list = new List<string>(); foreach (var kv in holders) list.Add(kv.Value + " (#" + kv.Key + ")");
                s.RtxHolders = list.Count > 0 ? string.Join(", ", list) : "D0 Idle / Background";
            }
            catch { }
            finally { if (inited) try { IntPtr ps = NativeWin32.GetProcAddress(h, "nvmlShutdown"); if (ps != IntPtr.Zero) ((D_nvmlShutdown)Marshal.GetDelegateForFunctionPointer(ps, typeof(D_nvmlShutdown)))(); } catch { } NativeWin32.FreeLibrary(h); }
        }

        static string SafeProcName(int pid) { try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; } catch { return "pid"; } }

        static bool IsProtectedProcess(string name, int pid)
        {
            if (pid <= 4) return true;
            string n = name.ToLowerInvariant();
            return n == "idle" || n == "system" || n == "registry" || n == "smss" || n == "csrss" || n == "wininit" || n == "services" || n == "lsass" || n == "winlogon" || n == "fontdrvhost" || n == "memory compression";
        }

        public static void InvalidateSlowCaches() { _cachedMux = null; _cachedKbd = null; _cachedLegacyDrivers = null; _cachedBrightness = -1; _lastSlowCheck = DateTime.MinValue; }
        public static void UpdateCachedBacklight(bool supported, bool on) { _cachedKbdSup = supported; _cachedKbdOn = on; _cachedKbd = !supported ? "N/A" : (on ? "ON" : "OFF"); }
        public static void InvalidateBrightnessCache(int newPct = -1) { _cachedBrightness = (newPct >= 0 && newPct <= 100) ? newPct : -1; _lastSlowCheck = newPct >= 0 ? DateTime.UtcNow : DateTime.MinValue; }

        public static string DetectLegacyDrivers()
        {
            if (_cachedLegacyDrivers != null) return _cachedLegacyDrivers;
            var found = new List<string>();
            try
            {
                using (var rk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                {
                    if (rk != null)
                    {
                        foreach (string name in rk.GetSubKeyNames())
                        {
                            string n = name.ToLowerInvariant();
                            if (n.Contains("winring0") || n.Contains("librehardwaremonitor") || n.Contains("inpoutx64"))
                            {
                                found.Add(name);
                            }
                        }
                    }
                }
            }
            catch { }
            _cachedLegacyDrivers = found.Count > 0 ? string.Join(", ", found.ToArray()) : "None (Clean Zero-WinRing0)";
            return _cachedLegacyDrivers;
        }

        static string CheckExternalUsbQuick()
        {
            var awake = new List<string>();
            try
            {
                using (var usbKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
                    if (usbKey != null)
                        foreach (string sub in usbKey.GetSubKeyNames())
                        {
                            if (!sub.StartsWith("VID_", StringComparison.OrdinalIgnoreCase)) continue;
                            using (var dk = usbKey.OpenSubKey(sub))
                                if (dk != null)
                                    foreach (string inst in dk.GetSubKeyNames())
                                    {
                                        string full = @"USB\" + sub + "\\" + inst;
                                        if (GetDevDState(full) == "D0" && IsUsbDeviceRemovable(full))
                                            using (var ik = dk.OpenSubKey(inst))
                                            {
                                                string desc = ik != null ? Convert.ToString(ik.GetValue("DeviceDesc")) : sub;
                                                int sc = desc.IndexOf(';'); if (sc >= 0 && sc + 1 < desc.Length) desc = desc.Substring(sc + 1);
                                                if (!string.IsNullOrEmpty(desc) && !awake.Contains(desc)) awake.Add(desc);
                                            }
                                    }
                        }
            }
            catch { }
            return awake.Count > 0 ? string.Join(", ", awake) : "";
        }

        public static TelemetrySnapshot Collect(PdhSampler pdh, AmdAdlSampler adl, ProcSortMode sortMode, bool waitPdh = false, bool includeProcs = true, int maxProcs = 14, bool fullDeviceScan = false, bool collectProcIo = true)
        {
            EnsureSystemIdentity();
            EnsureNvidiaBusTree();

            var s = new TelemetrySnapshot();
            s.IsLightweightTraySample = false;
            s.IsAdmin = HpWmiBios.IsUserAdmin();
            s.SystemModel = _sysModel; s.BoardId = _boardId; s.CpuModel = _cpuModel;
            s.IsHpSystem = _isHpSystem;
            s.HasHpGamingWmi = HpWmiBios.HasGamingWmiSchema();
            s.OmenKeySupported = OmenKeyWatcher.HasEventSchema();
            s.OmenHubInstalled = IsOmenHubInstalled();
            s.GpuShortName = _gpuShortName ?? "dGPU"; s.RtxPresent = _rtxPresent; s.IsNvidiaGpu = _isNvidiaGpu;
            s.IsAmdApu = (_cpuModel ?? "").IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0;
            s.IsIntelCpu = (_cpuModel ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
            s.EcoQoSSupported = Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 19041;

            NativeWin32.SYSTEM_BATTERY_STATE sbs;
            bool battPresentFlag = false;
            if (NativeWin32.CallNtPowerInformation(5, IntPtr.Zero, 0, out sbs, Marshal.SizeOf(typeof(NativeWin32.SYSTEM_BATTERY_STATE))) == 0)
            {
                battPresentFlag = sbs.BatteryPresent;
                s.AcOnLine = sbs.AcOnLine; s.Charging = sbs.Charging; s.Discharging = sbs.Discharging;
                s.RemMWh = sbs.RemainingCapacity; s.FullMWh = sbs.MaxCapacity;
                s.BattPct = sbs.MaxCapacity > 0 ? (100.0 * sbs.RemainingCapacity / sbs.MaxCapacity) : 0;
                s.BattWatts = sbs.Rate / 1000.0; s.EtaSeconds = sbs.EstimatedTime;
            }
            uint ioVolt, ioCap; int ioRate;
            ReadBatteryIoctl(out ioVolt, out ioRate, out ioCap);
            if (ioVolt > 0) s.VoltageMv = ioVolt;
            if (ioRate != 0) s.BattWatts = ioRate / 1000.0;
            s.DesignMWh = BattHealth.DesignMWh;
            if (s.FullMWh > 0)
            {
                BattHealth.FullMWh = s.FullMWh;
                s.BattPct = Math.Min(100.0, 100.0 * s.RemMWh / s.FullMWh);
            }
            else if (BattHealth.FullMWh > 0)
            {
                s.FullMWh = BattHealth.FullMWh;
                s.BattPct = Math.Min(100.0, 100.0 * s.RemMWh / s.FullMWh);
            }
            s.BatteryPresent = battPresentFlag || s.FullMWh > 0 || s.DesignMWh > 0;

            pdh.Sample(s, waitPdh);
            s.EnergyMeterSupported = !double.IsNaN(s.CpuPkgW);
            adl.Sample(s);
            if (s.IGpuW < 0 && !double.IsNaN(s.IntelIGpuW)) s.IGpuW = (int)Math.Round(s.IntelIGpuW);
            if (s.CpuTempC <= 0)
            {
                int tz = ReadThermalZoneFallbackC();
                if (tz > 0) s.CpuTempC = tz;
            }
            s.NvmeTempC = ReadNvmeTempSafe();

            uint tMin, tMax, tCur;
            if (NativeWin32.NtQueryTimerResolution(out tMin, out tMax, out tCur) == 0) s.TimerResMs = tCur / 10000.0;

            try
            {
                long rx = 0, tx = 0;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || ni.Name.IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) >= 0 || ni.Name.IndexOf("WLAN", StringComparison.OrdinalIgnoreCase) >= 0))
                    { var st = ni.GetIPv4Statistics(); rx += st.BytesReceived; tx += st.BytesSent; }
                }
                var now = DateTime.UtcNow;
                if (_prevNetBytesRx >= 0 && (now - _prevNetTime).TotalSeconds >= 0.2)
                {
                    double dt = (now - _prevNetTime).TotalSeconds;
                    s.NetRxKBs = Math.Max(0, (rx - _prevNetBytesRx) / dt / 1024.0);
                    s.NetTxKBs = Math.Max(0, (tx - _prevNetBytesTx) / dt / 1024.0);
                }
                _prevNetBytesRx = rx; _prevNetBytesTx = tx; _prevNetTime = now;
            }
            catch { }

            var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
            if (NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm)) { s.Width = dm.dmPelsWidth; s.Height = dm.dmPelsHeight; s.RefreshHz = dm.dmDisplayFrequency; }

            var mem = new NativeWin32.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(NativeWin32.MEMORYSTATUSEX)) };
            if (NativeWin32.GlobalMemoryStatusEx(ref mem))
            { s.RamTotalGB = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0); s.RamFreeGB = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0); s.RamUsedGB = s.RamTotalGB - s.RamFreeGB; }

            if (_rtxPresent)
            {
                s.RtxDState = GetDevDState(_rtxId);
                s.RootPortDState = string.IsNullOrEmpty(_rpId) ? "D3" : GetDevDState(_rpId);
                s.NvHdaDState = string.IsNullOrEmpty(_nvHdaId) ? "D3" : GetDevDState(_nvHdaId);
                if (s.RtxDState == "D0" && _isNvidiaGpu) QueryNvmlOnlyBecauseAlreadyD0(s);
            }
            else
            {
                s.RtxDState = "UMA"; s.RootPortDState = "UMA"; s.NvHdaDState = "UMA";
            }

            if (fullDeviceScan && ((DateTime.UtcNow - _lastDeviceScan).TotalSeconds > 6 || _cachedAwakeDevices.Count == 0))
            { _cachedAwakeDevices = ScanAwakeHardwareDevices(); _lastDeviceScan = DateTime.UtcNow; }
            else if (_cachedAwakeDevices.Count == 0 && (DateTime.UtcNow - _lastDeviceScan).TotalSeconds > 18)
            { _cachedAwakeDevices = ScanAwakeHardwareDevices(); _lastDeviceScan = DateTime.UtcNow; }
            s.AwakeDevices = _cachedAwakeDevices;
            s.UsbAwakeDevices = CheckExternalUsbQuick();

            if (_cachedBrightness < 0 || (DateTime.UtcNow - _lastSlowCheck).TotalSeconds > 20)
            {
                try { using (var br = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (ManagementObject o in br.Get()) using (o) { _cachedBrightness = Convert.ToInt32(o["CurrentBrightness"]); break; } } catch { }
                _lastSlowCheck = DateTime.UtcNow;
            }
            s.BrightnessPct = _cachedBrightness;
            s.BrightnessSupported = _cachedBrightness >= 0;

            try { string dispKey = GetAmdDispKey(); s.VariBrightSupported = dispKey != null; if (dispKey != null) using (var k = Registry.LocalMachine.OpenSubKey(dispKey)) if (k != null && k.GetValue("DalABMConfig") != null) s.VariBrightLevel = Convert.ToInt32(k.GetValue("DalABMConfig")); } catch { }
            try
            {
                string intelDisp = GetIntelDispKey();
                if (intelDisp != null)
                    using (var k = Registry.LocalMachine.OpenSubKey(intelDisp))
                        if (k != null && k.GetValue("FeatureTestControl") != null)
                        {
                            int ftc = Convert.ToInt32(k.GetValue("FeatureTestControl"));
                            s.IntelDpstSupported = true;
                            s.IntelDpstOn = (ftc & 0x10) == 0; // Bit 0x10 set disables DPST
                        }
            }
            catch { }
            try
            {
                string wifiKey = GetWifiNicKey();
                s.WifiNicName = _wifiShortName ?? "Wi-Fi";
                if (wifiKey != null)
                    using (var k = Registry.LocalMachine.OpenSubKey(wifiKey))
                        if (k != null)
                        {
                            string lpe = Convert.ToString(k.GetValue("LowPowerEnable")), tx = Convert.ToString(k.GetValue("TxPowerLevel")), uapsd = Convert.ToString(k.GetValue("UAPSDSupport"));
                            s.WifiSupportsVendorPower = !string.IsNullOrEmpty(lpe) || !string.IsNullOrEmpty(tx);
                            if (s.WifiSupportsVendorPower)
                            {
                                s.WifiSaveOn = lpe == "1";
                                s.WifiPowerMode = (lpe == "1" ? "AutoSave" : "Perf/Off") + (tx == "1" ? " | MedTX" : tx == "2" ? " | LowTX" : " | HighTX") + (uapsd == "1" ? " | UAPSD" : "");
                            }
                            else { s.WifiSaveOn = false; s.WifiPowerMode = "Standard (Win PowerCfg)"; }
                        }
            }
            catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")) { object v = k != null ? k.GetValue(@"C:\Windows\explorer.exe") : null; s.ExplorerPinnedIGpu = v != null && v.ToString().Contains("GpuPreference=1"); } } catch { }

            ReadActiveDcSchemeQuick(s);
            if (!s.WifiSupportsVendorPower)
            {
                IntPtr pSch = IntPtr.Zero;
                try
                {
                    if (NativeWin32.PowerGetActiveScheme(IntPtr.Zero, out pSch) == 0 && pSch != IntPtr.Zero)
                    {
                        Guid sch = (Guid)Marshal.PtrToStructure(pSch, typeof(Guid));
                        int wfIdx = ReadDcSetting(sch, "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a", -1);
                        if (wfIdx >= 0)
                        {
                            s.WifiSaveOn = wfIdx >= 2;
                            s.WifiPowerMode = wfIdx >= 2 ? "Win PowerSaver" : (wfIdx == 1 ? "Low Save" : "Max Perf");
                        }
                    }
                }
                catch { }
                finally { if (pSch != IntPtr.Zero) NativeWin32.LocalFree(pSch); }
            }
            if (!s.HasHpGamingWmi)
            {
                HpWmiBios.FanControlSupported = false;
                s.FanControlSupported = false; s.ChargeModeSupported = false;
                s.MuxMode = "N/A"; s.BacklightStatus = "N/A"; s.BacklightSupported = false; s.BacklightOn = false;
            }
            else if (s.IsAdmin)
            {
                if (_cachedFanCount < 0) _cachedFanCount = HpWmiBios.GetFanCount();
                if (!_fanBoundsProbed) { HpWmiBios.ProbeFanTableBounds(out _minFanUnit, out _maxFanUnit); _fanBoundsProbed = true; }
                s.FanCount = _cachedFanCount; s.MinFanSlider = _minFanUnit; s.MaxFanSlider = _maxFanUnit; s.FanScaleIsPercent = HpWmiBios.FanScaleIsPercent;
                bool gotRpm = HpWmiBios.GetFanRpms(s.FanCount, out s.CpuFanRpm, out s.GpuFanRpm);
                s.MaxFan = HpWmiBios.GetMaxFan();
                if (!_fanCapProbed)
                {
                    _fanCapProbed = true;
                    HpWmiBios.FanControlSupported = (s.FanCount > 0 || gotRpm || s.MaxFan >= 0);
                }
                s.FanControlSupported = HpWmiBios.FanControlSupported;
                s.ChargeModeSupported = HpWmiBios.ProbeChargeModeSupported();
                if (_cachedMux == null) _cachedMux = HpWmiBios.GetGraphicsModeName();
                if (_cachedKbd == null) HpWmiBios.GetBacklightState(out _cachedKbdSup, out _cachedKbdOn, out _cachedKbd);
                s.MuxMode = _cachedMux;
                s.BacklightStatus = _cachedKbd; s.BacklightSupported = _cachedKbdSup; s.BacklightOn = _cachedKbdOn;
                s.BiosSkinC = HpWmiBios.GetSensorTemp(0); s.BiosAmbientC = HpWmiBios.GetSensorTemp(1);
                s.BiosPchC = HpWmiBios.GetSensorTemp(2); s.BiosVrmC = HpWmiBios.GetSensorTemp(3);
            }
            else
            {
                s.FanControlSupported = s.HasHpGamingWmi;
                s.ChargeModeSupported = s.HasHpGamingWmi;
                s.MuxMode = "Locked (Admin)"; s.BacklightStatus = "Locked"; s.BacklightSupported = false; s.BacklightOn = false;
            }
            s.LegacyDriversDetected = DetectLegacyDrivers();

            if (includeProcs) CollectProcesses(s, sortMode, maxProcs, collectProcIo || sortMode == ProcSortMode.HighIo);
            return s;
        }

        static readonly Dictionary<int, string> _pidExeCache = new Dictionary<int, string>();

        static string TryGetProcessExeSafe(Process p)
        {
            string cached;
            if (_pidExeCache.TryGetValue(p.Id, out cached))
            {
                try
                {
                    if (!string.IsNullOrEmpty(cached)
                        && string.Equals(Path.GetFileNameWithoutExtension(cached), p.ProcessName, StringComparison.OrdinalIgnoreCase))
                        return cached;
                }
                catch { }
                _pidExeCache.Remove(p.Id);
            }
            try
            {
                string fn = p.MainModule.FileName;
                if (_pidExeCache.Count > 512) _pidExeCache.Clear();
                _pidExeCache[p.Id] = fn;
                return fn;
            }
            catch { return null; }
        }

        static HashSet<string> ReadPinnedIGpuExes()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k == null) return set;
                    foreach (string name in k.GetValueNames())
                    {
                        string val = Convert.ToString(k.GetValue(name)) ?? "";
                        if (val.IndexOf("GpuPreference=1", StringComparison.OrdinalIgnoreCase) >= 0)
                            set.Add(name);
                    }
                }
            }
            catch { }
            return set;
        }

        static void CollectProcesses(TelemetrySnapshot s, ProcSortMode sortMode, int maxProcs, bool collectIo)
        {
            try
            {
                var now = DateTime.UtcNow;
                double dt = _prevProcTime != DateTime.MinValue ? Math.Max(0.2, (now - _prevProcTime).TotalSeconds) : 0;
                int cores = Environment.ProcessorCount;
                var newCpu = new Dictionary<int, double>();
                var newIo = new Dictionary<int, ulong>();
                var list = new List<ProcEntry>();
                var conflicts = new List<string>();
                var pinnedExes = ReadPinnedIGpuExes();
                s.OmenBgRunning = false;

                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.ProcessName.Equals("OmenCommandCenterBackground", StringComparison.OrdinalIgnoreCase)) { s.OmenBgRunning = true; if (!conflicts.Contains("OGH")) conflicts.Add("OGH"); }
                        else if ((p.ProcessName.Equals("OmenCap", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("HPOmenCap", StringComparison.OrdinalIgnoreCase)) && !conflicts.Contains("OmenCap")) { s.OmenBgRunning = true; conflicts.Add("OmenCap"); }
                        else if (p.ProcessName.Equals("OmenLightStudio", StringComparison.OrdinalIgnoreCase) && !conflicts.Contains("LightStudio")) conflicts.Add("LightStudio");

                        double cpu = p.TotalProcessorTime.TotalSeconds;
                        double wsMb = p.WorkingSet64 / (1024.0 * 1024.0);
                        int th = p.Threads.Count;
                        newCpu[p.Id] = cpu;

                        ulong totIo = 0; double ioMBs = 0;
                        if (collectIo)
                        {
                            NativeWin32.IO_COUNTERS ioc;
                            try
                            {
                                if (NativeWin32.GetProcessIoCounters(p.Handle, out ioc))
                                {
                                    totIo = ioc.ReadBytes + ioc.WriteBytes;
                                    newIo[p.Id] = totIo;
                                    ulong prevI;
                                    if (dt > 0 && _prevProcIo.TryGetValue(p.Id, out prevI) && totIo >= prevI)
                                        ioMBs = ((totIo - prevI) / dt / (1024.0 * 1024.0));
                                }
                            }
                            catch { }
                        }

                        double livePct = 0; double prevC;
                        if (dt > 0 && _prevProcCpu.TryGetValue(p.Id, out prevC))
                            livePct = Math.Max(0, ((cpu - prevC) / dt / cores) * 100.0);

                        bool holdsRtx = s.RtxHolderPids.Contains(p.Id);
                        if (holdsRtx || livePct >= 0.03 || ioMBs >= 0.05 || cpu > 1.0 || wsMb > 120)
                        {
                            bool isProt = IsProtectedProcess(p.ProcessName, p.Id);
                            string exePath = isProt ? null : TryGetProcessExeSafe(p);
                            bool pinIGpu = !string.IsNullOrEmpty(exePath) && pinnedExes.Contains(exePath);
                            list.Add(new ProcEntry
                            {
                                Name = p.ProcessName, ExePath = exePath, Pid = p.Id, LiveCpuPct = livePct, CpuSec = cpu,
                                RamMb = wsMb, IoMBs = ioMBs, Threads = th, HoldsRtx = holdsRtx, PinnedIGpu = pinIGpu,
                                Protected = isProt,
                                Throttled = RollbackVault.ModifiedEcoPids.Contains(p.Id)
                            });
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }

                s.ConflictingControllers = string.Join(", ", conflicts.ToArray());
                _prevProcCpu.Clear(); foreach (var kv in newCpu) _prevProcCpu[kv.Key] = kv.Value;
                _prevProcIo.Clear(); foreach (var kv in newIo) _prevProcIo[kv.Key] = kv.Value;
                _prevProcTime = now;

                list.Sort((a, b) =>
                {
                    if (sortMode == ProcSortMode.GpuHolds)
                    {
                        int cg = b.HoldsRtx.CompareTo(a.HoldsRtx); if (cg != 0) return cg;
                        int cp = b.PinnedIGpu.CompareTo(a.PinnedIGpu); if (cp != 0) return cp;
                        int cl = b.LiveCpuPct.CompareTo(a.LiveCpuPct); return cl != 0 ? cl : b.RamMb.CompareTo(a.RamMb);
                    }
                    if (sortMode == ProcSortMode.LiveCpu) { int c = b.LiveCpuPct.CompareTo(a.LiveCpuPct); if (c != 0 && (b.LiveCpuPct > 0.02 || a.LiveCpuPct > 0.02)) return c; return b.RamMb.CompareTo(a.RamMb); }
                    if (sortMode == ProcSortMode.HighRam) return b.RamMb.CompareTo(a.RamMb);
                    if (sortMode == ProcSortMode.HighIo) { int c = b.IoMBs.CompareTo(a.IoMBs); return c != 0 ? c : b.LiveCpuPct.CompareTo(a.LiveCpuPct); }
                    return b.CpuSec.CompareTo(a.CpuSec);
                });

                for (int i = 0; i < Math.Min(maxProcs, list.Count); i++) s.TopProcs.Add(list[i]);
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        static void ReadActiveDcSchemeQuick(TelemetrySnapshot s)
        {
            IntPtr pScheme = IntPtr.Zero;
            try
            {
                if (NativeWin32.PowerGetActiveScheme(IntPtr.Zero, out pScheme) != 0 || pScheme == IntPtr.Zero) return;
                Guid scheme = (Guid)Marshal.PtrToStructure(pScheme, typeof(Guid));
                s.DcCoalescingMs = ReadDcSetting(scheme, "2e601130-5351-4d9d-8e04-252966bad054", "c36f0eb4-2988-4a70-8eee-0884fc2c2433", -1);
                s.DcProcIrMs = ReadDcSetting(scheme, "2e601130-5351-4d9d-8e04-252966bad054", "c42b79aa-aa3a-484b-a98f-2cf32aa90a28", -1);
                int boost = ReadDcSetting(scheme, "54533251-82be-4824-96c1-47b60b740d00", "be337238-0d82-4146-a960-4f3749d470c7", -1);
                s.DcBoostMode = boost == 0 ? "Disabled" : boost == 2 ? "Aggressive" : boost == 4 ? "Efficient" : ("Mode " + boost);
                s.IntelPerfEppDc = ReadDcSetting(scheme, "54533251-82be-4824-96c1-47b60b740d00", "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", -1);
                s.EnergySaverPct = ReadDcSetting(scheme, "de830923-a562-41af-a086-e3a2c6bad2da", "e69653ca-cf7f-4f05-aa73-cb833fa90ad4", -1);
            }
            catch { }
            finally { if (pScheme != IntPtr.Zero) NativeWin32.LocalFree(pScheme); }
        }

        static int ReadDcSetting(Guid scheme, string sub, string set, int defVal)
        {
            try { Guid gs = new Guid(sub), g = new Guid(set); uint v; if (NativeWin32.PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref gs, ref g, out v) == 0) return (int)v; } catch { }
            return defVal;
        }

        static int ReadAcpiThermalFastC(bool allowSlowWmi = true)
        {
            if (HpWmiBios.IsUserAdmin())
            {
                try
                {
                    int best = -1;
                    using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                        foreach (ManagementObject o in s.Get()) using (o)
                        {
                            int ci = (int)Math.Round(Convert.ToInt32(o["CurrentTemperature"]) / 10.0 - 273.15);
                            if (ci >= 15 && ci <= 110 && ci > best) best = ci;
                        }
                    if (best > 0) return best;
                }
                catch { }
            }
            return allowSlowWmi ? ReadThermalZoneFallbackC() : -1;
        }

        static void ReadPdhRaplOneShot(out double pkgW, out double pp1W)
        {
            pkgW = double.NaN; pp1W = double.NaN;
            IntPtr q = IntPtr.Zero;
            try
            {
                if (NativeWin32.PdhOpenQueryW(null, IntPtr.Zero, out q) != 0 || q == IntPtr.Zero) return;
                IntPtr cPkg = IntPtr.Zero, cAlt = IntPtr.Zero, cPp1 = IntPtr.Zero;
                NativeWin32.PdhAddEnglishCounterW(q, @"\Energy Meter(RAPL_Package0_PKG)\Power", IntPtr.Zero, out cPkg);
                NativeWin32.PdhAddEnglishCounterW(q, @"\Energy Meter(EMI_Package)\Power", IntPtr.Zero, out cAlt);
                NativeWin32.PdhAddEnglishCounterW(q, @"\Energy Meter(RAPL_Package0_PP1)\Power", IntPtr.Zero, out cPp1);
                NativeWin32.PdhCollectQueryData(q);
                Thread.Sleep(55);
                NativeWin32.PdhCollectQueryData(q);
                uint t; NativeWin32.PDH_FMT_COUNTERVALUE v;
                if (cPkg != IntPtr.Zero && NativeWin32.PdhGetFormattedCounterValue(cPkg, NativeWin32.PDH_FMT_DOUBLE, out t, out v) == 0)
                    pkgW = v.doubleValue / 1000.0;
                else if (cAlt != IntPtr.Zero && NativeWin32.PdhGetFormattedCounterValue(cAlt, NativeWin32.PDH_FMT_DOUBLE, out t, out v) == 0)
                    pkgW = v.doubleValue / 1000.0;
                if (cPp1 != IntPtr.Zero && NativeWin32.PdhGetFormattedCounterValue(cPp1, NativeWin32.PDH_FMT_DOUBLE, out t, out v) == 0)
                    pp1W = v.doubleValue / 1000.0;
            }
            catch { }
            finally { if (q != IntPtr.Zero) try { NativeWin32.PdhCloseQuery(q); } catch { } }
        }

        public static void SampleThermalOnly(AmdAdlSampler adl, out int cpuC, out int gpuC, out int biosSkinC, out int biosAmbC)
        {
            cpuC = -1; gpuC = -1; biosSkinC = -1; biosAmbC = -1;
            try
            {
                var tmp = new TelemetrySnapshot();
                if (adl != null && adl.Sample(tmp) && tmp.CpuTempC > 0) cpuC = tmp.CpuTempC;
                if (cpuC <= 0) cpuC = ReadAcpiThermalFastC(false);
                EnsureNvidiaBusTree();
                if (_rtxPresent && GetDevDState(_rtxId) == "D0")
                {
                    QueryNvmlOnlyBecauseAlreadyD0(tmp);
                    gpuC = tmp.RtxTempC;
                }
                if (HpWmiBios.IsUserAdmin())
                {
                    biosSkinC = HpWmiBios.GetSensorTemp(0);
                    biosAmbC = HpWmiBios.GetSensorTemp(1);
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        /// <summary>Sub-3ms pure Win32/Registry snapshot used to populate tray flyout frame 1 immediately.</summary>
        public static TelemetrySnapshot CollectInstantTraySeed()
        {
            EnsureSystemIdentity();
            EnsureNvidiaBusTree();
            var s = new TelemetrySnapshot();
            s.IsLightweightTraySample = true;
            s.IsAdmin = HpWmiBios.IsUserAdmin();
            s.IsHpSystem = _isHpSystem;
            s.HasHpGamingWmi = HpWmiBios.HasGamingWmiSchema();
            s.GpuShortName = _gpuShortName ?? "dGPU";
            s.RtxPresent = _rtxPresent;
            s.IsNvidiaGpu = _isNvidiaGpu;
            s.IsAmdApu = (_cpuModel ?? "").IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0;
            s.IsIntelCpu = (_cpuModel ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;

            NativeWin32.SYSTEM_BATTERY_STATE sbs;
            bool battPresentFlag = false;
            if (NativeWin32.CallNtPowerInformation(5, IntPtr.Zero, 0, out sbs, Marshal.SizeOf(typeof(NativeWin32.SYSTEM_BATTERY_STATE))) == 0)
            {
                battPresentFlag = sbs.BatteryPresent;
                s.AcOnLine = sbs.AcOnLine; s.Charging = sbs.Charging; s.Discharging = sbs.Discharging;
                s.RemMWh = sbs.RemainingCapacity; s.FullMWh = sbs.MaxCapacity;
                s.BattPct = sbs.MaxCapacity > 0 ? Math.Min(100.0, 100.0 * sbs.RemainingCapacity / sbs.MaxCapacity) : 0;
                s.BattWatts = sbs.Rate / 1000.0;
            }
            s.DesignMWh = BattHealth.DesignMWh;
            if (s.FullMWh == 0 && BattHealth.FullMWh > 0)
            {
                s.FullMWh = BattHealth.FullMWh;
                s.BattPct = s.FullMWh > 0 ? Math.Min(100.0, 100.0 * s.RemMWh / s.FullMWh) : 0;
            }
            s.BatteryPresent = battPresentFlag || s.FullMWh > 0 || s.DesignMWh > 0;
            if (s.BatteryPresent)
            {
                uint ioVolt, ioCap; int ioRate;
                ReadBatteryIoctl(out ioVolt, out ioRate, out ioCap);
                if (ioVolt > 0) s.VoltageMv = ioVolt;
                if (ioRate != 0) s.BattWatts = ioRate / 1000.0;
            }
            s.RtxDState = _rtxPresent ? GetDevDState(_rtxId) : "UMA";
            var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
            if (NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm)) { s.Width = dm.dmPelsWidth; s.Height = dm.dmPelsHeight; s.RefreshHz = dm.dmDisplayFrequency; }
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")) { object v = k != null ? k.GetValue(@"C:\Windows\explorer.exe") : null; s.ExplorerPinnedIGpu = v != null && v.ToString().Contains("GpuPreference=1"); } } catch { }
            if (_cachedKbd != null) { s.BacklightSupported = _cachedKbdSup; s.BacklightOn = _cachedKbdOn; s.BacklightStatus = _cachedKbd; }
            s.FanCount = _cachedFanCount;
            s.FanControlSupported = s.IsAdmin ? HpWmiBios.FanControlSupported : s.HasHpGamingWmi;
            return s;
        }

        public static TelemetrySnapshot CollectTrayHoverSnapshot(bool includeExtras = false)
        {
            EnsureSystemIdentity();
            EnsureNvidiaBusTree();
            var s = new TelemetrySnapshot();
            s.IsLightweightTraySample = true;
            s.IsAdmin = HpWmiBios.IsUserAdmin();
            s.IsHpSystem = _isHpSystem;
            s.HasHpGamingWmi = HpWmiBios.HasGamingWmiSchema();
            s.GpuShortName = _gpuShortName ?? "dGPU";
            s.RtxPresent = _rtxPresent;
            s.IsNvidiaGpu = _isNvidiaGpu;
            s.IsAmdApu = (_cpuModel ?? "").IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0;
            s.IsIntelCpu = (_cpuModel ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;

            NativeWin32.SYSTEM_BATTERY_STATE sbs;
            bool battPresentFlag = false;
            if (NativeWin32.CallNtPowerInformation(5, IntPtr.Zero, 0, out sbs, Marshal.SizeOf(typeof(NativeWin32.SYSTEM_BATTERY_STATE))) == 0)
            {
                battPresentFlag = sbs.BatteryPresent;
                s.AcOnLine = sbs.AcOnLine; s.Charging = sbs.Charging; s.Discharging = sbs.Discharging;
                s.RemMWh = sbs.RemainingCapacity; s.FullMWh = sbs.MaxCapacity;
                s.BattPct = sbs.MaxCapacity > 0 ? Math.Min(100.0, 100.0 * sbs.RemainingCapacity / sbs.MaxCapacity) : 0;
                s.BattWatts = sbs.Rate / 1000.0;
            }
            s.DesignMWh = BattHealth.DesignMWh;
            if (s.FullMWh == 0 && BattHealth.FullMWh > 0)
            {
                s.FullMWh = BattHealth.FullMWh;
                s.BattPct = s.FullMWh > 0 ? Math.Min(100.0, 100.0 * s.RemMWh / s.FullMWh) : 0;
            }
            s.BatteryPresent = battPresentFlag || s.FullMWh > 0 || s.DesignMWh > 0;
            if (s.BatteryPresent)
            {
                uint ioVolt, ioCap; int ioRate;
                ReadBatteryIoctl(out ioVolt, out ioRate, out ioCap);
                if (ioVolt > 0) s.VoltageMv = ioVolt;
                if (ioRate != 0) s.BattWatts = ioRate / 1000.0;
            }

            // Isolated ADL read (~39ms total including FreeLibrary) so tray never retains GPU library overhead
            using (var adl = new AmdAdlSampler()) { adl.Sample(s); }

            if (s.CpuTempC <= 0)
            {
                int tz = ReadAcpiThermalFastC(false);
                if (tz > 0) s.CpuTempC = tz;
            }
            if (s.CpuTempC <= 0 && s.IsAdmin)
            {
                int b0 = HpWmiBios.GetSensorTemp(0);
                if (b0 > 0) s.CpuTempC = b0;
            }
            s.NvmeTempC = ReadNvmeTempSafe();

            if (s.ApuAsicW <= 0 && (s.AcOnLine || !s.BatteryPresent))
            {
                double pkgW, pp1W;
                ReadPdhRaplOneShot(out pkgW, out pp1W);
                s.CpuPkgW = pkgW;
                s.IntelIGpuW = pp1W;
                if (s.IGpuW < 0 && !double.IsNaN(pp1W)) s.IGpuW = (int)Math.Round(pp1W);
            }

            if (_rtxPresent)
            {
                s.RtxDState = GetDevDState(_rtxId);
                s.RootPortDState = string.IsNullOrEmpty(_rpId) ? "D3" : GetDevDState(_rpId);
                s.NvHdaDState = string.IsNullOrEmpty(_nvHdaId) ? "D3" : GetDevDState(_nvHdaId);
                if (s.RtxDState == "D0" && _isNvidiaGpu) QueryNvmlOnlyBecauseAlreadyD0(s);
            }
            else
            {
                s.RtxDState = "UMA";
                s.RootPortDState = "UMA";
                s.NvHdaDState = "UMA";
            }

            var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
            if (NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm)) { s.Width = dm.dmPelsWidth; s.Height = dm.dmPelsHeight; s.RefreshHz = dm.dmDisplayFrequency; }

            if (includeExtras)
            {
                s.BrightnessPct = _cachedBrightness;
                s.BrightnessSupported = _cachedBrightness >= 0;
                try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences")) { object v = k != null ? k.GetValue(@"C:\Windows\explorer.exe") : null; s.ExplorerPinnedIGpu = v != null && v.ToString().Contains("GpuPreference=1"); } } catch { }
                if (s.HasHpGamingWmi && s.IsAdmin)
                {
                    if (_cachedFanCount < 0) _cachedFanCount = HpWmiBios.GetFanCount();
                    s.FanCount = _cachedFanCount;
                    bool gotRpm = HpWmiBios.GetFanRpms(Math.Max(1, s.FanCount), out s.CpuFanRpm, out s.GpuFanRpm);
                    s.MaxFan = HpWmiBios.GetMaxFan();
                    if (!_fanCapProbed) { _fanCapProbed = true; HpWmiBios.FanControlSupported = (s.FanCount > 0 || gotRpm || s.MaxFan >= 0); }
                    s.FanControlSupported = HpWmiBios.FanControlSupported;
                    if (_cachedKbd == null) HpWmiBios.GetBacklightState(out _cachedKbdSup, out _cachedKbdOn, out _cachedKbd);
                    s.BacklightStatus = _cachedKbd; s.BacklightSupported = _cachedKbdSup; s.BacklightOn = _cachedKbdOn;
                }
                else
                {
                    s.FanControlSupported = s.HasHpGamingWmi;
                }
            }
            return s;
        }

        public static string RunSelfAuditText()
        {
            var sb = new StringBuilder();
            var sw = Stopwatch.StartNew();
            RollbackVault.EnsureBaselineCaptured();
            using (var pdh = new PdhSampler())
            using (var adl = new AmdAdlSampler())
            {
                Collect(pdh, adl, ProcSortMode.LiveCpu, true, true, 12, true, true);
                Thread.Sleep(500);
                var s1 = Collect(pdh, adl, ProcSortMode.LiveCpu, false, true, 12, false, false);
                Thread.Sleep(250);
                var s2 = Collect(pdh, adl, ProcSortMode.LiveCpu, false, true, 12, false, true);
                sw.Stop();
                sb.AppendLine("=== OMENDECK SELF-AUDIT REPORT ===");
                sb.AppendLine(string.Format("3-Tick Benchmark Total: {0} ms (incl 750ms sleeps -> net compute ~{1} ms)", sw.ElapsedMilliseconds, Math.Max(0, sw.ElapsedMilliseconds - 750)));
                sb.AppendLine(string.Format("System={0} ({1}) | HP={2} GamingWMI={3} FanCtrl={4} Charge0x2B={5} dGPU={6}(NV={7})",
                    s2.SystemModel, s2.BoardId, s2.IsHpSystem, s2.HasHpGamingWmi, s2.FanControlSupported, s2.ChargeModeSupported, s2.GpuShortName, s2.IsNvidiaGpu));
                string fanRng = HpWmiBios.FanScaleIsPercent
                    ? string.Format("{0}%-{1}%", s2.MinFanSlider, s2.MaxFanSlider)
                    : string.Format("{0}00-{1}00 RPM", s2.MinFanSlider, s2.MaxFanSlider);
                sb.AppendLine(string.Format("Admin={0} | Fans={1} ({2}) | Kbd={3} | OmenKeyWMI={4}", s2.IsAdmin, s2.FanCount, fanRng, s2.BacklightStatus, s2.OmenKeySupported));
                sb.AppendLine(string.Format("LegacyDrivers={0} | SuppressedOpcodes={1}", s2.LegacyDriversDetected, HpWmiBios.SuppressedOpcodeCount));
                sb.AppendLine("ChargeModeProbe=" + HpWmiBios.ProbeBatteryChargeModeReadOnly());
                sb.AppendLine("MuxProbe=" + HpWmiBios.ProbeMuxReadOnly() + " | FanLUT=" + HpWmiBios.FanLutSummary + " | OmenKey=" + OmenKeyWatcher.StatusText + " | KeyDaemon=" + KeyWatcherHost.IsTaskInstalled());
                sb.AppendLine("DiagLogErrors=" + DiagLog.Count);
                sb.AppendLine("DispKey=" + (GetAmdDispKey() ?? GetIntelDispKey() ?? "N/A") + (s2.IntelDpstSupported ? (" (DPST=" + s2.IntelDpstOn + ")") : "") + " | PERFEPP_DC=" + s2.IntelPerfEppDc + "% | WifiKey=" + (GetWifiNicKey() ?? "NONE"));
                string reason;
                bool stdOk = PrivilegeBoundary.Check(PrivilegeOp.TelemetryCollection, out reason);
                bool admOk = PrivilegeBoundary.Check(PrivilegeOp.BiosFanAndThermalControl, out reason);
                sb.AppendLine(string.Format("PrivilegeBoundary: StdTelemetry={0} | AdminBios={1} ({2})", stdOk, admOk, reason));
                sb.AppendLine(string.Format("Sensors: Batt={0:N2}W Volt={1}mV | RAPL={2:N2}W PP0={3:N2}W PP1={4:N2}W | APU={5}W CPU={6}C NVMe={7}C",
                    s2.BattWatts, s2.VoltageMv, s2.CpuPkgW, s2.CpuCoresW, s2.IntelIGpuW, s2.ApuAsicW, s2.CpuTempC, s2.NvmeTempC));
                sb.AppendLine(string.Format("D3 Guard ({0}): GPU={1} Root={2} HDA={3} | Devices={4} | History={5}",
                    s2.GpuShortName, s2.RtxDState, s2.RootPortDState, s2.NvHdaDState, s2.AwakeDevices.Count, OmenDeckAnalytics.History.Count));
            }
            return sb.ToString();
        }

        public static string BuildSnapshotText()
        {
            RollbackVault.EnsureBaselineCaptured();
            using (var pdh = new PdhSampler())
            using (var adl = new AmdAdlSampler())
            {
                Collect(pdh, adl, ProcSortMode.LiveCpu, true, true, 12);
                Thread.Sleep(500);
                var s = Collect(pdh, adl, ProcSortMode.LiveCpu, false, true, 12);
                OmenDeckAnalytics.Ingest(s);
                var sb = new StringBuilder();
                string asmVer = typeof(HardwareProbe).Assembly.GetName().Version.ToString(3);
                sb.AppendLine("=== OMENDECK v" + asmVer + " SNAPSHOT (" + s.SystemModel + " · " + s.BoardId + ") ===");
                string fanRng = s.FanScaleIsPercent
                    ? string.Format("Bounds {0}%-{1}%", s.MinFanSlider, s.MaxFanSlider)
                    : string.Format("Bounds {0}00-{1}00 RPM", s.MinFanSlider, s.MaxFanSlider);
                sb.AppendLine(string.Format("Admin={0} | Fans={1} ({2}) | Kbd={3} | MUX={4} | LegacyDrivers={5}",
                    s.IsAdmin, s.FanCount, fanRng, s.BacklightStatus, s.MuxMode, s.LegacyDriversDetected));
                sb.AppendLine(string.Format("Power={0} | Batt={1:N1}% ({2}/{3} mWh, Design={4} mWh, Health={5:N1}%, {6:+0.00;-0.00;0.00} W, {7} mV)",
                    s.AcOnLine ? "AC" : "Battery", s.BattPct, s.RemMWh, s.FullMWh, s.DesignMWh, BattHealth.HealthPct, s.BattWatts, s.VoltageMv));
                sb.AppendLine(string.Format("SILICON SPLIT: CPU Core Pkg (RAPL)={0:N2} W | Cores (PP0)={1:N2} W | iGPU (PP1)={2:N2} W | APU Silicon={3} W | iGPU_Int={4} W",
                    s.CpuPkgW, s.CpuCoresW, s.IntelIGpuW, s.ApuAsicW, s.IGpuW));
                sb.AppendLine(string.Format("IDLE & CLOCKS: Clock={0:N0}MHz ({1:N0}% Max) | Util={2:N1}% | C3={3:N1}% C2={4:N1}% C1={5:N1}% | Timer={6:N3}ms",
                    s.CpuFreqMhz, s.CpuPctMaxFreq, s.CpuUtilPct, s.C3Pct, s.C2Pct, s.C1Pct, s.TimerResMs));
                sb.AppendLine(string.Format("TEMPS: CPU={0}C | iGPU={1}C | SoC={2}C | NVMe={3}C | dGPU={4}C | BIOS Skin={5}C Amb={6}C PCH={7}C VRM={8}C",
                    s.CpuTempC, s.IGpuTempC, s.SocTempC, s.NvmeTempC, s.RtxTempC, s.BiosSkinC, s.BiosAmbientC, s.BiosPchC, s.BiosVrmC));
                sb.AppendLine(string.Format("BUSES ({8}): GPU={0} | RootPort={1} | NV_HDA={2} | dGPU_P={3:N1}W P{4} Holders=[{5}] | AwakeUSB=[{6}] | Conflicts=[{7}]",
                    s.RtxDState, s.RootPortDState, s.NvHdaDState, s.RtxPowerW, s.RtxPState, s.RtxHolders, s.UsbAwakeDevices, s.ConflictingControllers, s.GpuShortName));
                return sb.ToString();
            }
        }

        static string RedactPciSerial(string devId)
        {
            if (string.IsNullOrEmpty(devId)) return "None";
            int last = devId.LastIndexOf('\\');
            return last > 0 ? devId.Substring(0, last) : devId;
        }

        public static string ExportSanitizedDiagnostics(TelemetrySnapshot snap, bool openExplorer = true)
        {
            EnsureSystemIdentity(); EnsureNvidiaBusTree();
            var sb = new StringBuilder();
            sb.AppendLine("### OmenDeck Sanitized GitHub Issue Diagnostics");
            sb.AppendLine("Generated (UTC): " + DateTime.UtcNow.ToString("u"));
            sb.AppendLine("Model: " + _sysModel + " | BoardID: " + _boardId + " | CPU: " + _cpuModel);
            sb.AppendLine("OS: " + Environment.OSVersion.VersionString + " | Cores: " + Environment.ProcessorCount + " | Admin: " + HpWmiBios.IsUserAdmin());
            sb.AppendLine("GPU PnP: " + RedactPciSerial(_rtxId) + " (" + (_gpuShortName ?? "None") + ")");
            sb.AppendLine("RootPort PnP: " + RedactPciSerial(_rpId) + " | NV_HDA PnP: " + RedactPciSerial(_nvHdaId));
            sb.AppendLine("Display: " + (GetAmdDispKey() != null ? "AMD Subkey" : GetIntelDispKey() != null ? "Intel Subkey (DPST=" + (snap != null && snap.IntelDpstSupported ? snap.IntelDpstOn.ToString() : "N/A") + ")" : "Other") + " | PERFEPP_DC: " + (snap != null ? snap.IntelPerfEppDc + "%" : "--") + " | Wi-Fi NIC: " + (_wifiShortName ?? "None"));
            sb.AppendLine("HP WMI BIOS: Available=" + HpWmiBios.WmiAvailable + " | FanCount=" + (snap != null ? snap.FanCount : -1) + " | " + HpWmiBios.FanLutSummary + " | LegacyThermal=" + HpWmiBios.PreferLegacyThermalBytes + " | LastRC=" + HpWmiBios.LastReturnCode + " | SuppressedOpcodes=" + HpWmiBios.SuppressedOpcodeCount);
            sb.AppendLine("Legacy Drivers Scan: " + DetectLegacyDrivers());
            sb.AppendLine("Charge Mode Probe (read-only): " + HpWmiBios.ProbeBatteryChargeModeReadOnly());
            sb.AppendLine("Battery Health: " + BattHealth.DeviceName + " | Design=" + BattHealth.DesignMWh + " mWh | Full=" + BattHealth.FullMWh + " mWh | Cycles=" + BattHealth.CycleCount);
            if (snap != null)
            {
                sb.AppendLine(string.Format("Live State: {0} | {1:N1}% ({2:+0.00;-0.00;0.00}W) | CPU {3}C | GPU={4} Root={5} HDA={6} | Fans={7}/{8} RPM | Backlight={9} | Conflicts=[{10}]",
                    snap.AcOnLine ? "AC" : "DC", snap.BattPct, snap.BattWatts, snap.CpuTempC, snap.RtxDState, snap.RootPortDState, snap.NvHdaDState, snap.CpuFanRpm, snap.GpuFanRpm, snap.BacklightStatus, snap.ConflictingControllers));
            }
            if (PrivilegeBoundary.AuditLog.Count > 0)
            {
                sb.AppendLine("Privilege Boundary Log:");
                foreach (var al in PrivilegeBoundary.AuditLog) sb.AppendLine("  " + al);
            }
            string[] diagEntries = DiagLog.Snapshot();
            if (diagEntries.Length > 0)
            {
                sb.AppendLine("Internal Diagnostic Log (" + diagEntries.Length + " recent):");
                foreach (var de in diagEntries) sb.AppendLine("  " + de);
            }

            string outDir = AppDomain.CurrentDomain.BaseDirectory;
            string fname = "OmenDeck_Diagnostics_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt";
            string path = Path.Combine(outDir, fname);
            try { File.WriteAllText(path, sb.ToString()); }
            catch
            {
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), fname);
                File.WriteAllText(path, sb.ToString());
            }
            if (openExplorer)
            {
                try { System.Windows.Forms.Clipboard.SetText(sb.ToString()); } catch { }
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); } catch { }
            }
            return openExplorer ? ("Diagnostics copied to clipboard & saved: " + Path.GetFileName(path)) : path;
        }
    }

    static class AppUpdater
    {
        internal static string ExtractJsonStringField(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return null;
            string pat = "\"" + key + "\"";
            int pos = 0;
            while (pos < json.Length)
            {
                int idx = json.IndexOf(pat, pos, StringComparison.Ordinal);
                if (idx < 0) return null;
                int cur = idx + pat.Length;
                while (cur < json.Length && char.IsWhiteSpace(json[cur])) cur++;
                if (cur >= json.Length || json[cur] != ':') { pos = idx + pat.Length; continue; }
                cur++;
                while (cur < json.Length && char.IsWhiteSpace(json[cur])) cur++;
                if (cur >= json.Length || json[cur] != '"') { pos = cur; continue; }
                cur++;
                var sb = new StringBuilder();
                while (cur < json.Length)
                {
                    char c = json[cur++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && cur < json.Length)
                    {
                        char esc = json[cur++];
                        if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                        else if (esc == 'n') sb.Append('\n');
                        else if (esc == 'r') sb.Append('\r');
                        else if (esc == 't') sb.Append('\t');
                        else if (esc == 'u' && cur + 4 <= json.Length)
                        {
                            int code;
                            if (int.TryParse(json.Substring(cur, 4), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out code))
                            { sb.Append((char)code); cur += 4; }
                        }
                    }
                    else sb.Append(c);
                }
                return null;
            }
            return null;
        }

        internal static bool IsSafeGitHubReleaseUrl(string url)
        {
            Uri u;
            return !string.IsNullOrEmpty(url)
                && Uri.TryCreate(url.Trim(), UriKind.Absolute, out u)
                && u.Scheme == Uri.UriSchemeHttps
                && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                && u.AbsolutePath.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static bool IsNewerVersionTag(string tag, string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(tag)) return false;
            string cleanR = tag.Trim().TrimStart('v', 'V').Split('-')[0];
            string cleanL = (currentVersion ?? "").Trim().TrimStart('v', 'V').Split('-')[0];
            Version vRemote, vLocal;
            if (Version.TryParse(cleanR, out vRemote) && Version.TryParse(cleanL, out vLocal))
                return vRemote > vLocal;
            return !cleanR.Equals(cleanL, StringComparison.OrdinalIgnoreCase);
        }

        public static void CheckLatestAsync(string repoSlug, string currentVersion, System.Windows.Forms.Control uiInvoker, Action<bool, string, string> done)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string tag = null;
                string url = "https://github.com/" + repoSlug + "/releases/latest";
                string err = null;
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/" + repoSlug + "/releases/latest");
                    req.UserAgent = "RaidoDex-Updater/1.0";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 5000;
                    using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string json = sr.ReadToEnd();
                        string parsedTag = ExtractJsonStringField(json, "tag_name");
                        if (!string.IsNullOrEmpty(parsedTag)) tag = parsedTag.Trim();
                        string parsedUrl = ExtractJsonStringField(json, "html_url");
                        if (IsSafeGitHubReleaseUrl(parsedUrl)) url = parsedUrl;
                    }
                }
                catch (Exception ex) { err = ex.Message; }

                bool newer = IsNewerVersionTag(tag, currentVersion);

                string msg = err != null
                    ? ("Update check failed: " + err)
                    : string.IsNullOrEmpty(tag)
                        ? "No releases found on GitHub."
                        : (newer ? ("Update available: " + tag + " (current v" + currentVersion + ")") : ("Up to date (current v" + currentVersion + ", latest " + tag + ")"));

                if (uiInvoker != null && !uiInvoker.IsDisposed && uiInvoker.IsHandleCreated)
                {
                    try { uiInvoker.BeginInvoke((Action)(() => done(newer, url, msg))); } catch { }
                }
            });
        }
    }

    enum OmenKeyAction { Off = 0, ShowHide = 1, MaxFan = 2, CycleThermal = 3, ToggleHz = 4, ToggleKbd = 5 }

    static class FanStateStore
    {
        static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmenDeck", "fan_state.ini");

        public static void Save(string mode, int rpm)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                File.WriteAllText(ConfigPath, "Mode=" + (mode ?? "Auto") + "\r\nRpm=" + rpm + "\r\n");
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static bool Load(out string mode, out int rpm)
        {
            mode = "Auto"; rpm = 3000;
            try
            {
                if (!File.Exists(ConfigPath)) return false;
                foreach (string line in File.ReadAllLines(ConfigPath))
                {
                    if (line.StartsWith("Mode=", StringComparison.OrdinalIgnoreCase)) mode = line.Substring(5).Trim();
                    else if (line.StartsWith("Rpm=", StringComparison.OrdinalIgnoreCase))
                    {
                        int v;
                        if (int.TryParse(line.Substring(4).Trim(), out v) && v >= 1000 && v <= 10500) rpm = v;
                    }
                }
                return true;
            }
            catch { return false; }
        }
    }

    struct FanCurvePoint
    {
        public int TempC;
        public int DutyPct;
    }

    /// <summary>
    /// <summary>
    /// Stores and evaluates customizable 5-point piecewise linear fan curves (separate DC Battery &amp; AC Charger profiles in fan_curve.ini).
    /// Normalized in 0-100% duty across hardware slider bounds so both RPM and % LUT OMEN/Victus boards work uniformly.
    /// </summary>
    static class CustomFanCurveStore
    {
        static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmenDeck", "fan_curve.ini");

        public static readonly FanCurvePoint[] DcPoints = new[]
        {
            new FanCurvePoint { TempC = 48, DutyPct = 0 },
            new FanCurvePoint { TempC = 60, DutyPct = 20 },
            new FanCurvePoint { TempC = 70, DutyPct = 40 },
            new FanCurvePoint { TempC = 80, DutyPct = 68 },
            new FanCurvePoint { TempC = 88, DutyPct = 92 }
        };

        public static readonly FanCurvePoint[] AcPoints = new[]
        {
            new FanCurvePoint { TempC = 45, DutyPct = 10 },
            new FanCurvePoint { TempC = 56, DutyPct = 28 },
            new FanCurvePoint { TempC = 67, DutyPct = 50 },
            new FanCurvePoint { TempC = 77, DutyPct = 74 },
            new FanCurvePoint { TempC = 86, DutyPct = 96 }
        };

        public static bool AutoSwitchAcDc = true;
        public static bool EditProfileIsAc = false;
        public static bool DcZeroRpmBelowT1 = true;
        public static bool AcZeroRpmBelowT1 = false;
        public static string DcPresetName = "Quiet";
        public static string AcPresetName = "Balanced";

        public static FanCurvePoint[] Points { get { return GetPoints(EditProfileIsAc); } }
        public static bool ZeroRpmBelowT1
        {
            get { return EditProfileIsAc ? AcZeroRpmBelowT1 : DcZeroRpmBelowT1; }
            set { if (EditProfileIsAc) AcZeroRpmBelowT1 = value; else DcZeroRpmBelowT1 = value; }
        }
        public static string PresetName
        {
            get { return EditProfileIsAc ? AcPresetName : DcPresetName; }
            set { if (EditProfileIsAc) AcPresetName = value; else DcPresetName = value; }
        }

        public static FanCurvePoint[] GetPoints(bool isAc) { return isAc ? AcPoints : DcPoints; }
        public static bool ActiveProfileIsAc()
        {
            return AutoSwitchAcDc
                ? (System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online)
                : EditProfileIsAc;
        }
        public static void ResetHold() { _lastHoldTemp = -1; }

        static bool _loaded = false;
        static int _lastHoldTemp = -1;

        static void ParsePoint(FanCurvePoint[] arr, int idx, string v)
        {
            string[] parts = v.Split(',');
            int tc, dp;
            if (idx >= 0 && idx < 5 && parts.Length == 2 && int.TryParse(parts[0], out tc) && int.TryParse(parts[1], out dp))
            {
                arr[idx].TempC = Math.Max(35, Math.Min(95, tc));
                arr[idx].DutyPct = Math.Max(0, Math.Min(100, dp));
            }
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            EditProfileIsAc = (System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online);
            try
            {
                if (!File.Exists(ConfigPath)) return;
                bool hasDual = false;
                string[] lines = File.ReadAllLines(ConfigPath);
                foreach (string line in lines)
                {
                    if (line.StartsWith("DC_", StringComparison.OrdinalIgnoreCase) || line.StartsWith("AC_", StringComparison.OrdinalIgnoreCase))
                    {
                        hasDual = true;
                        break;
                    }
                }
                foreach (string line in lines)
                {
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    if (k.Equals("AutoSwitchAcDc", StringComparison.OrdinalIgnoreCase)) AutoSwitchAcDc = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k.Equals("EditProfileIsAc", StringComparison.OrdinalIgnoreCase)) EditProfileIsAc = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k.Equals("DC_ZeroRpmBelowT1", StringComparison.OrdinalIgnoreCase)) DcZeroRpmBelowT1 = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k.Equals("AC_ZeroRpmBelowT1", StringComparison.OrdinalIgnoreCase)) AcZeroRpmBelowT1 = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k.Equals("DC_Preset", StringComparison.OrdinalIgnoreCase)) DcPresetName = v;
                    else if (k.Equals("AC_Preset", StringComparison.OrdinalIgnoreCase)) AcPresetName = v;
                    else if (k.StartsWith("DC_P", StringComparison.OrdinalIgnoreCase) && k.Length == 5)
                    {
                        int idx; if (int.TryParse(k.Substring(4), out idx)) ParsePoint(DcPoints, idx, v);
                    }
                    else if (k.StartsWith("AC_P", StringComparison.OrdinalIgnoreCase) && k.Length == 5)
                    {
                        int idx; if (int.TryParse(k.Substring(4), out idx)) ParsePoint(AcPoints, idx, v);
                    }
                    else if (!hasDual)
                    {
                        if (k.Equals("ZeroRpmBelowT1", StringComparison.OrdinalIgnoreCase)) { AcZeroRpmBelowT1 = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase)); }
                        else if (k.Equals("Preset", StringComparison.OrdinalIgnoreCase)) { AcPresetName = v; }
                        else if (k.StartsWith("P", StringComparison.OrdinalIgnoreCase) && k.Length == 2)
                        {
                            int idx; if (int.TryParse(k.Substring(1), out idx)) ParsePoint(AcPoints, idx, v);
                        }
                    }
                }
                EnforceMonotonic(DcPoints);
                EnforceMonotonic(AcPoints);
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        static void EnforceMonotonic(FanCurvePoint[] arr)
        {
            for (int i = 0; i < 5; i++)
            {
                int minT = i == 0 ? 35 : arr[i - 1].TempC + 4;
                int maxT = 95 - (4 - i) * 4;
                arr[i].TempC = Math.Max(minT, Math.Min(maxT, arr[i].TempC));
                int minD = i == 0 ? 0 : arr[i - 1].DutyPct;
                arr[i].DutyPct = Math.Max(minD, Math.Min(100, arr[i].DutyPct));
            }
        }

        public static void Save()
        {
            EnsureLoaded();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                var sb = new StringBuilder();
                sb.AppendLine("AutoSwitchAcDc=" + (AutoSwitchAcDc ? "1" : "0"));
                sb.AppendLine("EditProfileIsAc=" + (EditProfileIsAc ? "1" : "0"));
                sb.AppendLine("DC_Preset=" + DcPresetName);
                sb.AppendLine("DC_ZeroRpmBelowT1=" + (DcZeroRpmBelowT1 ? "1" : "0"));
                for (int i = 0; i < 5; i++) sb.AppendLine("DC_P" + i + "=" + DcPoints[i].TempC + "," + DcPoints[i].DutyPct);
                sb.AppendLine("AC_Preset=" + AcPresetName);
                sb.AppendLine("AC_ZeroRpmBelowT1=" + (AcZeroRpmBelowT1 ? "1" : "0"));
                for (int i = 0; i < 5; i++) sb.AppendLine("AC_P" + i + "=" + AcPoints[i].TempC + "," + AcPoints[i].DutyPct);
                File.WriteAllText(ConfigPath, sb.ToString());
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static void UpdatePoint(int idx, int tempC, int dutyPct) { UpdatePoint(EditProfileIsAc, idx, tempC, dutyPct); }
        public static void UpdatePoint(bool isAc, int idx, int tempC, int dutyPct)
        {
            EnsureLoaded();
            if (idx < 0 || idx >= 5) return;
            var arr = GetPoints(isAc);
            int minT = idx == 0 ? 35 : arr[idx - 1].TempC + 4;
            int maxT = idx == 4 ? 95 : arr[idx + 1].TempC - 4;
            arr[idx].TempC = Math.Max(minT, Math.Min(maxT, tempC));
            int d = Math.Max(0, Math.Min(100, dutyPct));
            arr[idx].DutyPct = d;
            for (int i = idx - 1; i >= 0; i--) arr[i].DutyPct = Math.Min(arr[i].DutyPct, arr[i + 1].DutyPct);
            for (int i = idx + 1; i < 5; i++) arr[i].DutyPct = Math.Max(arr[i].DutyPct, arr[i - 1].DutyPct);
            if (isAc) AcPresetName = "Custom"; else DcPresetName = "Custom";
            _lastHoldTemp = -1;
            Save();
        }

        public static void ApplyPreset(string preset) { ApplyPreset(EditProfileIsAc, preset); }
        public static void ApplyPreset(bool isAc, string preset)
        {
            EnsureLoaded();
            var arr = GetPoints(isAc);
            int[,] def = preset == "Quiet"
                ? new[,] { { 48, 0 }, { 60, 20 }, { 70, 40 }, { 80, 68 }, { 88, 92 } }
                : preset == "Cool"
                ? new[,] { { 42, 20 }, { 52, 42 }, { 62, 64 }, { 72, 84 }, { 82, 100 } }
                : new[,] { { 45, 10 }, { 56, 28 }, { 67, 50 }, { 77, 74 }, { 86, 96 } };
            for (int i = 0; i < 5; i++) { arr[i].TempC = def[i, 0]; arr[i].DutyPct = def[i, 1]; }
            if (isAc) { AcZeroRpmBelowT1 = (preset == "Quiet"); AcPresetName = preset; }
            else { DcZeroRpmBelowT1 = (preset == "Quiet"); DcPresetName = preset; }
            _lastHoldTemp = -1;
            Save();
        }

        public static int InterpolateDutyPct(int tempC) { return InterpolateDutyPct(ActiveProfileIsAc(), tempC); }
        public static int InterpolateDutyPct(bool isAc, int tempC)
        {
            EnsureLoaded();
            var arr = GetPoints(isAc);
            bool zero = isAc ? AcZeroRpmBelowT1 : DcZeroRpmBelowT1;
            if (zero && tempC < arr[0].TempC && tempC < 55) return 0;
            if (tempC <= arr[0].TempC) return arr[0].DutyPct;
            if (tempC >= arr[4].TempC) return arr[4].DutyPct;
            for (int i = 0; i < 4; i++)
            {
                if (tempC <= arr[i + 1].TempC)
                {
                    int dt = Math.Max(1, arr[i + 1].TempC - arr[i].TempC);
                    double f = (double)(tempC - arr[i].TempC) / dt;
                    return (int)Math.Round(arr[i].DutyPct + f * (arr[i + 1].DutyPct - arr[i].DutyPct));
                }
            }
            return arr[4].DutyPct;
        }

        public static int DutyPctToFanVal(int pct, int minUnit, int maxUnit) { return DutyPctToFanVal(EditProfileIsAc, pct, minUnit, maxUnit); }
        public static int DutyPctToFanVal(bool isAc, int pct, int minUnit, int maxUnit)
        {
            bool zero = isAc ? AcZeroRpmBelowT1 : DcZeroRpmBelowT1;
            if (pct <= 0 && zero) return 0;
            int span = Math.Max(1, maxUnit - minUnit);
            int u = minUnit + (int)Math.Round(Math.Max(0, Math.Min(100, pct)) / 100.0 * span);
            return Math.Max(minUnit * 100, Math.Min(maxUnit * 100, u * 100));
        }

        public static int EvaluateRpm(int maxTempC, int prevTargetRpm, int minUnit, int maxUnit)
        {
            EnsureLoaded();
            bool ac = ActiveProfileIsAc();
            int pct = InterpolateDutyPct(ac, maxTempC);
            int target = DutyPctToFanVal(ac, pct, minUnit, maxUnit);
            // 3C downward hysteresis keeps fan targets calm across minor temperature ripples
            if (prevTargetRpm > target && _lastHoldTemp > 0 && maxTempC > (_lastHoldTemp - 3))
                return prevTargetRpm;
            _lastHoldTemp = maxTempC;
            return target;
        }
    }

    /// <summary>
    /// Universal Windows Modern Standby / Sleep Blocker and Last-Wake diagnostics (runs on demand without idle overhead).
    /// </summary>
    static class SleepAuditStore
    {
        public static readonly object LockObj = new object();
        public static DateTime LastScanUtc = DateTime.MinValue;
        public static string LastWakeSummary = "Click 'Scan Sleep' to inspect wake source & blockers.";
        public static readonly List<string> ActiveRequests = new List<string>();
        public static bool Scanning { get; private set; }

        static string RunPowerCfgText(string args)
        {
            int rc; bool timedOut;
            return SystemControls.RunCaptureWithTimeout("powercfg.exe", args, 4000, out rc, out timedOut) ?? "";
        }

        public static void ScanAsync(Action onDone)
        {
            lock (LockObj) { if (Scanning) return; Scanning = true; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    string reqRaw = RunPowerCfgText("/requests");
                    string lwRaw = RunPowerCfgText("/lastwake");
                    var reqList = new List<string>();
                    string curCat = "";
                    foreach (string rawLine in reqRaw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string t = rawLine.Trim();
                        if (t.EndsWith(":") && t.Length <= 24) { curCat = t.TrimEnd(':'); continue; }
                        if (t.Equals("None.", StringComparison.OrdinalIgnoreCase)) continue;
                        if (t.StartsWith("["))
                        {
                            // Trim long NT device path prefixes to keep process/driver name scannable
                            int bs = t.LastIndexOf('\\');
                            string clean = bs > 0 && t.IndexOf(']') > 0
                                ? t.Substring(0, t.IndexOf(']') + 1) + " " + t.Substring(bs + 1)
                                : t;
                            reqList.Add("[" + curCat + "] " + clean);
                        }
                        else if (reqList.Count > 0 && reqList.Count <= 24)
                        {
                            reqList[reqList.Count - 1] += " (" + t + ")";
                        }
                    }

                    string lwSummary = "Wake History: 0 events";
                    var lwLines = new List<string>();
                    foreach (string rawLine in lwRaw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string t = rawLine.Trim();
                        if (t.StartsWith("Type:", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Friendly Name:", StringComparison.OrdinalIgnoreCase)
                            || t.StartsWith("Wake Source Count", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Description:", StringComparison.OrdinalIgnoreCase))
                            lwLines.Add(t);
                    }
                    if (lwLines.Count > 0) lwSummary = string.Join(" · ", lwLines.ToArray());

                    lock (LockObj)
                    {
                        ActiveRequests.Clear();
                        ActiveRequests.AddRange(reqList);
                        LastWakeSummary = lwSummary;
                        LastScanUtc = DateTime.UtcNow;
                    }
                }
                catch { }
                finally
                {
                    lock (LockObj) { Scanning = false; }
                    if (onDone != null) onDone();
                }
            });
        }
    }

    static class OmenKeyWatcher
    {
        static readonly object _lock = new object();
        static ManagementEventWatcher _watcher;
        static DateTime _lastPressUtc = DateTime.MinValue;
        static bool _stopping = false;
        static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmenDeck", "omen_key.ini");

        public static readonly AutoResetEvent DroppedSignal = new AutoResetEvent(false);
        public static event Action Pressed;
        public static event Action Dropped;
        public static OmenKeyAction CurrentAction = OmenKeyAction.ShowHide;
        public static bool IsActive { get; private set; }
        public static string StatusText = "Idle";

        public static void LoadAction()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    int v;
                    if (int.TryParse(File.ReadAllText(ConfigPath).Trim(), out v) && v >= 0 && v <= 5)
                        CurrentAction = (OmenKeyAction)v;
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static void SaveAction(OmenKeyAction act)
        {
            CurrentAction = act;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                File.WriteAllText(ConfigPath, ((int)act).ToString());
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static bool HasEventSchema() { return HpWmiBios.HasEventWmiSchema(); }

        public static bool Start(out string status)
        {
            lock (_lock)
            {
                if (_watcher != null && IsActive) { status = StatusText; return true; }
                StopLocked();
                if (!HasEventSchema())
                {
                    StatusText = "N/A (No hpqBEvnt)";
                    status = StatusText;
                    return false;
                }
                if (!HpWmiBios.IsUserAdmin())
                {
                    StatusText = "Admin Required";
                    status = StatusText;
                    return false;
                }
                try
                {
                    _stopping = false;
                    var scope = new ManagementScope(@"\\localhost\root\wmi");
                    scope.Connect();
                    var query = new EventQuery("SELECT * FROM hpqBEvnt");
                    var w = new ManagementEventWatcher(scope, query);
                    w.EventArrived += OnWmiEvent;
                    w.Stopped += OnWmiStopped;
                    w.Start();
                    _watcher = w;
                    IsActive = true;
                    StatusText = "Active (hpqBEvnt)";
                    status = StatusText;
                    return true;
                }
                catch (Exception ex)
                {
                    DiagLog.Record("OmenKey.Start", ex);
                    StopLocked();
                    StatusText = "Unavailable";
                    status = "Unavailable: " + ex.Message;
                    return false;
                }
            }
        }

        static void OnWmiEvent(object sender, EventArrivedEventArgs e)
        {
            try
            {
                var ev = e.NewEvent;
                if (ev == null) return;
                object idObj = ev.Properties["EventID"] != null ? ev.Properties["EventID"].Value : null;
                object dataObj = ev.Properties["EventData"] != null ? ev.Properties["EventData"].Value : null;
                if (idObj == null || dataObj == null) return;
                uint id = Convert.ToUInt32(idObj);
                uint data = Convert.ToUInt32(dataObj);
                StatusText = string.Format("Active (0x{0:X}/0x{1:X})", id, data);
                if (id != 29u || data != 8613u) return; // HP ACPI WMI OMEN Key (0x1D / 0x21A5)
                if ((DateTime.UtcNow - _lastPressUtc).TotalMilliseconds < 350) return;
                _lastPressUtc = DateTime.UtcNow;
                if (CurrentAction == OmenKeyAction.Off) return;
                var handler = Pressed;
                if (handler != null) handler();
            }
            catch (Exception ex) { DiagLog.Record("OmenKey.Event", ex); }
        }

        static void OnWmiStopped(object sender, StoppedEventArgs e)
        {
            lock (_lock)
            {
                if (_stopping || !object.ReferenceEquals(sender, _watcher)) return;
                IsActive = false;
                StatusText = "Reconnecting (" + e.Status + ")";
                try { _watcher.EventArrived -= OnWmiEvent; _watcher.Stopped -= OnWmiStopped; } catch { }
                try { _watcher.Dispose(); } catch { }
                _watcher = null;
            }
            DiagLog.Record("OmenKey.Stopped", "Watcher stopped: " + e.Status);
            try { DroppedSignal.Set(); } catch { }
            var h = Dropped;
            if (h != null) h();
        }

        public static bool Restart(out string status)
        {
            Stop();
            status = "Stopped";
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (Start(out status)) return true;
                Thread.Sleep(350);
            }
            return false;
        }

        public static void Stop()
        {
            lock (_lock) { StopLocked(); }
        }

        static void StopLocked()
        {
            _stopping = true;
            IsActive = false;
            if (_watcher != null)
            {
                try { _watcher.EventArrived -= OnWmiEvent; _watcher.Stopped -= OnWmiStopped; } catch { }
                try { _watcher.Stop(); } catch { }
                try { _watcher.Dispose(); } catch { }
                _watcher = null;
            }
            _stopping = false;
        }

        public static bool ProbeStartStop(out string status)
        {
            lock (_lock)
            {
                if (_watcher != null && IsActive) { status = "Active (already armed)"; return true; }
            }
            bool ok = Start(out status);
            Stop();
            return ok;
        }
    }

    // Ultra-low-power standalone OMEN Key daemon (`OmenDeck.exe --key-watcher`).
    // Runs with zero WinForms/GDI+/PDH/NVML/ADL/timers and stays alive even if OmenDeck GUI is closed or End-Tasked.
    internal interface IExecutableSecurityInspector
    {
        bool FileExists(string path);
        bool HasReparsePointInChain(string path);
        bool IsTrustedAdminProtectedAcl(string exePath, string parentDir, out string failureDetail);
        string ProgramFilesDir { get; }
        string ProgramFilesX86Dir { get; }
        string UserProfileDir { get; }
        string LocalAppDataDir { get; }
        string TempDir { get; }
    }

    internal sealed class SystemExecutableSecurityInspector : IExecutableSecurityInspector
    {
        public string ProgramFilesDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); } }
        public string ProgramFilesX86Dir { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86); } }
        public string UserProfileDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public string LocalAppDataDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public string TempDir { get { return Path.GetTempPath(); } }

        public bool FileExists(string path) { return !string.IsNullOrEmpty(path) && File.Exists(path); }

        public bool HasReparsePointInChain(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return true;
                var dir = new DirectoryInfo(Path.GetDirectoryName(path));
                while (dir != null)
                {
                    if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0) return true;
                    dir = dir.Parent;
                }
                return false;
            }
            catch { return true; }
        }

        public bool IsTrustedAdminProtectedAcl(string exePath, string parentDir, out string failureDetail)
        {
            failureDetail = null;
            if (!IsPathWriteProtected(parentDir, out failureDetail)) return false;
            if (!IsPathWriteProtected(exePath, out failureDetail)) return false;
            return true;
        }

        static bool IsPathWriteProtected(string targetPath, out string failureDetail)
        {
            failureDetail = null;
            try
            {
                AuthorizationRuleCollection rules;
                if (Directory.Exists(targetPath))
                    rules = Directory.GetAccessControl(targetPath).GetAccessRules(true, true, typeof(SecurityIdentifier));
                else
                    rules = File.GetAccessControl(targetPath).GetAccessRules(true, true, typeof(SecurityIdentifier));

                var adminSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                SecurityIdentifier tiSid = null;
                try { tiSid = new SecurityIdentifier("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"); } catch { }

                FileSystemRights writeMask = FileSystemRights.WriteData | FileSystemRights.AppendData |
                    FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories |
                    FileSystemRights.WriteExtendedAttributes | FileSystemRights.WriteAttributes |
                    FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles |
                    FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership |
                    FileSystemRights.Modify | FileSystemRights.FullControl;

                foreach (FileSystemAccessRule rule in rules)
                {
                    if (rule.AccessControlType != AccessControlType.Allow) continue;
                    var sid = rule.IdentityReference as SecurityIdentifier;
                    if (sid == null) continue;
                    if (sid.Equals(adminSid) || sid.Equals(systemSid) || (tiSid != null && sid.Equals(tiSid))) continue;
                    if ((rule.FileSystemRights & writeMask) != 0)
                    {
                        failureDetail = string.Format("Untrusted writable ACL ({0}) on '{1}'.", sid.Value, targetPath);
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                failureDetail = "Unable to verify NTFS ACL safety: " + ex.Message;
                return false;
            }
        }
    }

    static class ScheduledTaskSecurity
    {
        public static bool ValidateElevatedTaskExecutablePath(string rawExePath, out string reason)
        {
            return ValidateElevatedTaskExecutablePathWith(rawExePath, new SystemExecutableSecurityInspector(), out reason);
        }

        internal static bool ValidateElevatedTaskExecutablePathWith(string rawExePath, IExecutableSecurityInspector inspector, out string reason)
        {
            reason = "Elevated scheduled task requires OmenDeck.exe in an Administrator-protected Program Files directory.";
            if (string.IsNullOrWhiteSpace(rawExePath) || inspector == null) return false;
            if (rawExePath.StartsWith(@"\\", StringComparison.Ordinal))
            {
                reason = "Blocked: UNC network paths are not allowed for elevated scheduled tasks.";
                return false;
            }
            string exe;
            try { exe = Path.GetFullPath(rawExePath.Trim()); }
            catch { reason = "Blocked: Invalid executable path."; return false; }

            if (!Path.IsPathRooted(exe) || exe.StartsWith(@"\\", StringComparison.Ordinal))
            {
                reason = "Blocked: Non-local or UNC executable path rejected.";
                return false;
            }
            if (!Path.GetFileName(exe).Equals("OmenDeck.exe", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Blocked: Elevated scheduled task binary must be OmenDeck.exe.";
                return false;
            }
            if (!inspector.FileExists(exe))
            {
                reason = "Blocked: Executable does not exist at " + exe + ".";
                return false;
            }
            if (inspector.HasReparsePointInChain(exe))
            {
                reason = "Blocked: Symlink/junction reparse points are not permitted in the elevated task path.";
                return false;
            }

            string normExe = exe.TrimEnd('\\');
            if (normExe.IndexOf(@"\scoop\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normExe.IndexOf(@"\Downloads\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normExe.IndexOf(@"\Desktop\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                reason = "Blocked: Portable Downloads, Desktop, and Scoop folders are user-writable and untrusted for elevated scheduled tasks. Install OmenDeck.exe under Program Files first.";
                return false;
            }

            foreach (string untrustedRoot in new[] { inspector.UserProfileDir, inspector.LocalAppDataDir, inspector.TempDir })
            {
                if (IsUnderDirectory(normExe, untrustedRoot))
                {
                    reason = "Blocked: User-writable profile/AppData/Temp paths cannot be used for elevated scheduled tasks. Install OmenDeck.exe under Program Files first.";
                    return false;
                }
            }

            bool underProgramFiles = IsUnderDirectory(normExe, inspector.ProgramFilesDir) || IsUnderDirectory(normExe, inspector.ProgramFilesX86Dir);
            if (!underProgramFiles)
            {
                reason = "Blocked: Elevated scheduled tasks require OmenDeck.exe to be installed under Program Files (e.g. C:\\Program Files\\OmenDeck\\OmenDeck.exe), not a user-writable portable folder.";
                return false;
            }

            string parentDir = Path.GetDirectoryName(normExe);
            string aclFailure;
            if (!inspector.IsTrustedAdminProtectedAcl(normExe, parentDir, out aclFailure))
            {
                reason = "Blocked: " + (aclFailure ?? "Directory/file permissions allow non-admin writes.");
                return false;
            }

            reason = "Verified Administrator-protected installation path.";
            return true;
        }

        static bool IsUnderDirectory(string candidatePath, string dirRoot)
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(dirRoot)) return false;
            try
            {
                string root = Path.GetFullPath(dirRoot.Trim()).TrimEnd('\\') + "\\";
                return candidatePath.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }

    static class KeyWatcherHost
    {
        public const string TaskName = "OmenDeckKeyWatcher";
        public const string ElevatedTaskName = "OmenDeckElevated";
        public const string AdminKeyActiveEventName = "Local\\OmenDeck_AdminKeyActive";
        const string WatcherMutexName = "Local\\OmenDeck_KeyWatcher_Mutex";
        const string StopEventName = "Local\\OmenDeck_KeyWatcher_Stop";

        static bool TaskExists(string name)
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/query /TN \"" + name + "\"")
                {
                    CreateNoWindow = true, UseShellExecute = false,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return false;
                    p.WaitForExit(3000);
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        static string QueryTaskXml(string name)
        {
            int rc; bool timedOut;
            string xml = SystemControls.RunCaptureWithTimeout("schtasks.exe", "/query /TN \"" + name + "\" /XML", 3000, out rc, out timedOut);
            return (!timedOut && rc == 0) ? (xml ?? "") : "";
        }

        public static bool IsTaskInstalled() { return TaskExists(TaskName); }

        public static bool IsRunning()
        {
            try
            {
                using (var m = Mutex.OpenExisting(WatcherMutexName)) return m != null;
            }
            catch { return false; }
        }

        public static void EnsureHealthyTaskAndDaemon(string exePath)
        {
            if (!HpWmiBios.IsUserAdmin() || !OmenKeyWatcher.HasEventSchema()) return;
            try
            {
                string _;
                if (!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(exePath, out _)) return;
                if (!IsTaskInstalled()) return;
                string xml = QueryTaskXml(TaskName);
                bool needsRepair = string.IsNullOrEmpty(xml)
                    || xml.IndexOf("<StopIfGoingOnBatteries>true</StopIfGoingOnBatteries>", StringComparison.OrdinalIgnoreCase) >= 0
                    || xml.IndexOf("<DisallowStartIfOnBatteries>true</DisallowStartIfOnBatteries>", StringComparison.OrdinalIgnoreCase) >= 0
                    || xml.IndexOf("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", StringComparison.OrdinalIgnoreCase) < 0
                    || xml.IndexOf(exePath, StringComparison.OrdinalIgnoreCase) < 0;
                if (needsRepair)
                {
                    StopRunningDaemon();
                    InstallTask(exePath, out _);
                }
                else if (!IsRunning())
                {
                    try { Process.Start(new ProcessStartInfo("schtasks.exe", "/run /TN \"" + TaskName + "\"") { CreateNoWindow = true, UseShellExecute = false }); }
                    catch { Process.Start(new ProcessStartInfo(exePath, "--key-watcher") { UseShellExecute = false, CreateNoWindow = true }); }
                }
            }
            catch (Exception ex) { DiagLog.Record("KeyWatcher.Ensure", ex); }
        }

        public static bool InstallTask(string exePath, out string msg)
        {
            msg = "Failed to register Key Watcher task.";
            if (!HpWmiBios.IsUserAdmin()) { msg = "Administrator required to register Key Watcher task."; return false; }
            string secReason;
            if (!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(exePath, out secReason))
            {
                PrivilegeBoundary.RecordAudit("DENIED KeyWatcher task: " + secReason);
                msg = secReason;
                return false;
            }
            try
            {
                string fullExe = Path.GetFullPath(exePath);
                bool ok = SystemControls.RegisterElevatedXmlTask(TaskName, fullExe, "--key-watcher", true, true);
                if (!ok) { msg = "schtasks XML registration failed."; return false; }
                if (!IsRunning())
                {
                    try { Process.Start(new ProcessStartInfo("schtasks.exe", "/run /TN \"" + TaskName + "\"") { CreateNoWindow = true, UseShellExecute = false }); }
                    catch { Process.Start(new ProcessStartInfo(fullExe, "--key-watcher") { UseShellExecute = false, CreateNoWindow = true }); }
                }
                msg = "Key Watcher daemon installed (runs on AC+DC, auto-recovers on sleep/WMI drop).";
                return true;
            }
            catch (Exception ex) { DiagLog.Record("KeyWatcher.Install", ex); msg = ex.Message; return false; }
        }

        public static bool RemoveTask(out string msg)
        {
            msg = "Key Watcher removed.";
            if (IsTaskInstalled() && !HpWmiBios.IsUserAdmin())
            {
                msg = "Administrator required to remove Key Watcher task.";
                return false;
            }
            try
            {
                StopRunningDaemon();
                var psi = new ProcessStartInfo("schtasks.exe", "/delete /F /TN \"" + TaskName + "\"")
                {
                    CreateNoWindow = true, UseShellExecute = false,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) { msg = "Could not invoke schtasks.exe."; return false; }
                    p.WaitForExit(5000);
                    if (p.ExitCode != 0 && IsTaskInstalled())
                    {
                        msg = "Failed to remove Key Watcher task (ExitCode=" + p.ExitCode + ").";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex) { DiagLog.Record("KeyWatcher.Remove", ex); msg = ex.Message; return false; }
        }

        public static void StopRunningDaemon()
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(StopEventName)) ev.Set();
                Thread.Sleep(250);
            }
            catch { }
        }

        static void LaunchMainApp(string exePath)
        {
            string _;
            try
            {
                if (TaskExists(ElevatedTaskName))
                {
                    string taskXml = QueryTaskXml(ElevatedTaskName);
                    int cs = taskXml.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
                    int ce = cs >= 0 ? taskXml.IndexOf("</Command>", cs, StringComparison.OrdinalIgnoreCase) : -1;
                    string taskCmd = (cs >= 0 && ce > cs) ? taskXml.Substring(cs + 9, ce - cs - 9).Trim() : "";
                    if (ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(taskCmd, out _))
                    {
                        using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", "/run /TN \"" + ElevatedTaskName + "\"") { CreateNoWindow = true, UseShellExecute = false }))
                            if (p != null) p.WaitForExit(3000);
                        return;
                    }
                    DiagLog.Record("KeyWatcher.LaunchTask", "Skipped untrusted OmenDeckElevated task path: " + taskCmd);
                }
            }
            catch (Exception ex) { DiagLog.Record("KeyWatcher.LaunchTask", ex); }
            try
            {
                if (File.Exists(exePath)) Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
            }
            catch (Exception ex) { DiagLog.Record("KeyWatcher.LaunchExe", ex); }
        }

        static void TrimSelf()
        {
            try
            {
                NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, true);
                NativeWin32.SetProcessWorkingSetSize(NativeWin32.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static int RunDaemon(string exePath)
        {
            bool created;
            using (var mutex = new Mutex(true, WatcherMutexName, out created))
            {
                if (!created) return 0;
                using (var stopEv = new EventWaitHandle(false, EventResetMode.ManualReset, StopEventName))
                {
                    OmenKeyWatcher.LoadAction();
                    TrimSelf();
                    if (!OmenKeyWatcher.HasEventSchema())
                    {
                        DiagLog.Record("KeyWatcher.Init", "hpqBEvnt WMI schema absent; exiting cleanly.");
                        return 0;
                    }

                    string st = "";
                    for (int i = 0; i < 6; i++)
                    {
                        if (OmenKeyWatcher.Start(out st)) break;
                        if (stopEv.WaitOne(4000)) return 0;
                    }

                    OmenKeyWatcher.Pressed += () =>
                    {
                        try
                        {
                            // Yield ONLY when an elevated main GUI is actively handling hpqBEvnt (not if GUI is standard-user).
                            try
                            {
                                using (var adminEv = EventWaitHandle.OpenExisting(AdminKeyActiveEventName))
                                {
                                    if (adminEv != null) return;
                                }
                            }
                            catch (WaitHandleCannotBeOpenedException) { }

                            OmenKeyWatcher.LoadAction();
                            if (OmenKeyWatcher.CurrentAction == OmenKeyAction.Off) return;
                            LaunchMainApp(exePath);
                            TrimSelf();
                        }
                        catch (Exception ex) { DiagLog.Record("KeyWatcher.Press", ex); }
                    };

                    TrimSelf();
                    var waitHandles = new WaitHandle[] { stopEv, OmenKeyWatcher.DroppedSignal };
                    var monoClock = Stopwatch.StartNew();
                    DateTime prevWallUtc = DateTime.UtcNow;
                    double prevMonoSec = 0;

                    while (true)
                    {
                        int signaled = WaitHandle.WaitAny(waitHandles, 15000);
                        if (signaled == 0) break;

                        DateTime nowUtc = DateTime.UtcNow;
                        double nowMonoSec = monoClock.Elapsed.TotalSeconds;
                        bool wokeFromSleep = ((nowUtc - prevWallUtc).TotalSeconds - (nowMonoSec - prevMonoSec)) > 6.0;
                        prevWallUtc = nowUtc;
                        prevMonoSec = nowMonoSec;

                        if (signaled == 1 || wokeFromSleep || !OmenKeyWatcher.IsActive)
                        {
                            if (wokeFromSleep && stopEv.WaitOne(600)) break;
                            string rst;
                            OmenKeyWatcher.Restart(out rst);
                            TrimSelf();
                        }
                    }

                    OmenKeyWatcher.Stop();
                }
            }
            return 0;
        }
    }

    static class SystemControls
    {
        public static bool SetRefreshRateRaw(uint hz)
        {
            var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
            if (!NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm)) return false;
            if (dm.dmDisplayFrequency == hz) return true;
            dm.dmDisplayFrequency = hz; dm.dmFields = NativeWin32.DM_DISPLAYFREQUENCY;
            return NativeWin32.ChangeDisplaySettingsExW(null, ref dm, IntPtr.Zero, 0, IntPtr.Zero) == 0;
        }

        public static bool SetRefreshRate(uint hz)
        {
            RollbackVault.EnsureBaselineCaptured();
            var dm = new NativeWin32.DEVMODEW(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
            uint prev = NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref dm) ? dm.dmDisplayFrequency : 144;
            bool ok = SetRefreshRateRaw(hz);
            if (ok && prev != hz) RollbackVault.PushUndo("Display -> " + hz + "Hz (from " + prev + "Hz)", () => SetRefreshRateRaw(prev));
            return ok;
        }

        public static bool SetBrightnessRaw(int pct)
        {
            pct = Math.Max(0, Math.Min(100, pct));
            try { using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (ManagementObject m in searcher.Get()) using (m) { m.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)pct }); return true; } } catch { }
            return false;
        }

        public static bool SetBrightness(int pct)
        {
            RollbackVault.EnsureBaselineCaptured();
            return SetBrightnessRaw(pct);
        }

        static readonly Dictionary<string, byte> _pinnedExeCache = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<int, byte> _checkedPinPids = new Dictionary<int, byte>();
        static readonly Dictionary<int, byte> _ecoPidsApplied = new Dictionary<int, byte>();
        static bool _memCompEnsured = false;
        static readonly string[] BackgroundEcoTargets = new[] { "brave", "chrome", "msedge", "firefox", "msedgewebview2", "SearchHost", "StartMenuExperienceHost", "Widgets", "WidgetService", "PhoneExperienceHost", "Discord", "Spotify", "OneNote" };
        internal static readonly string[] AutoPinProcessNames = new[] { "msedgewebview2", "brave", "chrome", "msedge", "firefox", "Discord", "Spotify", "Code", "StreamLite", "mpv", "vlc", "obs64", "WindowsTerminal", "SystemSettings", "ApplicationFrameHost" };

        static readonly HashSet<string> _userUnpinnedExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static void PinExeIfExists(RegistryKey k, string path, List<KeyValuePair<string, string>> batchModified = null)
        {
            if (string.IsNullOrEmpty(path) || _pinnedExeCache.ContainsKey(path) || _userUnpinnedExes.Contains(path) || !File.Exists(path)) return;
            object cur = k.GetValue(path);
            string curStr = cur != null ? cur.ToString() : "";
            _pinnedExeCache[path] = 1;
            if (curStr.IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (curStr.IndexOf("GpuPreference=1", StringComparison.OrdinalIgnoreCase) >= 0 && curStr.IndexOf("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase) >= 0) return;
            const string pinnedVal = "SwapEffectUpgradeEnable=1;GpuPreference=1;";
            string prevVal = cur != null ? curStr : null;
            RollbackVault.RecordGpuPrefBaseline(path, prevVal, pinnedVal);
            if (batchModified != null) batchModified.Add(new KeyValuePair<string, string>(path, prevVal));
            k.SetValue(path, pinnedVal, RegistryValueKind.String);
        }

        internal static bool PinExeIfExistsWith(IRollbackBackend backend, string path, List<KeyValuePair<string, string>> batchModified = null)
        {
            if (backend == null || string.IsNullOrEmpty(path) || _pinnedExeCache.ContainsKey(path) || _userUnpinnedExes.Contains(path) || !backend.FileExists(path)) return false;
            string cur = backend.GetHkcuString(RollbackVault.UserGpuPrefSubKey, path);
            string curStr = cur ?? "";
            _pinnedExeCache[path] = 1;
            if (curStr.IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (curStr.IndexOf("GpuPreference=1", StringComparison.OrdinalIgnoreCase) >= 0 && curStr.IndexOf("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            const string pinnedVal = "SwapEffectUpgradeEnable=1;GpuPreference=1;";
            RollbackVault.RecordGpuPrefBaseline(path, cur, pinnedVal);
            if (batchModified != null) batchModified.Add(new KeyValuePair<string, string>(path, cur));
            return backend.SetHkcuString(RollbackVault.UserGpuPrefSubKey, path, pinnedVal);
        }

        public static string ResolveExePathForApp(string appName, string hintPath = null)
        {
            if (!string.IsNullOrEmpty(hintPath) && File.Exists(hintPath))
            {
                string hintName = null;
                try { hintName = Path.GetFileNameWithoutExtension(hintPath); } catch { }
                if (string.Equals(hintName, appName, StringComparison.OrdinalIgnoreCase))
                    return hintPath;
            }
            try
            {
                foreach (var p in Process.GetProcessesByName(appName))
                {
                    try { string fn = p.MainModule.FileName; if (!string.IsNullOrEmpty(fn) && File.Exists(fn)) return fn; }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k != null)
                        foreach (string name in k.GetValueNames())
                            if (string.Equals(Path.GetFileNameWithoutExtension(name), appName, StringComparison.OrdinalIgnoreCase))
                                return name;
                }
            }
            catch { }
            return null;
        }

        public static bool ToggleExeIGpuPin(string appName, string hintPath, bool wantPin, out bool newPinned, out string msg)
        {
            newPinned = false;
            string exe = ResolveExePathForApp(appName, hintPath);
            if (string.IsNullOrEmpty(exe))
            {
                msg = string.Format("Cannot read executable path for '{0}' (protected or elevated process).", appName);
                return false;
            }
            try
            {
                RollbackVault.EnsureBaselineCaptured();
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k == null) { msg = "Unable to open DirectX UserGpuPreferences registry key."; return false; }
                    object prevObj = k.GetValue(exe);
                    string prevVal = prevObj != null ? prevObj.ToString() : null;
                    if (wantPin)
                    {
                        _userUnpinnedExes.Remove(exe);
                        _pinnedExeCache[exe] = 1;
                        const string pinnedVal = "SwapEffectUpgradeEnable=1;GpuPreference=1;";
                        RollbackVault.RecordGpuPrefBaseline(exe, prevVal, pinnedVal);
                        k.SetValue(exe, pinnedVal, RegistryValueKind.String);
                        newPinned = true;
                        msg = string.Format("Pinned {0}.exe -> Power Saving (iGPU) [Rollback Ready].", appName);
                    }
                    else
                    {
                        _userUnpinnedExes.Add(exe);
                        _pinnedExeCache.Remove(exe);
                        RollbackVault.RecordGpuPrefBaseline(exe, prevVal, null);
                        k.DeleteValue(exe, false);
                        newPinned = false;
                        msg = string.Format("Cleared iGPU lock on {0}.exe (restored Windows Auto GPU choice).", appName);
                    }
                    RollbackVault.PushUndo((wantPin ? "Pin iGPU: " : "Unpin iGPU: ") + appName, () =>
                    {
                        try
                        {
                            RollbackVault.TryRestoreGpuPrefEntry(new SystemRollbackBackend(), exe, prevVal);
                            if (prevVal != null && prevVal.IndexOf("GpuPreference=1", StringComparison.OrdinalIgnoreCase) >= 0) _userUnpinnedExes.Remove(exe);
                        }
                        catch { }
                    });
                    return true;
                }
            }
            catch (Exception ex) { msg = "iGPU pin failed: " + ex.Message; return false; }
        }

        public static bool PinShellsToIGpu()
        {
            _pinnedExeCache.Clear();
            RollbackVault.EnsureBaselineCaptured();
            var batchModified = new List<KeyValuePair<string, string>>();
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RollbackVault.UserGpuPrefSubKey))
                {
                    if (k == null) return false;
                    PinExeIfExists(k, @"C:\Windows\explorer.exe", batchModified);
                    PinExeIfExists(k, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "shellhost.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "ApplicationFrameHost.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Taskmgr.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"ImmersiveControlPanel\SystemSettings.exe"), batchModified);
                    string[] sysTargets = new[] { "ShellHost.exe", "StartMenuExperienceHost.exe", "SearchHost.exe", "TextInputHost.exe", "LockApp.exe", "Widgets.exe" };
                    try
                    {
                        string sysApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps");
                        if (Directory.Exists(sysApps))
                            foreach (string dir in Directory.GetDirectories(sysApps))
                                foreach (string exe in sysTargets)
                                    PinExeIfExists(k, Path.Combine(dir, exe), batchModified);
                    }
                    catch { }
                    string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string prog = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string prog86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                    PinExeIfExists(k, Path.Combine(prog, @"BraveSoftware\Brave-Browser\Application\brave.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(prog, @"Google\Chrome\Application\chrome.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(prog, @"Mozilla Firefox\firefox.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(prog86, @"Microsoft\Edge\Application\msedge.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(prog, @"VideoLAN\VLC\vlc.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(prog, @"mpv Player\mpv.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(localApp, @"Spotify\Spotify.exe"), batchModified);
                    PinExeIfExists(k, Path.Combine(localApp, @"Programs\Microsoft VS Code\Code.exe"), batchModified);
                    PinExeIfExists(k, System.Windows.Forms.Application.ExecutablePath, batchModified);
                    PinRunningAppsToKey(k, batchModified);
                    RollbackVault.PushUndo("Pin Shell/UI -> iGPU", () =>
                    {
                        try
                        {
                            var b = new SystemRollbackBackend();
                            for (int i = 0; i < batchModified.Count; i++)
                                RollbackVault.TryRestoreGpuPrefEntry(b, batchModified[i].Key, batchModified[i].Value);
                        }
                        catch { }
                    });
                }
                return true;
            }
            catch { return false; }
        }

        internal static bool PinShellsToIGpuWith(IRollbackBackend backend, IEnumerable<string> candidatePaths)
        {
            if (backend == null || candidatePaths == null) return false;
            _pinnedExeCache.Clear();
            RollbackVault.HasInitialBaseline = true;
            var batchModified = new List<KeyValuePair<string, string>>();
            foreach (string path in candidatePaths)
                PinExeIfExistsWith(backend, path, batchModified);
            if (batchModified.Count > 0)
            {
                RollbackVault.PushUndo("Pin Shell/UI -> iGPU", () =>
                {
                    for (int i = 0; i < batchModified.Count; i++)
                        RollbackVault.TryRestoreGpuPrefEntry(backend, batchModified[i].Key, batchModified[i].Value);
                });
            }
            return true;
        }

        public static void RestartExplorerCleanly()
        {
            PinShellsToIGpu();
            foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); p.WaitForExit(3000); } catch { } finally { p.Dispose(); } }
            Thread.Sleep(400);
            if (Process.GetProcessesByName("explorer").Length == 0) Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
        }

        public static bool SetIntelDpst(bool enable, bool recordUndo = true)
        {
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.MachineWideRegistryWrite, out _)) return false;
            string dispKey = HardwareProbe.GetIntelDispKey();
            if (dispKey == null) return false;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(dispKey, true))
                {
                    if (k == null || k.GetValue("FeatureTestControl") == null) return false;
                    int prev = Convert.ToInt32(k.GetValue("FeatureTestControl"));
                    int next = enable ? (prev & ~0x10) : (prev | 0x10);
                    if (next == prev) return true;
                    k.SetValue("FeatureTestControl", next, RegistryValueKind.DWord);
                    if (recordUndo) RollbackVault.PushUndo("Intel DPST -> " + (enable ? "ON" : "OFF"), () => SetIntelDpst(!enable, false));
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool SetDcPerfEpp(int eppPct, bool recordUndo = true)
        {
            RollbackVault.EnsureBaselineCaptured();
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.PowerCfgSystemScheme, out _)) return false;
            int clamped = Math.Max(0, Math.Min(100, eppPct));
            int prev = -1;
            IntPtr pSch = IntPtr.Zero;
            try
            {
                if (NativeWin32.PowerGetActiveScheme(IntPtr.Zero, out pSch) == 0 && pSch != IntPtr.Zero)
                {
                    Guid sch = (Guid)Marshal.PtrToStructure(pSch, typeof(Guid));
                    Guid sub = new Guid("54533251-82be-4824-96c1-47b60b740d00"), set = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863");
                    uint v;
                    if (NativeWin32.PowerReadDCValueIndex(IntPtr.Zero, ref sch, ref sub, ref set, out v) == 0) prev = (int)v;
                }
            }
            catch { }
            finally { if (pSch != IntPtr.Zero) NativeWin32.LocalFree(pSch); }
            bool ok = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 " + clamped)
                   & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
            if (ok && recordUndo && prev >= 0 && prev != clamped)
                RollbackVault.PushUndo("DC PERFEPP -> " + clamped + "%", () => SetDcPerfEpp(prev, false));
            return ok;
        }

        public static bool SetVariBrightRaw(int level)
        {
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.MachineWideRegistryWrite, out _)) return false;
            string dispKey = HardwareProbe.GetAmdDispKey();
            if (dispKey == null) return false;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(dispKey, true))
                {
                    if (k == null) return false;
                    k.SetValue("DalABMConfig", level, RegistryValueKind.DWord);
                    k.SetValue("Dal_UserVariBrightLevel", level, RegistryValueKind.DWord);
                    k.SetValue("PP_UserVariBrightLevel", level, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch { return false; }
        }

        public static bool SetVariBrightLevel(int level)
        {
            RollbackVault.EnsureBaselineCaptured();
            int prev = -1;
            string dispKey = HardwareProbe.GetAmdDispKey();
            if (dispKey != null) try { using (var k = Registry.LocalMachine.OpenSubKey(dispKey)) if (k != null && k.GetValue("DalABMConfig") != null) prev = Convert.ToInt32(k.GetValue("DalABMConfig")); } catch { }
            bool ok = SetVariBrightRaw(level);
            if (ok && prev >= 0 && prev != level) RollbackVault.PushUndo("AMD ABM Level -> L" + level, () => SetVariBrightRaw(prev));
            return ok;
        }

        public static bool SetWifiPowerSaving(bool savePower, bool recordUndo = true)
        {
            RollbackVault.EnsureBaselineCaptured();
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.PowerCfgSystemScheme, out _)) return false;
            string prevLpe = null, prevTx = null, prevUap = null, prevAmsdu = null;
            string wifiSub = HardwareProbe.GetWifiNicKey();
            bool wroteVendor = false;
            try
            {
                if (wifiSub != null)
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(wifiSub, true))
                    {
                        if (k != null && (k.GetValue("LowPowerEnable") != null || k.GetValue("TxPowerLevel") != null))
                        {
                            prevLpe = Convert.ToString(k.GetValue("LowPowerEnable"));
                            prevTx = Convert.ToString(k.GetValue("TxPowerLevel"));
                            prevUap = Convert.ToString(k.GetValue("UAPSDSupport"));
                            prevAmsdu = Convert.ToString(k.GetValue("AMSDUTx"));
                            k.SetValue("LowPowerEnable", savePower ? "1" : "0", RegistryValueKind.String);
                            k.SetValue("TxPowerLevel", savePower ? "1" : "0", RegistryValueKind.String);
                            k.SetValue("UAPSDSupport", savePower ? "1" : "0", RegistryValueKind.String);
                            k.SetValue("AMSDUTx", savePower ? "0" : "1", RegistryValueKind.String);
                            wroteVendor = true;
                        }
                    }
                }
                bool okPwr = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 19cbb8fa-5279-450e-9fac-8a3d5fedd0c1 12bbebe6-58d6-4636-95bb-3217ef867c1a " + (savePower ? "2" : "0"))
                          && RunHidden("powercfg", "/setactive SCHEME_CURRENT");
                bool okNic = !wroteVendor || RunHidden("powershell", "-NoProfile -Command \"Get-NetAdapter | Where-Object { $_.MediaType -match '802\\.11|Wireless' -or $_.PhysicalMediaType -match '802\\.11|Wireless' } | Restart-NetAdapter -Confirm:$false\"");
                if (!okPwr || !okNic)
                {
                    if (wroteVendor && wifiSub != null)
                        using (var kr = Registry.LocalMachine.OpenSubKey(wifiSub, true))
                            if (kr != null) { if (prevLpe != null) kr.SetValue("LowPowerEnable", prevLpe); if (prevTx != null) kr.SetValue("TxPowerLevel", prevTx); if (prevUap != null) kr.SetValue("UAPSDSupport", prevUap); if (prevAmsdu != null) kr.SetValue("AMSDUTx", prevAmsdu); }
                    return false;
                }
                if (recordUndo) RollbackVault.PushUndo("Wi-Fi -> " + (savePower ? "Power Saver" : "Max Perf"), () => SetWifiPowerSaving(!savePower, false));
                return true;
            }
            catch { return false; }
        }

        public static int GetProfileFloorRpm(int modeIdx, int minUnit, int maxUnit)
        {
            int lo = minUnit * 100, hi = maxUnit * 100;
            if (HpWmiBios.FanScaleIsPercent)
            {
                int pct = modeIdx == 0 ? Math.Max(minUnit, 30) : modeIdx == 1 ? Math.Max(minUnit, 42) : modeIdx == 2 ? Math.Max(minUnit, 60) : minUnit;
                return Math.Max(lo, Math.Min(hi, pct * 100));
            }
            int raw = modeIdx == 0 ? 1800 : modeIdx == 1 ? 2400 : modeIdx == 2 ? 3600 : lo;
            return Math.Max(lo, Math.Min(hi, raw));
        }

        public static int EvaluateProfileCurveRpm(int modeIdx, int maxTempC, int prevTargetRpm, int minUnit, int maxUnit)
        {
            if (modeIdx == 3) return EvaluateSmartCurveRpm(maxTempC, prevTargetRpm, minUnit, maxUnit);
            int lo = minUnit * 100, hi = maxUnit * 100;
            int floor = GetProfileFloorRpm(modeIdx, minUnit, maxUnit);
            if (HpWmiBios.FanScaleIsPercent)
            {
                int span = Math.Max(10, maxUnit - minUnit);
                int pctTarget = maxTempC <= 52 ? (floor / 100) :
                                maxTempC <= 65 ? Math.Max(floor / 100, minUnit + span * 35 / 100) :
                                maxTempC <= 76 ? Math.Max(floor / 100, minUnit + span * 65 / 100) :
                                maxTempC <= 84 ? Math.Min(maxUnit, minUnit + span * 85 / 100) : maxUnit;
                if (prevTargetRpm > pctTarget * 100 && maxTempC > (pctTarget >= 80 ? 78 : 62)) return Math.Max(floor, prevTargetRpm);
                return Math.Max(floor, Math.Min(hi, pctTarget * 100));
            }
            int target;
            if (modeIdx == 0) // Eco: 1800 RPM whisper floor
            {
                target = maxTempC <= 55 ? floor :
                         maxTempC <= 68 ? Math.Max(floor, 2500) :
                         maxTempC <= 78 ? Math.Max(floor, 3400) :
                         maxTempC <= 86 ? Math.Min(hi, 4400) : hi;
                if (prevTargetRpm > target)
                {
                    int th = prevTargetRpm <= 2500 ? 52 : prevTargetRpm <= 3400 ? 65 : prevTargetRpm <= 4400 ? 75 : 83;
                    if (maxTempC > th) return Math.Max(floor, prevTargetRpm);
                }
            }
            else if (modeIdx == 2) // Perf: 3600 RPM active airflow floor
            {
                target = maxTempC <= 50 ? floor :
                         maxTempC <= 62 ? Math.Max(floor, 4200) :
                         maxTempC <= 72 ? Math.Max(floor, 5000) :
                         maxTempC <= 80 ? Math.Min(hi, 5800) : hi;
                if (prevTargetRpm > target)
                {
                    int th = prevTargetRpm <= 4200 ? 47 : prevTargetRpm <= 5000 ? 59 : prevTargetRpm <= 5800 ? 69 : 77;
                    if (maxTempC > th) return Math.Max(floor, prevTargetRpm);
                }
            }
            else // Balanced: 2400 RPM cool idle floor
            {
                target = maxTempC <= 50 ? floor :
                         maxTempC <= 62 ? Math.Max(floor, 3000) :
                         maxTempC <= 72 ? Math.Max(floor, 3900) :
                         maxTempC <= 82 ? Math.Min(hi, 4900) : hi;
                if (prevTargetRpm > target)
                {
                    int th = prevTargetRpm <= 3000 ? 47 : prevTargetRpm <= 3900 ? 59 : prevTargetRpm <= 4900 ? 69 : 79;
                    if (maxTempC > th) return Math.Max(floor, prevTargetRpm);
                }
            }
            return Math.Max(floor, Math.Min(hi, target));
        }

        public static int EvaluateSmartCurveRpm(int maxTempC, int prevTargetRpm, int minUnit, int maxUnit)
        {
            return CustomFanCurveStore.EvaluateRpm(maxTempC, prevTargetRpm, minUnit, maxUnit);
        }

        public static bool SetPowerOverlay(bool bestEfficiency)
        {
            try
            {
                Guid g = bestEfficiency
                    ? new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a")  // Best Power Efficiency
                    : Guid.Empty;                                          // Balanced
                return NativeWin32.PowerSetActiveOverlayScheme(g) == 0;
            }
            catch { return false; }
        }

        public static bool SetDcPowerPreset(string preset, bool recordUndo = true)
        {
            RollbackVault.EnsureBaselineCaptured();
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.PowerCfgSystemScheme, out _)) return false;
            if (preset == "UltraBattery")
            {
                SetPowerOverlay(true);
                EnsureMemoryCompressionEnabled();
                bool ok = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR be337238-0d82-4146-a960-4f3749d470c7 0")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 95")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6864 85")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6865 85")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR bc5038f7-23e0-4960-96da-33abaf5935ec 60")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR LATENCYHINTPERF 0")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 94d3a615-a899-4ac5-ae2b-e4d8f634367f 0")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PCIEXPRESS ee12f906-d277-404b-b6da-e5fa1a576df5 2")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 1")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_DISK 0b2d69d7-a2a1-449c-9680-f91c70521c60 2")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c36f0eb4-2988-4a70-8eee-0884fc2c2433 500")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c42b79aa-aa3a-484b-a98f-2cf32aa90a28 30")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT de830923-a562-41af-a086-e3a2c6bad2da e69653ca-cf7f-4f05-aa73-cb833fa90ad4 100");
                ok = ok & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
                if (recordUndo && ok) RollbackVault.PushUndo("DC Scheme -> " + preset, () => SetDcPowerPreset("BalancedDC", false));
                return ok;
            }
            else if (preset == "BalancedDC")
            {
                SetPowerOverlay(false);
                bool ok = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR be337238-0d82-4146-a960-4f3749d470c7 4")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 70")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR bc5038f7-23e0-4960-96da-33abaf5935ec 85")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR LATENCYHINTPERF 30")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c36f0eb4-2988-4a70-8eee-0884fc2c2433 200")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c42b79aa-aa3a-484b-a98f-2cf32aa90a28 15")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT de830923-a562-41af-a086-e3a2c6bad2da e69653ca-cf7f-4f05-aa73-cb833fa90ad4 30");
                ok = ok & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
                if (recordUndo && ok) RollbackVault.PushUndo("DC Scheme -> " + preset, () => SetDcPowerPreset("UltraBattery", false));
                return ok;
            }
            else if (preset == "PerfDC")
            {
                try { NativeWin32.PowerSetActiveOverlayScheme(new Guid("ded574b5-45a0-4f42-8737-46345c09c238")); } catch { }
                bool ok = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR be337238-0d82-4146-a960-4f3749d470c7 2")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR 36687f9e-e3a5-4dbf-b1dc-15eb381c6863 25")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR bc5038f7-23e0-4960-96da-33abaf5935ec 100")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR LATENCYHINTPERF 99")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c36f0eb4-2988-4a70-8eee-0884fc2c2433 50")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT 2e601130-5351-4d9d-8e04-252966bad054 c42b79aa-aa3a-484b-a98f-2cf32aa90a28 0")
                    & RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT de830923-a562-41af-a086-e3a2c6bad2da e69653ca-cf7f-4f05-aa73-cb833fa90ad4 20");
                ok = ok & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
                if (recordUndo && ok) RollbackVault.PushUndo("DC Scheme -> " + preset, () => SetDcPowerPreset("UltraBattery", false));
                return ok;
            }
            return false;
        }

        public static string EnsureOmenHubPausedForFanOverride()
        {
            string _;
            if (!PrivilegeBoundary.Check(PrivilegeOp.ManageBackgroundServices, out _)) return "";
            bool found = false;
            foreach (string name in new[] { "OmenCommandCenterBackground", "OverlayHelper", "OMENOverlay", "OmenCap" })
            {
                var procs = Process.GetProcessesByName(name);
                if (procs.Length > 0) found = true;
                foreach (var p in procs) p.Dispose();
            }
            if (!found) return "";
            string msg;
            return ToggleOmenHubBackground(true, out msg) ? " (paused OGH/OmenCap conflict)" : "";
        }

        public static bool ToggleOmenHubBackground(bool stop)
        {
            string _;
            return ToggleOmenHubBackground(stop, out _);
        }

        public static bool ToggleOmenHubBackground(bool stop, out string msg)
        {
            if (!PrivilegeBoundary.Check(PrivilegeOp.ManageBackgroundServices, out msg))
                return false;
            return ToggleOmenHubBackgroundWith(new SystemRollbackBackend(), stop, out msg);
        }

        internal static void ToggleOmenHubBackgroundWith(IRollbackBackend backend, bool stop)
        {
            string _;
            ToggleOmenHubBackgroundWith(backend, stop, out _);
        }

        internal static bool ToggleOmenHubBackgroundWith(IRollbackBackend backend, bool stop, out string msg)
        {
            if (backend == null) { msg = "System backend unavailable."; return false; }
            if (!backend.IsUserAdmin)
            {
                msg = "Privilege boundary blocked 'Pause/Resume OMEN Hub service & tasks': requires Administrator elevation.";
                return false;
            }
            string flag = backend.PauseFlagPath;
            string sid = backend.GetCurrentUserSid() ?? "";

            if (stop)
            {
                if (!backend.FlagExists(flag))
                {
                    bool ov1 = !string.IsNullOrEmpty(sid) && backend.IsScheduledTaskEnabled("OmenOverlay-sid-" + sid);
                    bool ov2 = !string.IsNullOrEmpty(sid) && backend.IsScheduledTaskEnabled("OmenOverlayCustomEvent-sid-" + sid);
                    bool svc = backend.IsServiceRunning("HPOmenCap");
                    if (!backend.WriteFlagText(flag, string.Format("Overlay={0};OverlayCustom={1};Svc={2}", ov1 ? 1 : 0, ov2 ? 1 : 0, svc ? 1 : 0)))
                    {
                        msg = "Failed to persist OMEN Hub pause state before stopping services.";
                        return false;
                    }
                }
                if (!string.IsNullOrEmpty(sid))
                {
                    backend.DisableAndEndTask("OmenOverlay-sid-" + sid);
                    backend.DisableAndEndTask("OmenOverlayCustomEvent-sid-" + sid);
                }
                backend.StopServiceAndKillOgh("HPOmenCap");
                msg = "Paused OMEN Hub background processes.";
                return true;
            }

            string raw = backend.ReadFlagText(flag);
            backend.DeleteFlagFile(flag);
            if (string.IsNullOrWhiteSpace(raw))
            {
                bool startedFallback = backend.StartService("HPOmenCap");
                msg = startedFallback
                    ? "Launched OMEN Hub background service (HPOmenCap)."
                    : "Failed to start HPOmenCap service (not installed or access denied).";
                return startedFallback;
            }

            bool restoreOv1 = false, restoreOv2 = false, restoreSvc = false;
            foreach (string part in raw.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq).Trim();
                string v = part.Substring(eq + 1).Trim();
                if (k == "Overlay") restoreOv1 = (v == "1");
                else if (k == "OverlayCustom") restoreOv2 = (v == "1");
                else if (k == "Svc") restoreSvc = (v == "1");
            }

            bool anyFailed = false;
            if (!string.IsNullOrEmpty(sid))
            {
                if (restoreOv1 && !backend.EnableTask("OmenOverlay-sid-" + sid, true)) anyFailed = true;
                if (restoreOv2 && !backend.EnableTask("OmenOverlayCustomEvent-sid-" + sid, false)) anyFailed = true;
            }
            if (restoreSvc && !backend.StartService("HPOmenCap")) anyFailed = true;
            msg = anyFailed
                ? "OMEN Hub resume completed with one or more task/service start errors."
                : "Resumed previously active OMEN Hub background services.";
            return !anyFailed;
        }

        public static int ThrottleProcessByName(string procName, bool enable)
        {
            int count = 0;
            foreach (var p in Process.GetProcessesByName(procName))
            {
                try
                {
                    if (NativeWin32.SetEcoQoS(p.Id, enable))
                    {
                        count++;
                        if (enable) { if (!RollbackVault.ModifiedEcoPids.Contains(p.Id)) RollbackVault.ModifiedEcoPids.Add(p.Id); }
                        else RollbackVault.ModifiedEcoPids.Remove(p.Id);
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
            return count;
        }

        public static void EnsureMemoryCompressionEnabled()
        {
            if (_memCompEnsured) return;
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.PowerCfgSystemScheme, out _)) return;
            _memCompEnsured = true;
            try
            {
                RunHidden("powershell.exe", "-NoProfile -Command \"Enable-MMAgent -MemoryCompression -PageCombining\"");
            }
            catch { }
        }

        static void PinRunningAppsToKey(RegistryKey k, List<KeyValuePair<string, string>> batchModified = null)
        {
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id <= 4) continue;
                    string pn = p.ProcessName;
                    bool isNamed = Array.Exists(AutoPinProcessNames, n => string.Equals(n, pn, StringComparison.OrdinalIgnoreCase));
                    if (!isNamed && p.MainWindowHandle == IntPtr.Zero) continue;
                    PinExeIfExists(k, p.MainModule.FileName, batchModified);
                }
                catch { }
                finally { p.Dispose(); }
            }
        }

        /// <summary>
        /// Incrementally pins newly launched GUI apps to the iGPU and applies EcoQoS to background drainers while sparing the active foreground window.
        /// </summary>
        public static void GuardNewAppsOnBattery()
        {
            RollbackVault.EnsureBaselineCaptured();
            try
            {
                uint fgPid = 0;
                IntPtr fg = NativeWin32.GetForegroundWindow();
                if (fg != IntPtr.Zero) NativeWin32.GetWindowThreadProcessId(fg, out fgPid);
                using (var k = Registry.CurrentUser.CreateSubKey(RollbackVault.UserGpuPrefSubKey))
                {
                    foreach (var p in Process.GetProcesses())
                    {
                        try
                        {
                            if (p.Id <= 4) continue;
                            string pn = p.ProcessName;
                            if (k != null && !_checkedPinPids.ContainsKey(p.Id))
                            {
                                _checkedPinPids[p.Id] = 1;
                                if (p.MainWindowHandle != IntPtr.Zero || Array.Exists(AutoPinProcessNames, n => string.Equals(n, pn, StringComparison.OrdinalIgnoreCase)))
                                {
                                    string exe = p.MainModule.FileName;
                                    if (!_pinnedExeCache.ContainsKey(exe)) PinExeIfExists(k, exe);
                                }
                            }
                            if ((uint)p.Id != fgPid && !_ecoPidsApplied.ContainsKey(p.Id) && Array.Exists(BackgroundEcoTargets, n => string.Equals(n, pn, StringComparison.OrdinalIgnoreCase)))
                            {
                                _ecoPidsApplied[p.Id] = 1;
                                if (NativeWin32.SetEcoQoS(p.Id, true) && !RollbackVault.ModifiedEcoPids.Contains(p.Id))
                                    RollbackVault.ModifiedEcoPids.Add(p.Id);
                            }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                if (_ecoPidsApplied.Count > 512) _ecoPidsApplied.Clear();
                if (_checkedPinPids.Count > 512) _checkedPinPids.Clear();
            }
            catch { }
        }

        internal static void GuardNewAppsOnBatteryWith(IRollbackBackend backend, IEnumerable<string> newCandidateExePaths)
        {
            if (backend == null || newCandidateExePaths == null) return;
            RollbackVault.HasInitialBaseline = true;
            foreach (string exe in newCandidateExePaths)
            {
                if (!string.IsNullOrEmpty(exe) && !_pinnedExeCache.ContainsKey(exe))
                    PinExeIfExistsWith(backend, exe);
            }
        }

        public static bool HasHibernateSupport()
        {
            try { return NativeWin32.IsPwrHibernateAllowed(); } catch { return false; }
        }

        public static int GetLidActionDc()
        {
            IntPtr ps = IntPtr.Zero;
            try
            {
                if (NativeWin32.PowerGetActiveScheme(IntPtr.Zero, out ps) == 0 && ps != IntPtr.Zero)
                {
                    Guid sc = (Guid)Marshal.PtrToStructure(ps, typeof(Guid));
                    Guid sub = new Guid("4f971e89-eebd-4455-a8de-9e59040e7347");
                    Guid set = new Guid("5ca83367-6e45-459f-a27b-476b1d01c936");
                    uint v;
                    if (NativeWin32.PowerReadDCValueIndex(IntPtr.Zero, ref sc, ref sub, ref set, out v) == 0) return (int)v;
                }
            }
            catch { }
            finally { if (ps != IntPtr.Zero) NativeWin32.LocalFree(ps); }
            return -1;
        }

        public static bool SetLidHibernateOnDc(bool hibernate, out string detail)
        {
            string _; if (!PrivilegeBoundary.Check(PrivilegeOp.PowerCfgSystemScheme, out _)) { detail = "Admin Required"; return false; }
            if (hibernate && !HasHibernateSupport()) { detail = "Hibernate unavailable on this laptop (run 'powercfg /h on')"; return false; }
            int prev = GetLidActionDc();
            int target = hibernate ? 2 : 1;
            if (prev == target) { detail = hibernate ? "Lid DC=Hibernate" : "Lid DC=Sleep"; return true; }
            bool ok = RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_BUTTONS LIDACTION " + target)
                   & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
            if (ok && prev >= 0 && prev != target)
                RollbackVault.PushUndo("Lid Action DC -> " + (target == 2 ? "Hibernate" : "Sleep"), () => SetLidActionRaw(prev));
            detail = ok ? (hibernate ? "Lid DC -> Hibernate (No S0ix burn)" : "Lid DC -> Sleep") : "powercfg LIDACTION failed";
            return ok;
        }

        static bool SetLidActionRaw(int action)
        {
            return RunHidden("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_BUTTONS LIDACTION " + action)
                & RunHidden("powercfg", "/setactive SCHEME_CURRENT");
        }

        public static int ApplyBackgroundEcoQoS()
        {
            int total = 0;
            foreach (string name in BackgroundEcoTargets)
                total += ThrottleProcessByName(name, true);
            return total;
        }

        public static bool KillProcessSafe(int pid, string name, out string message)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    if (!p.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)) { message = "Process PID changed; skipped."; return false; }
                    p.Kill(); message = "Ended " + name + " (PID " + pid + ")."; return true;
                }
            }
            catch (Exception ex) { message = "Could not end " + name + ": " + ex.Message; return false; }
        }

        public static bool RegisterElevatedXmlTask(string taskName, string exePath, string arguments, bool onLogon, bool restartOnFailure)
        {
            try
            {
                string user = Environment.UserDomainName + "\\" + Environment.UserName;
                string trigXml = onLogon ? "<Triggers><LogonTrigger><Enabled>true</Enabled></LogonTrigger></Triggers>" : "<Triggers />";
                string restartXml = restartOnFailure ? "<RestartOnFailure><Interval>PT1M</Interval><Count>999</Count></RestartOnFailure>" : "";
                string xml = string.Format(@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  {1}
  <Principals><Principal id=""Author""><UserId>{0}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>false</AllowHardTerminate><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit>{2}</Settings>
  <Actions Context=""Author""><Exec><Command>{3}</Command><Arguments>{4}</Arguments></Exec></Actions>
</Task>",
                    System.Security.SecurityElement.Escape(user),
                    trigXml,
                    restartXml,
                    System.Security.SecurityElement.Escape(exePath),
                    System.Security.SecurityElement.Escape(arguments ?? ""));
                string tmpXml = Path.Combine(Path.GetTempPath(), "omendeck_task_" + taskName + "_" + Process.GetCurrentProcess().Id + ".xml");
                File.WriteAllText(tmpXml, xml, Encoding.Unicode);
                bool ok = RunHidden("schtasks.exe", "/create /tn \"" + taskName + "\" /xml \"" + tmpXml + "\" /f");
                try { File.Delete(tmpXml); } catch { }
                return ok;
            }
            catch { return false; }
        }

        public static bool InstallElevatedTaskAndShortcut()
        {
            string _;
            return InstallElevatedTaskAndShortcut(out _);
        }

        public static bool InstallElevatedTaskAndShortcut(out string msg)
        {
            if (!PrivilegeBoundary.Check(PrivilegeOp.InstallScheduledTask, out msg)) return false;
            string rawExe = System.Windows.Forms.Application.ExecutablePath;
            if (!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(rawExe, out msg))
            {
                PrivilegeBoundary.RecordAudit("DENIED task install: " + msg);
                return false;
            }
            string exe = Path.GetFullPath(rawExe);
            string baseDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
            if (!exe.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            {
                msg = "Blocked: Executable path mismatch with application base directory.";
                PrivilegeBoundary.RecordAudit("DENIED task install: invalid path " + exe);
                return false;
            }

            bool ok = RegisterElevatedXmlTask("OmenDeckElevated", exe, "--elevated-ui", false, false);
            if (ok)
            {
                PrivilegeBoundary.RecordAudit("Installed narrow task -> " + exe + " --elevated-ui");
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string ps = "$w=New-Object -ComObject WScript.Shell; $s=$w.CreateShortcut('" + Path.Combine(desktop, "OmenDeck.lnk").Replace("'", "''") +
                            "'); $s.TargetPath='schtasks.exe'; $s.Arguments='/run /tn OmenDeckElevated'; $s.IconLocation='" + exe.Replace("'", "''") + ",0'; $s.WindowStyle=7; $s.Save()";
                RunHidden("powershell.exe", "-NoProfile -Command \"" + ps + "\"");
                msg = "Created OmenDeckElevated task + Desktop OmenDeck.lnk.";
            }
            else
            {
                msg = "Failed to register OmenDeckElevated scheduled task.";
            }
            return ok;
        }

        internal static void KillProcessTree(Process p)
        {
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    var psi = new ProcessStartInfo("taskkill.exe", "/T /F /PID " + p.Id)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var tk = Process.Start(psi))
                    {
                        if (tk != null) tk.WaitForExit(3000);
                    }
                }
            }
            catch { }
            try { if (!p.HasExited) p.Kill(); } catch { }
            try { p.WaitForExit(1000); } catch { }
        }

        internal static string RunCaptureWithTimeout(string fileName, string args, int timeoutMs, out int exitCode, out bool timedOut)
        {
            exitCode = -1;
            timedOut = false;
            try
            {
                var psi = new ProcessStartInfo(fileName, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    var stdout = new StringBuilder();
                    p.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data != null) lock (stdout) stdout.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += (s, e) => { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        timedOut = true;
                        KillProcessTree(p);
                        return "";
                    }
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                    lock (stdout) return stdout.ToString();
                }
            }
            catch { return ""; }
        }

        public static bool RunHidden(string file, string args)
        {
            try { using (var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false })) if (p != null) { p.WaitForExit(9000); return p.ExitCode == 0; } } catch { }
            return false;
        }
    }

    /// <summary>Persistent per-rule toggles for automated AC/DC power, thermal, and UI policies.</summary>
    static class AcDcAutoPolicy
    {
        public static bool MasterEnabled = true;
        public static bool AutoRefreshHz = true;
        public static bool AutoPowerOverlay = true;
        public static bool AutoThermalProfile = true;
        public static bool AutoKbdOffOnDc = true;
        public static bool AutoSlowPollOnDc = true;
        public static bool AutoEcoAppsOnDc = true;
        public static bool AutoAcDropAlert = true;
        public static bool AutoLidHibernateOnDc = false;

        static readonly string PrefsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"OmenDeck\power_prefs.ini");

        public static void Load()
        {
            try
            {
                if (!File.Exists(PrefsPath)) return;
                foreach (string line in File.ReadAllLines(PrefsPath))
                {
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    bool b; if (!bool.TryParse(v, out b)) continue;
                    if (k == "AutoAcDc") MasterEnabled = b;
                    else if (k == "AutoRefreshAcDc") AutoRefreshHz = b;
                    else if (k == "AutoOverlayAcDc") AutoPowerOverlay = b;
                    else if (k == "AutoThermalAcDc") AutoThermalProfile = b;
                    else if (k == "AutoKbdOffDc") AutoKbdOffOnDc = b;
                    else if (k == "AutoPollAcDc") AutoSlowPollOnDc = b;
                    else if (k == "AutoEcoAppsDc") AutoEcoAppsOnDc = b;
                    else if (k == "AutoAcDropAlert") AutoAcDropAlert = b;
                    else if (k == "AutoLidHibDc") AutoLidHibernateOnDc = b;
                }
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PrefsPath));
                var sb = new StringBuilder();
                sb.AppendLine("AutoAcDc=" + MasterEnabled);
                sb.AppendLine("AutoRefreshAcDc=" + AutoRefreshHz);
                sb.AppendLine("AutoOverlayAcDc=" + AutoPowerOverlay);
                sb.AppendLine("AutoThermalAcDc=" + AutoThermalProfile);
                sb.AppendLine("AutoKbdOffDc=" + AutoKbdOffOnDc);
                sb.AppendLine("AutoPollAcDc=" + AutoSlowPollOnDc);
                sb.AppendLine("AutoEcoAppsDc=" + AutoEcoAppsOnDc);
                sb.AppendLine("AutoAcDropAlert=" + AutoAcDropAlert);
                sb.AppendLine("AutoLidHibDc=" + AutoLidHibernateOnDc);
                File.WriteAllText(PrefsPath, sb.ToString());
            }
            catch (Exception ex) { DiagLog.Record("Core.Catch", ex); }
        }

        public static int ActiveCount()
        {
            int n = 0;
            if (AutoRefreshHz) n++;
            if (AutoPowerOverlay) n++;
            if (AutoThermalProfile) n++;
            if (AutoKbdOffOnDc) n++;
            if (AutoSlowPollOnDc) n++;
            if (AutoEcoAppsOnDc) n++;
            if (AutoAcDropAlert) n++;
            if (AutoLidHibernateOnDc) n++;
            return n;
        }
    }
}
