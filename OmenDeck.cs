using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("OmenDeck")]
[assembly: AssemblyDescription("Open-Source Zero-WinRing0 HP OMEN & Victus Power, Thermal & Wakeup Commander")]
[assembly: AssemblyProduct("OmenDeck")]
[assembly: AssemblyCopyright("Copyright (c) 2026 OmenDeck Contributors (MIT License)")]
[assembly: AssemblyVersion("1.4.2.0")]
[assembly: AssemblyFileVersion("1.4.2.0")]

namespace OmenDeck
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try { NativeWin32.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { NativeWin32.SetProcessDPIAware(); } catch { } }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => NativeWin32.WriteCrashLog("UIThread", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { HpWmiBios.RecoverOnExit(); HpWmiBios.RecoverBatteryChargeOnStartOrExit(); NativeWin32.WriteCrashLog("AppDomain", e.ExceptionObject as Exception); };

            bool snapshot = false;
            bool selfAudit = false;
            bool testControls = false;
            bool diagExport = false;
            bool elevatedUiOnly = false;
            bool waitMutex = false;
            bool startInTray = false;
            bool keyWatcherMode = false;
            bool installKeyWatcher = false;
            bool removeKeyWatcher = false;
            bool auditUi = false;
            string screenshotPath = null;
            string tabsDir = null;
            string muxShot = null;
            string flyoutShot = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--elevated-ui") { elevatedUiOnly = true; break; }
                if (args[i] == "--key-watcher") { keyWatcherMode = true; break; }
                if (args[i] == "--install-key-watcher") { installKeyWatcher = true; break; }
                if (args[i] == "--remove-key-watcher") { removeKeyWatcher = true; break; }
                if (args[i] == "--elevated-wait") { waitMutex = true; }
                else if (args[i] == "--tray") { startInTray = true; }
                else if (args[i] == "--snapshot") snapshot = true;
                else if (args[i] == "--self-audit") selfAudit = true;
                else if (args[i] == "--test-controls") testControls = true;
                else if (args[i] == "--audit-ui") auditUi = true;
                else if (args[i] == "--diag") diagExport = true;
                else if (args[i] == "--screenshot" && i + 1 < args.Length) screenshotPath = args[++i];
                else if (args[i] == "--screenshot-tabs" && i + 1 < args.Length) tabsDir = args[++i];
                else if (args[i] == "--screenshot-mux" && i + 1 < args.Length) muxShot = args[++i];
                else if (args[i] == "--screenshot-flyout" && i + 1 < args.Length) flyoutShot = args[++i];
            }

            if (elevatedUiOnly) { snapshot = false; selfAudit = false; testControls = false; auditUi = false; diagExport = false; screenshotPath = null; tabsDir = null; flyoutShot = null; }

            if (keyWatcherMode) return KeyWatcherHost.RunDaemon(Application.ExecutablePath);
            if (installKeyWatcher)
            {
                string kwMsg;
                bool kwOk = KeyWatcherHost.InstallTask(Application.ExecutablePath, out kwMsg);
                Console.WriteLine(kwMsg);
                return kwOk ? 0 : 1;
            }
            if (removeKeyWatcher)
            {
                string kwMsg;
                bool kwOk = KeyWatcherHost.RemoveTask(out kwMsg);
                Console.WriteLine(kwMsg);
                return kwOk ? 0 : 1;
            }

            if (testControls)
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                Console.WriteLine("=== OMENDECK LIVE CONTROL VERIFY ===");
                Console.WriteLine("Admin=" + HpWmiBios.IsUserAdmin());
                int minU, maxU; HpWmiBios.ProbeFanTableBounds(out minU, out maxU);
                int fc = HpWmiBios.GetFanCount();
                string fanRng = HpWmiBios.FanScaleIsPercent
                    ? string.Format("{0}%-{1}%", minU, maxU)
                    : string.Format("{0}00-{1}00 RPM", minU, maxU);
                Console.WriteLine(string.Format("FanCount={0} Bounds={1} LUT=[{2}]", fc, fanRng, HpWmiBios.FanLutSummary));
                int r0, g0; HpWmiBios.GetFanRpms(fc, out r0, out g0);
                Console.WriteLine(string.Format("Baseline RPM={0}/{1}", r0, g0));
                string dMax, dEco, dPerf, dBal, dRst;
                bool okMax = HpWmiBios.SetMaxFanVerified(true, maxU, out dMax); uint rcMax = HpWmiBios.LastReturnCode;
                Thread.Sleep(3500);
                int rMax, gMax; HpWmiBios.GetFanRpms(fc, out rMax, out gMax);
                Console.WriteLine(string.Format("SetMaxFan(ON,{0})={1} RC={2} -> RPM={3}/{4} [{5}]", maxU, okMax, rcMax, rMax, gMax, dMax));
                int testManScaled = HpWmiBios.FanScaleIsPercent ? Math.Min(maxU, Math.Max(minU, 60)) * 100 : Math.Min(maxU * 100, Math.Max(minU * 100, 4000));
                bool okMan = HpWmiBios.SetManualFanRpm(testManScaled, testManScaled, minU, maxU); uint rcMan = HpWmiBios.LastReturnCode;
                Thread.Sleep(3500);
                int rMan, gMan; HpWmiBios.GetFanRpms(fc, out rMan, out gMan);
                Console.WriteLine(string.Format("SetManualFan({0})={1} RC={2} -> RPM={3}/{4}", HpWmiBios.FanScaleIsPercent ? ((testManScaled / 100) + "%") : (testManScaled + ""), okMan, rcMan, rMan, gMan));
                bool okEco = HpWmiBios.SetThermalModeVerified(0, out dEco); uint rcEco = HpWmiBios.LastReturnCode;
                bool okPerf = HpWmiBios.SetThermalModeVerified(2, out dPerf); uint rcPerf = HpWmiBios.LastReturnCode;
                bool okBal = HpWmiBios.SetThermalModeVerified(1, out dBal); uint rcBal = HpWmiBios.LastReturnCode;
                bool okRst = HpWmiBios.SetMaxFanVerified(false, maxU, out dRst) & HpWmiBios.SetThermalMode(1);
                Console.WriteLine(string.Format("ThermalMode Eco={0}(rc={1} {2}) Perf={3}(rc={4} {5}) Bal={6}(rc={7} {8}) ResetAuto={9} ({10})", okEco, rcEco, dEco, okPerf, rcPerf, dPerf, okBal, rcBal, dBal, okRst, dRst));
                Console.WriteLine("ChargeModeProbe=" + HpWmiBios.ProbeBatteryChargeModeReadOnly());
                Console.WriteLine("MuxProbe=" + HpWmiBios.ProbeMuxReadOnly());
                string okSt; bool okKey = OmenKeyWatcher.ProbeStartStop(out okSt);
                Console.WriteLine("OmenKeyProbe=" + okKey + " (" + okSt + ")");
                Color[] _z; int _kt; string _ks;
                Console.WriteLine("RgbProbe=" + (HpWmiBios.GetRgbZones(out _z, out _kt, out _ks) ? _ks : ("NoRGB: " + _ks)));
                string prevFanMode; int prevFanRpm; bool hadFanState = FanStateStore.Load(out prevFanMode, out prevFanRpm);
                FanStateStore.Save("Manual", 9500);
                string rtMode; int rtRpm; bool rtOk = FanStateStore.Load(out rtMode, out rtRpm) && rtMode == "Manual" && rtRpm == 9500;
                if (hadFanState) FanStateStore.Save(prevFanMode, prevFanRpm);
                else try { string fp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OmenDeck\fan_state.ini"); if (File.Exists(fp)) File.Delete(fp); } catch { }
                Console.WriteLine(string.Format("StoreAndSysProbe: FanStore95Pct={0} | LidActionDC={1} | Hib={2} | KeyDaemon={3}",
                    rtOk, SystemControls.GetLidActionDc(), SystemControls.HasHibernateSupport(), KeyWatcherHost.IsTaskInstalled()));
                return (okMax && okMan && okEco && okPerf && okBal && okRst && rtOk) ? 0 : 1;
            }

            if (auditUi)
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var f = new OmenDeckForm(true))
                {
                    f.LoadInitialMetricsSync();
                    string report;
                    bool pass = f.RunHeadlessUiAudit(out report);
                    Console.WriteLine(report);
                    return pass ? 0 : 1;
                }
            }

            if (selfAudit)
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                Console.WriteLine(HardwareProbe.RunSelfAuditText());
                return 0;
            }

            if (snapshot)
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                Console.WriteLine(HardwareProbe.BuildSnapshotText());
                return 0;
            }

            if (diagExport)
            {
                try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                OmenDeckAnalytics.RefreshBatteryReportXml(false);
                using (var pdh = new PdhSampler())
                using (var adl = new AmdAdlSampler())
                {
                    var s = HardwareProbe.Collect(pdh, adl, ProcSortMode.LiveCpu, true, false, 0, true, false);
                    Console.WriteLine(HardwareProbe.ExportSanitizedDiagnostics(s, false));
                }
                return 0;
            }

            if (!string.IsNullOrEmpty(muxShot))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var d = new MuxSwitchDialog(0, 1)) d.RenderPreviewToPng(muxShot);
                return 0;
            }
            if (!string.IsNullOrEmpty(flyoutShot))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var snap = HardwareProbe.CollectTrayHoverSnapshot(true);
                using (var fl = new TrayFlyoutForm())
                {
                    fl.SyncState(snap, 60, 144, 1, false, false, false);
                    fl.RenderPreviewToPng(flyoutShot);
                }
                return 0;
            }
            if (!string.IsNullOrEmpty(screenshotPath) || !string.IsNullOrEmpty(tabsDir))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var f = new OmenDeckForm(true))
                {
                    f.LoadInitialMetricsSync();
                    if (!string.IsNullOrEmpty(screenshotPath)) f.RenderToPng(screenshotPath);
                    if (!string.IsNullOrEmpty(tabsDir)) f.RenderAllTabsToDir(tabsDir);
                }
                return 0;
            }

            Mutex mutex = null;
            bool createdNew = false;
            int attempts = waitMutex ? 15 : 1;
            for (int a = 0; a < attempts; a++)
            {
                mutex = new Mutex(true, "Local\\OmenDeck_SingleInstance_App", out createdNew);
                if (createdNew) break;
                mutex.Dispose();
                mutex = null;
                if (a + 1 < attempts) Thread.Sleep(200);
            }
            if (!createdNew || mutex == null)
            {
                try
                {
                    using (var ev = EventWaitHandle.OpenExisting("Local\\OmenDeck_ShowEvent"))
                        ev.Set();
                }
                catch { NativeWin32.BringExistingWindowToFront("OMEN DECK"); }
                return 0;
            }
            EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\OmenDeck_ShowEvent");
            AppDomain.CurrentDomain.ProcessExit += (s, e) => { HpWmiBios.RecoverOnExit(); HpWmiBios.RecoverBatteryChargeOnStartOrExit(); };
            using (mutex)
            using (showEvent)
            {
                if (startInTray) NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, true);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new OmenDeckForm(false, startInTray, showEvent));
            }
            return 0;
        }
    }

    sealed class OmenDeckForm : Form
    {
        readonly PdhSampler _pdh = new PdhSampler();
        readonly AmdAdlSampler _adl = new AmdAdlSampler();
        readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer _fanKeepaliveTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer _trayWatchTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer _trimTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer _startupDeltaTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer _flyoutTimer = new System.Windows.Forms.Timer();
        TrayFlyoutForm _trayFlyout;
        Point _trayClickAnchor;
        DateTime _suppressTrayClickUntilUtc = DateTime.MinValue;
        int _flyoutSampling = 0;
        volatile bool _flyoutReprobeQueued = false;
        volatile string _pendingFlyoutStatus = null;
        bool _uiBuilt = false;
        bool _pollPaused = false;
        int _powerWinSeconds = 900;
        EventWaitHandle _adminKeyActiveHandle;
        bool _hotkeysEnabled = true;
        bool _hotkeysRegistered = false;
        ToolStripMenuItem _miHotkeys, _miDropRtx;
        readonly ToolStripMenuItem[] _miOmenKeyActs = new ToolStripMenuItem[6];
        byte _muxMask = 0;
        int _curMuxMode = -1, _pendingMuxMode = -1;
        bool? _initialBiosOptEn = null, _initialBiosFanEn = null, _initialBiosFnEn = null;
        string _biosOptSettingName = "";
        bool _pendingBiosOptReboot = false, _pendingBiosFanReboot = false, _pendingBiosFnReboot = false;
        DateTime _lastTrayGuardUtc = DateTime.MinValue;
        int _lastSeenCpuTemp = -1;
        DateTime _lastCpuTempChangeUtc = DateTime.UtcNow;
        int _invalidTempTicks = 0;
        DateTime _lastBalloonUtc = DateTime.MinValue;
        DateTime _lastFanCommandUtc = DateTime.MinValue;
        DateTime _lastDriftRecoverUtc = DateTime.MinValue;
        DateTime _lastFailsafeReassertUtc = DateTime.MinValue;
        DateTime _lastTrayTipProbeUtc = DateTime.MinValue;
        DateTime _lastTrayAnalyticsUtc = DateTime.MinValue;
        DateTime _lastUiRefreshUtc = DateTime.MinValue;
        int _trayHoverSampling = 0;
        int _trayAnalyticsSampling = 0;
        string _lastTrayTipText = "";
        const int HK_TOGGLE = 0xD001, HK_MAXFAN = 0xD002, HK_HZ = 0xD003;
        const uint MOD_ALT = 0x0001, MOD_CONTROL = 0x0002, MOD_NOREPEAT = 0x4000;
        NotifyIcon _tray;
        IntPtr _hIconLarge, _hIconSmall;
        Icon _appIcon, _trayIcon;
        bool _allowExit = false;
        bool _kbdWasOnBeforeDc = false;
        bool _userPickedPoll = false;
        int _pollTickCount = 0;
        bool? _prevAcOnline = null;
        bool _adaptiveGov = false;
        Panel _pnlMuxBox;
        SegmentedBar _segMuxOverview;
        int[] _muxOverviewVals = new[] { 0, 1 };
        int _govLowCount = 0, _govHighCount = 0;
        DateTime _lastGovSwitch = DateTime.MinValue;
        bool _manualFanActive = false;
        bool _smartCurveActive = false;
        bool _profileFloorActive = false;
        bool _maxFanRequested = false;
        int _driftRetryCount = 0;
        int _smartCurveRpm = 2400;
        int _minFanSlider = 20, _maxFanSlider = 62;
        int _activeThermalMode = -1;
        uint _lowHz = 60, _highHz = 144;
        ProcSortMode _procSort = ProcSortMode.LiveCpu;
        int _activeTab = 0;

        ObsidianCard _hdr, _cardFanCtl;
        SegmentedBar _navTabs, _segPoll, _segThermal, _segDcPower, _segHz, _segVariBright, _segWifi, _segProcSort;
        PillButton _pillPwr, _pillAdmin, _btnDiag, _pillReboot;
        WindowChromeButton _btnWinMin, _btnWinMax, _btnWinClose;
        PillButton _btnDropRtx, _btnPinIGpu, _btnToggleOmen, _btnTask, _btnTray, _btnKbdToggle, _btnMaxFan, _btnAutoFan, _btnApplyRpm, _btnMaxBattery, _btnEditCurve;
        SleekSlider _sldFanRpm, _sldBrightness;
        ToggleSwitchRow _tglZeroFan, _tglAutoAcDc, _tglAutoKbdDc;
        Label _lblManualTarget, _lblBrightnessHdr, _lblWifiHdr, _lblVbHdr;

        Panel _pageHost;
        TableLayoutPanel _viewOverview;
        PowerAnalyticsView _viewPowerLab;
        WakeupDetectiveView _viewWakeup;
        ThermalsBatteryView _viewThermals;
        ProcessGovernorView _viewProcesses;
        KeyboardRgbView _viewKeyboard;
        int _chargeModeSetting = 0; // 0=Auto, 1=80% Limit, 2=Hold Inhibit

        DateTime _lastBrightSet = DateTime.MinValue;
        DateTime _lastDcAppGuard = DateTime.MinValue;

        MetricHeroCard _cardBatt, _cardCpu, _cardGpu, _cardFan;
        ThermalPowerStrip _tempPowerStrip;
        ProcessManagerPanel _procPanel;
        Label _lblGlobalStatus;

        TelemetrySnapshot _latest;
        string _footerStatus = "Hotkeys: Ctrl+Alt+O Open · Ctrl+Alt+M MaxFan · Ctrl+Alt+R Hz · In-app: 1-6 Tabs, F5 Refresh, Esc Tray.";

        bool _suppressInitialShow = false;
        RegisteredWaitHandle _showWaitHandle;
        EventWaitHandle _showEvent;

        public OmenDeckForm(bool headless) : this(headless, false, null) { }

        public OmenDeckForm(bool headless, bool startInTray, EventWaitHandle showEvent)
        {
            _suppressInitialShow = startInTray;
            _showEvent = showEvent;
            Text = "OMEN DECK";
            BackColor = Theme.Canvas;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.None;
            DoubleBuffered = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;

            DiscoverPanelRefreshRates();
            RollbackVault.EnsureBaselineCaptured();
            HpWmiBios.RecoverBatteryChargeOnStartOrExit();
            AcDcAutoPolicy.Load();
            OmenDeckAnalytics.EnsureInitialized();

            _trimTimer.Interval = 180;
            _trimTimer.Tick += (s, e) =>
            {
                _trimTimer.Stop();
                if (!Visible && (_trayFlyout == null || _trayFlyout.IsDisposed || !_trayFlyout.Visible))
                {
                    NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, true);
                    NativeWin32.TrimMemory(true);
                }
            };
            _startupDeltaTimer.Interval = 550;
            _startupDeltaTimer.Tick += (s, e) => { _startupDeltaTimer.Stop(); if (Visible && _uiBuilt) SafeRefresh(false); };
            _flyoutTimer.Interval = 1500;
            _flyoutTimer.Tick += (s, e) => { if (_trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible) RefreshTrayFlyoutAsync(null); else _flyoutTimer.Stop(); };

            if (headless || !startInTray)
            {
                EnsureUiBuilt();
            }
            else
            {
                CreateHandle();
                ApplyAppIcons();
                if (HpWmiBios.IsUserAdmin()) HpWmiBios.ProbeFanTableBounds(out _minFanSlider, out _maxFanSlider);
            }

            if (!headless)
            {
                BuildTray();
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                bool startOnAc = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
                _timer.Interval = startOnAc ? 2000 : 5000;
                if (_segPoll != null) { _segPoll.SelectedIndex = startOnAc ? 1 : 2; _segPoll.Invalidate(); }
                _timer.Tick += (s, e) => { if (Visible && WindowState != FormWindowState.Minimized) SafeRefresh(false); };
                _fanKeepaliveTimer.Interval = 12000; // Refreshes 0x10 (128B) heartbeat + manual/max fan target every 12s
                _fanKeepaliveTimer.Tick += (s, e) => { try { RunFanKeepaliveTick(); } catch (Exception ex) { NativeWin32.WriteCrashLog("Keepalive", ex); } };
                _trayWatchTimer.Interval = 5000; // Lightweight thermal, RPM-drift & OMEN Key watchdog when hidden in tray
                _trayWatchTimer.Tick += (s, e) => { try { RunTrayThermalWatchTick(); } catch (Exception ex) { NativeWin32.WriteCrashLog("TrayWatch", ex); } };
                RegisterGlobalHotkeys();
                OmenKeyWatcher.LoadAction();
                KeyWatcherHost.EnsureHealthyTaskAndDaemon(Application.ExecutablePath);
                OmenKeyWatcher.Pressed += () => { try { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)HandleOmenKeyPressed); } catch { } };
                OmenKeyWatcher.Dropped += HandleOmenKeyDropped;
                if (OmenKeyWatcher.CurrentAction != OmenKeyAction.Off)
                {
                    string keySt; OmenKeyWatcher.Start(out keySt);
                }
                SyncAdminKeyActiveSignal();
                if (_showEvent != null)
                {
                    _showWaitHandle = ThreadPool.RegisterWaitForSingleObject(_showEvent, (st, timedOut) =>
                    {
                        try { if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)RestoreFromTray); } catch { }
                    }, null, -1, false);
                }
                if (!startInTray)
                {
                    SafeRefresh(true);
                    RefreshMuxAndKeyControls();
                }
                RestoreSavedFanStateOnLaunch();
                ApplyPowerStatePolicyOnStartup();
                BiosThermalRecovery.MarkInitialized();
                if (startInTray)
                {
                    EnsureTrayFlyoutBuilt();
                    bool needWatch = (_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested) && HpWmiBios.IsUserAdmin();
                    _trayWatchTimer.Interval = needWatch ? 5000 : 15000;
                    _trayWatchTimer.Start();
                    RequestTrayHoverRefresh(true);
                    _trimTimer.Start();
                }
                else
                {
                    Load += (s, e) => { CenterToActiveScreen(); if (!_pollPaused) _timer.Start(); };
                    Shown += (s, e) => { CenterToActiveScreen(); _startupDeltaTimer.Start(); };
                }
            }
        }

        void EnsureUiBuilt()
        {
            if (_uiBuilt) return;
            BuildUi();
            _uiBuilt = true;
            CenterToActiveScreen();
            try
            {
                int dark = 1;
                NativeWin32.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                int roundPref = 2; // DWMWCP_ROUND on Windows 11
                NativeWin32.DwmSetWindowAttribute(Handle, 33, ref roundPref, 4);
                int borderCol = 0x0017212A; // #2A2117 BGR
                NativeWin32.DwmSetWindowAttribute(Handle, 34, ref borderCol, 4);
            }
            catch { }
            ApplyAppIcons();
            CenterToActiveScreen();
            if (_segPoll != null)
            {
                _segPoll.SelectedIndex = _pollPaused ? 3 : (_timer.Interval <= 1000 ? 0 : _timer.Interval <= 2000 ? 1 : 2);
                _segPoll.Invalidate();
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_suppressInitialShow && value)
            {
                if (!IsHandleCreated) CreateHandle();
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        void RestoreSavedFanStateOnLaunch()
        {
            if (!HpWmiBios.IsUserAdmin()) return;
            string mode; int rpm;
            if (!FanStateStore.Load(out mode, out rpm)) return;
            if (string.Equals(mode, "Max", StringComparison.OrdinalIgnoreCase))
            {
                _manualFanActive = true; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = true; _driftRetryCount = 0;
                _lastFanCommandUtc = DateTime.UtcNow;
                if (_segThermal != null) { _segThermal.SelectedIndex = -1; _segThermal.Invalidate(); }
                if (_btnMaxFan != null) { _btnMaxFan.Active = true; _btnMaxFan.Invalidate(); }
                if (_btnApplyRpm != null) { _btnApplyRpm.Active = false; _btnApplyRpm.Invalidate(); }
                SyncFanSliderUi(_maxFanSlider * 100, "Max Fan", false);
                SyncKeepaliveState();
                string d; HpWmiBios.SetMaxFanVerified(true, _maxFanSlider, out d);
                SetFooter("Restored saved Max Fan ON [" + d + "].");
            }
            else if (string.Equals(mode, "Manual", StringComparison.OrdinalIgnoreCase))
            {
                int clamped = Math.Max(_minFanSlider * 100, Math.Min(_maxFanSlider * 100, rpm));
                _manualFanActive = true; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = false; _driftRetryCount = 0;
                _lastFanCommandUtc = DateTime.UtcNow;
                if (_segThermal != null) { _segThermal.SelectedIndex = -1; _segThermal.Invalidate(); }
                if (_btnMaxFan != null) { _btnMaxFan.Active = false; _btnMaxFan.Invalidate(); }
                if (_btnApplyRpm != null) { _btnApplyRpm.Active = true; _btnApplyRpm.Invalidate(); }
                SyncFanSliderUi(clamped, "Manual Fan", false);
                SyncKeepaliveState();
                HpWmiBios.SetManualFanRpm(clamped, clamped, _minFanSlider, _maxFanSlider);
                SetFooter("Restored saved Manual Target -> " + FormatFanVal(clamped) + " (12s EC heartbeat ON).");
            }
            else if (string.Equals(mode, "Eco", StringComparison.OrdinalIgnoreCase)) ApplyThermalProfileWithFloor(0, "Restored ", false);
            else if (string.Equals(mode, "Balanced", StringComparison.OrdinalIgnoreCase)) ApplyThermalProfileWithFloor(1, "Restored ", false);
            else if (string.Equals(mode, "Perf", StringComparison.OrdinalIgnoreCase)) ApplyThermalProfileWithFloor(2, "Restored ", false);
            else if (string.Equals(mode, "Curve", StringComparison.OrdinalIgnoreCase)) ApplyThermalProfileWithFloor(3, "Restored ", false);
        }

        void DiscoverPanelRefreshRates()
        {
            try
            {
                var cur = new NativeWin32.DEVMODEW();
                cur.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
                if (!NativeWin32.EnumDisplaySettingsW(null, NativeWin32.ENUM_CURRENT_SETTINGS, ref cur)) return;
                uint cw = cur.dmPelsWidth, ch = cur.dmPelsHeight;
                uint lo = uint.MaxValue, hi = 0;

                var dm = new NativeWin32.DEVMODEW();
                dm.dmSize = (ushort)Marshal.SizeOf(typeof(NativeWin32.DEVMODEW));
                for (int i = 0; NativeWin32.EnumDisplaySettingsW(null, i, ref dm); i++)
                {
                    if (dm.dmPelsWidth == cw && dm.dmPelsHeight == ch && dm.dmDisplayFrequency >= 40)
                    {
                        if (dm.dmDisplayFrequency < lo) lo = dm.dmDisplayFrequency;
                        if (dm.dmDisplayFrequency > hi) hi = dm.dmDisplayFrequency;
                    }
                }
                if (lo < uint.MaxValue && hi > 0) { _lowHz = lo; _highHz = hi; }
                else if (cur.dmDisplayFrequency >= 40) { _lowHz = cur.dmDisplayFrequency; _highHz = cur.dmDisplayFrequency; }
            }
            catch { }
        }

        void CenterToActiveScreen()
        {
            try
            {
                var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                int x = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
                int y = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
                Location = new Point(x, y);
            }
            catch { }
        }

        void SafeRefresh(bool first)
        {
            if (IsDisposed || !IsHandleCreated || !_uiBuilt) return;
            try { RefreshMetrics(first); }
            catch (Exception ex) { NativeWin32.WriteCrashLog("Refresh", ex); SetFooter("Telemetry recovered after transient driver glitch."); }
        }

        void ShowTrayToast(string title, string text, ToolTipIcon icon = ToolTipIcon.Info)
        {
            if (_tray == null || (DateTime.UtcNow - _lastBalloonUtc).TotalSeconds < 2) return;
            _lastBalloonUtc = DateTime.UtcNow;
            try { _tray.ShowBalloonTip(2500, title, text, icon); } catch { }
        }

        void RegisterGlobalHotkeys()
        {
            if (!_hotkeysEnabled || _hotkeysRegistered || !IsHandleCreated) return;
            try
            {
                bool a = NativeWin32.RegisterHotKey(Handle, HK_TOGGLE, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.O);
                bool b = NativeWin32.RegisterHotKey(Handle, HK_MAXFAN, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.M);
                bool c = NativeWin32.RegisterHotKey(Handle, HK_HZ, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)Keys.R);
                _hotkeysRegistered = a || b || c;
            }
            catch { }
        }

        void UnregisterGlobalHotkeys()
        {
            if (!_hotkeysRegistered || !IsHandleCreated) return;
            try
            {
                NativeWin32.UnregisterHotKey(Handle, HK_TOGGLE);
                NativeWin32.UnregisterHotKey(Handle, HK_MAXFAN);
                NativeWin32.UnregisterHotKey(Handle, HK_HZ);
            }
            catch { }
            _hotkeysRegistered = false;
        }

        bool CheckThermalWatchdog(int cpuC, int gpuC, int biosSkinC, double cpuUtilPct, string sourceTag)
        {
            bool manualOrSilent = _manualFanActive || _smartCurveActive || _profileFloorActive || (_tglZeroFan != null && _tglZeroFan.Checked);
            if (!HpWmiBios.IsUserAdmin() || !manualOrSilent) return false;

            int bestDie = Math.Max(cpuC, gpuC);
            bool biosOverheat = biosSkinC >= 58;
            if (bestDie >= 93 || biosOverheat)
            {
                bool alreadyFast = _maxFanRequested && _latest != null && Math.Max(_latest.CpuFanRpm, _latest.GpuFanRpm) >= 4500;
                if (!alreadyFast || (DateTime.UtcNow - _lastFailsafeReassertUtc).TotalSeconds >= 15)
                {
                    _lastFailsafeReassertUtc = DateTime.UtcNow;
                    TriggerThermalFailsafe(biosOverheat && bestDie < 93
                        ? ("THERMAL FAILSAFE (BIOS Skin " + biosSkinC + "C): Released manual cap -> Max Fan ON!")
                        : ("THERMAL FAILSAFE (>=" + bestDie + "C): Released manual cap -> Max Fan ON!"));
                }
                return true;
            }

            if (cpuC <= 0)
            {
                _invalidTempTicks++;
            }
            else
            {
                _invalidTempTicks = 0;
                if (cpuC != _lastSeenCpuTemp) { _lastSeenCpuTemp = cpuC; _lastCpuTempChangeUtc = DateTime.UtcNow; }
            }

            bool frozenUnderLoad = cpuC > 0 && (cpuUtilPct >= 45.0 || gpuC >= 70 || biosSkinC >= 48) && (DateTime.UtcNow - _lastCpuTempChangeUtc).TotalSeconds > 180;
            bool sensorsBlind = (_invalidTempTicks >= 3 && biosSkinC <= 0 && gpuC <= 0);
            bool zeroFanTooWarm = (_tglZeroFan != null && _tglZeroFan.Checked) && (cpuC >= 60 || gpuC >= 58 || biosSkinC >= 48);

            if (zeroFanTooWarm || ((sensorsBlind || frozenUnderLoad) && !_maxFanRequested))
            {
                string reason = zeroFanTooWarm ? "0-RPM temp threshold crossed" : (frozenUnderLoad ? "frozen CPU sensor under load" : "missing temp sensors");
                SetFansAutoMode("WATCHDOG (" + sourceTag + "): Released manual/0-RPM due to " + reason + " -> Auto Balanced", "Restored Auto Balanced (" + reason + ").", true);
                return true;
            }
            return false;
        }

        static string FormatFanVal(int scaled100)
        {
            return HpWmiBios.FanScaleIsPercent ? ((scaled100 / 100) + "%") : (scaled100 + " RPM");
        }

        string FormatFanRange()
        {
            return HpWmiBios.FanScaleIsPercent
                ? (_minFanSlider + "% - " + _maxFanSlider + "%")
                : ((_minFanSlider * 100) + " - " + (_maxFanSlider * 100) + " RPM");
        }

        void SyncFanSliderUi(int rpm, string modeLabel, bool isFloor)
        {
            if (_sldFanRpm != null && rpm > 0)
            {
                int unit = Math.Max(_minFanSlider, Math.Min(_maxFanSlider, rpm / 100));
                _sldFanRpm.Value = unit;
            }
            if (_lblManualTarget != null)
            {
                string rng = FormatFanRange();
                if (isFloor)
                    _lblManualTarget.Text = string.Format("{0} Floor: {1} ({2})", modeLabel, FormatFanVal(rpm), rng);
                else if (modeLabel == "Smart Curve")
                    _lblManualTarget.Text = string.Format("Curve Target: {0} ({1})", FormatFanVal(rpm), rng);
                else if (modeLabel == "Max Fan")
                    _lblManualTarget.Text = string.Format("Max Fan Target: {0} ({1})", FormatFanVal(rpm), rng);
                else
                    _lblManualTarget.Text = string.Format("Manual Fan Target ({0})", rng);
            }
        }

        void ApplyThermalProfileWithFloor(int idx, string sourcePrefix, bool persist = true)
        {
            int prevMode = _activeThermalMode;
            _activeThermalMode = idx;
            if (_segThermal != null) { _segThermal.SelectedIndex = idx; _segThermal.Invalidate(); }
            if (_tglZeroFan != null) _tglZeroFan.Checked = false;
            _maxFanRequested = false;
            if (_btnMaxFan != null) { _btnMaxFan.Active = false; _btnMaxFan.Invalidate(); }
            if (_btnApplyRpm != null) { _btnApplyRpm.Active = (idx == 3); _btnApplyRpm.Invalidate(); }

            _manualFanActive = true;
            _smartCurveActive = (idx == 3);
            _profileFloorActive = (idx >= 0 && idx <= 2);
            _driftRetryCount = 0;
            _lastFanCommandUtc = DateTime.UtcNow;

            string pNote = SystemControls.EnsureOmenHubPausedForFanOverride();
            int t = _latest != null && _latest.CpuTempC > 0 ? Math.Max(_latest.CpuTempC, _latest.RtxTempC) : 50;
            int floor = SystemControls.GetProfileFloorRpm(idx, _minFanSlider, _maxFanSlider);
            int target = SystemControls.EvaluateProfileCurveRpm(idx, t, 0, _minFanSlider, _maxFanSlider);
            _smartCurveRpm = target;

            string tn = idx == 0 ? "Eco" : idx == 1 ? "Balanced" : idx == 2 ? "Perf" : "Smart Curve";
            bool okMode = true;
            if (idx >= 0 && idx <= 2)
            {
                string _;
                okMode = HpWmiBios.SetThermalModeVerified(idx, out _, prevMode >= 0 ? (int?)prevMode : null, true);
                Thread.Sleep(25);
            }
            bool okFan = HpWmiBios.SetManualFanRpm(target, target, _minFanSlider, _maxFanSlider);
            if (!okFan && okMode && idx >= 0 && idx <= 2)
            {
                _manualFanActive = false; _smartCurveActive = false; _profileFloorActive = false;
                if (persist) FanStateStore.Save("Auto", _minFanSlider * 100);
                SyncKeepaliveState();
                SetFooter(string.Format("{0}{1} BIOS profile set (fixed OEM fan curve on this board){2}.", sourcePrefix, tn, pNote));
                return;
            }
            if (persist) FanStateStore.Save(idx == 3 ? "Curve" : tn, target);
            SyncFanSliderUi(target, tn, idx >= 0 && idx <= 2);
            SyncKeepaliveState();

            string msg = (okMode && okFan)
                ? (idx == 3
                    ? string.Format("{0}Smart Fan Curve -> {1} @ {2}C (12s EC heartbeat ON){3}.", sourcePrefix, FormatFanVal(target), t, pNote)
                    : string.Format("{0}{1} -> min {2} floor (now {3} @ {4}C · saved){5}.", sourcePrefix, tn, FormatFanVal(floor), FormatFanVal(target), t, pNote))
                : string.Format("{0}{1} rejected (RC={2}).", sourcePrefix, tn, HpWmiBios.LastReturnCode);
            SetFooter(msg);
        }

        void TriggerThermalFailsafe(string msg)
        {
            _manualFanActive = false; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = true; _driftRetryCount = 0;
            _lastFanCommandUtc = DateTime.UtcNow;
            if (_tglZeroFan != null) _tglZeroFan.Checked = false;
            if (_segThermal != null) { _segThermal.SelectedIndex = -1; _segThermal.Invalidate(); }
            if (_btnMaxFan != null) { _btnMaxFan.Active = true; _btnMaxFan.Invalidate(); }
            if (_btnApplyRpm != null) { _btnApplyRpm.Active = false; _btnApplyRpm.Invalidate(); }
            SyncFanSliderUi(_maxFanSlider * 100, "Max Fan", false);
            SyncKeepaliveState();
            SystemControls.EnsureOmenHubPausedForFanOverride();
            string d;
            HpWmiBios.SetMaxFanVerified(true, _maxFanSlider, out d);
            SetFooter(msg + " [" + d + "]");
            ShowTrayToast("OmenDeck Thermal Failsafe", msg, ToolTipIcon.Warning);
        }

        void CheckFanDriftAndRecover(int cpuRpm, int gpuRpm, string sourceTag)
        {
            if (!HpWmiBios.IsUserAdmin()) return;
            bool needMax = _maxFanRequested;
            bool needManual = _manualFanActive && (_tglZeroFan == null || !_tglZeroFan.Checked);
            if (!needMax && !needManual) return;
            if ((DateTime.UtcNow - _lastFanCommandUtc).TotalSeconds < 12) return;
            if ((DateTime.UtcNow - _lastDriftRecoverUtc).TotalSeconds < 6) return;
            if (cpuRpm < 0 && gpuRpm < 0) return;

            int topRpm = Math.Max(cpuRpm, gpuRpm);
            if (needMax)
            {
                int minOk = HpWmiBios.FanScaleIsPercent ? 3200 : Math.Max(4200, (_maxFanSlider - 16) * 100);
                if (topRpm >= minOk) { _driftRetryCount = 0; return; }
                int waitSec = _driftRetryCount >= 3 ? 24 : 6;
                if ((DateTime.UtcNow - _lastDriftRecoverUtc).TotalSeconds < waitSec) return;
                _lastDriftRecoverUtc = DateTime.UtcNow;
                string paused = SystemControls.EnsureOmenHubPausedForFanOverride();
                string wakeNote = "";
                if (_driftRetryCount >= 1) { HpWmiBios.WakeFanController(false); wakeNote = " + SafeWake"; }
                _driftRetryCount++;
                string d;
                HpWmiBios.SetMaxFanVerified(true, _maxFanSlider, out d);
                string msg = string.Format("Drift Guard ({0}): Fans dropped to {1}/{2} RPM -> Re-latched Max Fan{3}{4} [{5}].", sourceTag, cpuRpm, gpuRpm, wakeNote, paused, d);
                SetFooter(msg);
                if (!Visible || WindowState == FormWindowState.Minimized)
                    ShowTrayToast("OmenDeck Drift Guard", string.Format("Recovered fan drop ({0}/{1} RPM -> Max Fan ON).", cpuRpm, gpuRpm), ToolTipIcon.Warning);
            }
            else if (needManual && !needMax)
            {
                if (HpWmiBios.FanScaleIsPercent) { _driftRetryCount = 0; return; } // 12s EC keepalive maintains % targets without false RPM mismatches
                int target = (_smartCurveActive || _profileFloorActive) ? _smartCurveRpm : (_sldFanRpm != null ? _sldFanRpm.Value * 100 : 3000);
                if (target < _minFanSlider * 100) return;
                if (topRpm >= target - 500) { _driftRetryCount = 0; return; }
                if (topRpm < target - 900)
                {
                    int waitSec = _driftRetryCount >= 3 ? 24 : 6;
                    if ((DateTime.UtcNow - _lastDriftRecoverUtc).TotalSeconds < waitSec) return;
                    _lastDriftRecoverUtc = DateTime.UtcNow;
                    string paused = SystemControls.EnsureOmenHubPausedForFanOverride();
                    string wakeNote = "";
                    if (_driftRetryCount >= 1) { HpWmiBios.WakeFanController(false); wakeNote = " + SafeWake"; }
                    _driftRetryCount++;
                    HpWmiBios.SetManualFanRpm(target, target, _minFanSlider, _maxFanSlider);
                    SetFooter(string.Format("Drift Guard ({0}): Fans stuck at {1}/{2} -> Restored {3}{4}{5}.", sourceTag, cpuRpm, gpuRpm, FormatFanVal(target), wakeNote, paused));
                }
            }
        }

        void RunTrayThermalWatchTick()
        {
            if (HpWmiBios.IsUserAdmin() && OmenKeyWatcher.CurrentAction != OmenKeyAction.Off && !OmenKeyWatcher.IsActive)
            {
                string st; OmenKeyWatcher.Start(out st);
                SyncAdminKeyActiveSignal();
            }
            if (Visible && WindowState != FormWindowState.Minimized) { _trayWatchTimer.Stop(); return; }
            if (AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoEcoAppsOnDc
                && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline
                && (DateTime.UtcNow - _lastTrayGuardUtc).TotalSeconds >= 28)
            {
                _lastTrayGuardUtc = DateTime.UtcNow;
                SystemControls.GuardNewAppsOnBattery();
            }
            if (_chargeModeSetting == 1 && HpWmiBios.IsUserAdmin() && HpWmiBios.ChargeModeSupported)
            {
                NativeWin32.SYSTEM_BATTERY_STATE sbs;
                if (NativeWin32.CallNtPowerInformation(5, IntPtr.Zero, 0, out sbs, Marshal.SizeOf(typeof(NativeWin32.SYSTEM_BATTERY_STATE))) == 0 && sbs.MaxCapacity > 0)
                    SyncChargeLimitPolicy(sbs.AcOnLine, 100.0 * sbs.RemainingCapacity / sbs.MaxCapacity, true);
            }
            RecordTrayAnalyticsTickAsync();
            bool needFanWatch = (_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)) && HpWmiBios.IsUserAdmin();
            if (!needFanWatch)
            {
                bool needChargeWatch = _chargeModeSetting == 1 && HpWmiBios.IsUserAdmin() && HpWmiBios.ChargeModeSupported;
                if (!(AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoEcoAppsOnDc) && !needChargeWatch && _pollPaused) _trayWatchTimer.Stop();
                return;
            }
            int cpuC, gpuC, skinC, ambC;
            HardwareProbe.SampleThermalOnly(_adl, out cpuC, out gpuC, out skinC, out ambC);
            if (_latest == null) _latest = new TelemetrySnapshot();
            if (cpuC > 0) _latest.CpuTempC = cpuC;
            if (gpuC > 0) _latest.RtxTempC = gpuC;
            if (skinC > 0) _latest.BiosSkinC = skinC;
            {
                NativeWin32.SYSTEM_BATTERY_STATE sbs;
                if (NativeWin32.CallNtPowerInformation(5, IntPtr.Zero, 0, out sbs, Marshal.SizeOf(typeof(NativeWin32.SYSTEM_BATTERY_STATE))) == 0)
                {
                    _latest.AcOnLine = sbs.AcOnLine; _latest.Charging = sbs.Charging; _latest.Discharging = sbs.Discharging;
                    _latest.RemMWh = sbs.RemainingCapacity; _latest.FullMWh = sbs.MaxCapacity;
                    if (sbs.MaxCapacity > 0) _latest.BattPct = Math.Min(100.0, 100.0 * sbs.RemainingCapacity / sbs.MaxCapacity);
                    _latest.BattWatts = sbs.Rate / 1000.0;
                }
            }
            ApplyTrayTooltip(_latest);
            if (CheckThermalWatchdog(cpuC, gpuC, skinC, _latest != null ? _latest.CpuUtilPct : 0, "Tray")) return;
            int rCpu, rGpu;
            if (HpWmiBios.GetFanRpms(_latest != null && _latest.FanCount > 0 ? _latest.FanCount : 2, out rCpu, out rGpu))
            {
                if (_latest != null) { _latest.CpuFanRpm = rCpu; _latest.GpuFanRpm = rGpu; }
                CheckFanDriftAndRecover(rCpu, rGpu, "Tray");
            }
            if (_smartCurveActive || _profileFloorActive)
            {
                int t = Math.Max(cpuC > 0 ? cpuC : 50, gpuC > 0 ? gpuC : 0);
                int want = SystemControls.EvaluateProfileCurveRpm(_activeThermalMode, t, _smartCurveRpm, _minFanSlider, _maxFanSlider);
                if (want != _smartCurveRpm)
                {
                    _smartCurveRpm = want;
                    HpWmiBios.SetManualFanRpm(_smartCurveRpm, _smartCurveRpm, _minFanSlider, _maxFanSlider);
                }
            }
        }

        void RunFanKeepaliveTick()
        {
            if ((!_manualFanActive && !_smartCurveActive && !_profileFloorActive && !_maxFanRequested && (_tglZeroFan == null || !_tglZeroFan.Checked)) || !HpWmiBios.IsUserAdmin()) { _fanKeepaliveTimer.Stop(); return; }
            int cpuC, gpuC, skinC, ambC;
            HardwareProbe.SampleThermalOnly(_adl, out cpuC, out gpuC, out skinC, out ambC);
            if (cpuC <= 0 && _latest != null) cpuC = _latest.CpuTempC;
            if (gpuC <= 0 && _latest != null) gpuC = _latest.RtxTempC;
            if (skinC <= 0 && _latest != null) skinC = _latest.BiosSkinC;
            if (CheckThermalWatchdog(cpuC, gpuC, skinC, _latest != null ? _latest.CpuUtilPct : 0, "Keepalive")) return;

            if (_smartCurveActive || _profileFloorActive)
            {
                int t = Math.Max(cpuC > 0 ? cpuC : 50, gpuC > 0 ? gpuC : 0);
                int prev = _smartCurveRpm;
                _smartCurveRpm = SystemControls.EvaluateProfileCurveRpm(_activeThermalMode, t, prev, _minFanSlider, _maxFanSlider);
                if (_smartCurveRpm != prev)
                {
                    string tn = _activeThermalMode == 0 ? "Eco" : _activeThermalMode == 1 ? "Balanced" : _activeThermalMode == 2 ? "Perf" : "Smart Curve";
                    SyncFanSliderUi(_smartCurveRpm, tn, _profileFloorActive);
                }
                HpWmiBios.SetManualFanRpm(_smartCurveRpm, _smartCurveRpm, _minFanSlider, _maxFanSlider);
            }
            else if (_maxFanRequested) HpWmiBios.SetMaxFan(true, _maxFanSlider);
            else if (_tglZeroFan != null && _tglZeroFan.Checked) HpWmiBios.SetManualFanRpm(0, 0, _minFanSlider, _maxFanSlider);
            else if (_sldFanRpm != null) { int r = _sldFanRpm.Value * 100; HpWmiBios.SetManualFanRpm(r, r, _minFanSlider, _maxFanSlider); }
        }

        void SyncChargeLimitPolicy(bool acOnLine, double battPct, bool canControl)
        {
            if (!canControl || _chargeModeSetting != 1 || !acOnLine) return;
            string cd;
            if (battPct >= 80.0 && !HpWmiBios.ChargeInhibitActive) { HpWmiBios.SetBatteryChargeInhibit(true, out cd); if (_viewThermals != null) _viewThermals.FirmwareChargeStatus = "80% Cap (" + cd + ")"; }
            else if (battPct <= 75.0 && HpWmiBios.ChargeInhibitActive) { HpWmiBios.SetBatteryChargeInhibit(false, out cd); if (_viewThermals != null) _viewThermals.FirmwareChargeStatus = "80% Cap (" + cd + ")"; }
        }

        void RecordTrayAnalyticsTickAsync()
        {
            if (_pollPaused || IsDisposed || !IsHandleCreated) return;
            if (Visible && WindowState != FormWindowState.Minimized) return;
            if ((DateTime.UtcNow - _lastTrayAnalyticsUtc).TotalSeconds < 14.0) return;
            if (Interlocked.CompareExchange(ref _trayAnalyticsSampling, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                TelemetrySnapshot snap = null;
                try { snap = HardwareProbe.CollectTrayHoverSnapshot(false); }
                catch (Exception ex) { DiagLog.Record("Tray.Analytics", ex); }
                finally { Interlocked.Exchange(ref _trayAnalyticsSampling, 0); }

                if (snap == null || IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (IsDisposed) return;
                        _lastTrayAnalyticsUtc = DateTime.UtcNow;
                        if (_latest != null)
                        {
                            if (_latest.TopProcs != null && _latest.TopProcs.Count > 0) snap.TopProcs = _latest.TopProcs;
                            if (_latest.AwakeDevices != null && _latest.AwakeDevices.Count > 0) snap.AwakeDevices = _latest.AwakeDevices;
                            if (!string.IsNullOrEmpty(_latest.DcBoostMode) && _latest.DcBoostMode != "Unknown") snap.DcBoostMode = _latest.DcBoostMode;
                        }
                        OmenDeckAnalytics.Ingest(snap);
                        _latest = snap;
                        ApplyTrayTooltip(snap);
                        if ((!Visible || WindowState == FormWindowState.Minimized) && (_trayFlyout == null || _trayFlyout.IsDisposed || !_trayFlyout.Visible))
                            _trimTimer.Start();
                    }));
                }
                catch { }
            });
        }

        void SyncKeepaliveState()
        {
            bool active = _manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked);
            if (!Visible && (_trayFlyout == null || _trayFlyout.IsDisposed || !_trayFlyout.Visible))
                try { NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, !(active && HpWmiBios.IsUserAdmin())); } catch { }
            bool needChargeWatch = _chargeModeSetting == 1 && HpWmiBios.IsUserAdmin() && HpWmiBios.ChargeModeSupported;
            if (active && HpWmiBios.IsUserAdmin())
            {
                if (!_fanKeepaliveTimer.Enabled) _fanKeepaliveTimer.Start();
                if (!Visible || WindowState == FormWindowState.Minimized) { _trayWatchTimer.Interval = 5000; if (!_trayWatchTimer.Enabled) _trayWatchTimer.Start(); }
                else _trayWatchTimer.Stop();
            }
            else
            {
                _fanKeepaliveTimer.Stop();
                if ((!Visible || WindowState == FormWindowState.Minimized) && ((AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoEcoAppsOnDc) || needChargeWatch || !_pollPaused))
                { _trayWatchTimer.Interval = 15000; if (!_trayWatchTimer.Enabled) _trayWatchTimer.Start(); }
                else _trayWatchTimer.Stop();
            }
        }

        void LatchMaxFanMode(string sourcePrefix, bool showToast)
        {
            _manualFanActive = true; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = true; _driftRetryCount = 0;
            _lastFanCommandUtc = DateTime.UtcNow;
            if (_tglZeroFan != null) _tglZeroFan.Checked = false;
            if (_segThermal != null) { _segThermal.SelectedIndex = -1; _segThermal.Invalidate(); }
            if (_btnMaxFan != null) { _btnMaxFan.Active = true; _btnMaxFan.Invalidate(); }
            if (_btnApplyRpm != null) { _btnApplyRpm.Active = false; _btnApplyRpm.Invalidate(); }
            SyncFanSliderUi(_maxFanSlider * 100, "Max Fan", false);
            FanStateStore.Save("Max", _maxFanSlider * 100);
            SyncKeepaliveState();
            string pNote = SystemControls.EnsureOmenHubPausedForFanOverride();
            string d;
            bool ok = HpWmiBios.SetMaxFanVerified(true, _maxFanSlider, out d);
            SetFooter(ok
                ? (sourcePrefix + "Max Fan ON -> " + FormatFanVal(_maxFanSlider * 100) + " + saved [" + d + "]" + pNote + ".")
                : (sourcePrefix + "Max Fan command rejected (RC=" + HpWmiBios.LastReturnCode + ")."));
            if (showToast) ShowTrayToast("OmenDeck Fans", ok ? ("Max Fan ON (" + d + ")") : "Max Fan rejected", ok ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        void SetFansAutoMode(string reasonPrefix, string toastText, bool persistAuto)
        {
            _manualFanActive = false; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = false; _activeThermalMode = 1; _driftRetryCount = 0;
            if (_tglZeroFan != null) _tglZeroFan.Checked = false;
            if (_btnMaxFan != null) { _btnMaxFan.Active = false; _btnMaxFan.Invalidate(); }
            if (_btnApplyRpm != null) { _btnApplyRpm.Active = false; _btnApplyRpm.Invalidate(); }
            if (_segThermal != null) { _segThermal.SelectedIndex = -1; _segThermal.Invalidate(); }
            SyncFanSliderUi(_minFanSlider * 100, "Manual Fan", false);
            if (persistAuto) FanStateStore.Save("Auto", _minFanSlider * 100);
            SyncKeepaliveState();
            string d1, d2;
            bool ok1 = HpWmiBios.SetMaxFanVerified(false, _maxFanSlider, out d1);
            bool ok2 = HpWmiBios.SetThermalModeVerified(1, out d2, null, false);
            BiosThermalRecovery.ClearExplicitAutoReset();
            SetFooter((ok1 || ok2)
                ? (reasonPrefix + " [" + d2 + "].")
                : ("Reset Auto rejected (RC=" + HpWmiBios.LastReturnCode + ")."));
            if (!string.IsNullOrEmpty(toastText))
                ShowTrayToast("OmenDeck Fans", toastText + " (" + d2 + ")", toastText.IndexOf("threshold") >= 0 || toastText.IndexOf("sensor") >= 0 ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }

        void ToggleMaxFanHotkey()
        {
            if (!HpWmiBios.IsUserAdmin()) { ShowTrayToast("OmenDeck", "Max Fan hotkey requires Administrator.", ToolTipIcon.Warning); return; }
            if (_maxFanRequested) SetFansAutoMode("Hotkey: Fans -> True BIOS Auto Balanced (0 RPM when cool)", "Auto Balanced", true);
            else LatchMaxFanMode("Hotkey: ", true);
            if (Visible) SafeRefresh(false);
        }

        void ToggleRefreshRateHotkey()
        {
            if (_highHz == _lowHz) return;
            uint cur = _latest != null ? _latest.RefreshHz : _highHz;
            uint next = cur <= (_lowHz + 12) ? _highHz : _lowHz;
            bool ok = SystemControls.SetRefreshRate(next);
            SetFooter(ok ? ("Hotkey: Refresh rate -> " + next + " Hz.") : ("Hotkey: Failed to switch to " + next + " Hz."));
            if (ok) ShowTrayToast("OmenDeck Display", "Switched panel to " + next + " Hz.");
            if (Visible) SafeRefresh(false);
        }

        void BuildTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open OmenDeck", null, (s, e) => RestoreFromTray());
            menu.Items.Add("Export Diagnostics (GitHub Report)", null, (s, e) =>
            {
                var snap = _latest ?? HardwareProbe.Collect(_pdh, _adl, _procSort, true, false, 0, true, false);
                SetFooter(HardwareProbe.ExportSanitizedDiagnostics(snap));
            });
            menu.Items.Add("Check Updates (v1.4.2)", null, (s, e) => CheckForUpdatesUi());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_lowHz + " Hz (Battery)", null, (s, e) => { SystemControls.SetRefreshRate(_lowHz); if (Visible) SafeRefresh(false); });
            if (_highHz != _lowHz) menu.Items.Add(_highHz + " Hz (Smooth)", null, (s, e) => { SystemControls.SetRefreshRate(_highHz); if (Visible) SafeRefresh(false); });
            _miDropRtx = new ToolStripMenuItem("Sleep dGPU -> D3", null, (s, e) => { SystemControls.RestartExplorerCleanly(); Thread.Sleep(1100); RefreshTrayIcon(); if (Visible) SafeRefresh(false); });
            menu.Items.Add(_miDropRtx);
            menu.Items.Add(new ToolStripSeparator());
            if (HpWmiBios.IsUserAdmin())
            {
                menu.Items.Add("Toggle Keyboard Backlight", null, (s, e) => { ToggleKeyboardBacklightUi(); });
                menu.Items.Add("Fans: Auto (Balanced)", null, (s, e) => { SetFansAutoMode("Tray: True BIOS Auto Balanced (0 RPM when cool)", null, true); if (Visible) SafeRefresh(false); });
                menu.Items.Add("Fans: Max Fan ON", null, (s, e) => { LatchMaxFanMode("Tray: ", false); if (Visible) SafeRefresh(false); });
            }
            _miHotkeys = new ToolStripMenuItem("Global Hotkeys (Ctrl+Alt+O / M / R)") { Checked = _hotkeysEnabled, CheckOnClick = true };
            _miHotkeys.Click += (s, e) => { _hotkeysEnabled = _miHotkeys.Checked; if (_hotkeysEnabled) RegisterGlobalHotkeys(); else UnregisterGlobalHotkeys(); };
            menu.Items.Add(_miHotkeys);
            if (HpWmiBios.IsUserAdmin())
            {
                var miKey = new ToolStripMenuItem("OMEN Key Action");
                string[] actNames = new[] { "Off (Disabled)", "Show / Hide OmenDeck", "Toggle Max Fan", "Cycle Eco / Balanced / Perf", "Toggle Refresh Rate", "Toggle Keyboard Backlight" };
                for (int i = 0; i < 6; i++)
                {
                    int cap = i;
                    var item = new ToolStripMenuItem(actNames[i]) { Checked = ((int)OmenKeyWatcher.CurrentAction == cap) };
                    item.Click += (s, e) => ApplyOmenKeyAction((OmenKeyAction)cap);
                    _miOmenKeyActs[i] = item;
                    miKey.DropDownItems.Add(item);
                }
                menu.Items.Add(miKey);
            }
            menu.Items.Add("Exit OmenDeck", null, (s, e) => ExitCleanly());

            _trayIcon = _hIconSmall != IntPtr.Zero ? Icon.FromHandle(_hIconSmall) : CreateModernTrayIcon();
            menu.Opening += (s, e) => { CloseTrayFlyout(); };
            _tray = new NotifyIcon { Icon = _trayIcon, Text = "OMEN DECK · Hover for Temp & W", ContextMenuStrip = menu, Visible = true };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (DateTime.UtcNow < _suppressTrayClickUntilUtc) return;
                if (_trayFlyout != null && !_trayFlyout.IsDisposed)
                {
                    if (_trayFlyout.Visible) { CloseTrayFlyout(); return; }
                    if ((DateTime.UtcNow - _trayFlyout.LastDeactivateUtc).TotalMilliseconds < 280) return;
                }
                _trayClickAnchor = Cursor.Position;
                ToggleTrayFlyout(_trayClickAnchor);
            };
            _tray.DoubleClick += (s, e) =>
            {
                _suppressTrayClickUntilUtc = DateTime.UtcNow.AddMilliseconds(450);
                CloseTrayFlyout();
                RestoreFromTray();
            };
            _tray.MouseMove += (s, e) => RequestTrayHoverRefresh(false);
        }

        void EnsureTrayFlyoutBuilt()
        {
            if (IsDisposed) return;
            if (_trayFlyout != null && !_trayFlyout.IsDisposed) return;
            _trayFlyout = new TrayFlyoutForm();
            _trayFlyout.ThermalPresetClicked += idx => HandleFlyoutThermalClick(idx);
            _trayFlyout.ToggleHzClicked += () =>
            {
                ToggleRefreshRateHotkey();
                RefreshTrayFlyoutAsync(_footerStatus);
            };
            _trayFlyout.ToggleKbdClicked += () =>
            {
                if (!HpWmiBios.IsUserAdmin()) { if (_trayFlyout != null) _trayFlyout.SetStatus("Requires Administrator."); return; }
                ToggleKeyboardBacklightUi();
                RefreshTrayFlyoutAsync(_footerStatus);
            };
            _trayFlyout.SleepGpuClicked += () =>
            {
                if (_latest != null && (!_latest.RtxPresent || _latest.RtxDState == "D3"))
                {
                    SystemControls.PinShellsToIGpu();
                    RefreshTrayFlyoutAsync(_latest.RtxPresent ? "dGPU in D3 (3-bus quiet) · Pinned UI apps -> iGPU." : "Pinned shell & UI apps -> iGPU.");
                    return;
                }
                if (_trayFlyout != null) _trayFlyout.SuppressDeactivate = true;
                var dr = MessageBox.Show("Pins explorer.exe to iGPU and restarts Explorer so dGPU can drop to D3 sleep.", "Drop dGPU to D3", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (_trayFlyout != null && !_trayFlyout.IsDisposed) _trayFlyout.SuppressDeactivate = false;
                if (dr == DialogResult.Yes)
                {
                    if (_trayFlyout != null && !_trayFlyout.IsDisposed) _trayFlyout.SetStatus("Restarting Explorer on iGPU...");
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        SystemControls.RestartExplorerCleanly();
                        Thread.Sleep(1100);
                        try
                        {
                            if (!IsDisposed && IsHandleCreated)
                                BeginInvoke((Action)(() =>
                                {
                                    if (IsDisposed) return;
                                    RefreshTrayIcon();
                                    RefreshTrayFlyoutAsync("Restarted Explorer on iGPU to drop dGPU to D3.");
                                    if (_trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible) _trayFlyout.Activate();
                                }));
                        }
                        catch { }
                    });
                }
            };
            _trayFlyout.MaxBatteryClicked += () =>
            {
                if (_trayFlyout != null && !_trayFlyout.IsDisposed)
                {
                    _trayFlyout.SetStatus("Applying 1-Click Max Battery Saver...");
                    _trayFlyout.Update();
                }
                RunOneClickMaxBatterySaver();
                RefreshTrayFlyoutAsync(_footerStatus);
            };
            _trayFlyout.OpenFullDeckClicked += () => RestoreFromTray();
            _trayFlyout.FlyoutClosed += () =>
            {
                _flyoutTimer.Stop();
                if (!IsDisposed && (!Visible || WindowState == FormWindowState.Minimized))
                    _trimTimer.Start();
            };
            try { var _ = _trayFlyout.Handle; } catch { }
        }

        void ToggleTrayFlyout(Point anchor)
        {
            if (IsDisposed) return;
            _trimTimer.Stop();
            NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, false);
            if (_trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible) { CloseTrayFlyout(); return; }
            EnsureTrayFlyoutBuilt();
            if (_latest == null) _latest = HardwareProbe.CollectInstantTraySeed();
            _trayFlyout.SyncState(_latest, _lowHz, _highHz, _activeThermalMode, _maxFanRequested, _profileFloorActive, _manualFanActive);
            _trayFlyout.PositionNearAnchor(anchor);
            _trayFlyout.Show();
            _trayFlyout.Activate();
            _flyoutTimer.Start();
            RefreshTrayFlyoutAsync(null);
        }

        void HandleFlyoutThermalClick(int idx)
        {
            if (!HpWmiBios.IsUserAdmin()) { if (_trayFlyout != null) _trayFlyout.SetStatus("Fans require Administrator."); return; }
            if (idx == 0) ApplyThermalProfileWithFloor(0, "Tray: ");
            else if (idx == 1) SetFansAutoMode("Tray: True BIOS Auto Balanced", null, true);
            else if (idx == 2) ApplyThermalProfileWithFloor(2, "Tray: ");
            else if (idx == 3) { if (_maxFanRequested) SetFansAutoMode("Tray: Auto Balanced", null, true); else LatchMaxFanMode("Tray: ", false); }
            if (Visible) SafeRefresh(false);
            RefreshTrayFlyoutAsync(_footerStatus);
        }

        void RefreshTrayFlyoutAsync(string statusOverride)
        {
            if (_trayFlyout == null || _trayFlyout.IsDisposed || !IsHandleCreated) return;
            if (!string.IsNullOrEmpty(statusOverride))
            {
                _trayFlyout.SetStatus(statusOverride);
                _pendingFlyoutStatus = statusOverride;
            }
            if (Interlocked.CompareExchange(ref _flyoutSampling, 1, 0) != 0)
            {
                if (!string.IsNullOrEmpty(statusOverride)) _flyoutReprobeQueued = true;
                return;
            }
            string activeStatus = statusOverride ?? _pendingFlyoutStatus;
            _pendingFlyoutStatus = null;
            _flyoutReprobeQueued = false;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                TelemetrySnapshot snap = null;
                try { snap = HardwareProbe.CollectTrayHoverSnapshot(true); }
                catch (Exception ex) { DiagLog.Record("Flyout.Probe", ex); }
                finally { Interlocked.Exchange(ref _flyoutSampling, 0); }

                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (IsDisposed) return;
                        if (snap != null)
                        {
                            if (_latest != null && _latest.TopProcs != null && _latest.TopProcs.Count > 0 && (snap.TopProcs == null || snap.TopProcs.Count == 0))
                                snap.TopProcs = _latest.TopProcs;
                            _latest = snap;
                            ApplyTrayTooltip(snap);
                            if (_trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible)
                                _trayFlyout.SyncState(snap, _lowHz, _highHz, _activeThermalMode, _maxFanRequested, _profileFloorActive, _manualFanActive, activeStatus);
                        }
                        if (_flyoutReprobeQueued && _trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible)
                        {
                            _flyoutReprobeQueued = false;
                            string nextSt = _pendingFlyoutStatus;
                            _pendingFlyoutStatus = null;
                            RefreshTrayFlyoutAsync(nextSt);
                        }
                    }));
                }
                catch { }
            });
        }

        void CloseTrayFlyout()
        {
            _flyoutTimer.Stop();
            if (_trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible)
            {
                try { _trayFlyout.Hide(); } catch { }
                if (!IsDisposed && (!Visible || WindowState == FormWindowState.Minimized)) _trimTimer.Start();
            }
        }

        void DisposeTrayFlyout()
        {
            _flyoutTimer.Stop();
            if (_trayFlyout != null)
            {
                var fl = _trayFlyout;
                _trayFlyout = null;
                try { if (!fl.IsDisposed) { fl.Hide(); fl.Dispose(); } } catch { }
            }
        }

        internal static string FormatTrayTooltip(TelemetrySnapshot s)
        {
            if (s == null) return "OMEN DECK · Hover for Temp & W";

            string siPart = s.ApuAsicW > 0
                ? string.Format(" · Si {0}W", s.ApuAsicW)
                : (!double.IsNaN(s.CpuPkgW) && s.CpuPkgW >= 0.05)
                    ? string.Format(" · Pkg {0:N1}W", s.CpuPkgW)
                    : "";
            bool gpuAwake = s.RtxPresent && s.RtxDState == "D0";
            string gpuWPart = (gpuAwake && !double.IsNaN(s.RtxPowerW) && s.RtxPowerW >= 0.5)
                ? string.Format(" · GPU {0:N0}W", s.RtxPowerW)
                : "";

            string line1;
            if (!s.BatteryPresent)
            {
                string cpuPart = siPart.Length > 0 ? siPart.Substring(3) : "AC";
                line1 = "AC · " + cpuPart + gpuWPart;
                if (siPart.Length == 0 && gpuWPart.Length == 0) line1 = "AC · Idle";
            }
            else if (!s.AcOnLine)
            {
                line1 = string.Format("BAT {0:N1}W ({1:N0}%)", Math.Abs(s.BattWatts), s.BattPct)
                      + (gpuWPart.Length > 0 ? gpuWPart : siPart);
            }
            else if (s.Charging && s.BattWatts > 0.2)
            {
                line1 = string.Format("AC +{0:N1}W ({1:N0}%)", s.BattWatts, s.BattPct)
                      + (gpuWPart.Length > 0 ? gpuWPart : siPart);
            }
            else
            {
                line1 = string.Format("AC {0:N0}%", s.BattPct)
                      + (siPart.Length > 0 ? siPart : " · Idle")
                      + gpuWPart;
            }

            string line2 = "CPU " + (s.CpuTempC > 0 ? (s.CpuTempC + "°C") : "--°C");
            if (s.RtxPresent)
            {
                if (gpuAwake)
                    line2 += s.RtxTempC > 0 ? string.Format(" · GPU {0}°C", s.RtxTempC) : " · GPU D0";
                else
                    line2 += " · dGPU D3";
            }
            else if (s.IGpuTempC > 0)
            {
                line2 += string.Format(" · iGPU {0}°C", s.IGpuTempC);
            }

            if (s.NvmeTempC > 0 && (line1.Length + 1 + line2.Length + 11) <= 63)
                line2 += string.Format(" · SSD {0}°C", s.NvmeTempC);

            string tip = line1 + "\n" + line2;
            if (tip.Length > 63)
            {
                int ssdIdx = line2.IndexOf(" · SSD ");
                if (ssdIdx > 0) tip = line1 + "\n" + line2.Substring(0, ssdIdx);
                if (tip.Length > 63) tip = tip.Substring(0, 62) + "…";
            }
            return tip;
        }

        void ApplyTrayTooltip(TelemetrySnapshot s)
        {
            if (_tray == null || IsDisposed) return;
            string tip = FormatTrayTooltip(s);
            if (!string.Equals(_lastTrayTipText, tip, StringComparison.Ordinal))
            {
                _lastTrayTipText = tip;
                try { _tray.Text = tip; } catch (Exception ex) { DiagLog.Record("Tray.Tip", ex); }
            }
        }

        void RequestTrayHoverRefresh(bool forceNow)
        {
            if (_tray == null || IsDisposed || !IsHandleCreated) return;
            if (!forceNow)
            {
                if (Visible && WindowState != FormWindowState.Minimized && !_pollPaused && _timer.Interval <= 2500 && (DateTime.UtcNow - _lastUiRefreshUtc).TotalSeconds < 2.5)
                    return;
                if ((DateTime.UtcNow - _lastTrayTipProbeUtc).TotalSeconds < 1.5) return;
            }
            if (Interlocked.CompareExchange(ref _trayHoverSampling, 1, 0) != 0) return;
            _lastTrayTipProbeUtc = DateTime.UtcNow;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                TelemetrySnapshot snap = null;
                try { snap = HardwareProbe.CollectTrayHoverSnapshot(); }
                catch (Exception ex) { DiagLog.Record("Tray.Probe", ex); }
                finally { Interlocked.Exchange(ref _trayHoverSampling, 0); }

                if (snap != null && !IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (IsDisposed || _tray == null) return;
                            _lastTrayTipProbeUtc = DateTime.UtcNow;
                            if (_latest == null) _latest = snap;
                            if (_lastTrayAnalyticsUtc == DateTime.MinValue && !_pollPaused && (!Visible || WindowState == FormWindowState.Minimized))
                            {
                                _lastTrayAnalyticsUtc = DateTime.UtcNow;
                                OmenDeckAnalytics.Ingest(snap);
                            }
                            ApplyTrayTooltip(snap);
                            if (!Visible || WindowState == FormWindowState.Minimized)
                                _trimTimer.Start();
                        }));
                    }
                    catch { }
                }
            });
        }

        void ApplyAppIcons()
        {
            try
            {
                if (_hIconLarge == IntPtr.Zero && _hIconSmall == IntPtr.Zero)
                    NativeWin32.ExtractIconExW(Application.ExecutablePath, 0, out _hIconLarge, out _hIconSmall, 1);
                if (_hIconLarge != IntPtr.Zero)
                {
                    if (_appIcon == null) _appIcon = Icon.FromHandle(_hIconLarge);
                    Icon = _appIcon;
                    NativeWin32.SendMessageW(Handle, 0x0080, (IntPtr)1, _hIconLarge);
                }
                if (_hIconSmall != IntPtr.Zero)
                    NativeWin32.SendMessageW(Handle, 0x0080, (IntPtr)0, _hIconSmall);
            }
            catch { }
        }

        static Icon CreateModernTrayIcon()
        {
            using (var bmp = new Bitmap(20, 20))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.Clear(Color.FromArgb(11, 9, 6));
                using (var border = new SolidBrush(Color.FromArgb(255, 158, 44)))
                using (var inner = new SolidBrush(Color.FromArgb(11, 9, 6)))
                using (var hi = new SolidBrush(Color.FromArgb(255, 192, 105)))
                using (var dim = new SolidBrush(Color.FromArgb(46, 35, 22)))
                {
                    g.FillRectangle(border, 1, 4, 16, 12);
                    g.FillRectangle(border, 17, 7, 2, 6);
                    g.FillRectangle(inner, 3, 6, 12, 8);
                    g.FillRectangle(border, 4, 7, 2, 6);
                    g.FillRectangle(border, 7, 7, 2, 6);
                    g.FillRectangle(hi, 10, 7, 2, 6);
                    g.FillRectangle(dim, 13, 7, 1, 6);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        void BuildUi()
        {
            float scale = 1f;
            try { uint d = NativeWin32.GetDpiForSystem(); if (d >= 96) scale = d / 96f; } catch { }
            Func<int, int> S = x => (int)Math.Round(x * scale);
            bool isAdmin = HpWmiBios.IsUserAdmin();

            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int w = Math.Min(S(1040), Math.Max(780, wa.Width - 28));
            int h = Math.Min(S(760), Math.Max(600, wa.Height - 40));
            ClientSize = new Size(w, h);
            MinimumSize = new Size(Math.Min(S(920), w), Math.Min(S(680), h));

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(S(9)), BackColor = Theme.Canvas };
            root.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(74, 58, 38), 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, root.Width - 1, root.Height - 1);
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(46)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
            Controls.Add(root);

            // 1. HEADER + AMBER PIXEL BATTERY EMBLEM + LIVE SPARKLINE
            _hdr = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "", Accent = Theme.Cyan, Radius = 4, Margin = new Padding(0, 0, 0, S(5)) };
            _hdr.Paint += (s, e) =>
            {
                if (IsDisposed || Disposing || _hdr.IsDisposed || _hdr.Width <= 40 || _hdr.Height <= 20 || _pillPwr == null) return;
                try
                {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                var oldSmooth = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.None;
                int bx = S(12), by = S(13), bw = S(22), bh = S(14);
                int pad = Math.Max(2, S(2));
                using (var amber = new SolidBrush(Color.FromArgb(255, 158, 44)))
                using (var gold = new SolidBrush(Color.FromArgb(255, 192, 105)))
                using (var dark = new SolidBrush(Color.FromArgb(11, 9, 6)))
                using (var dim = new SolidBrush(Color.FromArgb(46, 35, 22)))
                {
                    g.FillRectangle(amber, bx, by, bw, bh);
                    g.FillRectangle(amber, bx + bw, by + S(4), S(3), bh - S(8));
                    g.FillRectangle(dark, bx + pad, by + pad, bw - pad * 2, bh - pad * 2);
                    int barY = by + pad + Math.Max(1, S(1));
                    int barH = bh - pad * 2 - Math.Max(2, S(2));
                    int innerX = bx + pad + Math.Max(1, S(1));
                    int innerW = bw - pad * 2 - Math.Max(2, S(2));
                    int gap = Math.Max(1, S(1));
                    int barW = Math.Max(2, (innerW - gap * 3) / 4);
                    for (int bi = 0; bi < 4; bi++)
                    {
                        var br = bi == 2 ? gold : (bi == 3 ? dim : amber);
                        g.FillRectangle(br, innerX + bi * (barW + gap), barY, barW, barH);
                    }
                }
                g.SmoothingMode = oldSmooth;

                using (var bt = new SolidBrush(Theme.Text))
                using (var bd = new SolidBrush(Theme.TextSub))
                {
                    g.DrawString("OMEN DECK", Theme.FBigCompact, bt, S(42), S(9));
                    string sub = _latest != null ? (_latest.SystemModel + (string.IsNullOrEmpty(_latest.BoardId) ? "" : (" · " + _latest.BoardId))) : "Detecting Hardware...";
                    using (var sfSub = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                        g.DrawString(sub, Theme.FLine, bd, new RectangleF(S(134), S(12), S(130), S(18)), sfSub);
                }

                int sx = S(268);
                int rightBound = (_pillReboot != null && _pillReboot.Visible) ? _pillReboot.Left : _pillPwr.Left;
                int sw = rightBound - sx - S(12);
                if (sw >= S(70) && _hdr.Height > S(18) && OmenDeckAnalytics.History.Count >= 2)
                {
                    var sr = new Rectangle(sx, S(6), sw, _hdr.Height - S(12));
                    var ptsHist = OmenDeckAnalytics.SliceWindow(60);
                    if (ptsHist.Count >= 2)
                    {
                        var lBat = new List<double>(ptsHist.Count);
                        var lApu = new List<double>(ptsHist.Count);
                        double maxV = 28.0;
                        for (int i = 0; i < ptsHist.Count; i++)
                        {
                            lBat.Add(ptsHist[i].BatteryW); lApu.Add(ptsHist[i].ApuAsicW);
                            if (ptsHist[i].BatteryW > maxV) maxV = ptsHist[i].BatteryW;
                        }
                        maxV = Math.Ceiling(maxV * 1.25);
                        using (var gp = Theme.RoundRect(sr, 6))
                        {
                            using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                            using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, gp);
                            g.SetClip(gp);
                            Theme.DrawSparkSeries(g, sr, lBat, maxV, Theme.Amber, true);
                            Theme.DrawSparkSeries(g, sr, lApu, maxV, Theme.Cyan, false);
                            g.ResetClip();
                        }
                        using (var bs = new SolidBrush(Theme.TextSub))
                            g.DrawString("1m Total W / Silicon W", Theme.FStripLbl, bs, sx + S(6), sr.Top + S(2));
                    }
                }
                }
                catch (Exception ex) { DiagLog.Record("Header.Paint", ex); }
            };

            _pillReboot = new PillButton { Text = "Reboot Queued", Accent = Theme.Amber, Active = true, Visible = false, Size = new Size(S(112), S(26)) };
            _pillReboot.Click += (s, e) => ConfirmAndRebootQueued();
            _pillPwr = new PillButton { Text = "AC · " + _highHz + "Hz", Accent = Theme.Cyan, Active = true, Size = new Size(S(90), S(26)) };
            _pillPwr.Click += (s, e) =>
            {
                if (_highHz != _lowHz) ToggleRefreshRateHotkey();
                else SetFooter(string.Format("Power: {0} · Fixed {1} Hz display.", _latest != null && _latest.AcOnLine ? "AC Wall" : "Battery", _highHz));
            };
            _btnDiag = new PillButton { Text = "Export Diag", Accent = Theme.Violet, Active = false, Size = new Size(S(84), S(26)) };
            _btnDiag.Click += (s, e) => SetFooter(HardwareProbe.ExportSanitizedDiagnostics(_latest));
            _pillAdmin = new PillButton { Text = isAdmin ? "Admin Active" : "Unlock BIOS Fans", Accent = isAdmin ? Theme.Mint : Theme.Amber, Active = true, Size = new Size(S(112), S(26)) };
            if (!isAdmin) _pillAdmin.Click += (s, e) => RelaunchAdmin();
            else _pillAdmin.Click += (s, e) => SetFooter("Administrator active: WMI BIOS fans, 0x52 MUX, 0x2B Charge & HKLM efficiency unlocked.");

            _segPoll = new SegmentedBar
            {
                Labels = new[] { "1s", "2s", "5s", "Pause" },
                Colors = new[] { Theme.Cyan, Theme.Cyan, Theme.Mint, Theme.Amber },
                SelectedIndex = 1,
                Size = new Size(S(152), S(26))
            };
            _segPoll.SegmentClicked += idx =>
            {
                _userPickedPoll = true;
                _pollPaused = (idx == 3);
                _segPoll.SelectedIndex = idx;
                _segPoll.Invalidate();
                if (idx == 3) _timer.Stop();
                else { _timer.Interval = idx == 0 ? 1000 : idx == 1 ? 2000 : 5000; if (Visible) _timer.Start(); }
            };

            _btnWinMin = new WindowChromeButton { Kind = 0, Size = new Size(S(26), S(24)) };
            _btnWinMin.Click += (s, e) => { WindowState = FormWindowState.Minimized; };
            _btnWinMax = new WindowChromeButton { Kind = 1, Size = new Size(S(26), S(24)) };
            _btnWinMax.Click += (s, e) => ToggleMaximizeWindow();
            _btnWinClose = new WindowChromeButton { Kind = 2, Size = new Size(S(26), S(24)) };
            _btnWinClose.Click += (s, e) => { Close(); };

            _hdr.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (e.Clicks == 2) ToggleMaximizeWindow();
                else { NativeWin32.ReleaseCapture(); NativeWin32.SendMessageW(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero); }
            };

            _hdr.Controls.AddRange(new Control[] { _pillReboot, _pillPwr, _btnDiag, _pillAdmin, _segPoll, _btnWinMin, _btnWinMax, _btnWinClose });
            _hdr.Resize += (s, e) =>
            {
                int cy = (_hdr.Height - _btnWinClose.Height) / 2;
                int py = (_hdr.Height - _segPoll.Height) / 2;
                _btnWinClose.Location = new Point(_hdr.Width - _btnWinClose.Width - S(8), cy);
                _btnWinMax.Location = new Point(_btnWinClose.Left - _btnWinMax.Width - S(4), cy);
                _btnWinMin.Location = new Point(_btnWinMax.Left - _btnWinMin.Width - S(4), cy);
                _segPoll.Location = new Point(_btnWinMin.Left - _segPoll.Width - S(8), py);
                _pillAdmin.Location = new Point(_segPoll.Left - _pillAdmin.Width - S(6), py);
                _btnDiag.Location = new Point(_pillAdmin.Left - _btnDiag.Width - S(6), py);
                _pillPwr.Location = new Point(_btnDiag.Left - _pillPwr.Width - S(6), py);
                _pillReboot.Location = new Point(_pillPwr.Left - _pillReboot.Width - S(6), py);
            };
            root.Controls.Add(_hdr, 0, 0);

            // 2. NAVIGATION TAB STRIP
            _navTabs = new SegmentedBar
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, S(6)),
                Labels = new[] { "Overview", "Power Lab", "Wakeup Guard", "Thermals & Batt", "Processes", "Keyboard RGB" },
                Colors = new[] { Theme.Cyan, Theme.Amber, Theme.Coral, Theme.Mint, Theme.Violet, Theme.Amber },
                SelectedIndex = 0
            };
            _navTabs.SegmentClicked += idx => SwitchTab(idx);
            root.Controls.Add(_navTabs, 0, 1);

            // 3. TAB CONTENT HOST
            _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
            root.Controls.Add(_pageHost, 0, 2);

            BuildOverviewPage(S, isAdmin);
            _pageHost.Controls.Add(_viewOverview);

            _lblGlobalStatus = new Label
            {
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                ForeColor = Theme.TextSub,
                BackColor = Theme.Canvas,
                Font = Theme.FStripSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = _footerStatus,
                Padding = new Padding(4, 0, 4, 0)
            };
            root.Controls.Add(_lblGlobalStatus, 0, 3);
        }

        void EnsureTabBuilt(int idx)
        {
            if (idx == 1 && _viewPowerLab == null)
            {
                _viewPowerLab = new PowerAnalyticsView { Dock = DockStyle.Fill, Visible = false };
                _viewPowerLab.StatusMsg += SetFooter;
                _viewPowerLab.WindowChanged += sec => _powerWinSeconds = sec;
                _viewPowerLab.SetWindowSeconds(_powerWinSeconds);
                _pageHost.Controls.Add(_viewPowerLab);
            }
            else if (idx == 2 && _viewWakeup == null)
            {
                _viewWakeup = new WakeupDetectiveView { Dock = DockStyle.Fill, Visible = false };
                _viewWakeup.StatusMsg += SetFooter;
                _viewWakeup.GpuPinAppRequested += HandleGpuPinByName;
                _pageHost.Controls.Add(_viewWakeup);
            }
            else if (idx == 3 && _viewThermals == null)
            {
                OmenDeckAnalytics.RefreshBatteryReportXml(false);
                _viewThermals = new ThermalsBatteryView { Dock = DockStyle.Fill, Visible = false };
                _viewThermals.StatusMsg += SetFooter;
                _viewThermals.ChargeModeChanged += ApplyChargeModeSelection;
                _viewThermals.BiosOptimizerToggleRequested += HandleBiosOptimizerToggle;
                _viewThermals.LidHibernateToggled += HandleLidHibernateToggle;
                _viewThermals.AutomationChanged += SyncOverviewAutomationToggles;
                _viewThermals.ApplyDcNowClicked += RunSelectedDcAutomationNow;
                _viewThermals.ApplyCustomCurveRequested += () => { ApplyThermalProfileWithFloor(3, "Custom Curve: "); SafeRefresh(false); };
                _viewThermals.CheckUpdatesClicked += () => CheckForUpdatesUi();
                _viewThermals.SetFanBounds(_minFanSlider, _maxFanSlider, HpWmiBios.FanScaleIsPercent);
                _pageHost.Controls.Add(_viewThermals);
            }
            else if (idx == 4 && _viewProcesses == null)
            {
                _viewProcesses = new ProcessGovernorView { Dock = DockStyle.Fill, Visible = false };
                _viewProcesses.StatusMsg += SetFooter;
                _viewProcesses.SortChanged += sm => { _procSort = sm; SafeRefresh(false); };
                _viewProcesses.AdaptiveGovChanged += on => { _adaptiveGov = on; SetFooter(on ? "Adaptive Governor enabled: auto-switches Eco/Balanced on sustained battery load." : "Adaptive Governor paused."); };
                _viewProcesses.MuxModeRequested += HandleMuxSwitchRequest;
                _viewProcesses.BiosSettingToggleRequested += HandleProcessBiosToggle;
                _viewProcesses.OmenKeyActionChanged += ApplyOmenKeyAction;
                _viewProcesses.EndTaskClicked += HandleEndTask;
                _viewProcesses.EcoClicked += HandleEcoToggle;
                _viewProcesses.GpuPinClicked += HandleGpuPinToggle;
                _pageHost.Controls.Add(_viewProcesses);
            }
            else if (idx == 5 && _viewKeyboard == null)
            {
                _viewKeyboard = new KeyboardRgbView { Dock = DockStyle.Fill, Visible = false };
                _viewKeyboard.StatusMsg += SetFooter;
                _viewKeyboard.BacklightStateChanged += () => { HardwareProbe.InvalidateSlowCaches(); if (Visible) SafeRefresh(false); };
                _pageHost.Controls.Add(_viewKeyboard);
            }
        }

        void SwitchTab(int idx)
        {
            if (!_uiBuilt) EnsureUiBuilt();
            _activeTab = idx;
            EnsureTabBuilt(idx);
            _navTabs.SelectedIndex = idx; _navTabs.Invalidate();
            _viewOverview.Visible = idx == 0;
            if (_viewPowerLab != null) _viewPowerLab.Visible = idx == 1;
            if (_viewWakeup != null) _viewWakeup.Visible = idx == 2;
            if (_viewThermals != null) _viewThermals.Visible = idx == 3;
            if (_viewProcesses != null) _viewProcesses.Visible = idx == 4;
            if (_viewKeyboard != null) _viewKeyboard.Visible = idx == 5;
            if (idx == 3 && _viewThermals != null)
            {
                bool optSup, optRo, optEn, optAct;
                HpWmiBios.GetAdaptiveBatteryExtender(out _biosOptSettingName, out optSup, out optRo, out optEn, out optAct);
                if (optSup && !_initialBiosOptEn.HasValue) _initialBiosOptEn = optEn;
                _pendingBiosOptReboot = optSup && _initialBiosOptEn.HasValue && (optEn != _initialBiosOptEn.Value);
                _viewThermals.SyncBiosOptimizerState(optSup, optRo, optEn, optAct, HpWmiBios.IsUserAdmin(), _pendingBiosOptReboot);
                bool cmSup = HpWmiBios.ProbeChargeModeSupported();
                string cmLbl = !cmSup ? "N/A (No HP 0x2B)" : "Admin Required";
                if (cmSup && HpWmiBios.IsUserAdmin()) HpWmiBios.GetBatteryChargeMode(out cmLbl);
                string cmStatus = (!cmSup || !HpWmiBios.IsUserAdmin()) ? ("0x2B: " + cmLbl) : ((_chargeModeSetting == 1 ? "80% Cap · " : "") + "0x2B: " + cmLbl);
                _viewThermals.SyncChargeModeState(cmSup, HpWmiBios.IsUserAdmin(), cmStatus, _chargeModeSetting);
                bool kbdSup = _latest != null ? _latest.BacklightSupported : false;
                bool thermSup = HpWmiBios.HasGamingWmiSchema() && (!HpWmiBios.IsUserAdmin() || HpWmiBios.FanControlSupported);
                _viewThermals.SyncUniversalCapabilities(_lowHz, _highHz, kbdSup, thermSup, HpWmiBios.IsUserAdmin());
                if (_latest != null)
                {
                    if (!_latest.HasHpGamingWmi || (_latest.IsAdmin && !_latest.ChargeModeSupported))
                        _viewThermals.SyncChargeModeState(false, _latest.IsAdmin, _latest.HasHpGamingWmi ? "0x2B: Unsupported" : "0x2B: N/A (Non-HP WMI)", _chargeModeSetting);
                }
            }
            if (idx == 4) { RefreshMuxAndKeyControls(); SyncProcessBiosControls(); if (_viewProcesses != null) _viewProcesses.SyncAdaptiveGov(_adaptiveGov); }
            if (idx == 5 && _viewKeyboard != null) _viewKeyboard.ProbeFromHardware();
            if (idx == 2 || idx == 4) SafeRefresh(false);
            else if (_latest != null) PushDataToActiveViews(_latest);
        }

        void ApplyChargeModeSelection(int mode)
        {
            _chargeModeSetting = mode;
            if (!HpWmiBios.IsUserAdmin()) { SetFooter("Battery Charge Mode (0x2B) requires Administrator."); return; }
            string detail;
            if (mode == 0)
            {
                HpWmiBios.SetBatteryChargeInhibit(false, out detail);
                _viewThermals.FirmwareChargeStatus = "0x2B: " + detail;
                SetFooter("Battery Charge Mode -> Normal Auto (" + detail + ").");
            }
            else if (mode == 1)
            {
                double pct = _latest != null ? _latest.BattPct : 0;
                bool wantInhibit = pct >= 80.0;
                HpWmiBios.SetBatteryChargeInhibit(wantInhibit, out detail);
                _viewThermals.FirmwareChargeStatus = "80% Cap (" + detail + ")";
                SetFooter(string.Format("80% Limit armed (Batt {0:N0}% -> {1}; auto-restores Auto on exit).", pct, detail));
            }
            else
            {
                HpWmiBios.SetBatteryChargeInhibit(true, out detail);
                _viewThermals.FirmwareChargeStatus = "HOLD (" + detail + ")";
                SetFooter("Battery Charge INHIBITED via 0x2B (" + detail + "; auto-restores Auto on exit!).");
            }
            _viewThermals.UpdateData(_latest);
        }

        void SyncPendingRebootPill()
        {
            if (_pillReboot == null) return;
            bool any = _pendingMuxMode >= 0 || _pendingBiosOptReboot || _pendingBiosFanReboot || _pendingBiosFnReboot;
            if (_pillReboot.Visible != any) { _pillReboot.Visible = any; _hdr.Invalidate(); }
        }

        void ConfirmAndRebootQueued()
        {
            var items = new List<string>();
            if (_pendingMuxMode >= 0) items.Add("GPU MUX");
            if (_pendingBiosOptReboot) items.Add("Battery Optimizer");
            if (_pendingBiosFanReboot) items.Add("Fan Always On");
            if (_pendingBiosFnReboot) items.Add("Action Keys");
            if (MessageBox.Show("Restart Windows now to apply queued BIOS changes?\n\nQueued: " + (items.Count > 0 ? string.Join(", ", items.ToArray()) : "BIOS Settings"), "OmenDeck · Restart Queued Changes", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                TriggerQueuedReboot("BIOS Changes");
        }

        void TriggerQueuedReboot(string what)
        {
            try { Process.Start("shutdown", "/r /t 0"); }
            catch { SetFooter(what + " saved, but auto-restart failed. Please restart manually."); }
        }

        void HandleLidHibernateToggle(bool wantHib)
        {
            if (!HpWmiBios.IsUserAdmin()) { SetFooter("Lid Hibernate on DC requires Administrator."); return; }
            string detail;
            bool ok = SystemControls.SetLidHibernateOnDc(wantHib, out detail);
            SetFooter(ok ? detail : ("Lid Hibernate failed: " + detail));
        }

        void HandleBiosOptimizerToggle(bool wantEnable)
        {
            if (!HpWmiBios.IsUserAdmin()) { SetFooter("Adaptive Battery Extender requires Administrator."); return; }
            bool optSup, optRo, optEn, optAct;
            HpWmiBios.GetAdaptiveBatteryExtender(out _biosOptSettingName, out optSup, out optRo, out optEn, out optAct);
            if (!optSup || optRo) { SetFooter(optRo ? "Adaptive Battery Extender is locked (Read-Only) in this laptop's BIOS." : "Adaptive Battery Extender/Optimizer is not supported on this laptop's BIOS."); if (_viewThermals != null) _viewThermals.SyncBiosOptimizerState(optSup, optRo, optEn, optAct, true); return; }
            if (!_initialBiosOptEn.HasValue) _initialBiosOptEn = optEn;

            double designWh = HardwareProbe.BattHealth.DesignMWh > 0 ? HardwareProbe.BattHealth.DesignMWh / 1000.0 : 0;
            var dr = MuxSwitchDialog.ShowBiosOptimizerPrompt(this, optEn, optAct, wantEnable, designWh);
            if (dr == DialogResult.Cancel) return;

            string detail;
            bool ok = HpWmiBios.SetAdaptiveBatteryExtender(_biosOptSettingName, wantEnable, out detail);
            HpWmiBios.GetAdaptiveBatteryExtender(out _biosOptSettingName, out optSup, out optRo, out optEn, out optAct);
            _pendingBiosOptReboot = ok && _initialBiosOptEn.HasValue && (optEn != _initialBiosOptEn.Value);
            if (_viewThermals != null) _viewThermals.SyncBiosOptimizerState(optSup, optRo, optEn, optAct, true, _pendingBiosOptReboot);
            SyncPendingRebootPill();
            if (!ok) { SetFooter("BIOS Optimizer update failed: " + detail); return; }

            SetFooter(_pendingBiosOptReboot
                ? string.Format("BIOS Optimizer -> {0} queued (restart when ready).", wantEnable ? "Enable" : "Disable")
                : string.Format("BIOS Optimizer reverted to {0} ({1}).", wantEnable ? "Enable" : "Disable", detail));
            if (dr == DialogResult.Yes) TriggerQueuedReboot("BIOS Optimizer");
        }

        void SyncProcessBiosControls()
        {
            if (_viewProcesses == null) return;
            bool fSup, fRo, fEn, kSup, kRo, kEn; string fn, fk, fr;
            HpWmiBios.GetBiosEnumSetting(HpWmiBios.FanAlwaysOnNames, out fn, out fSup, out fRo, out fEn, out fr);
            HpWmiBios.GetBiosEnumSetting(HpWmiBios.ActionKeyNames, out fk, out kSup, out kRo, out kEn, out fr);
            if (fSup && !_initialBiosFanEn.HasValue) _initialBiosFanEn = fEn;
            if (kSup && !_initialBiosFnEn.HasValue) _initialBiosFnEn = kEn;
            _pendingBiosFanReboot = fSup && _initialBiosFanEn.HasValue && (fEn != _initialBiosFanEn.Value);
            _pendingBiosFnReboot = kSup && _initialBiosFnEn.HasValue && (kEn != _initialBiosFnEn.Value);
            _viewProcesses.SyncBiosSettingControls(fSup, fRo, fEn, _pendingBiosFanReboot, kSup, kRo, kEn, _pendingBiosFnReboot, HpWmiBios.IsUserAdmin());
            SyncPendingRebootPill();
        }

        void HandleProcessBiosToggle(string which)
        {
            if (!HpWmiBios.IsUserAdmin()) { SetFooter("BIOS settings require Administrator."); return; }
            bool isFan = (which == "FanAlwaysOn");
            string[] cands = isFan ? HpWmiBios.FanAlwaysOnNames : HpWmiBios.ActionKeyNames;
            string sName; bool sup, ro, curEn; string _;
            HpWmiBios.GetBiosEnumSetting(cands, out sName, out sup, out ro, out curEn, out _);
            if (!sup || ro) { SetFooter((isFan ? "Fan Always On" : "Action Key Mode") + (ro ? " is locked in this BIOS." : " is not supported on this laptop.")); SyncProcessBiosControls(); return; }
            bool want = !curEn;
            string title = isFan ? "BIOS Fan Always On" : "BIOS Action Key Mode";
            string impact = isFan
                ? (want ? "Keeps cooling fans spinning gently at idle while plugged into AC." : "Lets cooling fans spin down to 0 RPM at cool AC idle.")
                : (want ? "Makes top-row keys trigger brightness/media directly without holding Fn." : "Makes top-row keys act as standard F1-F12 (hold Fn for brightness/media).");
            var dr = MuxSwitchDialog.ShowBiosTogglePrompt(this, title, curEn ? "BIOS ON" : "BIOS OFF", want ? "BIOS ON" : "BIOS OFF", impact, curEn, want);
            if (dr == DialogResult.Cancel) return;
            string detail;
            bool ok = HpWmiBios.SetBiosEnumSetting(sName, want, out detail);
            SyncProcessBiosControls();
            if (!ok) { SetFooter(title + " failed: " + detail); return; }
            SetFooter(title + " -> " + (want ? "Enable" : "Disable") + " queued (" + detail + ").");
            if (dr == DialogResult.Yes) TriggerQueuedReboot(title);
        }

        void BuildOverviewPage(Func<int, int> S, bool isAdmin)
        {
            _viewOverview = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.Canvas };
            _viewOverview.RowStyles.Add(new RowStyle(SizeType.Absolute, S(142)));
            _viewOverview.RowStyles.Add(new RowStyle(SizeType.Absolute, S(66)));
            _viewOverview.RowStyles.Add(new RowStyle(SizeType.Absolute, S(276)));
            _viewOverview.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, S(6)) };
            for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _cardBatt = new MetricHeroCard { Dock = DockStyle.Fill, HeaderText = "Power & Battery", Accent = Theme.Mint, RingColor = Theme.Mint, Margin = new Padding(0, 0, S(6), 0) };
            _cardCpu = new MetricHeroCard { Dock = DockStyle.Fill, HeaderText = "CPU & Silicon Rails", Accent = Theme.Cyan, RingColor = Theme.Cyan, Margin = new Padding(0, 0, S(6), 0) };
            _cardGpu = new MetricHeroCard { Dock = DockStyle.Fill, HeaderText = "dGPU · 3-Bus Guard", Accent = Theme.Violet, RingColor = Theme.Violet, Margin = new Padding(0, 0, S(6), 0) };
            _cardFan = new MetricHeroCard { Dock = DockStyle.Fill, HeaderText = "Fans, Kbd & Display", Accent = Theme.Amber, RingColor = Theme.Amber, Margin = Padding.Empty };
            cards.Controls.AddRange(new Control[] { _cardBatt, _cardCpu, _cardGpu, _cardFan });
            _viewOverview.Controls.Add(cards, 0, 0);

            _tempPowerStrip = new ThermalPowerStrip { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(6)) };
            _viewOverview.Controls.Add(_tempPowerStrip, 0, 1);

            var deck = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, S(6)) };
            deck.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4f));
            deck.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            deck.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));

            int lx = S(12), fullW = S(292);
            var cFan = _cardFanCtl = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = isAdmin ? "Fans & Thermal Profile" : (HpWmiBios.HasGamingWmiSchema() ? "Fans & Thermal (Admin Locked)" : "Fans & Thermal (N/A - Non-HP WMI)"), Accent = Theme.Amber, Margin = new Padding(0, 0, S(6), 0) };
            _segThermal = new SegmentedBar { Location = new Point(lx, S(34)), Size = new Size(fullW, S(27)), Labels = new[] { "Eco", "Balanced", "Perf", "Curve" }, Colors = new[] { Theme.Mint, Theme.Cyan, Theme.Coral, Theme.Amber }, SelectedIndex = -1, Locked = !isAdmin };
            _segThermal.SegmentClicked += idx =>
            {
                ApplyThermalProfileWithFloor(idx, "");
                SafeRefresh(false);
            };
            _btnMaxFan = new PillButton { Text = "Max Fan ON", Accent = Theme.Coral, Locked = !isAdmin, Location = new Point(lx, S(68)), Size = new Size(S(140), S(27)) };
            _btnMaxFan.Click += (s, e) => { LatchMaxFanMode("", false); SafeRefresh(false); };
            _btnAutoFan = new PillButton { Text = "Reset Fans Auto", Accent = Theme.Mint, Locked = !isAdmin, Location = new Point(lx + S(148), S(68)), Size = new Size(S(144), S(27)) };
            _btnAutoFan.Click += (s, e) => { SetFansAutoMode("Fans reset to True BIOS Auto (saved · 0 RPM allowed when cool)", null, true); SafeRefresh(false); };
            _lblManualTarget = new Label { Text = "Manual Fan Target (2000 - 6200 RPM)", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(101)), Size = new Size(fullW, S(16)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _sldFanRpm = new SleekSlider { Location = new Point(lx, S(118)), Size = new Size(fullW, S(24)), Minimum = 20, Maximum = 62, Value = 30, DisplayMultiplier = 100, FormatSuffix = " RPM", Accent = Theme.Amber, Locked = !isAdmin };
            _btnApplyRpm = new PillButton { Text = "Apply Fan RPM", Accent = Theme.Amber, Locked = !isAdmin, Location = new Point(lx, S(147)), Size = new Size(fullW, S(27)) };
            _btnApplyRpm.Click += (s, e) =>
            {
                _manualFanActive = true; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = false; _driftRetryCount = 0;
                _lastFanCommandUtc = DateTime.UtcNow;
                _tglZeroFan.Checked = false;
                _segThermal.SelectedIndex = -1; _segThermal.Invalidate();
                _btnMaxFan.Active = false; _btnMaxFan.Invalidate();
                _btnApplyRpm.Active = true; _btnApplyRpm.Invalidate();
                SyncKeepaliveState();
                string pNote = SystemControls.EnsureOmenHubPausedForFanOverride();
                int r = _sldFanRpm.Value * 100;
                FanStateStore.Save("Manual", r);
                bool ok = HpWmiBios.SetManualFanRpm(r, r, _minFanSlider, _maxFanSlider);
                SyncFanSliderUi(r, "Manual Fan", false);
                SetFooter(ok
                    ? ("Manual fan target -> " + FormatFanVal(r) + " (saved · 12s EC heartbeat ON" + pNote + ").")
                    : ("Manual RPM rejected (RC=" + HpWmiBios.LastReturnCode + ")."));
                SafeRefresh(false);
            };
            _tglZeroFan = new ToggleSwitchRow { Text = "0 RPM Fan Stop (Cool <55C Idle Only)", Location = new Point(lx, S(180)), Size = new Size(fullW, S(23)), Accent = Theme.Amber, Locked = !isAdmin };
            _tglZeroFan.Toggled += (s, e) =>
            {
                if (_tglZeroFan.Checked)
                {
                    if (MessageBox.Show("Zero-RPM stops fans until Reset Auto or Exit (auto-aborts >=93C).\nUse ONLY on cool (<55C) battery idle!", "Confirm 0-RPM Fan Stop", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        _manualFanActive = true; _smartCurveActive = false; _profileFloorActive = false; _maxFanRequested = false; _driftRetryCount = 0;
                        _lastFanCommandUtc = DateTime.UtcNow;
                        _segThermal.SelectedIndex = -1; _segThermal.Invalidate();
                        _btnMaxFan.Active = false; _btnMaxFan.Invalidate();
                        _btnApplyRpm.Active = false; _btnApplyRpm.Invalidate();
                        SyncFanSliderUi(_minFanSlider * 100, "Manual Fan", false);
                        SyncKeepaliveState();
                        string pNote = SystemControls.EnsureOmenHubPausedForFanOverride();
                        bool ok = HpWmiBios.SetManualFanRpm(0, 0, _minFanSlider, _maxFanSlider);
                        SetFooter(ok ? ("0 RPM Fan Stop latched (auto-releases at >=93C)" + pNote + ".") : ("0 RPM rejected (RC=" + HpWmiBios.LastReturnCode + ")."));
                        SafeRefresh(false);
                    }
                    else { _tglZeroFan.Checked = false; SetFooter("0 RPM Fan Stop canceled."); }
                }
                else
                {
                    SetFansAutoMode("0 RPM disabled -> restored True BIOS Auto Balanced", null, false);
                    SafeRefresh(false);
                }
            };
            var lblDc = new Label { Text = "Windows DC Boost & Timer Coalescing:", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(210)), Size = new Size(fullW, S(16)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _segDcPower = new SegmentedBar { Location = new Point(lx, S(229)), Size = new Size(fullW, S(27)), Labels = new[] { "Ultra Saver", "Balanced DC", "Boost" }, Colors = new[] { Theme.Mint, Theme.Cyan, Theme.Coral }, Locked = !isAdmin };
            _segDcPower.SegmentClicked += idx =>
            {
                string preset = idx == 0 ? "UltraBattery" : idx == 1 ? "BalancedDC" : "PerfDC";
                bool ok = SystemControls.SetDcPowerPreset(preset);
                if (ok) { _segDcPower.SelectedIndex = idx; _segDcPower.Invalidate(); }
                SetFooter(ok ? ("DC Power Preset -> " + (idx == 0 ? "Ultra Saver (Boost Off, 500ms Coal)." : idx == 1 ? "Balanced DC." : "Boost Performance DC.")) : "Failed to apply powercfg DC preset (check Admin).");
                SafeRefresh(false);
            };
            EventHandler fanAdminMsg = (s, e) => SetFooter(!HpWmiBios.HasGamingWmiSchema() || (HpWmiBios.IsUserAdmin() && !HpWmiBios.FanControlSupported)
                ? "HP OMEN/Victus BIOS fan control WMI (hpqBIntM) is not supported on this laptop."
                : "Requires Administrator. Click 'Unlock BIOS Fans' at top right.");
            EventHandler adminMsg = (s, e) => SetFooter("Requires Administrator. Click 'Unlock BIOS Fans' at top right.");
            _segThermal.LockedClick += fanAdminMsg;
            _btnMaxFan.LockedClick += fanAdminMsg;
            _btnAutoFan.LockedClick += fanAdminMsg;
            _sldFanRpm.LockedClick += fanAdminMsg;
            _btnApplyRpm.LockedClick += fanAdminMsg;
            _tglZeroFan.LockedClick += fanAdminMsg;
            _segDcPower.LockedClick += adminMsg;

            _btnEditCurve = new PillButton { Text = "Edit Curve", Accent = Theme.Amber, Location = new Point(lx + fullW - S(76), S(6)), Size = new Size(S(78), S(22)) };
            _btnEditCurve.Click += (s, e) =>
            {
                SwitchTab(3);
                if (_viewThermals != null)
                {
                    _viewThermals.SetFanBounds(_minFanSlider, _maxFanSlider, HpWmiBios.FanScaleIsPercent);
                    _viewThermals.OpenFanCurveEditor();
                }
            };
            cFan.Controls.AddRange(new Control[] { _btnEditCurve, _segThermal, _btnMaxFan, _btnAutoFan, _lblManualTarget, _sldFanRpm, _btnApplyRpm, _tglZeroFan, lblDc, _segDcPower });
            ResizeCardRows(cFan, S, new Control[] { _segThermal, _lblManualTarget, _sldFanRpm, _btnApplyRpm, _tglZeroFan, lblDc, _segDcPower });

            var cDisp = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Display & Panel Efficiency", Accent = Theme.Cyan, Margin = new Padding(0, 0, S(6), 0) };
            var lblHz = new Label { Text = "Panel Refresh Rate:", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(34)), Size = new Size(fullW, S(16)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _segHz = new SegmentedBar
            {
                Location = new Point(lx, S(52)), Size = new Size(fullW, S(26)),
                Labels = _highHz != _lowHz ? new[] { _lowHz + " Hz (Battery)", _highHz + " Hz (Smooth)" } : new[] { _highHz + " Hz Panel" },
                Colors = _highHz != _lowHz ? new[] { Theme.Mint, Theme.Cyan } : new[] { Theme.Cyan },
                Locked = (_highHz == _lowHz)
            };
            _segHz.LockedClick += (s, e) => SetFooter("Display exposes a single fixed " + _highHz + " Hz mode on this laptop.");
            _segHz.SegmentClicked += idx => { uint hz = idx == 0 ? _lowHz : _highHz; bool ok = SystemControls.SetRefreshRate(hz); SetFooter(ok ? ("Display refresh -> " + hz + " Hz.") : ("Display refresh change rejected for " + hz + " Hz.")); SafeRefresh(false); };
            _lblBrightnessHdr = new Label { Text = "Screen Backlight Brightness:", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(84)), Size = new Size(fullW, S(16)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _sldBrightness = new SleekSlider { Location = new Point(lx, S(102)), Size = new Size(fullW, S(24)), Minimum = 5, Maximum = 100, Value = 30, FormatSuffix = "%", Accent = Theme.Cyan };
            _sldBrightness.ValueLiveChanged += (s, e) =>
            {
                if ((DateTime.UtcNow - _lastBrightSet).TotalMilliseconds < 65) return;
                _lastBrightSet = DateTime.UtcNow;
                if (SystemControls.SetBrightness(_sldBrightness.Value))
                    HardwareProbe.InvalidateBrightnessCache(_sldBrightness.Value);
            };
            _sldBrightness.ValueCommitted += (s, e) =>
            {
                _lastBrightSet = DateTime.UtcNow;
                if (SystemControls.SetBrightness(_sldBrightness.Value))
                    HardwareProbe.InvalidateBrightnessCache(_sldBrightness.Value);
            };
            _sldBrightness.LockedClick += (s, e) => SetFooter("WMI monitor backlight control is unavailable on this display.");
            _lblVbHdr = new Label { Text = "Display & Efficiency (ABM / DPST / EPP):", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(132)), Size = new Size(fullW, S(16)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _segVariBright = new SegmentedBar { Location = new Point(lx, S(150)), Size = new Size(fullW, S(26)), Labels = new[] { "Off", "L1", "L2", "L3", "L4" }, Colors = new[] { Theme.Coral, Theme.Cyan, Theme.Mint, Theme.Mint, Theme.Mint }, Locked = !isAdmin };
            _segVariBright.LockedClick += (s, e) => SetFooter(!HpWmiBios.IsUserAdmin() ? "Requires Administrator. Click 'Unlock BIOS Fans' at top right." : "Requires an AMD Vari-Bright, Intel DPST, or SpeedShift EPP panel.");
            _segVariBright.SegmentClicked += idx => HandleEfficiencySegmentClick(idx);
            _tglAutoAcDc = new ToggleSwitchRow { Text = "Auto AC/DC Rules (Edit in Thermals)", Checked = AcDcAutoPolicy.MasterEnabled, Location = new Point(lx, S(182)), Size = new Size(fullW, S(22)), Accent = Theme.Mint };
            _tglAutoAcDc.Toggled += (s, e) => { AcDcAutoPolicy.MasterEnabled = _tglAutoAcDc.Checked; AcDcAutoPolicy.Save(); if (_viewThermals != null) _viewThermals.SyncAutomationUi(); SetFooter(AcDcAutoPolicy.MasterEnabled ? ("Auto AC/DC enabled (" + AcDcAutoPolicy.ActiveCount() + "/7 rules active in Thermals & Batt).") : "Auto AC/DC automation paused."); };
            _tglAutoKbdDc = new ToggleSwitchRow { Text = "Auto Kbd RGB OFF on Battery", Checked = AcDcAutoPolicy.AutoKbdOffOnDc, Location = new Point(lx, S(207)), Size = new Size(fullW, S(22)), Accent = Theme.Amber, Locked = !isAdmin };
            _tglAutoKbdDc.LockedClick += (s, e) => SetFooter(!HpWmiBios.IsUserAdmin() ? "Requires Administrator. Click 'Unlock BIOS Fans' at top right." : "Keyboard WMI backlight control is unavailable on this laptop.");
            _tglAutoKbdDc.Toggled += (s, e) =>
            {
                AcDcAutoPolicy.AutoKbdOffOnDc = _tglAutoKbdDc.Checked;
                AcDcAutoPolicy.Save();
                if (_viewThermals != null) _viewThermals.SyncAutomationUi();
                SyncKeyboardPowerForBattery(SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online);
                HardwareProbe.InvalidateSlowCaches();
                SafeRefresh(false);
            };
            _btnMaxBattery = new PillButton { Text = "1-Click Max Battery Saver", Accent = Theme.Mint, Active = true, Location = new Point(lx, S(234)), Size = new Size(fullW, S(28)) };
            _btnMaxBattery.Click += (s, e) => RunOneClickMaxBatterySaver();
            cDisp.Controls.AddRange(new Control[] { lblHz, _segHz, _lblBrightnessHdr, _sldBrightness, _lblVbHdr, _segVariBright, _tglAutoAcDc, _tglAutoKbdDc, _btnMaxBattery });
            ResizeCardRows(cDisp, S, new Control[] { lblHz, _segHz, _lblBrightnessHdr, _sldBrightness, _lblVbHdr, _segVariBright, _tglAutoAcDc, _tglAutoKbdDc, _btnMaxBattery });

            var cGpu = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "dGPU Sleep, MUX Switch & Radio", Accent = Theme.Violet, Margin = Padding.Empty };
            int gpuHalf = (fullW - S(8)) / 2;
            _btnPinIGpu = new PillButton { Text = "Pin Shell -> iGPU", Accent = Theme.Mint, Location = new Point(lx, S(34)), Size = new Size(gpuHalf, S(26)) };
            _btnPinIGpu.Click += (s, e) => { SystemControls.PinShellsToIGpu(); SafeRefresh(false); SetFooter("Pinned explorer.exe & UI apps to iGPU (GpuPreference=1)."); };
            _btnDropRtx = new PillButton { Text = "Sleep dGPU -> D3", Accent = Theme.Violet, Location = new Point(lx + gpuHalf + S(8), S(34)), Size = new Size(fullW - gpuHalf - S(8), S(26)) };
            _btnDropRtx.LockedClick += (s, e) => SetFooter("No discrete GPU detected on PCIe (UMA / integrated graphics only).");
            _btnDropRtx.Click += (s, e) => { if (MessageBox.Show("Pins explorer.exe to iGPU and restarts Explorer so dGPU drops to D3.", "Drop dGPU to D3", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { SystemControls.RestartExplorerCleanly(); Thread.Sleep(1100); RefreshTrayIcon(); SetFooter("Restarted Explorer on iGPU to drop dGPU to D3."); SafeRefresh(false); } };

            _pnlMuxBox = new Panel { Location = new Point(lx, S(65)), Size = new Size(fullW, S(47)), BackColor = Theme.Well };
            _pnlMuxBox.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                var rr = new Rectangle(0, 0, _pnlMuxBox.Width - 1, _pnlMuxBox.Height - 1);
                using (var gp = Theme.RoundRect(rr, 5))
                {
                    using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                    using (var tint = new LinearGradientBrush(new Rectangle(0, 0, _pnlMuxBox.Width, S(18)), Color.FromArgb(34, Theme.Amber), Color.FromArgb(8, Theme.Amber), 0f))
                    { g.SetClip(gp); g.FillRectangle(tint, 0, 0, _pnlMuxBox.Width, S(18)); g.ResetClip(); }
                    using (var pen = new Pen(Color.FromArgb(205, Theme.Amber), 1.35f)) g.DrawPath(pen, gp);
                }
                string badge = _pendingMuxMode >= 0 ? "REBOOT PENDING" : (!HpWmiBios.IsUserAdmin() ? "ADMIN SWITCH" : (_muxMask == 0 ? "UMA ONLY" : (_curMuxMode == 1 ? "DISCRETE" : "HYBRID")));
                Color bCol = _pendingMuxMode >= 0 ? Theme.Amber : (!HpWmiBios.IsUserAdmin() ? Theme.Amber : (_curMuxMode == 1 ? Theme.Coral : Theme.Mint));
                using (var bT = new SolidBrush(Theme.Amber))
                using (var bR = new SolidBrush(bCol))
                using (var sfR = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString("GPU MUX SWITCH (0x52)", Theme.FStripLbl, bT, S(7), S(3));
                    g.DrawString(badge, Theme.FStripLbl, bR, new RectangleF(S(140), S(3), _pnlMuxBox.Width - S(147), S(14)), sfR);
                }
            };
            _segMuxOverview = new SegmentedBar
            {
                Location = new Point(S(6), S(19)),
                Size = new Size(fullW - S(12), S(23)),
                Labels = new[] { "Hybrid", "Discrete" },
                Colors = new[] { Theme.Mint, Theme.Amber },
                SelectedIndex = -1,
                Locked = !isAdmin
            };
            _segMuxOverview.LockedClick += (s, e) => SetFooter("GPU MUX Switch (0x52) requires Admin. Click 'Unlock BIOS Fans' at top right.");
            _segMuxOverview.SegmentClicked += idx =>
            {
                if (idx >= 0 && idx < _muxOverviewVals.Length) HandleMuxSwitchRequest(_muxOverviewVals[idx]);
            };
            _pnlMuxBox.Controls.Add(_segMuxOverview);

            _lblWifiHdr = new Label { Text = "Wi-Fi Radio Power Mode:", BackColor = Color.Transparent, UseMnemonic = false, Location = new Point(lx, S(118)), Size = new Size(fullW, S(15)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _segWifi = new SegmentedBar { Location = new Point(lx, S(135)), Size = new Size(fullW, S(25)), Labels = new[] { "Power Saver", "Max Perf" }, Colors = new[] { Theme.Mint, Theme.Cyan }, Locked = !isAdmin };
            _segWifi.LockedClick += (s, e) => SetFooter("Requires Administrator. Click 'Unlock BIOS Fans' at top right.");
            _segWifi.SegmentClicked += idx => { SetFooter("Updating Wi-Fi power profile..."); bool ok = SystemControls.SetWifiPowerSaving(idx == 0); SetFooter(ok ? ("Wi-Fi Radio -> " + (idx == 0 ? "Power Saver." : "Max Perf.")) : "Wi-Fi power mode update failed."); SafeRefresh(false); };
            _btnToggleOmen = new PillButton { Text = isAdmin ? "Pause OMEN Hub Background Services" : "Pause OMEN Hub (Admin Req)", Accent = Theme.Coral, Locked = !isAdmin, Location = new Point(lx, S(166)), Size = new Size(fullW, S(25)) };
            _btnToggleOmen.LockedClick += (s, e) =>
            {
                if (!HpWmiBios.IsUserAdmin()) adminMsg(s, e);
                else SetFooter("HP OMEN Gaming Hub / OmenCap is not installed on this laptop.");
            };
            _btnToggleOmen.Click += (s, e) =>
            {
                bool run = _latest != null && _latest.OmenBgRunning;
                string omenMsg;
                bool ok = SystemControls.ToggleOmenHubBackground(run, out omenMsg);
                if (ok) Thread.Sleep(300);
                SetFooter(omenMsg);
                SafeRefresh(false);
            };
            string taskSecReason;
            bool taskPathOk = ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out taskSecReason);
            _btnTask = new PillButton { Text = "Install No-UAC Desktop Shortcut", Accent = Theme.Cyan, Locked = !isAdmin || !taskPathOk, Location = new Point(lx, S(197)), Size = new Size(fullW, S(25)) };
            _btnTask.LockedClick += (s, e) =>
            {
                if (!HpWmiBios.IsUserAdmin()) { adminMsg(s, e); return; }
                string secWhy;
                ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out secWhy);
                SetFooter(secWhy);
            };
            _btnTask.Click += (s, e) => { string taskMsg; SystemControls.InstallElevatedTaskAndShortcut(out taskMsg); SetFooter(taskMsg); };
            int kbdHalf = (fullW - S(8)) / 2;
            _btnTray = new PillButton { Text = "Tray (0% CPU)", Accent = Theme.TextSub, Location = new Point(lx, S(228)), Size = new Size(kbdHalf, S(26)) };
            _btnTray.Click += (s, e) => HideToTray();
            _btnKbdToggle = new PillButton { Text = "Kbd Light: Auto", Accent = Theme.Amber, Locked = !isAdmin, Location = new Point(lx + kbdHalf + S(8), S(228)), Size = new Size(fullW - kbdHalf - S(8), S(26)) };
            _btnKbdToggle.LockedClick += (s, e) => SetFooter(!HpWmiBios.IsUserAdmin() ? "Requires Administrator. Click 'Unlock BIOS Fans' at top right." : "BIOS keyboard zone WMI unsupported on this model (use Fn hotkey).");
            _btnKbdToggle.Click += (s, e) => ToggleKeyboardBacklightUi();
            cGpu.Controls.AddRange(new Control[] { _btnPinIGpu, _btnDropRtx, _pnlMuxBox, _lblWifiHdr, _segWifi, _btnToggleOmen, _btnTask, _btnTray, _btnKbdToggle });
            ResizeCardRows(cGpu, S, new Control[] { _pnlMuxBox, _lblWifiHdr, _segWifi, _btnToggleOmen, _btnTask });

            deck.Controls.Add(cFan, 0, 0); deck.Controls.Add(cDisp, 1, 0); deck.Controls.Add(cGpu, 2, 0);
            _viewOverview.Controls.Add(deck, 0, 2);

            _procPanel = new ProcessManagerPanel { Dock = DockStyle.Fill, HeaderText = "Active Drainers · iGPU Pin, EcoQoS & End Task", Accent = Theme.Cyan, Margin = Padding.Empty };
            _segProcSort = new SegmentedBar { Labels = new[] { "Live CPU%", "High RAM", "Total CPU", "Disk I/O", "GPU Holds" }, Colors = new[] { Theme.Cyan, Theme.Violet, Theme.Mint, Theme.Amber, Theme.Coral }, SelectedIndex = 0, Size = new Size(S(364), S(22)) };
            _segProcSort.SegmentClicked += idx => { _segProcSort.SelectedIndex = idx; _segProcSort.Invalidate(); _procSort = (ProcSortMode)idx; SafeRefresh(false); };
            _procPanel.Controls.Add(_segProcSort);
            _procPanel.Resize += (s, e) => { _segProcSort.Location = new Point(_procPanel.Width - _segProcSort.Width - S(14), S(6)); };
            _procPanel.EndTaskClicked += HandleEndTask;
            _procPanel.EcoClicked += HandleEcoToggle;
            _procPanel.GpuPinClicked += HandleGpuPinToggle;
            _viewOverview.Controls.Add(_procPanel, 0, 3);
        }

        void HandleGpuPinToggle(ProcEntry proc)
        {
            if (proc == null) return;
            bool nextPinned; string msg;
            bool ok = SystemControls.ToggleExeIGpuPin(proc.Name, proc.ExePath, !proc.PinnedIGpu, out nextPinned, out msg);
            if (ok) proc.PinnedIGpu = nextPinned;
            SetFooter(msg);
            if (_procPanel != null) _procPanel.Invalidate();
            if (_viewProcesses != null) _viewProcesses.UpdateData(_latest, _footerStatus);
        }

        void HandleGpuPinByName(string appName)
        {
            bool nextPinned; string msg;
            SystemControls.ToggleExeIGpuPin(appName, null, true, out nextPinned, out msg);
            SetFooter(msg);
            SafeRefresh(false);
        }

        void HandleEndTask(ProcEntry proc)
        {
            if (MessageBox.Show(string.Format("Terminate '{0}.exe' (PID {1})?\nMemory freed: ~{2:N0} MB", proc.Name, proc.Pid, proc.RamMb),
                "Confirm End Task", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                string msg; SystemControls.KillProcessSafe(proc.Pid, proc.Name, out msg);
                SetFooter(msg); Thread.Sleep(220); SafeRefresh(false);
            }
        }

        void HandleEcoToggle(ProcEntry proc)
        {
            bool target = !proc.Throttled;
            bool ok = NativeWin32.SetEcoQoS(proc.Pid, target);
            if (ok)
            {
                proc.Throttled = target;
                if (target) { if (!RollbackVault.ModifiedEcoPids.Contains(proc.Pid)) RollbackVault.ModifiedEcoPids.Add(proc.Pid); }
                else RollbackVault.ModifiedEcoPids.Remove(proc.Pid);
                RollbackVault.PushUndo((target ? "EcoQoS ON: " : "EcoQoS OFF: ") + proc.Name, () => NativeWin32.SetEcoQoS(proc.Pid, !target));
            }
            SetFooter(ok ? string.Format("{0} Efficiency Mode (EcoQoS) on {1} (#{2}).", target ? "Enabled" : "Cleared", proc.Name, proc.Pid)
                         : string.Format("Could not set EcoQoS on {0} (#{1}).", proc.Name, proc.Pid));
            if (_procPanel != null) _procPanel.Invalidate();
            if (_viewProcesses != null) _viewProcesses.UpdateData(_latest, _footerStatus);
        }

        void ResizeCardRows(Control card, Func<int, int> S, Control[] fullWidthControls)
        {
            card.Resize += (s, e) =>
            {
                int w = Math.Max(S(150), card.Width - S(24));
                foreach (var c in fullWidthControls) c.Width = w;
                if (card == _btnMaxFan.Parent)
                {
                    int half = (w - S(8)) / 2;
                    _btnMaxFan.Width = half; _btnAutoFan.Left = _btnMaxFan.Right + S(8); _btnAutoFan.Width = w - half - S(8);
                    if (_btnEditCurve != null) _btnEditCurve.Location = new Point(card.Width - _btnEditCurve.Width - S(12), S(6));
                }
                if (card == _btnTray.Parent)
                {
                    int half = (w - S(8)) / 2;
                    _btnPinIGpu.Width = half; _btnDropRtx.Left = _btnPinIGpu.Right + S(8); _btnDropRtx.Width = w - half - S(8);
                    if (_segMuxOverview != null) _segMuxOverview.Width = Math.Max(S(120), w - S(12));
                    if (_btnKbdToggle != null) { _btnTray.Width = half; _btnKbdToggle.Left = _btnTray.Right + S(8); _btnKbdToggle.Width = w - half - S(8); }
                }
            };
        }

        void RefreshTrayIcon()
        {
            if (_tray == null) return;
            try { _tray.Visible = false; _tray.Visible = true; } catch { }
        }

        void ToggleKeyboardBacklightUi()
        {
            bool sup, nowOn;
            bool ok = HpWmiBios.ToggleKeyboardBacklight(out sup, out nowOn);
            HardwareProbe.UpdateCachedBacklight(sup, nowOn);
            SetFooter(ok ? ("Keyboard Backlight -> " + (nowOn ? "ON" : "OFF")) : (!sup ? "Keyboard zone WMI control unavailable on this model." : "EC rejected keyboard backlight toggle."));
            if (Visible) SafeRefresh(false);
        }

        public void LoadInitialMetricsSync()
        {
            SafeRefresh(true);
            Thread.Sleep(550);
            SafeRefresh(false);
            RefreshMuxAndKeyControls();
        }

        public void RenderToPng(string path)
        {
            Show(); PerformLayout(); Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(path, ImageFormat.Png); }
            _allowExit = true; Close();
        }

        public void RenderAllTabsToDir(string dir)
        {
            Directory.CreateDirectory(dir);
            OmenDeckAnalytics.RefreshBatteryReportXml(false);
            Show();
            for (int t = 0; t < 6; t++)
            {
                SwitchTab(t); PerformLayout(); Application.DoEvents();
                if (t == 2)
                    for (int w = 0; w < 20 && SleepAuditStore.Scanning; w++) { Thread.Sleep(40); Application.DoEvents(); }
                string p = Path.Combine(dir, "omendeck_tab" + t + ".png");
                using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(p, ImageFormat.Png); }
                if (t == 3 && _viewThermals != null)
                {
                    _viewThermals.SetFanBounds(_minFanSlider, _maxFanSlider, HpWmiBios.FanScaleIsPercent);
                    _viewThermals.OpenFanCurveEditor();
                    PerformLayout(); Application.DoEvents();
                    string pc = Path.Combine(dir, "omendeck_tab3_curve.png");
                    using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(pc, ImageFormat.Png); }
                }
            }
            _allowExit = true; Close();
        }

        void RefreshMetrics(bool firstSample)
        {
            _pollTickCount++;
            int maxProcs = (_activeTab == 4) ? 18 : 10;
            bool needProcs = firstSample || _activeTab == 4 || (_activeTab == 1 && (_pollTickCount % 2 == 0)) || (_activeTab == 0 && (_pollTickCount % 3 == 1));
            var s = HardwareProbe.Collect(_pdh, _adl, _procSort, firstSample, needProcs, maxProcs, _activeTab == 2, _activeTab == 4);
            if (!needProcs && _latest != null && _latest.TopProcs != null && _latest.TopProcs.Count > 0)
            {
                s.TopProcs = _latest.TopProcs;
                s.OmenBgRunning = _latest.OmenBgRunning;
                s.ConflictingControllers = _latest.ConflictingControllers;
            }
            OmenDeckAnalytics.Ingest(s);
            if (_prevAcOnline.HasValue && _prevAcOnline.Value && !s.AcOnLine && s.BattPct >= 95.0 && AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoAcDropAlert)
            {
                SetFooter(string.Format("AC disconnected at {0:N0}% ({1} mV -> BAT). Check charger plug/outlet.", s.BattPct, s.VoltageMv));
                ShowTrayToast("OmenDeck Power", string.Format("Switched to Battery at {0:N0}% ({1} mV).", s.BattPct, s.VoltageMv), ToolTipIcon.Warning);
            }
            _prevAcOnline = s.AcOnLine;
            _latest = s;

            if (s.MinFanSlider < s.MaxFanSlider)
            {
                _minFanSlider = s.MinFanSlider; _maxFanSlider = s.MaxFanSlider;
                _sldFanRpm.Minimum = _minFanSlider; _sldFanRpm.Maximum = _maxFanSlider;
                _sldFanRpm.DisplayMultiplier = s.FanScaleIsPercent ? 1 : 100;
                _sldFanRpm.FormatSuffix = s.FanScaleIsPercent ? "%" : " RPM";
                _sldFanRpm.Invalidate();
                if (!_profileFloorActive && !_smartCurveActive && !_maxFanRequested)
                    _lblManualTarget.Text = string.Format("Manual Fan Target ({0})", FormatFanRange());
            }

            if (s.IsAdmin)
            {
                if (!CheckThermalWatchdog(s.CpuTempC, s.RtxTempC, s.BiosSkinC, s.CpuUtilPct, "UI"))
                    CheckFanDriftAndRecover(s.CpuFanRpm, s.GpuFanRpm, "UI");
            }
            if (!s.AcOnLine && AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoEcoAppsOnDc && (DateTime.UtcNow - _lastDcAppGuard).TotalSeconds >= 20)
            {
                _lastDcAppGuard = DateTime.UtcNow;
                SystemControls.GuardNewAppsOnBattery();
            }
            if (_adaptiveGov && !s.AcOnLine && s.IsAdmin) RunAdaptiveGovernorTick(s);

            _pillPwr.Text = (s.AcOnLine ? "AC" : "BAT") + " · " + s.RefreshHz + " Hz";
            _pillPwr.Accent = s.AcOnLine ? Theme.Cyan : Theme.Mint;
            _pillPwr.Invalidate(); _hdr.Invalidate();

            _cardCpu.HeaderText = s.IsAmdApu ? "CPU Pkg vs APU Silicon" : (s.IsIntelCpu ? "CPU Package & iGPU (EMI)" : "CPU Pkg & System Rails");
            _cardGpu.HeaderText = s.RtxPresent ? (s.GpuShortName + " · 3-Bus Guard") : "Integrated GPU (UMA)";
            if (_lblWifiHdr != null) _lblWifiHdr.Text = s.WifiNicName + " Radio Power Mode:";
            if (_lblVbHdr != null)
            {
                _lblVbHdr.Text = s.VariBrightSupported ? "AMD Vari-Bright (Dynamic Backlight ABM):"
                               : s.IntelDpstSupported ? "Intel DC Efficiency (DPST & PERFEPP):"
                               : "Processor DC Efficiency (SpeedShift PERFEPP):";
            }

            var ws1 = OmenDeckAnalytics.ComputeWindowStats(60, s.RemMWh, s.FullMWh, s.AcOnLine);
            _cardBatt.BigValue = !s.BatteryPresent ? "No Battery" : (s.AcOnLine ? (s.Charging ? string.Format("+{0:N1} W CHG", s.BattWatts) : "AC FULL") : string.Format("{0:N2} W", Math.Abs(s.BattWatts)));
            _cardBatt.BigColor = !s.BatteryPresent ? Theme.TextSub : (s.AcOnLine ? Theme.Cyan : (Math.Abs(s.BattWatts) <= 9.5 ? Theme.Mint : Math.Abs(s.BattWatts) <= 13.5 ? Theme.Amber : Theme.Coral));
            _cardBatt.RingRatio = s.BatteryPresent ? (float)(s.BattPct / 100.0) : 1f;
            _cardBatt.RingLabel = s.BatteryPresent ? string.Format("{0:N0}%", s.BattPct) : "AC";
            _cardBatt.RingSub = !s.BatteryPresent ? "DSK" : (s.AcOnLine ? (s.Charging ? "CHG" : "AC") : "BAT");
            _cardBatt.RingColor = _cardBatt.BigColor;
            _cardBatt.Line1 = !s.BatteryPresent ? "No ACPI smart battery detected"
                              : (s.AcOnLine ? string.Format("{0:N1}/{1:N1} Wh · {2:N1}% Health", s.RemMWh / 1000.0, s.FullMWh / 1000.0, HardwareProbe.BattHealth.HealthPct)
                                            : string.Format("{0:N1} Wh ({1}) · 1m {2:N1}W · {3:N0}%/h", s.RemMWh / 1000.0, ws1.RollingEta, ws1.AvgW, ws1.BurnPctHr));
            _cardBatt.Line2 = string.Format("Volt: {0} mV · Health {1:N1}% ({2:N1}/{3:N0}Wh)", s.VoltageMv, HardwareProbe.BattHealth.HealthPct, s.FullMWh / 1000.0, s.DesignMWh / 1000.0);
            double pkgOrApu = s.ApuAsicW > 0 ? s.ApuAsicW : (double.IsNaN(s.CpuPkgW) ? 0 : s.CpuPkgW);
            double nonApuW = (!s.AcOnLine && pkgOrApu > 0) ? Math.Max(0, Math.Abs(s.BattWatts) - pkgOrApu) : -1;
            _cardBatt.Line3 = nonApuW >= 0
                ? string.Format("Other ~{0:N1}W · {1} · Coal {2}ms", nonApuW, s.DcBoostMode == "Disabled" ? "BoostOff" : s.DcBoostMode, s.DcCoalescingMs)
                : string.Format("Boost {0} · Coal {1}ms · Timer {2:N1}ms", s.DcBoostMode, s.DcCoalescingMs, s.TimerResMs);
            _cardBatt.Invalidate();

            double pkg = double.IsNaN(s.CpuPkgW) ? 0 : s.CpuPkgW;
            bool hasIntelSplit = s.IsIntelCpu && (!double.IsNaN(s.CpuCoresW) || !double.IsNaN(s.IntelIGpuW));
            _cardCpu.BigValue = s.ApuAsicW > 0
                ? string.Format("Pkg {0:N1}W · APU {1}W", pkg, s.ApuAsicW)
                : (hasIntelSplit
                    ? string.Format("Pkg {0:N1}W · iGPU {1:N1}W", pkg, double.IsNaN(s.IntelIGpuW) ? 0 : s.IntelIGpuW)
                    : string.Format("Pkg {0:N1}W · {1:N0}% CPU", pkg, s.CpuUtilPct));
            _cardCpu.RingRatio = double.IsNaN(s.C3Pct) ? 0f : (float)(s.C3Pct / 100.0);
            _cardCpu.RingLabel = double.IsNaN(s.C3Pct) ? "--" : string.Format("{0:N0}%", s.C3Pct);
            _cardCpu.RingSub = s.IsIntelCpu ? "OSC3" : "C3";
            _cardCpu.RingColor = (!double.IsNaN(s.C3Pct) && s.C3Pct >= 85) ? Theme.Mint : Theme.Amber;
            _cardCpu.Line1 = s.IsAmdApu
                ? string.Format("Core (RAPL) {0:N2}W · iGPU {1}W ({2}MHz,{3}%)", pkg, s.IGpuW >= 0 ? s.IGpuW : 0, s.IGpuClkMhz > 0 ? s.IGpuClkMhz : 0, s.IGpuUtilPct >= 0 ? s.IGpuUtilPct : 0)
                : (hasIntelSplit
                    ? string.Format("Cores (PP0) {0} · iGPU (PP1) {1} · {2}°C", double.IsNaN(s.CpuCoresW) ? "--" : (s.CpuCoresW.ToString("N2") + "W"), double.IsNaN(s.IntelIGpuW) ? "--" : (s.IntelIGpuW.ToString("N2") + "W"), s.CpuTempC > 0 ? s.CpuTempC.ToString() : "--")
                    : string.Format("RAPL Pkg {0:N2}W · Util {1:N1}% · Temp {2}°C", pkg, s.CpuUtilPct, s.CpuTempC > 0 ? s.CpuTempC.ToString() : "--"));
            _cardCpu.Line2 = string.Format("{0:N0} MHz ({1:N0}% Max) · RAM {2:N1}/{3:N1} GB", s.CpuFreqMhz, s.CpuPctMaxFreq, s.RamUsedGB, s.RamTotalGB);
            _cardCpu.Line3 = string.Format("Disk R/W: {0:N1}/{1:N1} MB/s · Net: {2:N0}/{3:N0} KB/s", s.DiskReadMBs, s.DiskWriteMBs, s.NetRxKBs, s.NetTxKBs);
            _cardCpu.Invalidate();

            if (!s.RtxPresent)
            {
                _cardGpu.BigValue = "UMA Only"; _cardGpu.BigColor = Theme.Mint;
                _cardGpu.RingRatio = 1f; _cardGpu.RingLabel = "UMA"; _cardGpu.RingSub = "iGPU"; _cardGpu.RingColor = Theme.Mint;
                _cardGpu.Line1 = "No discrete GPU active on PCIe";
                _cardGpu.Line2 = "MUX: " + s.MuxMode;
                _cardGpu.Line3 = "Wi-Fi: " + s.WifiPowerMode;
            }
            else if (s.RtxDState == "D3")
            {
                bool allBusD3 = s.RootPortDState == "D3" && s.NvHdaDState == "D3";
                _cardGpu.BigValue = allBusD3 ? "3-Bus D3" : ("D3 (Root " + s.RootPortDState + ")");
                _cardGpu.BigColor = allBusD3 ? Theme.Mint : Theme.Amber;
                _cardGpu.RingRatio = 1f; _cardGpu.RingLabel = "D3"; _cardGpu.RingSub = allBusD3 ? "3-BUS" : "PART"; _cardGpu.RingColor = _cardGpu.BigColor;
                _cardGpu.Line1 = string.Format("GPU:{0} Root:{1} HDA:{2} · Wakes: {3}+{4}", s.RtxDState, s.RootPortDState, s.NvHdaDState, OmenDeckAnalytics.TotalD0Wakes, OmenDeckAnalytics.TotalD3HotWakes);
                _cardGpu.Line2 = "MUX: " + s.MuxMode + (s.IsAdmin && _muxMask > 0 ? " (Switch Below)" : "");
                _cardGpu.Line3 = "Wi-Fi: " + s.WifiPowerMode;
            }
            else
            {
                bool hasWatts = s.IsNvidiaGpu && !double.IsNaN(s.RtxPowerW);
                _cardGpu.BigValue = hasWatts
                    ? string.Format("{0} · {1:N1}W · P{2}", s.RtxDState, s.RtxPowerW, s.RtxPState)
                    : (s.RtxDState + " · Active");
                _cardGpu.BigColor = (hasWatts && s.RtxPowerW > 3.0) ? Theme.Coral : Theme.Amber;
                _cardGpu.RingRatio = s.RtxTempC > 0 ? (float)Math.Min(1.0, s.RtxTempC / 90.0) : 0.4f;
                _cardGpu.RingLabel = s.RtxTempC > 0 ? (s.RtxTempC + "°C") : s.RtxDState;
                _cardGpu.RingSub = (s.IsNvidiaGpu && s.RtxPState >= 0) ? ("P" + s.RtxPState) : "PCIe"; _cardGpu.RingColor = _cardGpu.BigColor;
                _cardGpu.Line1 = s.IsNvidiaGpu ? ("Holders: " + (string.IsNullOrEmpty(s.RtxHolders) ? "None" : s.RtxHolders)) : ("PCIe Active (" + s.GpuShortName + " · Non-NVML)");
                _cardGpu.Line2 = string.Format("Root:{0} · Wakes: {1} · MUX: {2}", s.RootPortDState, OmenDeckAnalytics.TotalD0Wakes, s.MuxMode);
                _cardGpu.Line3 = "Wi-Fi: " + s.WifiPowerMode;
            }
            _cardGpu.Invalidate();

            bool fanSupported = s.HasHpGamingWmi && (!s.IsAdmin || s.FanControlSupported);
            if (_cardFanCtl != null)
            {
                _cardFanCtl.HeaderText = !s.HasHpGamingWmi || (s.IsAdmin && !s.FanControlSupported)
                    ? "Fans & Thermal (N/A - Non-HP WMI)"
                    : (s.IsAdmin ? "Fans & Thermal Profile" : "Fans & Thermal (Admin Locked)");
                _cardFanCtl.Invalidate();
            }
            bool lockFanControls = !s.IsAdmin || !fanSupported;
            _segThermal.Locked = lockFanControls; _segThermal.Invalidate();
            _btnMaxFan.Locked = lockFanControls; _btnMaxFan.Invalidate();
            _btnAutoFan.Locked = lockFanControls; _btnAutoFan.Invalidate();
            _sldFanRpm.Locked = lockFanControls; _sldFanRpm.Invalidate();
            _btnApplyRpm.Locked = lockFanControls; _btnApplyRpm.Invalidate();
            _tglZeroFan.Locked = lockFanControls; _tglZeroFan.Invalidate();

            if (!fanSupported)
            {
                _cardFan.BigValue = "N/A (OEM BIOS)"; _cardFan.BigColor = Theme.TextSub;
                _cardFan.RingRatio = 0.02f; _cardFan.RingLabel = "N/A"; _cardFan.RingSub = "FAN"; _cardFan.RingColor = Theme.TextMuted;
                _cardFan.Line1 = "HP OMEN/Victus Fan WMI unavailable";
                _btnMaxFan.Active = false; _btnMaxFan.Invalidate();
            }
            else if (s.IsAdmin)
            {
                bool maxActive = _maxFanRequested || s.MaxFan == 1;
                _cardFan.BigValue = s.FanCount == 1
                    ? string.Format("{0} RPM (1-Fan)", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--")
                    : string.Format("{0} / {1} RPM", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--", s.GpuFanRpm >= 0 ? s.GpuFanRpm.ToString() : "--");
                _cardFan.BigColor = maxActive ? Theme.Coral : Theme.Cyan;
                int maxR = Math.Max(s.CpuFanRpm, s.GpuFanRpm);
                _cardFan.RingRatio = maxR > 0 ? (float)Math.Min(1.0, maxR / (s.FanScaleIsPercent ? 6500.0 : (_maxFanSlider * 100.0))) : 0.02f;
                _cardFan.RingLabel = maxR >= 0 ? maxR.ToString() : "--"; _cardFan.RingSub = "RPM"; _cardFan.RingColor = _cardFan.BigColor;
                string fanModeTag = maxActive ? "MAX" : _profileFloorActive ? ((_activeThermalMode == 0 ? "Eco>=" : _activeThermalMode == 2 ? "Perf>=" : "Bal>=") + SystemControls.GetProfileFloorRpm(_activeThermalMode, _minFanSlider, _maxFanSlider)) : _smartCurveActive ? "Curve" : (_manualFanActive ? "ON" : "Auto");
                _cardFan.Line1 = string.Format("MaxFan: {0} · Fan: {1} · Kbd: {2}", maxActive ? "ON" : "Auto", fanModeTag, s.BacklightStatus);
                _btnMaxFan.Active = maxActive; _btnMaxFan.Invalidate();
            }
            else
            {
                _cardFan.BigValue = "Admin Locked"; _cardFan.BigColor = Theme.Amber;
                _cardFan.RingRatio = 0.02f; _cardFan.RingLabel = "BIOS"; _cardFan.RingSub = "LOCK"; _cardFan.RingColor = Theme.Amber;
                _cardFan.Line1 = "Click 'Unlock BIOS Fans' at top right";
            }
            _cardFan.Line2 = string.Format("Panel: {0}x{1} @ {2} Hz · Bright {3}", s.Width, s.Height, s.RefreshHz, s.BrightnessSupported ? (s.BrightnessPct + "%") : "N/A");
            string effInfo = s.VariBrightSupported ? ("ABM: L" + s.VariBrightLevel)
                           : s.IntelDpstSupported ? string.Format("DPST:{0} · EPP:{1}%", s.IntelDpstOn ? "ON" : "OFF", s.IntelPerfEppDc >= 0 ? s.IntelPerfEppDc : 0)
                           : (s.IntelPerfEppDc >= 0 ? ("EPP: " + s.IntelPerfEppDc + "%") : ("Skin: " + (s.BiosSkinC > 0 ? s.BiosSkinC + "°C" : "--")));
            _cardFan.Line3 = string.Format("{0} · Explorer Pin: {1}", effInfo, s.ExplorerPinnedIGpu ? "Yes" : "NO");
            _cardFan.Invalidate();

            _tempPowerStrip.Snap = s; _tempPowerStrip.Invalidate();

            _segHz.SelectedIndex = _highHz == _lowHz ? 0 : (s.RefreshHz <= (_lowHz + 12) ? 0 : 1); _segHz.Invalidate();
            _sldBrightness.Locked = !s.BrightnessSupported; _sldBrightness.Invalidate();
            if (s.VariBrightSupported)
            {
                if (_segVariBright.Labels[0] != "Off") _segVariBright.Labels = new[] { "Off", "L1", "L2", "L3", "L4" };
                _segVariBright.Locked = !s.IsAdmin;
                if (s.VariBrightLevel >= 0 && s.VariBrightLevel <= 4) _segVariBright.SelectedIndex = s.VariBrightLevel;
            }
            else if (s.IntelDpstSupported)
            {
                if (_segVariBright.Labels[0] != "DPST Off") _segVariBright.Labels = new[] { "DPST Off", "EPP 40", "EPP 75", "EPP 95", "DPST+95" };
                _segVariBright.Locked = !s.IsAdmin;
                _segVariBright.SelectedIndex = (s.IntelDpstOn && s.IntelPerfEppDc >= 90) ? 4
                                             : (!s.IntelDpstOn && s.IntelPerfEppDc >= 0 && s.IntelPerfEppDc < 40) ? 0
                                             : (s.IntelPerfEppDc >= 90) ? 3
                                             : (s.IntelPerfEppDc >= 65) ? 2 : 1;
            }
            else
            {
                if (_segVariBright.Labels[0] != "EPP 0") _segVariBright.Labels = new[] { "EPP 0", "EPP 40", "EPP 70", "EPP 85", "EPP 95" };
                _segVariBright.Locked = !s.IsAdmin;
                _segVariBright.SelectedIndex = s.IntelPerfEppDc >= 90 ? 4 : s.IntelPerfEppDc >= 80 ? 3 : s.IntelPerfEppDc >= 60 ? 2 : s.IntelPerfEppDc >= 25 ? 1 : 0;
            }
            _segVariBright.Invalidate();
            _segWifi.Locked = !s.IsAdmin;
            _segWifi.SelectedIndex = s.WifiSaveOn ? 0 : 1; _segWifi.Invalidate();
            if (s.DcCoalescingMs >= 450 && s.DcBoostMode == "Disabled") _segDcPower.SelectedIndex = 0;
            else if (s.DcBoostMode == "Aggressive") _segDcPower.SelectedIndex = 2;
            else _segDcPower.SelectedIndex = 1;
            _segDcPower.Invalidate();
            if (s.BrightnessPct >= 0 && Math.Abs(_sldBrightness.Value - s.BrightnessPct) > 1) _sldBrightness.Value = s.BrightnessPct;
            _btnPinIGpu.Text = s.RtxPresent ? "Pin Shell -> iGPU" : "Pin UI -> iGPU";
            _btnPinIGpu.Active = s.ExplorerPinnedIGpu; _btnPinIGpu.Invalidate();
            _btnDropRtx.Locked = !s.RtxPresent;
            _btnDropRtx.Text = s.RtxPresent ? "Sleep dGPU -> D3" : "No dGPU (UMA)";
            _btnDropRtx.Invalidate();
            if (_miDropRtx != null) _miDropRtx.Visible = s.RtxPresent;
            _btnToggleOmen.Locked = !s.IsAdmin || !s.OmenHubInstalled;
            _btnToggleOmen.Text = !s.OmenHubInstalled
                ? "OMEN Hub: Not Installed"
                : (!s.IsAdmin
                    ? "Pause OMEN Hub (Admin Req)"
                    : (s.OmenBgRunning ? "Pause OMEN Hub Background Services" : "OMEN Overlay Hub Paused (Start)"));
            _btnToggleOmen.Accent = (!s.OmenHubInstalled || !s.IsAdmin) ? Theme.TextMuted : (s.OmenBgRunning ? Theme.Coral : Theme.Mint);
            _btnToggleOmen.Active = s.IsAdmin && s.OmenHubInstalled && !s.OmenBgRunning; _btnToggleOmen.Invalidate();
            if (_tglAutoKbdDc != null)
            {
                bool kbdLock = !s.IsAdmin || (s.IsAdmin && !s.BacklightSupported) || !s.HasHpGamingWmi;
                _tglAutoKbdDc.Locked = kbdLock;
                _tglAutoKbdDc.Text = (!s.HasHpGamingWmi || (s.IsAdmin && !s.BacklightSupported)) ? "Auto Kbd Light OFF on Bat (N/A)" : "Auto Kbd Light OFF on Battery";
                _tglAutoKbdDc.Invalidate();
            }
            if (_btnKbdToggle != null)
            {
                _btnKbdToggle.Locked = !s.IsAdmin || !s.BacklightSupported;
                _btnKbdToggle.Text = !s.HasHpGamingWmi ? "Kbd: N/A" : (!s.IsAdmin ? "Kbd (Admin)" : (!s.BacklightSupported ? "Kbd Light: N/A" : (s.BacklightOn ? "Kbd Light: ON" : "Kbd Light: OFF")));
                _btnKbdToggle.Active = s.BacklightSupported && s.BacklightOn;
                _btnKbdToggle.Accent = (s.BacklightSupported && s.BacklightOn) ? Theme.Amber : Theme.TextSub;
                _btnKbdToggle.Invalidate();
            }

            if (_viewThermals != null)
            {
                _viewThermals.SyncUniversalCapabilities(_lowHz, _highHz, s.BacklightSupported, fanSupported, s.IsAdmin);
                if (!s.HasHpGamingWmi || (s.IsAdmin && !s.ChargeModeSupported))
                    _viewThermals.SyncChargeModeState(false, s.IsAdmin, s.HasHpGamingWmi ? "0x2B: Unsupported" : "0x2B: N/A (Non-HP WMI)", _chargeModeSetting);
            }

            if (s.IsAdmin && s.OmenKeySupported && OmenKeyWatcher.CurrentAction != OmenKeyAction.Off && !OmenKeyWatcher.IsActive)
            {
                string _; OmenKeyWatcher.Restart(out _);
                SyncAdminKeyActiveSignal();
            }

            SyncChargeLimitPolicy(s.AcOnLine, s.BattPct, s.IsAdmin && s.ChargeModeSupported);
            _lastUiRefreshUtc = DateTime.UtcNow;
            ApplyTrayTooltip(s);
            if (s.IsAdmin && s.ChargeModeSupported && _activeTab == 3 && _viewThermals != null)
            {
                string cmLbl; HpWmiBios.GetBatteryChargeMode(out cmLbl);
                _viewThermals.SyncChargeModeState(HpWmiBios.ChargeModeSupported, true, (_chargeModeSetting == 1 ? "80% Cap · " : "") + "0x2B: " + cmLbl, _chargeModeSetting);
            }
            PushDataToActiveViews(s);
        }

        void PushDataToActiveViews(TelemetrySnapshot s)
        {
            if (_activeTab == 0 && _procPanel != null) { _procPanel.Entries = s.TopProcs; _procPanel.FooterStatus = _footerStatus; _procPanel.Invalidate(); }
            else if (_activeTab == 1 && _viewPowerLab != null) _viewPowerLab.UpdateData(s);
            else if (_activeTab == 2 && _viewWakeup != null) _viewWakeup.UpdateData(s);
            else if (_activeTab == 3 && _viewThermals != null) _viewThermals.UpdateData(s);
            else if (_activeTab == 4 && _viewProcesses != null) _viewProcesses.UpdateData(s, _footerStatus);
        }

        void RunAdaptiveGovernorTick(TelemetrySnapshot s)
        {
            if ((_manualFanActive && !_profileFloorActive) || _smartCurveActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)) return;
            if ((DateTime.UtcNow - _lastGovSwitch).TotalSeconds < 20) return;
            if (s.CpuUtilPct < 15.0) { _govLowCount++; _govHighCount = 0; }
            else if (s.CpuUtilPct > 45.0) { _govHighCount++; _govLowCount = 0; }
            else { _govLowCount = 0; _govHighCount = 0; }

            if (_govLowCount >= 3 && _activeThermalMode != 0)
            {
                ApplyThermalProfileWithFloor(0, "Adaptive Governor: ");
                _lastGovSwitch = DateTime.UtcNow;
            }
            else if (_govHighCount >= 3 && _activeThermalMode != 1)
            {
                ApplyThermalProfileWithFloor(1, "Adaptive Governor: ");
                _lastGovSwitch = DateTime.UtcNow;
            }
        }

        void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    DiscoverPanelRefreshRates();
                    if (_segHz != null)
                    {
                        _segHz.Labels = _highHz != _lowHz ? new[] { _lowHz + " Hz (Battery)", _highHz + " Hz (Smooth)" } : new[] { _highHz + " Hz Panel" };
                        _segHz.Colors = _highHz != _lowHz ? new[] { Theme.Mint, Theme.Cyan } : new[] { Theme.Cyan };
                        _segHz.Locked = (_highHz == _lowHz);
                        _segHz.Invalidate();
                    }
                    if (_viewThermals != null)
                        _viewThermals.SyncUniversalCapabilities(_lowHz, _highHz, _latest != null && _latest.BacklightSupported, HpWmiBios.HasGamingWmiSchema() && (!HpWmiBios.IsUserAdmin() || HpWmiBios.FanControlSupported), HpWmiBios.IsUserAdmin());
                }));
            }
            catch { }
        }

        void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                if (e.Mode == PowerModes.Resume)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        HpWmiBios.CloseCache();
                        HardwareProbe.InvalidateSlowCaches();
                        RefreshTrayIcon();
                        bool ac = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
                        ApplyAcDcPolicy(ac, false, true, "Resume: ");
                        if (HpWmiBios.IsUserAdmin())
                        {
                            if (OmenKeyWatcher.CurrentAction != OmenKeyAction.Off)
                            {
                                string kwSt;
                                OmenKeyWatcher.Restart(out kwSt);
                                SyncAdminKeyActiveSignal();
                            }
                            if (_smartCurveActive || _profileFloorActive || _manualFanActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)) RunFanKeepaliveTick();
                            else if ((_activeThermalMode >= 0 && BiosThermalRecovery.HasThermalOverride) && (!AcDcAutoPolicy.MasterEnabled || !AcDcAutoPolicy.AutoThermalProfile)) HpWmiBios.SetThermalMode(_activeThermalMode);
                            SyncKeepaliveState();
                        }
                        if (Visible) SafeRefresh(true);
                    }));
                }
                else if (e.Mode == PowerModes.StatusChange)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || !IsHandleCreated) return;
                        bool ac = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
                        ApplyAcDcPolicy(ac, false, true, "AC/DC Auto: ");
                        if (HpWmiBios.IsUserAdmin() && (_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)))
                            RunFanKeepaliveTick();
                        if (Visible) SafeRefresh(false);
                    }));
                }
            }
            catch (Exception ex) { NativeWin32.WriteCrashLog("PowerMode", ex); }
        }

        void SyncOverviewAutomationToggles()
        {
            if (_tglAutoAcDc != null) _tglAutoAcDc.Checked = AcDcAutoPolicy.MasterEnabled;
            if (_tglAutoKbdDc != null) _tglAutoKbdDc.Checked = AcDcAutoPolicy.AutoKbdOffOnDc;
            SetFooter(string.Format("Automation rules saved ({0}/8 armed).", AcDcAutoPolicy.ActiveCount()));
        }

        void ApplyAcDcPolicy(bool onAc, bool isStartup, bool includeEcoApps, string sourceTag)
        {
            if (AcDcAutoPolicy.MasterEnabled)
            {
                if (AcDcAutoPolicy.AutoSlowPollOnDc && !_userPickedPoll && !_pollPaused)
                {
                    _timer.Interval = onAc ? 2000 : 5000;
                    if (_segPoll != null) { _segPoll.SelectedIndex = onAc ? 1 : 2; _segPoll.Invalidate(); }
                }
                if (AcDcAutoPolicy.AutoRefreshHz)
                {
                    if (isStartup) SystemControls.SetRefreshRateRaw(onAc ? _highHz : _lowHz);
                    else SystemControls.SetRefreshRate(onAc ? _highHz : _lowHz);
                }
                if (AcDcAutoPolicy.AutoPowerOverlay) SystemControls.SetPowerOverlay(!onAc);
                if (includeEcoApps && !onAc && AcDcAutoPolicy.AutoEcoAppsOnDc)
                {
                    SystemControls.PinShellsToIGpu();
                    SystemControls.ApplyBackgroundEcoQoS();
                }
            }
            SyncKeyboardPowerForBattery(onAc);
            if (_smartCurveActive && CustomFanCurveStore.AutoSwitchAcDc && HpWmiBios.IsUserAdmin())
            {
                CustomFanCurveStore.ResetHold();
                int liveT = _latest != null && _latest.CpuTempC > 0 ? Math.Max(_latest.CpuTempC, _latest.RtxTempC) : 50;
                _smartCurveRpm = SystemControls.EvaluateProfileCurveRpm(3, liveT, 0, _minFanSlider, _maxFanSlider);
                HpWmiBios.SetManualFanRpm(_smartCurveRpm, _smartCurveRpm, _minFanSlider, _maxFanSlider);
                SyncFanSliderUi(_smartCurveRpm, "Smart Curve", false);
            }
            if (AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoThermalProfile && HpWmiBios.IsUserAdmin())
            {
                if (!(_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)))
                    ApplyThermalProfileWithFloor(onAc ? 1 : 0, sourceTag, false);
            }
            if (!onAc && AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoLidHibernateOnDc && HpWmiBios.IsUserAdmin())
            {
                string _; SystemControls.SetLidHibernateOnDc(true, out _);
            }
        }

        void RunSelectedDcAutomationNow()
        {
            var done = new List<string>();
            if (AcDcAutoPolicy.AutoSlowPollOnDc && _segPoll != null)
            {
                _userPickedPoll = false;
                _timer.Interval = 5000; _segPoll.SelectedIndex = 2; _segPoll.Invalidate();
                done.Add("5s Poll");
            }
            if (AcDcAutoPolicy.AutoRefreshHz) { SystemControls.SetRefreshRate(_lowHz); done.Add(_lowHz + "Hz"); }
            if (AcDcAutoPolicy.AutoPowerOverlay && SystemControls.SetPowerOverlay(true)) done.Add("BestEff Overlay");
            if (AcDcAutoPolicy.AutoEcoAppsOnDc)
            {
                SystemControls.PinShellsToIGpu();
                int n = SystemControls.ApplyBackgroundEcoQoS();
                done.Add("iGPU+Eco(" + n + ")");
            }
            if (HpWmiBios.IsUserAdmin())
            {
                if (AcDcAutoPolicy.AutoKbdOffOnDc)
                {
                    HpWmiBios.SetKeyboardBacklight(false);
                    HardwareProbe.InvalidateSlowCaches();
                    done.Add("KbdOff");
                }
                if (AcDcAutoPolicy.AutoThermalProfile) { ApplyThermalProfileWithFloor(0, "", false); done.Add("Eco Thermal"); }
                if (AcDcAutoPolicy.AutoLidHibernateOnDc)
                {
                    string ld; if (SystemControls.SetLidHibernateOnDc(true, out ld)) done.Add("LidHib");
                }
            }
            SetFooter(done.Count > 0 ? ("Applied selected DC rules: " + string.Join(" · ", done.ToArray()) + ".") : "No automation rules are currently checked.");
            SafeRefresh(false);
        }

        void SyncKeyboardPowerForBattery(bool onAc)
        {
            if (!HpWmiBios.IsUserAdmin() || !AcDcAutoPolicy.AutoKbdOffOnDc) return;
            bool sup, curOn; string _;
            HpWmiBios.GetBacklightState(out sup, out curOn, out _);
            if (!sup) return;
            if (!onAc && curOn)
            {
                _kbdWasOnBeforeDc = true;
                HpWmiBios.SetKeyboardBacklight(false);
                HardwareProbe.InvalidateSlowCaches();
            }
            else if (onAc && _kbdWasOnBeforeDc && !curOn)
            {
                _kbdWasOnBeforeDc = false;
                HpWmiBios.SetKeyboardBacklight(true);
                HardwareProbe.InvalidateSlowCaches();
            }
        }

        void ApplyPowerStatePolicyOnStartup()
        {
            bool ac = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
            ApplyAcDcPolicy(ac, true, false, "Startup: ");
        }

        void HandleEfficiencySegmentClick(int idx)
        {
            if (_latest != null && _latest.VariBrightSupported)
            {
                bool ok = SystemControls.SetVariBrightLevel(idx);
                SetFooter(ok ? ("AMD Vari-Bright ABM -> " + (idx == 0 ? "Off" : ("L" + idx)) + ".") : "Vari-Bright ABM update failed.");
            }
            else if (_latest != null && _latest.IntelDpstSupported)
            {
                if (idx == 0)
                {
                    bool ok = SystemControls.SetIntelDpst(false);
                    SetFooter(ok ? "Intel DPST Disabled (FeatureTestControl bit 0x10 set; takes full effect after display reset/reboot)." : "Intel DPST update failed.");
                }
                else if (idx == 4)
                {
                    bool dOk = SystemControls.SetIntelDpst(true);
                    bool eOk = SystemControls.SetDcPerfEpp(95);
                    SetFooter((dOk || eOk) ? "Intel DPST ON + DC PERFEPP 95% (DPST bit cleared; reboot/display reset for DPST)." : "Intel efficiency update failed.");
                }
                else
                {
                    int epp = idx == 1 ? 40 : idx == 2 ? 75 : 95;
                    bool ok = SystemControls.SetDcPerfEpp(epp);
                    SetFooter(ok ? ("Intel DC PERFEPP -> " + epp + "% applied immediately.") : "PERFEPP update failed.");
                }
            }
            else
            {
                int[] epps = new[] { 0, 40, 70, 85, 95 };
                int epp = epps[Math.Max(0, Math.Min(4, idx))];
                bool ok = SystemControls.SetDcPerfEpp(epp);
                SetFooter(ok ? ("DC SpeedShift PERFEPP -> " + epp + "% applied immediately.") : "PERFEPP update failed.");
            }
            HardwareProbe.InvalidateSlowCaches();
            SafeRefresh(false);
        }

        void RunOneClickMaxBatterySaver()
        {
            var actions = new List<string>();
            if (_highHz != _lowHz && SystemControls.SetRefreshRate(_lowHz)) actions.Add(_lowHz + "Hz");
            if (_latest != null && _latest.BrightnessSupported && _latest.BrightnessPct > 28 && SystemControls.SetBrightness(24)) actions.Add("24% Bright");
            if (SystemControls.PinShellsToIGpu()) actions.Add("iGPU Pin");
            int ecoCount = SystemControls.ApplyBackgroundEcoQoS();
            if (ecoCount > 0) actions.Add("EcoQoS(" + ecoCount + ")");
            if (SystemControls.SetPowerOverlay(true)) actions.Add("EffOverlay");
            if (HpWmiBios.IsUserAdmin())
            {
                if (SystemControls.SetDcPowerPreset("UltraBattery")) actions.Add("UltraBat");
                if (SystemControls.SetWifiPowerSaving(true)) actions.Add("Wifi");
                if (_latest != null && _latest.VariBrightSupported && SystemControls.SetVariBrightLevel(4)) actions.Add("ABM4");
                else if (_latest != null && _latest.IntelDpstSupported)
                {
                    if (SystemControls.SetDcPerfEpp(95)) actions.Add("EPP95");
                    if (SystemControls.SetIntelDpst(true)) actions.Add("DPST");
                }
                else if (SystemControls.SetDcPerfEpp(95)) actions.Add("EPP95");
                if (HpWmiBios.HasGamingWmiSchema() && HpWmiBios.FanControlSupported) { ApplyThermalProfileWithFloor(0, "", false); actions.Add("Eco"); }
                if (_latest != null && _latest.BacklightSupported && HpWmiBios.SetKeyboardBacklight(false))
                {
                    actions.Add("KbdOff");
                    HardwareProbe.UpdateCachedBacklight(true, false);
                }
                if (HardwareProbe.IsOmenHubInstalled()) { SystemControls.ToggleOmenHubBackground(true); actions.Add("OghPaused"); }
            }
            HardwareProbe.InvalidateSlowCaches();
            SetFooter("Max Battery Saver applied [" + string.Join(" · ", actions.ToArray()) + "].");
            SafeRefresh(false);
        }

        void CheckForUpdatesUi()
        {
            SetFooter("Checking github.com/raidodex/OmenDeck/releases/latest...");
            AppUpdater.CheckLatestAsync("raidodex/OmenDeck", "1.4.2", this, (newer, url, msg) =>
            {
                SetFooter(msg);
                if (newer && MessageBox.Show(msg + "\n\nOpen release page now?", "OmenDeck Update", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
                }
            });
        }

        void SetFooter(string msg)
        {
            if (IsDisposed) return;
            _footerStatus = msg;
            if (_lblGlobalStatus != null && !_lblGlobalStatus.IsDisposed) _lblGlobalStatus.Text = msg;
            if (_procPanel != null && !_procPanel.IsDisposed) { _procPanel.FooterStatus = msg; _procPanel.Invalidate(); }
            if (_viewProcesses != null && !_viewProcesses.IsDisposed && _latest != null) _viewProcesses.UpdateData(_latest, msg);
        }

        void DisposeCachedTabs()
        {
            Control[] tabs = { _viewPowerLab, _viewWakeup, _viewThermals, _viewProcesses, _viewKeyboard };
            foreach (var c in tabs)
            {
                if (c == null) continue;
                try { if (_pageHost != null) _pageHost.Controls.Remove(c); } catch { }
                try { c.Dispose(); } catch { }
            }
            _viewPowerLab = null;
            _viewWakeup = null;
            _viewThermals = null;
            _viewProcesses = null;
            _viewKeyboard = null;
        }

        void HideToTray()
        {
            _trimTimer.Stop();
            CloseTrayFlyout();
            OmenDeckAnalytics.FlushCsvTail();
            _timer.Stop();
            _pdh.Close();
            bool needWatch = (_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || (_tglZeroFan != null && _tglZeroFan.Checked)) && HpWmiBios.IsUserAdmin();
            bool needGuard = (AcDcAutoPolicy.MasterEnabled && AcDcAutoPolicy.AutoEcoAppsOnDc)
                          || (_chargeModeSetting == 1 && HpWmiBios.IsUserAdmin() && HpWmiBios.ChargeModeSupported);
            if (!needWatch) { _adl.Close(); HpWmiBios.CloseCache(); }
            if (needWatch || needGuard || !_pollPaused)
            {
                _trayWatchTimer.Interval = needWatch ? 5000 : 15000;
                if (!_trayWatchTimer.Enabled) _trayWatchTimer.Start();
            }
            else
            {
                _trayWatchTimer.Stop();
            }
            Hide();
            ApplyTrayTooltip(_latest);
            EnsureTrayFlyoutBuilt();
            DisposeCachedTabs();
            NativeWin32.TrimMemory(false);
            _trimTimer.Start();
        }

        void RestoreFromTray()
        {
            _trimTimer.Stop();
            NativeWin32.SetEcoQoS(Process.GetCurrentProcess().Id, false);
            CloseTrayFlyout();
            _suppressInitialShow = false;
            _trayWatchTimer.Stop();
            bool needDelta = false;
            if (!_uiBuilt)
            {
                EnsureUiBuilt();
                SafeRefresh(true);
                RefreshMuxAndKeyControls();
                needDelta = true;
            }
            if (_activeTab != 0) SwitchTab(_activeTab);
            else if (_navTabs != null) { _navTabs.SelectedIndex = 0; _navTabs.Invalidate(); }
            Show(); WindowState = FormWindowState.Normal; CenterToActiveScreen(); Activate();
            SafeRefresh(!needDelta);
            if (needDelta) _startupDeltaTimer.Start();
            RefreshMuxAndKeyControls();
            if (!_pollPaused) _timer.Start();
        }

        void RefreshMuxAndKeyControls()
        {
            if (HpWmiBios.IsUserAdmin())
            {
                if (_muxMask == 0) _muxMask = HpWmiBios.GetGraphicsSupportedMask();
                _curMuxMode = HpWmiBios.GetGraphicsModeRaw();
            }
            if (_viewProcesses != null) _viewProcesses.SyncHardwareControls(_muxMask, _curMuxMode, _pendingMuxMode, OmenKeyWatcher.CurrentAction, OmenKeyWatcher.HasEventSchema());
            if (_segMuxOverview != null)
            {
                var labels = new List<string>();
                var colors = new List<Color>();
                var vals = new List<int>();
                if ((_muxMask & 0x02) != 0) { labels.Add("Hybrid"); colors.Add(Theme.Mint); vals.Add(0); }
                if ((_muxMask & 0x04) != 0) { labels.Add("Discrete"); colors.Add(Theme.Amber); vals.Add(1); }
                if ((_muxMask & 0x08) != 0) { labels.Add("Optimus"); colors.Add(Theme.Cyan); vals.Add(2); }
                if ((_muxMask & 0x01) != 0) { labels.Add("UMA"); colors.Add(Theme.Violet); vals.Add(3); }
                if (labels.Count == 0 && !HpWmiBios.IsUserAdmin())
                {
                    _muxOverviewVals = new[] { 0, 1 };
                    _segMuxOverview.Labels = new[] { "Hybrid", "Discrete" };
                    _segMuxOverview.Colors = new[] { Theme.Mint, Theme.Amber };
                    _segMuxOverview.Locked = true;
                    _segMuxOverview.SelectedIndex = -1;
                }
                else if (labels.Count == 0)
                {
                    _muxOverviewVals = new int[0];
                    _segMuxOverview.Labels = new[] { "UMA / Fixed" };
                    _segMuxOverview.Colors = new[] { Theme.TextMuted };
                    _segMuxOverview.Locked = true;
                    _segMuxOverview.SelectedIndex = -1;
                }
                else
                {
                    _muxOverviewVals = vals.ToArray();
                    _segMuxOverview.Labels = labels.ToArray();
                    _segMuxOverview.Colors = colors.ToArray();
                    _segMuxOverview.Locked = !HpWmiBios.IsUserAdmin();
                    int target = _pendingMuxMode >= 0 ? _pendingMuxMode : _curMuxMode;
                    _segMuxOverview.SelectedIndex = Array.IndexOf(_muxOverviewVals, target);
                }
                _segMuxOverview.Invalidate();
                if (_pnlMuxBox != null) _pnlMuxBox.Invalidate();
            }
        }

        void HandleMuxSwitchRequest(int mode)
        {
            if (!HpWmiBios.IsUserAdmin()) { SetFooter("GPU MUX Switch (0x52) requires Administrator."); return; }
            if (_muxMask == 0) _muxMask = HpWmiBios.GetGraphicsSupportedMask();
            string label = mode == 0 ? "Hybrid (iGPU + dGPU)" : mode == 1 ? "Discrete (MUX dGPU direct)" : mode == 2 ? "Optimus / DDS" : "UMA (iGPU Only)";
            int cur = HpWmiBios.GetGraphicsModeRaw();
            if (cur == mode && _pendingMuxMode < 0) { SetFooter("MUX is already set to " + label + "."); RefreshMuxAndKeyControls(); return; }
            var dr = MuxSwitchDialog.ShowPrompt(this, cur, mode);
            if (dr == DialogResult.Cancel) { RefreshMuxAndKeyControls(); return; }
            string detail;
            bool ok = HpWmiBios.SetGraphicsMode(mode, out detail);
            if (!ok) { SetFooter("MUX switch failed: " + detail); RefreshMuxAndKeyControls(); return; }
            _pendingMuxMode = (mode == cur) ? -1 : mode;
            RefreshMuxAndKeyControls();
            SyncPendingRebootPill();
            SetFooter(_pendingMuxMode < 0 ? ("MUX reverted to " + label + " (" + detail + ").") : ("MUX -> " + label + " queued (" + detail + ")."));
            if (dr == DialogResult.Yes) TriggerQueuedReboot("MUX");
        }

        void ApplyOmenKeyAction(OmenKeyAction act)
        {
            OmenKeyWatcher.SaveAction(act);
            for (int i = 0; i < _miOmenKeyActs.Length; i++)
                if (_miOmenKeyActs[i] != null) _miOmenKeyActs[i].Checked = (i == (int)act);
            if (act == OmenKeyAction.Off) OmenKeyWatcher.Stop();
            else if (HpWmiBios.IsUserAdmin() && !OmenKeyWatcher.IsActive)
            {
                string st; OmenKeyWatcher.Start(out st);
            }
            SyncAdminKeyActiveSignal();
            if (_viewProcesses != null) _viewProcesses.SyncHardwareControls(_muxMask, _curMuxMode, _pendingMuxMode, act, OmenKeyWatcher.HasEventSchema());
            SetFooter("OMEN Key action -> " + act + (OmenKeyWatcher.IsActive ? " (listening on hpqBEvnt)." : " (" + OmenKeyWatcher.StatusText + ")."));
        }

        void SyncAdminKeyActiveSignal()
        {
            bool active = HpWmiBios.IsUserAdmin() && OmenKeyWatcher.IsActive && OmenKeyWatcher.CurrentAction != OmenKeyAction.Off;
            if (active && _adminKeyActiveHandle == null)
            {
                try { _adminKeyActiveHandle = new EventWaitHandle(false, EventResetMode.ManualReset, KeyWatcherHost.AdminKeyActiveEventName); }
                catch { }
            }
            else if (!active && _adminKeyActiveHandle != null)
            {
                try { _adminKeyActiveHandle.Dispose(); } catch { }
                _adminKeyActiveHandle = null;
            }
        }

        void HandleOmenKeyDropped()
        {
            if (IsDisposed || _allowExit || !HpWmiBios.IsUserAdmin() || OmenKeyWatcher.CurrentAction == OmenKeyAction.Off) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    for (int retry = 0; retry < 4; retry++)
                    {
                        Thread.Sleep(retry == 0 ? 500 : 2500);
                        if (IsDisposed || _allowExit || OmenKeyWatcher.CurrentAction == OmenKeyAction.Off) return;
                        string st;
                        if (OmenKeyWatcher.Restart(out st)) break;
                    }
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke((Action)(() => { SyncAdminKeyActiveSignal(); if (_viewProcesses != null && _activeTab == 4) RefreshMuxAndKeyControls(); }));
                }
                catch { }
            });
        }

        void HandleOmenKeyPressed()
        {
            var act = OmenKeyWatcher.CurrentAction;
            if (act == OmenKeyAction.Off) return;
            if (act == OmenKeyAction.ShowHide)
            {
                if (Visible && WindowState != FormWindowState.Minimized) HideToTray();
                else RestoreFromTray();
            }
            else if (act == OmenKeyAction.MaxFan)
            {
                ToggleMaxFanHotkey();
            }
            else if (act == OmenKeyAction.CycleThermal)
            {
                if (!HpWmiBios.IsUserAdmin()) return;
                int next = _activeThermalMode < 0 ? 1 : ((_activeThermalMode + 1) % 3);
                ApplyThermalProfileWithFloor(next, "OMEN Key: ");
                string[] names = new[] { "Eco", "Balanced", "Perf" };
                if (!Visible) ShowTrayToast("OmenDeck", names[next] + " (min " + FormatFanVal(SystemControls.GetProfileFloorRpm(next, _minFanSlider, _maxFanSlider)) + ")");
                else SafeRefresh(false);
            }
            else if (act == OmenKeyAction.ToggleHz)
            {
                ToggleRefreshRateHotkey();
            }
            else if (act == OmenKeyAction.ToggleKbd)
            {
                if (!HpWmiBios.IsUserAdmin()) return;
                ToggleKeyboardBacklightUi();
            }
        }

        void RelaunchAdmin()
        {
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--elevated-wait") { Verb = "runas", UseShellExecute = true }); ExitCleanly(); }
            catch { SetFooter("UAC canceled. Continuing in standard mode."); }
        }

        public bool RunHeadlessUiAudit(out string report)
        {
            var sb = new StringBuilder();
            int passed = 0, failed = 0;
            Action<string, bool> check = (name, ok) =>
            {
                if (ok) passed++; else failed++;
                sb.AppendLine(string.Format("[{0}] {1}", ok ? "PASS" : "FAIL", name));
            };

            Show();
            for (int t = 0; t < 6; t++)
            {
                SwitchTab(t);
                PerformLayout();
                Application.DoEvents();
                using (var bmp = new Bitmap(Math.Max(100, Width), Math.Max(100, Height)))
                    DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            }
            check("All 6 tabs build + layout + render", _viewPowerLab != null && _viewWakeup != null && _viewThermals != null && _viewProcesses != null && _viewKeyboard != null);

            bool boundsOk = true;
            Action<Control> walk = null;
            walk = c =>
            {
                if (c.Visible && (c.Width <= 0 || c.Height <= 0)) { boundsOk = false; sb.AppendLine("  Zero-size control: " + c.GetType().Name + " '" + c.Text + "'"); }
                foreach (Control child in c.Controls) walk(child);
            };
            for (int t = 0; t < 6; t++) { SwitchTab(t); PerformLayout(); walk(this); }
            check("All visible controls have non-zero geometry", boundsOk);

            SwitchTab(0);
            check("Header controls wired & sized", _pillPwr.Width > 0 && _btnDiag.Width > 0 && _pillAdmin.Width > 0 && _segPoll.Width > 0);
            bool sAdmin = HpWmiBios.IsUserAdmin();
            check("Fan locks match Admin + FanCtrl", _segThermal.Locked == (!sAdmin || (_latest != null && (!_latest.HasHpGamingWmi || (sAdmin && !_latest.FanControlSupported)))));
            check("MUX overview bar populated", _segMuxOverview != null && _segMuxOverview.Labels.Length >= 1);

            SwitchTab(1);
            var origAb = OmenDeckAnalytics.BaselineA;
            int origWin = _powerWinSeconds;
            OmenDeckAnalytics.PinBaselineA(_latest);
            _viewPowerLab.SetWindowSeconds(3600);
            _powerWinSeconds = 3600;
            HideToTray();
            bool trayLogArmed = _trayWatchTimer.Enabled && _trayWatchTimer.Interval <= 15000;
            var traySample = HardwareProbe.CollectTrayHoverSnapshot(false);
            int beforeHist = OmenDeckAnalytics.History.Count;
            OmenDeckAnalytics.Ingest(traySample);
            bool trayIngestOk = traySample != null && traySample.IsLightweightTraySample && traySample.RefreshHz > 0 && OmenDeckAnalytics.History.Count >= beforeHist;
            RestoreFromTray();
            bool winPreserved = (_viewPowerLab != null && _viewPowerLab.WindowSeconds == 3600 && _navTabs.SelectedIndex == 1);
            _viewPowerLab.SetWindowSeconds(60);
            _viewPowerLab.SetWindowSeconds(origWin);
            _powerWinSeconds = origWin;
            var w1 = OmenDeckAnalytics.ComputeWindowStats(60, _latest.RemMWh, _latest.FullMWh, _latest.AcOnLine);
            var w1h = OmenDeckAnalytics.ComputeWindowStats(3600, _latest.RemMWh, _latest.FullMWh, _latest.AcOnLine);
            bool abOk = OmenDeckAnalytics.BaselineA != null;
            OmenDeckAnalytics.BaselineA = origAb;
            check("PowerLab A/B pin + 1m/15m/1h stats valid", abOk && w1.Count >= 0 && w1h.Count >= w1.Count);
            check("HideToTray -> RestoreFromTray preserves active tab & window", Visible && winPreserved);
            check("Tray continuous telemetry logging armed (<=15s) & safe ingest", trayLogArmed && trayIngestOk);

            SwitchTab(2);
            SleepAuditStore.ScanAsync(null);
            for (int w = 0; w < 20 && SleepAuditStore.Scanning; w++) { Application.DoEvents(); Thread.Sleep(40); }
            check("WakeupGuard & SleepAudit (powercfg) populated", _latest.AwakeDevices != null && SleepAuditStore.LastScanUtc > DateTime.MinValue);

            SwitchTab(3);
            bool origEditAc = CustomFanCurveStore.EditProfileIsAc;
            bool origAutoAc = CustomFanCurveStore.AutoSwitchAcDc;
            CustomFanCurveStore.EditProfileIsAc = false;
            string origDcPreset = CustomFanCurveStore.PresetName;
            bool origDcZero = CustomFanCurveStore.ZeroRpmBelowT1;
            CustomFanCurveStore.EditProfileIsAc = true;
            string origAcPreset = CustomFanCurveStore.PresetName;
            bool origAcZero = CustomFanCurveStore.ZeroRpmBelowT1;
            int minC = CustomFanCurveStore.EvaluateRpm(40, 0, 20, 62);
            int maxC = CustomFanCurveStore.EvaluateRpm(90, 0, 20, 62);
            CustomFanCurveStore.ApplyPreset(false, "Quiet");
            CustomFanCurveStore.ApplyPreset(true, "Cool");
            bool dualDistinct = CustomFanCurveStore.InterpolateDutyPct(false, 45) != CustomFanCurveStore.InterpolateDutyPct(true, 45);
            _viewThermals.SetFanBounds(_minFanSlider, _maxFanSlider, HpWmiBios.FanScaleIsPercent);
            _viewThermals.OpenFanCurveEditor();
            bool openCurveSync = _viewThermals.IsCurveEditMode && _viewThermals.ThermViewSelectedIndex == 1;
            _viewThermals.PerformLayout(); Application.DoEvents();
            using (var bmpCurve = new Bitmap(Math.Max(100, Width), Math.Max(100, Height)))
                DrawToBitmap(bmpCurve, new Rectangle(0, 0, bmpCurve.Width, bmpCurve.Height));
            _viewThermals.ClickThermViewSegment(0);
            bool backToTrendsSync = !_viewThermals.IsCurveEditMode && _viewThermals.ThermViewSelectedIndex == 0;
            _viewThermals.ClickThermViewSegment(1);
            bool backToCurveSync = _viewThermals.IsCurveEditMode && _viewThermals.ThermViewSelectedIndex == 1;
            CustomFanCurveStore.ApplyPreset(false, origDcPreset == "Quiet" || origDcPreset == "Cool" ? origDcPreset : "Balanced");
            CustomFanCurveStore.EditProfileIsAc = false; CustomFanCurveStore.ZeroRpmBelowT1 = origDcZero;
            CustomFanCurveStore.ApplyPreset(true, origAcPreset == "Quiet" || origAcPreset == "Cool" ? origAcPreset : "Balanced");
            CustomFanCurveStore.EditProfileIsAc = true; CustomFanCurveStore.ZeroRpmBelowT1 = origAcZero;
            CustomFanCurveStore.EditProfileIsAc = origEditAc;
            CustomFanCurveStore.AutoSwitchAcDc = origAutoAc;
            CustomFanCurveStore.Save();
            check("Thermals & Batt 8 policies + Dual AC/DC Fan Curve Editor", AcDcAutoPolicy.ActiveCount() >= 0 && AcDcAutoPolicy.ActiveCount() <= 8 && maxC >= minC && dualDistinct && openCurveSync && backToTrendsSync && backToCurveSync);

            SwitchTab(4);
            bool ecoRoundTrip = false;
            bool igpuRoundTrip = false;
            try
            {
                using (var dummy = Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 8 /nobreak >nul") { CreateNoWindow = true, UseShellExecute = false }))
                {
                    if (dummy != null && !dummy.HasExited)
                    {
                        var pe = new ProcEntry { Name = dummy.ProcessName, Pid = dummy.Id, Throttled = false };
                        HandleEcoToggle(pe);
                        bool onInList = RollbackVault.ModifiedEcoPids.Contains(dummy.Id) && pe.Throttled;
                        SafeRefresh(false);
                        ProcEntry found = _latest != null && _latest.TopProcs != null ? _latest.TopProcs.Find(x => x.Pid == dummy.Id) : null;
                        bool persistedTick = (found == null) || found.Throttled;
                        HandleEcoToggle(pe);
                        bool cleared = !RollbackVault.ModifiedEcoPids.Contains(dummy.Id) && !pe.Throttled;
                        ecoRoundTrip = onInList && persistedTick && cleared;

                        string dummyExe = Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\cmd.exe");
                        bool np; string pm, um;
                        bool p1 = SystemControls.ToggleExeIGpuPin("cmd", dummyExe, true, out np, out pm) && np;
                        bool u1 = RollbackVault.UndoLast(out um);
                        igpuRoundTrip = p1 && u1;
                        try { dummy.Kill(); } catch { }
                    }
                }
            }
            catch { }
            check("Processes list, EcoQoS & [iGPU] UserGpuPreferences round-trip", _latest.TopProcs != null && _latest.TopProcs.Count > 0 && ecoRoundTrip && igpuRoundTrip);

            SwitchTab(5);
            check("KeyboardRGB probed", _viewKeyboard != null);

            using (var md = new MuxSwitchDialog(0, 1))
            {
                md.Show(); md.PerformLayout(); Application.DoEvents();
                using (var bmp = new Bitmap(md.Width, md.Height)) md.DrawToBitmap(bmp, new Rectangle(0, 0, md.Width, md.Height));
                check("MuxSwitchDialog renders cleanly", md.ClientSize.Width > 0 && md.ClientSize.Height > 0);
                md.Close();
            }

            var hoverSw = Stopwatch.StartNew();
            var hoverSnap = HardwareProbe.CollectTrayHoverSnapshot();
            hoverSw.Stop();
            string tipLive = FormatTrayTooltip(hoverSnap);
            sb.AppendLine(string.Format("  TrayHoverSample ({0} ms): \"{1}\"", hoverSw.ElapsedMilliseconds, tipLive.Replace("\n", " | ")));
            string tipDc = FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = false, BattWatts = -8.4, BattPct = 91, ApuAsicW = 5, CpuTempC = 42, RtxPresent = true, RtxDState = "D3", NvmeTempC = 39 });
            string tipD0 = FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = true, Charging = true, BattWatts = 24.5, BattPct = 65, CpuPkgW = 18.2, CpuTempC = 64, RtxPresent = true, RtxDState = "D0", RtxTempC = 61, RtxPowerW = 45.0, NvmeTempC = 42 });
            string tipUma = FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = false, BattWatts = -7.2, BattPct = 80, CpuPkgW = 4.6, CpuTempC = 44, IGpuTempC = 40, RtxPresent = false, NvmeTempC = 38 });
            bool tipSetOk = false;
            using (var testNi = new NotifyIcon()) { testNi.Text = tipLive; tipSetOk = (testNi.Text == tipLive); }
            check("Tray hover tooltip Temp+Watt <=63 chars & valid",
                hoverSnap != null && hoverSnap.CpuTempC > 0 && tipSetOk
                && tipLive.Length <= 63 && tipLive.Contains("°C") && tipLive.Contains("W")
                && tipDc.Length <= 63 && tipDc.Contains("BAT 8.4W") && tipDc.Contains("42°C")
                && tipDc.Contains("dGPU D3") && !tipDc.Contains("D3 0W")
                && tipD0.Length <= 63 && tipD0.Contains("GPU 45W") && tipD0.Contains("61°C")
                && tipUma.Length <= 63 && tipUma.Contains("Pkg 4.6W") && tipUma.Contains("40°C"));

            using (var fl = new TrayFlyoutForm())
            {
                var exSnap = HardwareProbe.CollectTrayHoverSnapshot(true);
                fl.SyncState(exSnap, _lowHz, _highHz, _activeThermalMode, _maxFanRequested, _profileFloorActive, _manualFanActive);
                fl.PositionNearAnchor(new Point(800, 1060));
                fl.Show(); fl.PerformLayout(); Application.DoEvents();
                bool flGeom = fl.ClientSize.Width > 0 && fl.ClientSize.Height > 0;
                foreach (Control cc in fl.Controls) if (cc.Visible && (cc.Width <= 0 || cc.Height <= 0)) flGeom = false;
                using (var bmp = new Bitmap(fl.Width, fl.Height)) fl.DrawToBitmap(bmp, new Rectangle(0, 0, fl.Width, fl.Height));
                fl.CloseFlyout();
                check("TrayFlyoutForm renders & positions cleanly", flGeom && exSnap != null);
            }

            EnsureTrayFlyoutBuilt();
            ToggleTrayFlyout(new Point(800, 1060));
            Application.DoEvents();
            CloseTrayFlyout();
            var flyoutReopenSw = Stopwatch.StartNew();
            ToggleTrayFlyout(new Point(800, 1060));
            flyoutReopenSw.Stop();
            bool flyReusedOk = _trayFlyout != null && !_trayFlyout.IsDisposed && _trayFlyout.Visible;
            CloseTrayFlyout();
            bool flyHiddenReused = _trayFlyout != null && !_trayFlyout.IsDisposed && !_trayFlyout.Visible;
            sb.AppendLine(string.Format("  TrayFlyoutCachedReopen: {0} ms", flyoutReopenSw.ElapsedMilliseconds));
            check("TrayFlyout cached reuse & fast reopen (<100ms)", flyReusedOk && flyHiddenReused && flyoutReopenSw.ElapsedMilliseconds < 100);

            int diagCnt = DiagLog.Count;
            check("Zero unexpected DiagLog errors during full sweep", diagCnt == 0);
            if (diagCnt > 0) foreach (string dl in DiagLog.Snapshot()) sb.AppendLine("  DiagLog: " + dl);

            SwitchTab(0);
            _allowExit = true;
            Close();
            sb.Insert(0, string.Format("=== OMENDECK HEADLESS UI & FEATURE AUDIT ({0} passed, {1} failed) ===\r\n", passed, failed));
            report = sb.ToString();
            return failed == 0;
        }

        void ExitCleanly()
        {
            _allowExit = true;
            _trimTimer.Stop();
            _startupDeltaTimer.Stop();
            _flyoutTimer.Stop();
            DisposeTrayFlyout();
            _timer.Stop();
            _fanKeepaliveTimer.Stop();
            _trayWatchTimer.Stop();
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_showWaitHandle != null) { try { _showWaitHandle.Unregister(null); } catch { } _showWaitHandle = null; }
            UnregisterGlobalHotkeys();
            OmenKeyWatcher.Dropped -= HandleOmenKeyDropped;
            OmenKeyWatcher.Stop();
            if (_adminKeyActiveHandle != null) { try { _adminKeyActiveHandle.Dispose(); } catch { } _adminKeyActiveHandle = null; }
            OmenDeckAnalytics.FlushCsvTail();
            foreach (int pid in RollbackVault.ModifiedEcoPids) { try { NativeWin32.SetEcoQoS(pid, false); } catch { } }
            RollbackVault.ModifiedEcoPids.Clear();
            if ((_manualFanActive || _smartCurveActive || _profileFloorActive || _maxFanRequested || BiosThermalRecovery.HasFanOverride || BiosThermalRecovery.HasThermalOverride) && HpWmiBios.IsUserAdmin()) HpWmiBios.RecoverOnExit();
            HpWmiBios.RecoverBatteryChargeOnStartOrExit();
            _pdh.Close(); _adl.Close(); HpWmiBios.CloseCache();
            if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
            Application.Exit();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) { SwitchTab(0); e.Handled = true; }
            else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) { SwitchTab(1); e.Handled = true; }
            else if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) { SwitchTab(2); e.Handled = true; }
            else if (e.KeyCode == Keys.D4 || e.KeyCode == Keys.NumPad4) { SwitchTab(3); e.Handled = true; }
            else if (e.KeyCode == Keys.D5 || e.KeyCode == Keys.NumPad5) { SwitchTab(4); e.Handled = true; }
            else if (e.KeyCode == Keys.D6 || e.KeyCode == Keys.NumPad6) { SwitchTab(5); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { SafeRefresh(true); SetFooter("Refreshed telemetry snapshot."); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape) { HideToTray(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.D) { SetFooter(HardwareProbe.ExportSanitizedDiagnostics(_latest)); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeTrayFlyout();
                _timer.Dispose(); _fanKeepaliveTimer.Dispose(); _trayWatchTimer.Dispose(); _trimTimer.Dispose(); _startupDeltaTimer.Dispose(); _flyoutTimer.Dispose();
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
            }
            if (_hIconLarge != IntPtr.Zero) { NativeWin32.DestroyIcon(_hIconLarge); _hIconLarge = IntPtr.Zero; }
            if (_hIconSmall != IntPtr.Zero) { NativeWin32.DestroyIcon(_hIconSmall); _hIconSmall = IntPtr.Zero; }
            base.Dispose(disposing);
        }

        void ToggleMaximizeWindow()
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            if (_btnWinMax != null) { _btnWinMax.IsMaximized = WindowState == FormWindowState.Maximized; _btnWinMax.Invalidate(); }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x00020000 | 0x00080000; // WS_MINIMIZEBOX | WS_SYSMENU
                cp.ClassStyle |= 0x00020000;         // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) // WM_HOTKEY
            {
                int id = m.WParam.ToInt32();
                if (id == HK_TOGGLE) { if (Visible && WindowState != FormWindowState.Minimized) HideToTray(); else RestoreFromTray(); }
                else if (id == HK_MAXFAN) ToggleMaxFanHotkey();
                else if (id == HK_HZ) ToggleRefreshRateHotkey();
                return;
            }
            if (m.Msg == 0x0084 && WindowState == FormWindowState.Normal) // WM_NCHITTEST edge/corner resize
            {
                Point p = PointToClient(new Point((int)(m.LParam.ToInt64() & 0xFFFF), (int)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
                const int g = 6;
                bool l = p.X <= g, r = p.X >= ClientSize.Width - g, t = p.Y <= g, b = p.Y >= ClientSize.Height - g;
                if (t && l) { m.Result = (IntPtr)13; return; }
                if (t && r) { m.Result = (IntPtr)14; return; }
                if (b && l) { m.Result = (IntPtr)16; return; }
                if (b && r) { m.Result = (IntPtr)17; return; }
                if (l) { m.Result = (IntPtr)10; return; }
                if (r) { m.Result = (IntPtr)11; return; }
                if (t) { m.Result = (IntPtr)12; return; }
                if (b) { m.Result = (IntPtr)15; return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_btnWinMax != null) { _btnWinMax.IsMaximized = WindowState == FormWindowState.Maximized; _btnWinMax.Invalidate(); }
            if (WindowState == FormWindowState.Minimized) HideToTray();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; HideToTray(); return; }
            base.OnFormClosing(e);
        }
    }
}
