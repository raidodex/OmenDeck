using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OmenDeck;

namespace OmenDeckTests
{
    sealed class FakeRollbackBackend : IRollbackBackend
    {
        public bool IsUserAdmin { get; set; }
        public uint CurrentRefreshHz { get; set; }
        public int CurrentBrightness { get; set; }
        public readonly List<int> EcoDisabledPids = new List<int>();
        public readonly HashSet<string> ExistingFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Dictionary<string, string>> Hkcu = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Dictionary<string, string>> Hklm = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        public bool FailServiceStart { get; set; }
        public string WifiNicKeyToReturn { get; set; }
        public int AutoFansRestoredCount { get; set; }
        public int LastVariBright { get; set; }
        public int VariBrightWrites { get; set; }
        public bool? LastIntelDpst { get; set; }
        public readonly List<string> HiddenCommands = new List<string>();
        public Guid LastOverlayScheme { get; set; }
        public int HkcuWrites { get; set; }
        public int HkcuDeletes { get; set; }
        public int HklmWrites { get; set; }

        public string PauseFlagPath { get { return @"MEM:\OmenDeck\pause_ogh.flag"; } }
        public string PauseFlagContent { get; set; }
        public string UserSid { get; set; }
        public readonly Dictionary<string, bool> TasksEnabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, bool> ServicesRunning = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> EnableTaskCalls = new List<string>();
        public readonly List<string> DisableTaskCalls = new List<string>();
        public readonly List<string> StartServiceCalls = new List<string>();
        public readonly List<string> StopServiceCalls = new List<string>();

        public FakeRollbackBackend()
        {
            IsUserAdmin = true;
            CurrentRefreshHz = 60;
            CurrentBrightness = 40;
            LastVariBright = -1;
            UserSid = "S-1-5-21-TEST";
        }

        public bool SetRefreshRateRaw(uint hz) { CurrentRefreshHz = hz; return true; }
        public bool SetBrightnessRaw(int pct) { CurrentBrightness = pct; return true; }
        public bool DisableEcoQoS(int pid) { EcoDisabledPids.Add(pid); return true; }
        public bool FileExists(string path) { return !string.IsNullOrEmpty(path) && ExistingFiles.Contains(path); }
        public string GetHkcuString(string subKey, string valueName)
        {
            Dictionary<string, string> bag;
            string val;
            if (Hkcu.TryGetValue(subKey, out bag) && bag.TryGetValue(valueName, out val)) return val;
            return null;
        }
        public bool SetHkcuString(string subKey, string valueName, string value)
        {
            HkcuWrites++;
            Dictionary<string, string> bag;
            if (!Hkcu.TryGetValue(subKey, out bag)) { bag = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Hkcu[subKey] = bag; }
            bag[valueName] = value;
            return true;
        }
        public bool DeleteHkcuValue(string subKey, string valueName)
        {
            HkcuDeletes++;
            Dictionary<string, string> bag;
            if (Hkcu.TryGetValue(subKey, out bag)) bag.Remove(valueName);
            return true;
        }
        public void SafeRestoreAutoFans() { AutoFansRestoredCount++; }
        public void SetVariBrightRaw(int val) { LastVariBright = val; VariBrightWrites++; }
        public void SetIntelDpst(bool enable, bool recordUndo) { LastIntelDpst = enable; }
        public string GetWifiNicKey() { return WifiNicKeyToReturn; }
        public bool SetHklmString(string subKey, string valueName, string value)
        {
            if (string.IsNullOrEmpty(subKey)) return false;
            Dictionary<string, string> bag;
            if (!Hklm.TryGetValue(subKey, out bag)) return false; // Simulate missing HKLM key returning false without crash
            HklmWrites++;
            bag[valueName] = value;
            return true;
        }
        public bool RunHidden(string fileName, string args) { HiddenCommands.Add(fileName + " " + args); return true; }
        public bool SetOverlayScheme(Guid guid) { LastOverlayScheme = guid; return true; }
        public bool FlagExists(string path) { return PauseFlagContent != null; }
        public string ReadFlagText(string path) { return PauseFlagContent; }
        public bool WriteFlagText(string path, string content) { PauseFlagContent = content; return true; }
        public bool DeleteFlagFile(string path) { PauseFlagContent = null; return true; }
        public string GetCurrentUserSid() { return UserSid; }
        public bool IsScheduledTaskEnabled(string taskName) { bool v; return TasksEnabled.TryGetValue(taskName, out v) && v; }
        public bool DisableAndEndTask(string taskName) { DisableTaskCalls.Add(taskName); TasksEnabled[taskName] = false; return true; }
        public bool EnableTask(string taskName, bool runNow) { EnableTaskCalls.Add(taskName + "|run=" + (runNow ? "1" : "0")); TasksEnabled[taskName] = true; return true; }
        public bool IsServiceRunning(string serviceName) { bool v; return ServicesRunning.TryGetValue(serviceName, out v) && v; }
        public bool StopServiceAndKillOgh(string serviceName) { StopServiceCalls.Add(serviceName); ServicesRunning[serviceName] = false; return true; }
        public bool StartService(string serviceName) { StartServiceCalls.Add(serviceName); if (FailServiceStart) return false; ServicesRunning[serviceName] = true; return true; }
    }

    sealed class FakeExecutableSecurityInspector : IExecutableSecurityInspector
    {
        public readonly HashSet<string> Files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ReparsePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> UnprotectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public string ProgramFilesDir { get; set; }
        public string ProgramFilesX86Dir { get; set; }
        public string UserProfileDir { get; set; }
        public string LocalAppDataDir { get; set; }
        public string TempDir { get; set; }

        public FakeExecutableSecurityInspector()
        {
            ProgramFilesDir = @"C:\Program Files";
            ProgramFilesX86Dir = @"C:\Program Files (x86)";
            UserProfileDir = @"C:\Users\testuser";
            LocalAppDataDir = @"C:\Users\testuser\AppData\Local";
            TempDir = @"C:\Users\testuser\AppData\Local\Temp";
        }

        public bool FileExists(string path) { return !string.IsNullOrEmpty(path) && Files.Contains(path); }
        public bool HasReparsePointInChain(string path) { return !string.IsNullOrEmpty(path) && ReparsePaths.Contains(path); }
        public bool IsTrustedAdminProtectedAcl(string exePath, string parentDir, out string failureDetail)
        {
            if (UnprotectedPaths.Contains(exePath) || UnprotectedPaths.Contains(parentDir))
            {
                failureDetail = "Simulated writable non-admin ACE present.";
                return false;
            }
            failureDetail = null;
            return true;
        }
    }

