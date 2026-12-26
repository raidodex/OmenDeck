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
        public readonly Dictionary<string, Dictionary<string, string>> Hkcu = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Dictionary<string, string>> Hklm = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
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
        public bool StartService(string serviceName) { StartServiceCalls.Add(serviceName); ServicesRunning[serviceName] = true; return true; }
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

            Console.WriteLine(string.Format("=== OMENDECK UNIT + MOCK ROLLBACK TESTS: {0} passed, {1} failed ===", _passed, _failed));
            return _failed == 0 ? 0 : 1;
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
            RollbackVault.ModifiedEcoPids.Clear();
            RollbackVault.UndoStack.Clear();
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
        }
    }
}