    sealed class FakeBiosRecoveryBackend : IBiosRecoveryBackend
    {
        public bool IsUserAdmin { get; set; }
        public int MaxFanReadback { get; set; }
        public int SetMaxFanFalseCalls { get; set; }
        public int SetManualZeroCalls { get; set; }
        public readonly List<int> ThermalModeWrites = new List<int>();
        public bool ThrowOnSetMaxFan { get; set; }

        public FakeBiosRecoveryBackend()
        {
            IsUserAdmin = true;
            MaxFanReadback = 1;
        }

        public int GetMaxFan() { return MaxFanReadback; }
        public bool SetMaxFan(bool on)
        {
            if (ThrowOnSetMaxFan) throw new InvalidOperationException("Simulated WMI failure");
            if (!on) SetMaxFanFalseCalls++;
            return true;
        }
        public bool SetManualFanRpmZero() { SetManualZeroCalls++; return true; }
        public bool SetThermalMode(int modeIdx) { ThermalModeWrites.Add(modeIdx); return true; }
    }

    static class TestRunner
    {
        static int _passed = 0;
        static int _failed = 0;

        static void AssertTrue(bool cond, string name)
        {
            if (cond) { _passed++; Console.WriteLine("[PASS] " + name); }
            else { _failed++; Console.WriteLine("[FAIL] " + name); }
        }

        static void AssertEqual(object expected, object actual, string name)
        {
            bool eq = (expected == null && actual == null) || (expected != null && expected.Equals(actual));
            if (eq) { _passed++; Console.WriteLine("[PASS] " + name); }
            else
            {
                _failed++;
                Console.WriteLine(string.Format("[FAIL] {0}: expected <{1}>, got <{2}>", name, expected ?? "null", actual ?? "null"));
            }
        }

        public static int Main()
        {
            // 1. CustomFanCurveStore pure math, 0-RPM gate, linear interpolation & hysteresis (never mutates disk)
            CustomFanCurveStore.EnsureLoaded();
            var dc = CustomFanCurveStore.GetPoints(false);
            var origDc = (FanCurvePoint[])dc.Clone();
            bool origZeroDc = CustomFanCurveStore.DcZeroRpmBelowT1;
            bool origAuto = CustomFanCurveStore.AutoSwitchAcDc;
            bool origEdit = CustomFanCurveStore.EditProfileIsAc;
            try
            {
                dc[0] = new FanCurvePoint { TempC = 48, DutyPct = 10 };
                dc[1] = new FanCurvePoint { TempC = 60, DutyPct = 20 };
                dc[2] = new FanCurvePoint { TempC = 70, DutyPct = 40 };
                dc[3] = new FanCurvePoint { TempC = 80, DutyPct = 70 };
                dc[4] = new FanCurvePoint { TempC = 90, DutyPct = 100 };

                CustomFanCurveStore.DcZeroRpmBelowT1 = true;
                AssertEqual(0, CustomFanCurveStore.InterpolateDutyPct(false, 42), "Curve DC 0-RPM below T1 (<55C)");
                AssertEqual(10, CustomFanCurveStore.InterpolateDutyPct(false, 48), "Curve DC at exact T1 node");
                AssertEqual(30, CustomFanCurveStore.InterpolateDutyPct(false, 65), "Curve DC linear midpoint 60C..70C");
                AssertEqual(100, CustomFanCurveStore.InterpolateDutyPct(false, 95), "Curve DC clamp above T5");

                AssertEqual(0, CustomFanCurveStore.DutyPctToFanVal(false, 0, 15, 65), "Duty 0% -> 0 RPM when 0-RPM enabled");
                AssertEqual(4000, CustomFanCurveStore.DutyPctToFanVal(false, 50, 15, 65), "Duty 50% scales 15..65 -> 4000 RPM");

                CustomFanCurveStore.AutoSwitchAcDc = false;
                CustomFanCurveStore.EditProfileIsAc = false;
                CustomFanCurveStore.ResetHold();
                int rHigh = CustomFanCurveStore.EvaluateRpm(70, 0, 15, 65);
                int rHeld = CustomFanCurveStore.EvaluateRpm(68, rHigh, 15, 65); // within 3C drop hysteresis window
                int rDrop = CustomFanCurveStore.EvaluateRpm(60, rHigh, 15, 65); // outside 3C window -> releases
                AssertEqual(rHigh, rHeld, "EvaluateRpm 3C downward hysteresis holds higher target at 68C");
                AssertTrue(rDrop < rHigh, "EvaluateRpm releases to lower target once cooled to 60C");
            }
            finally
            {
                Array.Copy(origDc, dc, 5);
                CustomFanCurveStore.DcZeroRpmBelowT1 = origZeroDc;
                CustomFanCurveStore.AutoSwitchAcDc = origAuto;
                CustomFanCurveStore.EditProfileIsAc = origEdit;
                CustomFanCurveStore.ResetHold();
            }

            // 2. RollbackVault in-memory serialize / parse round-trip including Wi-Fi & Explorer keys
            RollbackVault.OrigRefreshHz = 144;
            RollbackVault.OrigBrightness = 65;
            RollbackVault.OrigVariBright = 2;
            RollbackVault.OrigIntelDpst = 1;
            RollbackVault.OrigWifiLpe = "1";
            RollbackVault.OrigWifiTx = "2";
            RollbackVault.OrigWifiUapsd = "1";
            RollbackVault.OrigWifiAmsdu = "0";
            RollbackVault.OrigWifiPowerSaving = 2;
            RollbackVault.OrigDcBoost = 0;
            RollbackVault.OrigDcCoal = 1;
            RollbackVault.OrigDcProcIr = 5000;
            RollbackVault.OrigEnergySaver = 1;
            RollbackVault.OrigDcMaxCpu = 80;
            RollbackVault.OrigPerfEpp = 75;
            RollbackVault.OrigDcAspm = 2;
            RollbackVault.OrigExplorerPref = "GpuPreference=1;";
            RollbackVault.OrigOverlayDcGuid = "961cc777-2547-4f9d-8174-7d86181b8a7a";

            string ini = RollbackVault.SerializeVaultLines();
            AssertTrue(ini.Contains("OrigWifiAmsdu=0") && ini.Contains("OrigExplorerPref=GpuPreference=1;"), "RollbackVault serializes Wi-Fi AMSDU & Explorer pref");

            RollbackVault.OrigRefreshHz = 0;
            RollbackVault.OrigWifiAmsdu = "";
            RollbackVault.OrigExplorerPref = "";
            RollbackVault.OrigWifiPowerSaving = -1;
            bool loadedOk = RollbackVault.ParseVaultLines(ini.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));
            AssertTrue(loadedOk, "RollbackVault parses valid serialized baseline");
            AssertEqual(144u, RollbackVault.OrigRefreshHz, "RollbackVault round-trips OrigRefreshHz");
            AssertEqual("0", RollbackVault.OrigWifiAmsdu, "RollbackVault round-trips OrigWifiAmsdu");
            AssertEqual(2, RollbackVault.OrigWifiPowerSaving, "RollbackVault round-trips OrigWifiPowerSaving");
            AssertEqual("GpuPreference=1;", RollbackVault.OrigExplorerPref, "RollbackVault round-trips OrigExplorerPref");

            // 3. AppUpdater safe JSON extraction & version comparison
            string sampleJson = "{\"tag_name\": \"v1.4.1\", \"html_url\": \"https:\\/\\/github.com\\/raidodex\\/OmenDeck\\/releases\\/tag\\/v1.4.1\", \"body\": \"Added \\\"RollbackVault\\\" fixes\"}";
            AssertEqual("v1.4.1", AppUpdater.ExtractJsonStringField(sampleJson, "tag_name"), "AppUpdater parses tag_name without regex");
            AssertEqual("https://github.com/raidodex/OmenDeck/releases/tag/v1.4.1", AppUpdater.ExtractJsonStringField(sampleJson, "html_url"), "AppUpdater unescapes GitHub release html_url");
            AssertTrue(AppUpdater.IsSafeGitHubReleaseUrl("https://github.com/raidodex/OmenDeck/releases/tag/v1.4.1"), "AppUpdater accepts HTTPS github.com release tag URL");
            AssertTrue(!AppUpdater.IsSafeGitHubReleaseUrl("https://evil.example/raidodex/OmenDeck/releases/tag/v1.4.1"), "AppUpdater rejects non-GitHub release URL");
            AssertTrue(AppUpdater.IsNewerVersionTag("v1.4.1", "1.4.0"), "AppUpdater detects v1.4.1 > 1.4.0");
            AssertTrue(AppUpdater.IsNewerVersionTag("v1.4.2", "1.4.1"), "AppUpdater detects v1.4.2 > 1.4.1");
            AssertTrue(!AppUpdater.IsNewerVersionTag("v1.4.1", "1.4.1"), "AppUpdater treats v1.4.1 == 1.4.1 as current");

            // 4. Mocked RollbackVault + OGH prior-state restoration tests (zero host Registry/powercfg/schtasks writes)
            RunMockedRollbackTests();

            // 5. Tooltip D3 wording & clean AutoPinProcessNames checks
            string tipD3 = OmenDeckForm.FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = false, BattWatts = -8.4, BattPct = 91, ApuAsicW = 5, CpuTempC = 42, RtxPresent = true, RtxDState = "D3", NvmeTempC = 39 });
            AssertTrue(tipD3.Contains("dGPU D3") && !tipD3.Contains("D3 0W"), "FormatTrayTooltip reports dGPU D3 without unsupported 0W suffix");
            string tipAcD3 = OmenDeckForm.FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = true, BattPct = 100, CpuTempC = 45, RtxPresent = true, RtxDState = "D3" });
            AssertTrue(tipAcD3.Contains("dGPU D3") && !tipAcD3.Contains("D3 0W"), "FormatTrayTooltip AC idle reports dGPU D3 without unsupported 0W suffix");
            string tipD0Active = OmenDeckForm.FormatTrayTooltip(new TelemetrySnapshot { BatteryPresent = true, AcOnLine = true, Charging = true, BattWatts = 24.5, BattPct = 65, CpuPkgW = 18.2, CpuTempC = 64, RtxPresent = true, RtxDState = "D0", RtxTempC = 61, RtxPowerW = 45.0 });
            AssertTrue(tipD0Active.Contains("GPU 45W") && tipD0Active.Contains("61°C"), "FormatTrayTooltip preserves measured active GPU wattage");

            var seenPins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasIdeRef = false, hasDuplicatePin = false;
            foreach (string pin in SystemControls.AutoPinProcessNames)
            {
                if (string.IsNullOrEmpty(pin) || pin.IndexOf("IDE", StringComparison.OrdinalIgnoreCase) >= 0 || pin.Contains(" ")) hasIdeRef = true;
                if (!seenPins.Add(pin)) hasDuplicatePin = true;
            }
            AssertTrue(!hasIdeRef, "AutoPinProcessNames contains zero IDE-specific or whitespace process entries");
            AssertTrue(!hasDuplicatePin, "AutoPinProcessNames contains zero duplicate entries");
            AssertTrue(seenPins.Contains("msedgewebview2") && seenPins.Contains("WindowsTerminal") && seenPins.Contains("StreamLite") && seenPins.Contains("SystemSettings"), "AutoPinProcessNames preserves legitimate Windows shell & media apps");

            // 6. Thermals Live Trends / Fan Curve segmented toggle selection sync
            using (var tv = new ThermalsBatteryView())
            {
                AssertEqual(0, tv.ThermViewSelectedIndex, "ThermalsBatteryView starts on Live Trends (index 0)");
                tv.OpenFanCurveEditor();
                AssertEqual(1, tv.ThermViewSelectedIndex, "OpenFanCurveEditor highlights Fan Curve (index 1)");
                tv.ClickThermViewSegment(0);
                AssertTrue(!tv.IsCurveEditMode && tv.ThermViewSelectedIndex == 0, "Clicking Live Trends switches view & highlights index 0");
                tv.ClickThermViewSegment(1);
                AssertTrue(tv.IsCurveEditMode && tv.ThermViewSelectedIndex == 1, "Clicking Fan Curve switches view & highlights index 1");
            }

            // 7. Order 16 regression tests
            try
            {
                RollbackVault.PersistToDisk = false;
                RunOrder16SamplingTests();
                RunOrder16GpuRollbackTests();
                RunOrder16PrivilegeTests();
                RunOrder16ScheduledTaskSecurityTests();
                RunOrder16BiosRecoveryTests();
            }
            finally
            {
                ResetVaultForTest();
                RollbackVault.PersistToDisk = true;
            }

            Console.WriteLine(string.Format("=== OMENDECK UNIT + MOCK ROLLBACK TESTS: {0} passed, {1} failed ===", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        static void RunOrder16SamplingTests()
        {
            using (var pdh = new PdhSampler())
            using (var adl = new AmdAdlSampler())
            {
                var fullSnap = HardwareProbe.Collect(pdh, adl, ProcSortMode.LiveCpu, false, false, 4, false, false);
                AssertTrue(fullSnap != null && !fullSnap.IsLightweightTraySample, "HardwareProbe.Collect sets IsLightweightTraySample=false for main UI");
            }
            var seedSnap = HardwareProbe.CollectInstantTraySeed();
            AssertTrue(seedSnap != null && seedSnap.IsLightweightTraySample, "CollectInstantTraySeed preserves IsLightweightTraySample=true");
            var hoverSnap = HardwareProbe.CollectTrayHoverSnapshot(false);
            AssertTrue(hoverSnap != null && hoverSnap.IsLightweightTraySample, "CollectTrayHoverSnapshot preserves IsLightweightTraySample=true");

            OmenDeckAnalytics.Thermal.FanCurveState = "INITIAL";
            OmenDeckAnalytics.Thermal.UnexpectedRiseAlert = false;
            var traySample = new TelemetrySnapshot
            {
                IsLightweightTraySample = true,
                IsAdmin = true,
                AcOnLine = false,
                BattWatts = -9.0,
                NvmeTempC = 75,
                CpuFanRpm = 2200,
                GpuFanRpm = 2200
            };
            traySample.TopProcs.Add(new ProcEntry { Name = "trayapp", LiveCpuPct = 2.0, RamMb = 120, HoldsRtx = true });
            OmenDeckAnalytics.Ingest(traySample);
            AssertEqual("INITIAL", OmenDeckAnalytics.Thermal.FanCurveState, "Lightweight tray sample skips main-UI FanCurveState update");
            AssertTrue(!OmenDeckAnalytics.Thermal.UnexpectedRiseAlert, "Lightweight tray sample skips main-UI UnexpectedRiseAlert");

            var mainSample = new TelemetrySnapshot
            {
                IsLightweightTraySample = false,
                IsAdmin = true,
                AcOnLine = false,
                BattWatts = -11.0,
                NvmeTempC = 75,
                CpuFanRpm = 2200,
                GpuFanRpm = 2200
            };
            mainSample.TopProcs.Add(new ProcEntry { Name = "mainapp", LiveCpuPct = 3.0, RamMb = 250, HoldsRtx = true });
            OmenDeckAnalytics.Ingest(mainSample);
            AssertEqual("Whisper Fan Curve (2200 RPM)", OmenDeckAnalytics.Thermal.FanCurveState, "Full main UI sample restores FanCurveState evaluation");
            AssertTrue(OmenDeckAnalytics.Thermal.UnexpectedRiseAlert, "Full main UI sample restores thermal alert evaluation");
            AssertTrue(OmenDeckAnalytics.Attributions.Exists(a => a.AppGroup == "User Apps"), "Full main UI sample restores power attribution updates");
        }

        static void RunOrder16GpuRollbackTests()
        {
            const string gpuKey = RollbackVault.UserGpuPrefSubKey;
            const string expExe = @"C:\Windows\explorer.exe";
            const string chromeExe = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            const string edgeExe = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
            const string vlcExe = @"C:\Program Files\VideoLAN\VLC\vlc.exe";
            const string unrelatedGame = @"C:\Games\Custom\game.exe";
            const string missingExe = @"C:\NoSuchApp\missing.exe";

            ResetVaultForTest();
            var b = new FakeRollbackBackend();
            b.ExistingFiles.Add(expExe);
            b.ExistingFiles.Add(chromeExe);
            b.ExistingFiles.Add(edgeExe);
            b.ExistingFiles.Add(vlcExe);
            // explorer absent, chrome had GpuPreference=0;, edge had user discrete pin (=2), game unrelated (=2)
            b.Hkcu[gpuKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { chromeExe, "GpuPreference=0;" },
                { edgeExe, "GpuPreference=2;" },
                { unrelatedGame, "GpuPreference=2;" }
            };

            AssertTrue(SystemControls.PinShellsToIGpuWith(b, new[] { expExe, chromeExe, edgeExe, missingExe }), "PinShellsToIGpuWith executes cleanly");
            AssertEqual("SwapEffectUpgradeEnable=1;GpuPreference=1;", b.Hkcu[gpuKey][expExe], "PinShellsToIGpuWith pins previously absent explorer.exe");
            AssertEqual("SwapEffectUpgradeEnable=1;GpuPreference=1;", b.Hkcu[gpuKey][chromeExe], "PinShellsToIGpuWith pins chrome.exe overwriting prior pref");
            AssertEqual("GpuPreference=2;", b.Hkcu[gpuKey][edgeExe], "PinShellsToIGpuWith leaves existing GpuPreference=2 entry untouched");
            AssertTrue(!b.Hkcu[gpuKey].ContainsKey(missingExe), "PinShellsToIGpuWith ignores missing executables");

            // UndoLast should revert both modified entries (delete explorer, restore chrome=0) while leaving edge/game intact
            string undoMsg;
            AssertTrue(RollbackVault.UndoLast(out undoMsg), "PinShellsToIGpuWith UndoLast returns true");
            AssertTrue(!b.Hkcu[gpuKey].ContainsKey(expExe), "UndoLast removes previously absent explorer.exe");
            AssertEqual("GpuPreference=0;", b.Hkcu[gpuKey][chromeExe], "UndoLast restores chrome.exe original GpuPreference=0;");
            AssertEqual("GpuPreference=2;", b.Hkcu[gpuKey][unrelatedGame], "UndoLast leaves unrelated user entry untouched");

            // Re-pin via PinShellsToIGpuWith + GuardNewAppsOnBatteryWith, then test independent user edit preservation + full RollbackAll
            ResetVaultForTest();
            b.Hkcu[gpuKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { chromeExe, "GpuPreference=0;" },
                { unrelatedGame, "GpuPreference=2;" }
            };
            SystemControls.PinShellsToIGpuWith(b, new[] { expExe, chromeExe });
            SystemControls.GuardNewAppsOnBatteryWith(b, new[] { vlcExe });
            AssertEqual("SwapEffectUpgradeEnable=1;GpuPreference=1;", b.Hkcu[gpuKey][vlcExe], "GuardNewAppsOnBatteryWith pins new app vlc.exe");

            // Round-trip serialization preserves OrigGpuPreferences (both valued and absent entries)
            string serialized = RollbackVault.SerializeVaultLines();
            AssertTrue(serialized.Contains("OrigGpuPref=" + expExe + "|<ABSENT>") && serialized.Contains("OrigGpuPref=" + chromeExe + "|VAL:GpuPreference=0;"), "RollbackVault serializes multi-entry GPU preferences including absent values");

            // User independently edits vlc.exe in Windows Settings after OmenDeck pinned it
            b.Hkcu[gpuKey][vlcExe] = "GpuPreference=2;";

            string rbMsg;
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(b, out rbMsg), "RollbackAllToBaselineWith restores multi-entry GPU baselines");
            AssertTrue(!b.Hkcu[gpuKey].ContainsKey(expExe), "Rollback deletes previously absent explorer.exe");
            AssertEqual("GpuPreference=0;", b.Hkcu[gpuKey][chromeExe], "Rollback restores chrome.exe previous value");
            AssertEqual("GpuPreference=2;", b.Hkcu[gpuKey][vlcExe], "Rollback does NOT overwrite independent user modification on vlc.exe");
            AssertEqual("GpuPreference=2;", b.Hkcu[gpuKey][unrelatedGame], "Rollback preserves unrelated user entries");

            // Also verify ParseVaultLines loads OrigGpuPref entries accurately
            ResetVaultForTest();
            bool parsed = RollbackVault.ParseVaultLines(serialized.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));
            AssertTrue(RollbackVault.OrigGpuPreferences.ContainsKey(expExe) && RollbackVault.OrigGpuPreferences[expExe] == null, "ParseVaultLines restores <ABSENT> GPU preference entry");
            AssertEqual("GpuPreference=0;", RollbackVault.OrigGpuPreferences[chromeExe], "ParseVaultLines restores valued GPU preference entry");
        }

        static void RunOrder16PrivilegeTests()
        {
            PrivilegeRule bgRule = null;
            for (int i = 0; i < PrivilegeBoundary.Rules.Length; i++)
                if (PrivilegeBoundary.Rules[i].Op == PrivilegeOp.ManageBackgroundServices) { bgRule = PrivilegeBoundary.Rules[i]; break; }
            AssertTrue(bgRule != null && bgRule.Permission == RequiredPerm.Administrator, "PrivilegeBoundary enforces Administrator for ManageBackgroundServices");

            var nonAdmin = new FakeRollbackBackend { IsUserAdmin = false };
            nonAdmin.ServicesRunning["HPOmenCap"] = true;
            string msg;
            bool pauseOk = SystemControls.ToggleOmenHubBackgroundWith(nonAdmin, true, out msg);
            AssertTrue(!pauseOk && msg.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0, "Non-admin OMEN Hub pause returns explicit Administrator error");
            AssertTrue(nonAdmin.PauseFlagContent == null && nonAdmin.StopServiceCalls.Count == 0 && nonAdmin.DisableTaskCalls.Count == 0, "Non-admin OMEN Hub pause makes zero task/service/flag mutations");

            bool resumeOk = SystemControls.ToggleOmenHubBackgroundWith(nonAdmin, false, out msg);
            AssertTrue(!resumeOk && msg.IndexOf("Administrator", StringComparison.OrdinalIgnoreCase) >= 0, "Non-admin OMEN Hub resume returns explicit Administrator error");

            var adminFailSvc = new FakeRollbackBackend { IsUserAdmin = true, FailServiceStart = true };
            adminFailSvc.PauseFlagContent = "Overlay=0;OverlayCustom=0;Svc=1";
            bool adminResumeOk = SystemControls.ToggleOmenHubBackgroundWith(adminFailSvc, false, out msg);
            AssertTrue(!adminResumeOk && msg.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0, "Failed HPOmenCap service start returns false without false success message");
        }

        static void RunOrder16ScheduledTaskSecurityTests()
        {
            var ins = new FakeExecutableSecurityInspector();
            string downloadsExe = @"C:\Users\testuser\Downloads\OmenDeck.exe";
            string scoopExe = @"C:\Users\testuser\scoop\apps\omendeck\current\OmenDeck.exe";
            string desktopExe = @"C:\Users\testuser\Desktop\OmenDeck.exe";
            string tempExe = @"C:\Users\testuser\AppData\Local\Temp\OmenDeck.exe";
            string uncExe = @"\\attacker\share\OmenDeck.exe";
            string badNameExe = @"C:\Program Files\OmenDeck\Other.exe";
            string progFilesExe = @"C:\Program Files\OmenDeck\OmenDeck.exe";

            ins.Files.Add(downloadsExe);
            ins.Files.Add(scoopExe);
            ins.Files.Add(desktopExe);
            ins.Files.Add(tempExe);
            ins.Files.Add(badNameExe);
            ins.Files.Add(progFilesExe);

            string reason;
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(downloadsExe, ins, out reason), "ScheduledTaskSecurity rejects Downloads portable path");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(scoopExe, ins, out reason), "ScheduledTaskSecurity rejects Scoop user-writable path");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(desktopExe, ins, out reason), "ScheduledTaskSecurity rejects Desktop path");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(tempExe, ins, out reason), "ScheduledTaskSecurity rejects Temp path");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(uncExe, ins, out reason), "ScheduledTaskSecurity rejects UNC path");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(badNameExe, ins, out reason), "ScheduledTaskSecurity rejects non-OmenDeck executable name");

            ins.ReparsePaths.Add(progFilesExe);
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(progFilesExe, ins, out reason), "ScheduledTaskSecurity rejects reparse-point chain");
            ins.ReparsePaths.Clear();

            ins.UnprotectedPaths.Add(@"C:\Program Files\OmenDeck");
            AssertTrue(!ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(progFilesExe, ins, out reason), "ScheduledTaskSecurity rejects writable non-admin directory ACL");
            ins.UnprotectedPaths.Clear();

            AssertTrue(ScheduledTaskSecurity.ValidateElevatedTaskExecutablePathWith(progFilesExe, ins, out reason), "ScheduledTaskSecurity accepts Admin-protected Program Files OmenDeck.exe");
        }

        static void RunOrder16BiosRecoveryTests()
        {
            // 11A: Incomplete initialization / no override applied -> 0 WMI writes
            BiosThermalRecovery.Reset();
            var b1 = new FakeBiosRecoveryBackend { IsUserAdmin = true, MaxFanReadback = 0 };
            AssertTrue(!BiosThermalRecovery.RestoreOnExit(b1), "BiosThermalRecovery skips writes before initialization completes");
            AssertEqual(0, b1.SetMaxFanFalseCalls + b1.SetManualZeroCalls + b1.ThermalModeWrites.Count, "11A: Uninitialized exit performs zero BIOS writes");

            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            var b2 = new FakeBiosRecoveryBackend { IsUserAdmin = true };
            AssertTrue(!BiosThermalRecovery.RestoreOnExit(b2), "11A2: Initialized exit with no override performs zero BIOS writes");
            AssertEqual(0, b2.ThermalModeWrites.Count, "11A2: Balanced(1) is never forced when no override was applied");

            // 11B: Fan-only override clears fan latch without overwriting user thermal mode
            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            BiosThermalRecovery.RecordFanOverride(true);
            var b3 = new FakeBiosRecoveryBackend { IsUserAdmin = true, MaxFanReadback = 1 };
            AssertTrue(BiosThermalRecovery.RestoreOnExit(b3), "11B: Fan-only override restores auto fan latch on exit");
            AssertEqual(1, b3.SetMaxFanFalseCalls, "11B: Releases Max Fan latch");
            AssertEqual(1, b3.SetManualZeroCalls, "11B: Clears manual RPM latch");
            AssertEqual(0, b3.ThermalModeWrites.Count, "11B: Does not clobber thermal mode when no thermal override applied");

            // 11C: Thermal override restores original previous thermal mode (Perf=2) cleanly
            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            BiosThermalRecovery.RecordThermalOverride(2, 0);
            var b4 = new FakeBiosRecoveryBackend { IsUserAdmin = true };
            AssertTrue(BiosThermalRecovery.RestoreOnExit(b4), "11C: Thermal override restores prior mode on exit");
            AssertEqual(1, b4.ThermalModeWrites.Count, "11C: Writes exactly once to restore prior thermal mode");
            AssertEqual(2, b4.ThermalModeWrites[0], "11C: Restores original Perf(2) instead of hardcoded Balanced(1)");

            // 11D: Thermal override with unknown prior mode does not guess Balanced(1)
            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            BiosThermalRecovery.RecordThermalOverride(null, 0);
            var b5 = new FakeBiosRecoveryBackend { IsUserAdmin = true };
            AssertTrue(!BiosThermalRecovery.RestoreOnExit(b5), "11D: Thermal override with null prior mode avoids guessing Balanced(1)");
            AssertEqual(0, b5.ThermalModeWrites.Count, "11D: Zero blind thermal mode writes");

            // 11E: Independent external user reset (0x26 readback == 0) prevents overwriting user choice
            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            BiosThermalRecovery.RecordFanOverride(true);
            BiosThermalRecovery.RecordThermalOverride(1, 2);
            var b6 = new FakeBiosRecoveryBackend { IsUserAdmin = true, MaxFanReadback = 0 };
            AssertTrue(!BiosThermalRecovery.RestoreOnExit(b6), "11E: External hardware reset (0x26==0) halts exit overwrite");
            AssertEqual(0, b6.SetMaxFanFalseCalls + b6.ThermalModeWrites.Count, "11E: Preserves independent user mode changes");

            // 11F: Crash/WMI exception during exit recovery is caught safely
            BiosThermalRecovery.Reset();
            BiosThermalRecovery.MarkInitialized();
            BiosThermalRecovery.RecordFanOverride(false);
            BiosThermalRecovery.RecordThermalOverride(1, 0);
            var b7 = new FakeBiosRecoveryBackend { IsUserAdmin = true, ThrowOnSetMaxFan = true };
            BiosThermalRecovery.RestoreOnExit(b7);
            AssertEqual(1, b7.ThermalModeWrites.Count, "11F: Exception on fan release does not crash exit and still restores prior thermal mode safely");
            BiosThermalRecovery.Reset();
        }

        static void ResetVaultForTest()
        {
            RollbackVault.HasInitialBaseline = false;
            RollbackVault.OrigRefreshHz = 0;
            RollbackVault.OrigBrightness = -1;
            RollbackVault.OrigVariBright = -1;
            RollbackVault.OrigIntelDpst = -1;
            RollbackVault.OrigWifiLpe = null;
            RollbackVault.OrigWifiTx = null;
            RollbackVault.OrigWifiUapsd = null;
            RollbackVault.OrigWifiAmsdu = null;
            RollbackVault.OrigWifiPowerSaving = -1;
            RollbackVault.OrigDcBoost = -1;
            RollbackVault.OrigDcCoal = -1;
            RollbackVault.OrigDcProcIr = -1;
            RollbackVault.OrigEnergySaver = -1;
            RollbackVault.OrigDcMaxCpu = -1;
            RollbackVault.OrigPerfEpp = -1;
            RollbackVault.OrigDcAspm = -1;
            RollbackVault.OrigExplorerPref = null;
            RollbackVault.OrigOverlayDcGuid = null;
            RollbackVault.OrigGpuPreferences.Clear();
            RollbackVault.WrittenGpuPreferences.Clear();
            RollbackVault.ModifiedEcoPids.Clear();
            RollbackVault.UndoStack.Clear();
            BiosThermalRecovery.Reset();
        }

        static void RunMockedRollbackTests()
        {
            const string explorerKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
            const string explorerVal = @"C:\Windows\explorer.exe";
            const string wifiSubKey = @"SYSTEM\ControlSet001\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\0001";
            const string sid = "S-1-5-21-TEST";
            const string tOverlay = "OmenOverlay-sid-" + sid;
            const string tCustom = "OmenOverlayCustomEvent-sid-" + sid;

            // Case 4A: Original values restored + selective OGH prior-state restoration + repeated rollback idempotency
            ResetVaultForTest();
            var f1 = new FakeRollbackBackend();
            f1.WifiNicKeyToReturn = wifiSubKey;
            f1.Hklm[wifiSubKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "LowPowerEnable", "0" }, { "TxPowerLevel", "100" }, { "UAPSDSupport", "0" }, { "AMSDUTx", "1" }
            };
            f1.Hkcu[explorerKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { explorerVal, "GpuPreference=2;" },
                { @"C:\Other\app.exe", "GpuPreference=1;" }
            };
            // Prior OGH state: only Overlay task was enabled; Custom task disabled; HPOmenCap service stopped
            f1.TasksEnabled[tOverlay] = true;
            f1.TasksEnabled[tCustom] = false;
            f1.ServicesRunning["HPOmenCap"] = false;
            SystemControls.ToggleOmenHubBackgroundWith(f1, true);
            AssertEqual("Overlay=1;OverlayCustom=0;Svc=0", f1.PauseFlagContent, "OGH pause records exact prior task/service states");
            // Redundant pause must NOT overwrite prior state with 0;0;0
            SystemControls.ToggleOmenHubBackgroundWith(f1, true);
            AssertEqual("Overlay=1;OverlayCustom=0;Svc=0", f1.PauseFlagContent, "Redundant OGH pause preserves original captured state");

            RollbackVault.HasInitialBaseline = true;
            RollbackVault.OrigRefreshHz = 144;
            RollbackVault.OrigBrightness = 70;
            RollbackVault.OrigVariBright = 2;
            RollbackVault.OrigIntelDpst = 0;
            RollbackVault.OrigWifiLpe = "1";
            RollbackVault.OrigWifiTx = "2";
            RollbackVault.OrigWifiUapsd = "1";
            RollbackVault.OrigWifiAmsdu = "0";
            RollbackVault.OrigWifiPowerSaving = 2;
            RollbackVault.OrigDcBoost = 2;
            RollbackVault.OrigDcAspm = 1;
            RollbackVault.OrigExplorerPref = "GpuPreference=1;";
            RollbackVault.OrigOverlayDcGuid = "961cc777-2547-4f9d-8174-7d86181b8a7a";
            RollbackVault.ModifiedEcoPids.Add(4242);
            RollbackVault.PushUndo("Dummy", () => { });

            string msg;
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f1, out msg), "4A: Full mocked rollback returns true");
            AssertEqual(144u, f1.CurrentRefreshHz, "4A: Refresh Hz restored to 144");
            AssertEqual(70, f1.CurrentBrightness, "4A: Brightness restored to 70");
            AssertEqual(1, f1.EcoDisabledPids.Count, "4A: Modified EcoQoS PID cleared");
            AssertEqual("GpuPreference=1;", f1.Hkcu[explorerKey][explorerVal], "4A: Explorer HKCU preference restored");
            AssertEqual("GpuPreference=1;", f1.Hkcu[explorerKey][@"C:\Other\app.exe"], "4A: Unrelated Explorer HKCU entry untouched");
            AssertEqual("1", f1.Hklm[wifiSubKey]["LowPowerEnable"], "4A: Wi-Fi LowPowerEnable restored");
            AssertEqual("0", f1.Hklm[wifiSubKey]["AMSDUTx"], "4A: Wi-Fi AMSDUTx restored");
            AssertEqual(1, f1.AutoFansRestoredCount, "4A: Auto fans restored");
            AssertEqual(2, f1.LastVariBright, "4A: VariBright restored");
            AssertTrue(f1.LastIntelDpst == false, "4A: Intel DPST disabled as baseline");
            AssertTrue(f1.HiddenCommands.Exists(c => c.Contains("powercfg /setdcvalueindex") && c.EndsWith("12bbebe6-58d6-4636-95bb-3217ef867c1a 2")), "4A: powercfg Wi-Fi PSM restored");
            AssertEqual(new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), f1.LastOverlayScheme, "4A: Overlay GUID restored");
            AssertTrue(f1.PauseFlagContent == null, "4A: pause_ogh.flag deleted after restore");
            AssertTrue(f1.TasksEnabled[tOverlay], "4A: Previously-enabled OmenOverlay task re-enabled");
            AssertTrue(!f1.TasksEnabled[tCustom], "4A: Previously-disabled OmenOverlayCustomEvent task stays disabled");
            AssertTrue(!f1.ServicesRunning["HPOmenCap"], "4A: Previously-stopped HPOmenCap stays stopped (not assumed running)");
            AssertEqual(1, f1.EnableTaskCalls.Count, "4A: Exactly 1 task enabled");
            AssertEqual(0, f1.StartServiceCalls.Count, "4A: 0 services started when previously stopped");
            AssertEqual(0, RollbackVault.UndoStack.Count, "4A: UndoStack cleared");

            // Case 4B: Already-restored values remain stable + repeated rollback causes zero extra OGH enables
            int prevHiddenCount = f1.HiddenCommands.Count;
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f1, out msg), "4B: Second repeated rollback returns true");
            AssertEqual("GpuPreference=1;", f1.Hkcu[explorerKey][explorerVal], "4B: Already-restored HKCU remains identical");
            AssertEqual("0", f1.Hklm[wifiSubKey]["AMSDUTx"], "4B: Already-restored HKLM remains identical");
            AssertEqual(1, f1.EnableTaskCalls.Count, "4B: Repeated rollback does not re-enable OGH tasks");
            AssertEqual(0, f1.StartServiceCalls.Count, "4B: Repeated rollback does not start OGH service");
            AssertTrue(f1.HiddenCommands.Count > prevHiddenCount, "4B: Repeated rollback cleanly idempotent on powercfg");

            // Case 4C: Missing registry values handled correctly (Explorer absent in baseline -> deleted cleanly; OGH all-disabled)
            ResetVaultForTest();
            var f2 = new FakeRollbackBackend();
            f2.Hkcu[explorerKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { explorerVal, "GpuPreference=2;" },
                { @"C:\Keep\me.exe", "GpuPreference=2;" }
            };
            f2.TasksEnabled[tOverlay] = false;
            f2.TasksEnabled[tCustom] = false;
            f2.ServicesRunning["HPOmenCap"] = false;
            SystemControls.ToggleOmenHubBackgroundWith(f2, true);
            AssertEqual("Overlay=0;OverlayCustom=0;Svc=0", f2.PauseFlagContent, "4C: Captures all-disabled prior OGH state");

            RollbackVault.HasInitialBaseline = true;
            RollbackVault.OrigExplorerPref = null; // Explorer originally had no entry
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f2, out msg), "4C: Rollback succeeds with missing Explorer baseline value");
            AssertTrue(!f2.Hkcu[explorerKey].ContainsKey(explorerVal), "4C: Deletes added Explorer pref when baseline had no value");
            AssertEqual("GpuPreference=2;", f2.Hkcu[explorerKey][@"C:\Keep\me.exe"], "4C: Preserves sibling registry values when deleting Explorer pref");
            AssertEqual(0, f2.EnableTaskCalls.Count, "4C: Zero tasks enabled when all OGH tasks were prior disabled");
            AssertEqual(0, f2.StartServiceCalls.Count, "4C: Zero services started when HPOmenCap was prior stopped");
            AssertTrue(f2.PauseFlagContent == null, "4C: Deletes flag cleanly");

            // Case 4D: Missing HKCU key & missing HKLM Wi-Fi key / null Wi-Fi key do not crash rollback
            ResetVaultForTest();
            var f3 = new FakeRollbackBackend();
            f3.WifiNicKeyToReturn = @"SYSTEM\ControlSet001\Control\Class\NONEXISTENT";
            // Notice f3.Hkcu and f3.Hklm are completely empty (missing keys!)
            RollbackVault.HasInitialBaseline = true;
            RollbackVault.OrigRefreshHz = 60;
            RollbackVault.OrigBrightness = 50;
            RollbackVault.OrigWifiLpe = "1";
            RollbackVault.OrigWifiAmsdu = "0";
            RollbackVault.OrigExplorerPref = null;
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f3, out msg), "4D: Missing HKCU & missing HKLM keys do not crash rollback");
            AssertTrue(!f3.Hkcu.ContainsKey(explorerKey), "4D: Missing HKCU key is NOT created when deleting absent baseline value");
            AssertEqual(0, f3.HklmWrites, "4D: Missing HKLM key skipped cleanly without writes/exceptions");
            AssertEqual(50, f3.CurrentBrightness, "4D: Other subsystems still restore when registry keys are missing");

            // Case 4E: Legacy pause_ogh.flag ("1") cleanup does not blindly enable disabled services
            ResetVaultForTest();
            var f4 = new FakeRollbackBackend();
            f4.PauseFlagContent = "1";
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f4, out msg), "4E: Rollback handles legacy flag without crash");
            AssertTrue(f4.PauseFlagContent == null, "4E: Legacy flag removed");
            AssertEqual(0, f4.EnableTaskCalls.Count, "4E: Legacy ambiguous flag does not assume enabled tasks");
            AssertEqual(0, f4.StartServiceCalls.Count, "4E: Legacy ambiguous flag does not assume running service");

            // Case 5A: ResolveExePathForApp rejects mismatched hintPath from stale PID reuse
            string cmdExe = Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\cmd.exe");
            string notepadExe = Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\notepad.exe");
            if (File.Exists(cmdExe) && File.Exists(notepadExe))
            {
                string mismatchResolved = SystemControls.ResolveExePathForApp("nonexistent_pid_reuse_app_xyz", notepadExe);
                AssertTrue(mismatchResolved == null, "5A: ResolveExePathForApp rejects stale mismatched hintPath");
                string matchResolved = SystemControls.ResolveExePathForApp("cmd", cmdExe);
                AssertEqual(cmdExe, matchResolved, "5A: ResolveExePathForApp accepts matching hintPath");
            }

            // Case 5B: TryRestoreGpuPrefEntry syncs WrittenGpuPreferences after undoing an unpin so full rollback still works
            ResetVaultForTest();
            var f5 = new FakeRollbackBackend();
            string appExe = @"C:\Apps\Sample.exe";
            f5.Hkcu[explorerKey] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { appExe, "SwapEffectUpgradeEnable=1;GpuPreference=1;" }
            };
            RollbackVault.HasInitialBaseline = true;
            RollbackVault.OrigGpuPreferences[appExe] = "GpuPreference=0;";
            // Simulate unpin deleting value and recording WrittenGpuPreferences = null
            f5.DeleteHkcuValue(explorerKey, appExe);
            RollbackVault.WrittenGpuPreferences[appExe] = null;
            // Undo unpin restores prior pinned value
            AssertTrue(RollbackVault.TryRestoreGpuPrefEntry(f5, appExe, "SwapEffectUpgradeEnable=1;GpuPreference=1;"), "5B: Undo of unpin restores previous pinned value");
            AssertEqual("SwapEffectUpgradeEnable=1;GpuPreference=1;", RollbackVault.WrittenGpuPreferences[appExe], "5B: WrittenGpuPreferences updated after TryRestoreGpuPrefEntry");
            // Subsequent full rollback must still restore original baseline GpuPreference=0;
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f5, out msg), "5B: Full rollback succeeds after undo of unpin");
            AssertEqual("GpuPreference=0;", f5.Hkcu[explorerKey][appExe], "5B: Full rollback restores original baseline after undo of unpin");

            // Case 5B2: Same pin -> unpin -> undo-unpin -> full rollback flow for an originally ABSENT entry
            string absentExe = @"C:\Apps\OriginallyAbsent.exe";
            RollbackVault.OrigGpuPreferences[absentExe] = null;
            f5.Hkcu[explorerKey].Remove(absentExe);
            RollbackVault.WrittenGpuPreferences[absentExe] = null;
            AssertTrue(RollbackVault.TryRestoreGpuPrefEntry(f5, absentExe, "SwapEffectUpgradeEnable=1;GpuPreference=1;"), "5B2: Undo of unpin restores pinned value for originally absent app");
            AssertEqual("SwapEffectUpgradeEnable=1;GpuPreference=1;", RollbackVault.WrittenGpuPreferences[absentExe], "5B2: WrittenGpuPreferences synced for originally absent app");
            AssertTrue(RollbackVault.RollbackAllToBaselineWith(f5, out msg), "5B2: Full rollback succeeds for originally absent app");
            AssertTrue(!f5.Hkcu[explorerKey].ContainsKey(absentExe), "5B2: Full rollback deletes originally absent app after undo of unpin");

            // Case 5C: RunCaptureWithTimeout enforces timeout, kills descendant tree, and drains heavy stderr without deadlock
            int rcTo, rcOk, rcNoisy, rcTree;
            bool timedOut, okTimedOut, noisyTimedOut, treeTimedOut;
            var swCap = System.Diagnostics.Stopwatch.StartNew();
            string capTo = SystemControls.RunCaptureWithTimeout("powershell.exe", "-NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 6\"", 300, out rcTo, out timedOut);
            swCap.Stop();
            AssertTrue(timedOut && capTo == "" && swCap.ElapsedMilliseconds < 3000, "5C: RunCaptureWithTimeout kills hung child promptly (" + swCap.ElapsedMilliseconds + "ms)");
            string capOk = SystemControls.RunCaptureWithTimeout("powershell.exe", "-NoProfile -NonInteractive -Command \"Write-Output 'CAPTURE_OK'\"", 5000, out rcOk, out okTimedOut);
            AssertTrue(!okTimedOut && rcOk == 0 && capOk.Trim() == "CAPTURE_OK", "5C: RunCaptureWithTimeout captures stdout cleanly on exit 0");
            string capNoisy = SystemControls.RunCaptureWithTimeout("powershell.exe", "-NoProfile -NonInteractive -Command \"1..250 | ForEach-Object { [Console]::Error.WriteLine('ERR_' + $_ + ('y' * 64)) }; Write-Output 'DRAIN_OK'\"", 5000, out rcNoisy, out noisyTimedOut);
            AssertTrue(!noisyTimedOut && rcNoisy == 0 && capNoisy.Trim() == "DRAIN_OK", "5C: RunCaptureWithTimeout drains heavy stderr (>16KB) without deadlock");

            string odPidFile = Path.Combine(Path.GetTempPath(), "od_tree_test_" + System.Diagnostics.Process.GetCurrentProcess().Id + ".pid");
            try { if (File.Exists(odPidFile)) File.Delete(odPidFile); } catch { }
            string odSpawnCmd = string.Format(
                "-NoProfile -NonInteractive -Command \"$c = Start-Process cmd.exe -ArgumentList '/c ping -n 20 127.0.0.1 >nul' -WindowStyle Hidden -PassThru; Set-Content -Path '{0}' -Value $c.Id; Start-Sleep -Seconds 15\"",
                odPidFile.Replace("'", "''"));
            SystemControls.RunCaptureWithTimeout("powershell.exe", odSpawnCmd, 1500, out rcTree, out treeTimedOut);
            bool odChildDead = false;
            int odChildPid = 0;
            try
            {
                if (File.Exists(odPidFile) && int.TryParse(File.ReadAllText(odPidFile).Trim(), out odChildPid) && odChildPid > 0)
                {
                    try
                    {
                        using (var cp = System.Diagnostics.Process.GetProcessById(odChildPid))
                        {
                            odChildDead = cp.HasExited || cp.WaitForExit(1000);
                            if (!odChildDead) { try { cp.Kill(); } catch { } }
                        }
                    }
                    catch (ArgumentException) { odChildDead = true; }
                }
            }
            finally { try { if (File.Exists(odPidFile)) File.Delete(odPidFile); } catch { } }
            AssertTrue(treeTimedOut && odChildPid > 0 && odChildDead, "5C: RunCaptureWithTimeout terminates descendant child process tree on timeout");
        }
    }
}
