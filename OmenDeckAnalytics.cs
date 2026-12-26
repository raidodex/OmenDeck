using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace OmenDeck
{
    sealed class WindowStats
    {
        public int Count;
        public double AvgW, MinW, MaxW, AvgCpuPkgW, AvgApuW, AvgC3Pct, BurnPctHr;
        public string RollingEta = "--";
    }

    sealed class ThermalHealthState
    {
        public double CpuRatePerMin, IGpuRatePerMin, NvmeRatePerMin;
        public bool ThrottlingDetected, UnexpectedRiseAlert;
        public int CpuHeadroomC = 50, NvmeHeadroomC = 45;
        public string FanCurveState = "Nominal";
        public string Summary = "Thermals Nominal";
    }

    sealed class AttributionItem
    {
        public string AppGroup;
        public string Tier;
        public double CpuPctSum;
        public double RamMbSum;
        public double IoMBsSum;
        public bool CausedGpuWake;
        public bool CoOccurredWithDrainSpike;
        public string Evidence;
    }

    static class OmenDeckAnalytics
    {
        public const int MaxHistorySamples = 4000;
        public static readonly List<PowerSamplePoint> History = new List<PowerSamplePoint>(4000);
        public static readonly List<GpuWakeEvent> WakeEvents = new List<GpuWakeEvent>();
        public static readonly Dictionary<string, OffenderSummary> Offenders = new Dictionary<string, OffenderSummary>(StringComparer.OrdinalIgnoreCase);
        public static readonly Dictionary<string, ProfileBucket> Profiles = new Dictionary<string, ProfileBucket>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<AttributionItem> Attributions = new List<AttributionItem>();
        public static readonly ThermalHealthState Thermal = new ThermalHealthState();

        public static AbSnapshot BaselineA;
        public static double CleanIdleBaselineW = 8.50;
        public static bool RegressionActive = false;
        public static string RegressionMessage = "Baseline Healthy";
        public static int TotalD0Wakes = 0, TotalD3HotWakes = 0, TotalWakeSeconds = 0;

        public static bool TopBufferClampActive = false;
        public static string TopBufferNote = "";
        static DateTime _topClampStartUtc = DateTime.MinValue;
        static DateTime _lastIngestUtc = DateTime.MinValue;
        static double _topClampBurnedMWh = 0;

        static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmenDeck");
        static readonly string HistCsvPath = Path.Combine(DataDir, "history_1h.csv");
        static readonly string BaseIniPath = Path.Combine(DataDir, "baseline.ini");
        static bool _loaded = false;
        static bool _batteryReportParsed = false;
        static int _saveCounter = 0;
        static int _csvAppendedCount = 0;

        static string _prevRtxState = "D3";
        static bool _prevCold = true;
        static GpuWakeEvent _openWake = null;
        static string _preWakeProcs = "Idle";
        static uint _lastCalibPct = 999, _lastCalibRem = 0;
        static int _regHighTicks = 0;
        static readonly Dictionary<string, double> _attrEwma = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public static void EnsureInitialized()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                Directory.CreateDirectory(DataDir);
                if (File.Exists(BaseIniPath))
                {
                    foreach (string line in File.ReadAllLines(BaseIniPath))
                    {
                        double v;
                        if (line.StartsWith("CleanIdleW=") && double.TryParse(line.Substring(11), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 2.0 && v < 40.0)
                            CleanIdleBaselineW = v;
                    }
                }
                if (File.Exists(HistCsvPath))
                {
                    DateTime cutoff = DateTime.UtcNow.AddHours(-1.1);
                    foreach (string line in File.ReadLines(HistCsvPath))
                    {
                        string[] c = line.Split(',');
                        if (c.Length < 14) continue;
                        long ticks; float bw, cw, aw, rw, c3, bp; short tc, tg, ts, tn; ushort mv; bool ac;
                        if (!long.TryParse(c[0], out ticks)) continue;
                        var dt = new DateTime(ticks, DateTimeKind.Utc);
                        if (dt < cutoff) continue;
                        float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out bw);
                        float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out cw);
                        float.TryParse(c[3], NumberStyles.Float, CultureInfo.InvariantCulture, out aw);
                        float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out rw);
                        short.TryParse(c[5], out tc); short.TryParse(c[6], out tg); short.TryParse(c[7], out ts); short.TryParse(c[8], out tn);
                        float.TryParse(c[9], NumberStyles.Float, CultureInfo.InvariantCulture, out c3);
                        float.TryParse(c[10], NumberStyles.Float, CultureInfo.InvariantCulture, out bp);
                        ushort.TryParse(c[11], out mv); bool.TryParse(c[12], out ac);
                        History.Add(new PowerSamplePoint { Utc = dt, BatteryW = bw, CpuPkgW = cw, ApuAsicW = aw, RtxW = rw, CpuTempC = tc, IGpuTempC = tg, SocTempC = ts, NvmeTempC = tn, C3Pct = c3, BattPct = bp, VoltageMv = mv, AcOn = ac, ProfileTag = string.Intern(c[13]) });
                    }
                    if (History.Count > MaxHistorySamples) History.RemoveRange(0, History.Count - MaxHistorySamples);
                }
                _csvAppendedCount = History.Count;
            }
            catch { }
        }

        public static bool SetCleanIdleBaseline(double watts)
        {
            if (watts < 2.0 || watts > 45.0) return false;
            CleanIdleBaselineW = watts;
            _regHighTicks = 0; RegressionActive = false; RegressionMessage = "Baseline Saved: " + watts.ToString("N2") + " W";
            try { Directory.CreateDirectory(DataDir); File.WriteAllText(BaseIniPath, "CleanIdleW=" + watts.ToString("F2", CultureInfo.InvariantCulture)); } catch { }
            return true;
        }

        public static void ClearWakeHistory()
        {
            WakeEvents.Clear();
            Offenders.Clear();
            TotalD0Wakes = 0;
            TotalD3HotWakes = 0;
            TotalWakeSeconds = 0;
            _openWake = null;
        }

        public static void PinBaselineA(TelemetrySnapshot s)
        {
            var ws = ComputeWindowStats(60, s.RemMWh, s.FullMWh, s.AcOnLine);
            double w = ws.Count > 0 ? ws.AvgW : (s.AcOnLine ? Math.Max(0, s.ApuAsicW) : Math.Abs(s.BattWatts));
            BaselineA = new AbSnapshot
            {
                PinnedUtc = DateTime.UtcNow, Label = s.ProfileTag, BattW = w,
                CpuPkgW = double.IsNaN(s.CpuPkgW) ? 0 : s.CpuPkgW, ApuW = s.ApuAsicW > 0 ? s.ApuAsicW : 0,
                C3Pct = double.IsNaN(s.C3Pct) ? 0 : s.C3Pct, BurnPctHr = ws.BurnPctHr, ProfileTag = s.ProfileTag
            };
        }

        public static bool RefreshBatteryReportXml(bool force = false)
        {
            if (!force && _batteryReportParsed && HardwareProbe.BattHealth.HistoryBars.Count > 0) return true;
            _batteryReportParsed = true;
            try
            {
                Directory.CreateDirectory(DataDir);
                string xmlPath = Path.Combine(DataDir, "battreport.xml");
                using (var p = Process.Start(new ProcessStartInfo("powercfg.exe", "/batteryreport /xml /output \"" + xmlPath + "\"") { CreateNoWindow = true, UseShellExecute = false }))
                    if (p != null) p.WaitForExit(6000);
                if (!File.Exists(xmlPath)) return false;

                string xml = File.ReadAllText(xmlPath);
                int batS = xml.IndexOf("<Battery>", StringComparison.Ordinal);
                int batE = batS >= 0 ? xml.IndexOf("</Battery>", batS, StringComparison.Ordinal) : -1;
                if (batS >= 0 && batE > batS)
                {
                    uint dc, fc, cy;
                    if (uint.TryParse(ExtractXmlTag(xml, batS, batE, "DesignCapacity"), out dc) && dc > 0) HardwareProbe.BattHealth.DesignMWh = dc;
                    if (uint.TryParse(ExtractXmlTag(xml, batS, batE, "FullChargeCapacity"), out fc) && fc > 0 && HardwareProbe.BattHealth.FullMWh == 0) HardwareProbe.BattHealth.FullMWh = fc;
                    if (uint.TryParse(ExtractXmlTag(xml, batS, batE, "CycleCount"), out cy)) HardwareProbe.BattHealth.CycleCount = cy;
                    string id = ExtractXmlTag(xml, batS, batE, "Id");
                    if (!string.IsNullOrEmpty(id)) HardwareProbe.BattHealth.DeviceName = id;
                }

                var histBars = new List<KeyValuePair<string, uint>>();
                int pos = xml.IndexOf("<History>", StringComparison.Ordinal);
                int histEnd = pos >= 0 ? xml.IndexOf("</History>", pos, StringComparison.Ordinal) : -1;
                while (pos >= 0 && (histEnd < 0 || pos < histEnd))
                {
                    int hs = xml.IndexOf("<HistoryEntry", pos, StringComparison.Ordinal);
                    if (hs < 0 || (histEnd >= 0 && hs > histEnd)) break;
                    int he = xml.IndexOf("/>", hs, StringComparison.Ordinal);
                    if (he < 0) break;
                    string dt = ExtractXmlAttr(xml, hs, he, "EndDate");
                    if (dt.Length >= 10) dt = dt.Substring(5, 5);
                    uint fcc = 0;
                    uint.TryParse(ExtractXmlAttr(xml, hs, he, "FullChargeCapacity"), out fcc);
                    if (fcc > 0 && !string.IsNullOrEmpty(dt)) histBars.Add(new KeyValuePair<string, uint>(dt, fcc));
                    pos = he + 2;
                }
                if (histBars.Count > 0)
                {
                    HardwareProbe.BattHealth.HistoryBars.Clear();
                    int start = Math.Max(0, histBars.Count - 12);
                    for (int i = start; i < histBars.Count; i++) HardwareProbe.BattHealth.HistoryBars.Add(histBars[i]);
                }

                double s0Sec = 0, s0Mwh = 0, hibSec = 0, hibMwh = 0;
                int ruStart = xml.IndexOf("<RecentUsage>", StringComparison.Ordinal);
                int ruEnd = ruStart >= 0 ? xml.IndexOf("</RecentUsage>", ruStart, StringComparison.Ordinal) : -1;
                pos = ruStart;
                bool hasPrev = false; DateTime prevT = DateTime.MinValue; double prevCap = 0; string prevEt = "", prevAc = "";
                while (pos >= 0 && (ruEnd < 0 || pos < ruEnd))
                {
                    int us = xml.IndexOf("<UsageEntry", pos, StringComparison.Ordinal);
                    if (us < 0 || (ruEnd >= 0 && us > ruEnd)) break;
                    int ue = xml.IndexOf("/>", us, StringComparison.Ordinal);
                    if (ue < 0) break;
                    string et = ExtractXmlAttr(xml, us, ue, "EntryType");
                    string ac = ExtractXmlAttr(xml, us, ue, "Ac");
                    DateTime curT; double curCap;
                    bool okT = DateTime.TryParse(ExtractXmlAttr(xml, us, ue, "Timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out curT);
                    bool okC = double.TryParse(ExtractXmlAttr(xml, us, ue, "ChargeCapacity"), NumberStyles.Float, CultureInfo.InvariantCulture, out curCap);
                    if (hasPrev && okT && okC && prevAc == "0" && (prevEt == "ConnectedStandby" || prevEt == "Suspend"))
                    {
                        double sec = (curT - prevT).TotalSeconds;
                        double loss = Math.Max(0, prevCap - curCap);
                        if (sec >= 300 && sec <= 86400 * 3)
                        {
                            if (prevEt == "ConnectedStandby") { s0Sec += sec; s0Mwh += loss; }
                            else { hibSec += sec; hibMwh += loss; }
                        }
                    }
                    hasPrev = okT && okC; prevT = curT; prevCap = curCap; prevEt = et; prevAc = ac;
                    pos = ue + 2;
                }
                var parts = new List<string>();
                if (s0Sec >= 300) parts.Add(string.Format("S0ix: -{0:N1}W ({1:N1}Wh / {2:N1}h)", (s0Mwh / 1000.0) / (s0Sec / 3600.0), s0Mwh / 1000.0, s0Sec / 3600.0));
                if (hibSec >= 300) parts.Add(string.Format("Hib: -{0:N1}W ({1:N1}Wh / {2:N1}h)", (hibMwh / 1000.0) / (hibSec / 3600.0), hibMwh / 1000.0, hibSec / 3600.0));
                HardwareProbe.BattHealth.SleepDrainSummary = parts.Count > 0 ? string.Join(" · ", parts.ToArray()) : "No recent DC standby/hibernate sessions in powercfg";
                return HardwareProbe.BattHealth.HistoryBars.Count > 0;
            }
            catch { return false; }
        }

        static string ExtractXmlTag(string xml, int start, int end, string tag)
        {
            string open = "<" + tag + ">", close = "</" + tag + ">";
            int s = xml.IndexOf(open, start, end - start, StringComparison.Ordinal);
            if (s < 0) return "";
            s += open.Length;
            int e = xml.IndexOf(close, s, end - s, StringComparison.Ordinal);
            return e > s ? xml.Substring(s, e - s).Trim() : "";
        }

        static string ExtractXmlAttr(string xml, int start, int end, string attr)
        {
            string pat = attr + "=\"";
            int s = xml.IndexOf(pat, start, end - start, StringComparison.Ordinal);
            if (s < 0) return "";
            s += pat.Length;
            int e = xml.IndexOf('"', s, end - s);
            return e > s ? xml.Substring(s, e - s) : "";
        }

        public static void Ingest(TelemetrySnapshot s)
        {
            if (s == null) return;
            EnsureInitialized();

            double pkg = double.IsNaN(s.CpuPkgW) ? 0 : s.CpuPkgW;
            double apu = s.ApuAsicW > 0 ? s.ApuAsicW : pkg;
            double rtx = (s.RtxDState == "D0" && !double.IsNaN(s.RtxPowerW)) ? s.RtxPowerW : 0;
            double batt = s.AcOnLine ? Math.Max(0, apu + rtx) : Math.Abs(s.BattWatts);
            if (!s.AcOnLine && s.Discharging && batt > 0.2) s.AvgBattWatts = batt;

            var pt = new PowerSamplePoint
            {
                Utc = s.TimestampUtc,
                BatteryW = (float)batt, CpuPkgW = (float)pkg, ApuAsicW = (float)apu, RtxW = (float)rtx,
                CpuTempC = (short)s.CpuTempC, IGpuTempC = (short)s.IGpuTempC, SocTempC = (short)s.SocTempC, NvmeTempC = (short)s.NvmeTempC,
                C3Pct = (float)(double.IsNaN(s.C3Pct) ? -1.0 : s.C3Pct), BattPct = (float)s.BattPct, VoltageMv = (ushort)Math.Min(65535u, s.VoltageMv), AcOn = s.AcOnLine,
                ProfileTag = string.Intern(s.ProfileTag)
            };
            History.Add(pt);
            if (History.Count > MaxHistorySamples) History.RemoveAt(0);

            if (!s.AcOnLine && s.Discharging && batt >= 1.5 && batt <= 140.0)
            {
                ProfileBucket b;
                if (!Profiles.TryGetValue(s.ProfileTag, out b)) { b = new ProfileBucket { Name = s.ProfileTag }; Profiles[s.ProfileTag] = b; }
                b.Samples++; b.SumBattW += batt;
                if (batt < b.MinW) b.MinW = batt;
                if (batt > b.MaxW) b.MaxW = batt;
            }

            TrackGpuWakeups(s);
            AnalyzeThermals(s);
            var ws1m = ComputeWindowStats(60, s.RemMWh, s.FullMWh, s.AcOnLine);
            AnalyzeCalibrationAndRegression(s, ws1m);
            if (!s.IsLightweightTraySample) UpdateAttribution(s, ws1m);

            if (++_saveCounter >= (s.IsLightweightTraySample ? 1 : 5)) { _saveCounter = 0; AppendNewCsvRows(); }
        }

        static void TrackGpuWakeups(TelemetrySnapshot s)
        {
            if (!s.RtxPresent) return;
            bool nowCold = (s.RtxDState == "D3" && s.RootPortDState == "D3" && s.NvHdaDState == "D3");
            bool nowD0 = (s.RtxDState == "D0");

            var activeNames = new List<string>();
            for (int i = 0; i < Math.Min(4, s.TopProcs.Count); i++)
                if (s.TopProcs[i].LiveCpuPct >= 0.4) activeNames.Add(s.TopProcs[i].Name);

            if (_openWake != null && nowCold)
            {
                _openWake.EndUtc = s.TimestampUtc;
                int dur = _openWake.DurationSec;
                TotalWakeSeconds += dur;
                RecordOffenders(_openWake, dur);
                _openWake = null;
            }
            else if (_openWake != null)
            {
                if (!double.IsNaN(s.RtxPowerW) && s.RtxPowerW > _openWake.PeakRtxW) _openWake.PeakRtxW = s.RtxPowerW;
                if (nowD0 && !string.IsNullOrEmpty(s.RtxHolders) && _openWake.Culprits.Contains("Inspecting"))
                    _openWake.Culprits = s.RtxHolders;
            }

            if (_openWake == null && !nowCold)
            {
                string kind = nowD0 ? "D3->D0 GPU Wake" : ("D3hot (" + s.RootPortDState + "/HDA:" + s.NvHdaDState + ")");
                if (nowD0) TotalD0Wakes++; else TotalD3HotWakes++;
                string culprits = nowD0 ? (string.IsNullOrEmpty(s.RtxHolders) ? "Inspecting..." : s.RtxHolders)
                                        : (s.NvHdaDState == "D0" ? "NV HD Audio / audiodg" : "PCIe RootPort");
                _openWake = new GpuWakeEvent
                {
                    StartUtc = s.TimestampUtc, Kind = kind,
                    PeakRtxW = double.IsNaN(s.RtxPowerW) ? 0 : s.RtxPowerW,
                    Culprits = culprits,
                    PreWakeTop = string.IsNullOrEmpty(_preWakeProcs) ? "Idle" : _preWakeProcs
                };
                WakeEvents.Insert(0, _openWake);
                if (WakeEvents.Count > 60) WakeEvents.RemoveAt(WakeEvents.Count - 1);
            }

            if (nowCold && activeNames.Count > 0) _preWakeProcs = string.Join(", ", activeNames);
            _prevRtxState = s.RtxDState;
            _prevCold = nowCold;
        }

        static void RecordOffenders(GpuWakeEvent ev, int dur)
        {
            string key = string.IsNullOrEmpty(ev.Culprits) || ev.Culprits.Contains("Idle") ? ev.PreWakeTop : ev.Culprits;
            if (string.IsNullOrEmpty(key)) key = "Background Process";
            int cut = key.IndexOf(','); if (cut > 0) key = key.Substring(0, cut).Trim();
            OffenderSummary o;
            if (!Offenders.TryGetValue(key, out o)) { o = new OffenderSummary { AppName = key }; Offenders[key] = o; }
            o.WakeCount++; o.TotalSec += dur; o.LastUtc = ev.StartUtc;
        }

        static void AnalyzeThermals(TelemetrySnapshot s)
        {
            Thermal.CpuHeadroomC = s.CpuTempC > 0 ? Math.Max(0, 95 - s.CpuTempC) : -1;
            Thermal.NvmeHeadroomC = s.NvmeTempC > 0 ? Math.Max(0, 84 - s.NvmeTempC) : -1;

            var oldPts = SliceWindow(60);
            if (oldPts.Count >= 4)
            {
                var first = oldPts[0];
                double mins = Math.Max(0.15, (s.TimestampUtc - first.Utc).TotalMinutes);
                if (s.CpuTempC > 0 && first.CpuTempC > 0) Thermal.CpuRatePerMin = (s.CpuTempC - first.CpuTempC) / mins;
                if (s.IGpuTempC > 0 && first.IGpuTempC > 0) Thermal.IGpuRatePerMin = (s.IGpuTempC - first.IGpuTempC) / mins;
                if (s.NvmeTempC > 0 && first.NvmeTempC > 0) Thermal.NvmeRatePerMin = (s.NvmeTempC - first.NvmeTempC) / mins;
            }

            if (!s.IsLightweightTraySample)
            {
                Thermal.ThrottlingDetected = (s.CpuTempC >= 88 && s.CpuUtilPct >= 25 && s.CpuPctMaxFreq > 0 && s.CpuPctMaxFreq < 82);
                Thermal.UnexpectedRiseAlert = (s.CpuUtilPct < 12 && Thermal.CpuRatePerMin >= 4.0 && s.CpuTempC >= 52) || (s.NvmeTempC >= 72);

                int peakFan = Math.Max(s.CpuFanRpm, s.GpuFanRpm);
                Thermal.FanCurveState = !s.IsAdmin ? "BIOS Locked (Unlock Admin)" :
                                        peakFan == 0 ? "0 RPM Passive Cooling" :
                                        peakFan <= 2400 ? "Whisper Fan Curve (" + peakFan + " RPM)" :
                                        peakFan <= 4200 ? "Active Cooling (" + peakFan + " RPM)" :
                                        "High Airflow (" + peakFan + " RPM)";
            }

            if (Thermal.ThrottlingDetected) Thermal.Summary = "THERMAL THROTTLING: Clock suppressed near " + s.CpuTempC + "C!";
            else if (Thermal.UnexpectedRiseAlert) Thermal.Summary = "HEAT ALERT: Rapid temp rise on low CPU or hot NVMe (" + s.NvmeTempC + "C)";
            else Thermal.Summary = "Thermals Nominal · CPU Headroom " + Thermal.CpuHeadroomC + "C · NVMe Headroom " + Thermal.NvmeHeadroomC + "C";
        }

        static void AnalyzeCalibrationAndRegression(TelemetrySnapshot s, WindowStats ws1m)
        {
            if (!s.AcOnLine && s.Discharging && s.BattPct >= 99.0)
            {
                if (_topClampStartUtc == DateTime.MinValue) { _topClampStartUtc = s.TimestampUtc; _topClampBurnedMWh = 0; }
                double dtH = _lastIngestUtc != DateTime.MinValue ? Math.Min(0.02, (s.TimestampUtc - _lastIngestUtc).TotalHours) : 0;
                _topClampBurnedMWh += Math.Abs(s.BattWatts) * 1000.0 * dtH;
                TopBufferClampActive = _topClampBurnedMWh >= 150 || (s.TimestampUtc - _topClampStartUtc).TotalSeconds >= 20;
                double estRemPct = s.FullMWh > 0 ? Math.Max(0, 100.0 * (s.RemMWh - _topClampBurnedMWh) / s.FullMWh) : s.BattPct;
                TopBufferNote = string.Format("EC 100% Clamp Active: Est true ~{0:N1}% (-{1:N0}mWh while EC froze 100%)", estRemPct, _topClampBurnedMWh);
            }
            else
            {
                if (TopBufferClampActive && s.BattPct < 99.0 && !s.AcOnLine)
                {
                    HardwareProbe.BattHealth.CalibrationLog.Insert(0, string.Format("{0:HH:mm:ss} | EC UNCLAMPED -> {1:N1}% (est {2:N0}mWh top buffer)",
                        s.TimestampUtc.ToLocalTime(), s.BattPct, _topClampBurnedMWh));
                }
                _topClampStartUtc = DateTime.MinValue; _topClampBurnedMWh = 0; TopBufferClampActive = false; TopBufferNote = "";
            }
            _lastIngestUtc = s.TimestampUtc;

            uint roundedPct = (uint)Math.Round(s.BattPct);
            if (_lastCalibPct == 999 || roundedPct != _lastCalibPct || (Math.Abs((long)s.RemMWh - (long)_lastCalibRem) >= 500))
            {
                _lastCalibPct = roundedPct; _lastCalibRem = s.RemMWh;
                string entry = string.Format("{0:HH:mm:ss} | {1} | {2:N1}% ({3}/{4} mWh) | {5} mV | {6:+0.0;-0.0;0.0} W",
                    s.TimestampUtc.ToLocalTime(), s.AcOnLine ? "AC" : "DC", s.BattPct, s.RemMWh, s.FullMWh, s.VoltageMv, s.BattWatts);
                HardwareProbe.BattHealth.CalibrationLog.Insert(0, entry);
                if (HardwareProbe.BattHealth.CalibrationLog.Count > 25) HardwareProbe.BattHealth.CalibrationLog.RemoveAt(HardwareProbe.BattHealth.CalibrationLog.Count - 1);
            }

            if (s.IsLightweightTraySample) return;
            if (s.AcOnLine) { _regHighTicks = 0; RegressionActive = false; RegressionMessage = "On AC Power · Clean Idle Baseline = " + CleanIdleBaselineW.ToString("N2") + " W"; return; }
            bool idleLike = (s.CpuUtilPct < 8.5 && s.RtxDState == "D3" && s.DiskReadMBs < 1.0);
            if (idleLike && ws1m.Count >= 5 && ws1m.AvgW > CleanIdleBaselineW + 3.2)
            {
                _regHighTicks++;
                if (_regHighTicks >= 4)
                {
                    RegressionActive = true;
                    string top = Attributions.Count > 0 ? Attributions[0].AppGroup : "background activity";
                    RegressionMessage = string.Format("REGRESSION: Idle {0:N1}W vs {1:N1}W base (+{2:N1}W · {3})", ws1m.AvgW, CleanIdleBaselineW, ws1m.AvgW - CleanIdleBaselineW, top);
                }
            }
            else
            {
                _regHighTicks = Math.Max(0, _regHighTicks - 1);
                if (_regHighTicks == 0) { RegressionActive = false; RegressionMessage = "Baseline Healthy"; }
            }
        }

        public static List<PowerSamplePoint> SliceWindow(int seconds)
        {
            var res = new List<PowerSamplePoint>();
            DateTime cut = DateTime.UtcNow.AddSeconds(-seconds);
            for (int i = 0; i < History.Count; i++) if (History[i].Utc >= cut) res.Add(History[i]);
            return res;
        }

        public static WindowStats ComputeWindowStats(int seconds, uint remMWh, uint fullMWh, bool acOn)
        {
            var pts = SliceWindow(seconds);
            var st = new WindowStats { Count = pts.Count };
            if (pts.Count == 0) return st;
            double sum = 0, min = 999, max = 0, sCpu = 0, sApu = 0, sC3 = 0;
            int c3Count = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                sum += p.BatteryW;
                if (p.BatteryW < min) min = p.BatteryW;
                if (p.BatteryW > max) max = p.BatteryW;
                sCpu += p.CpuPkgW; sApu += p.ApuAsicW;
                if (p.C3Pct >= 0) { sC3 += p.C3Pct; c3Count++; }
            }
            st.AvgW = sum / pts.Count; st.MinW = min; st.MaxW = max;
            st.AvgCpuPkgW = sCpu / pts.Count; st.AvgApuW = sApu / pts.Count; st.AvgC3Pct = c3Count > 0 ? (sC3 / c3Count) : 0;
            if (!acOn && st.AvgW > 0.5 && fullMWh > 0)
            {
                st.BurnPctHr = Math.Min(100, (st.AvgW * 1000.0 / fullMWh) * 100.0);
                double hrs = (remMWh / 1000.0) / st.AvgW;
                int h = (int)hrs; int m = Math.Max(0, (int)Math.Round((hrs - h) * 60));
                st.RollingEta = string.Format("{0}h {1:00}m", h, m);
            }
            else if (acOn) st.RollingEta = "AC Wall";
            return st;
        }

        public static void AppendNewCsvRows()
        {
            try
            {
                if (!File.Exists(HistCsvPath) || History.Count >= MaxHistorySamples || _csvAppendedCount > History.Count)
                {
                    FlushCsvTail();
                    return;
                }
                if (_csvAppendedCount >= History.Count) return;
                var sb = new StringBuilder();
                for (int i = _csvAppendedCount; i < History.Count; i++)
                {
                    var p = History[i];
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1:F2},{2:F2},{3:F1},{4:F1},{5},{6},{7},{8},{9:F1},{10:F1},{11},{12},{13}\n",
                        p.Utc.Ticks, p.BatteryW, p.CpuPkgW, p.ApuAsicW, p.RtxW, p.CpuTempC, p.IGpuTempC, p.SocTempC, p.NvmeTempC,
                        p.C3Pct, p.BattPct, p.VoltageMv, p.AcOn, p.ProfileTag.Replace(",", " "));
                }
                File.AppendAllText(HistCsvPath, sb.ToString());
                _csvAppendedCount = History.Count;
            }
            catch { }
        }

        public static void FlushCsvTail()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                int start = Math.Max(0, History.Count - MaxHistorySamples);
                var sb = new StringBuilder();
                for (int i = start; i < History.Count; i++)
                {
                    var p = History[i];
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1:F2},{2:F2},{3:F1},{4:F1},{5},{6},{7},{8},{9:F1},{10:F1},{11},{12},{13}\n",
                        p.Utc.Ticks, p.BatteryW, p.CpuPkgW, p.ApuAsicW, p.RtxW, p.CpuTempC, p.IGpuTempC, p.SocTempC, p.NvmeTempC,
                        p.C3Pct, p.BattPct, p.VoltageMv, p.AcOn, p.ProfileTag.Replace(",", " "));
                }
                File.WriteAllText(HistCsvPath, sb.ToString());
                _csvAppendedCount = History.Count;
            }
            catch { }
        }

        static string ClassifyAppGroup(string procName)
        {
            string n = (procName ?? "").ToLowerInvariant();
            if (n == "brave" || n == "chrome" || n == "msedge" || n == "firefox" || n == "opera" || n == "vivaldi") return "Browsers";
            if (n == "svchost" || n == "dwm" || n == "explorer" || n == "searchhost" || n == "msmpeng" ||
                n == "system" || n == "idle" || n == "textinputhost" || n == "startmenuexperiencehost" ||
                n == "shellhost" || n == "audiodg" || n == "omencommandcenterbackground" || n == "omendeck")
                return "Windows BG";
            if (n.Contains("code") || n.Contains("studio") || n.Contains("steam") || n.Contains("discord")) return "Dev / Games";
            return "User Apps";
        }

        static void UpdateAttribution(TelemetrySnapshot s, WindowStats ws1m)
        {
            var groups = new Dictionary<string, AttributionItem>();
            groups["Windows BG"] = new AttributionItem { AppGroup = "Windows BG", Tier = "Low", Evidence = "Idle / Not active" };

            for (int i = 0; i < s.TopProcs.Count; i++)
            {
                var p = s.TopProcs[i];
                string grp = ClassifyAppGroup(p.Name);
                AttributionItem item;
                if (!groups.TryGetValue(grp, out item)) { item = new AttributionItem { AppGroup = grp }; groups[grp] = item; }
                item.CpuPctSum += p.LiveCpuPct;
                item.RamMbSum += p.RamMb;
                item.IoMBsSum += p.IoMBs;
                if (p.HoldsRtx) item.CausedGpuWake = true;
            }

            double battW = s.AcOnLine ? (s.ApuAsicW > 0 ? s.ApuAsicW : 0) : Math.Abs(s.BattWatts);
            bool elevatedDrain = !s.AcOnLine && battW > (CleanIdleBaselineW + 2.5);
            bool gpuNotCold = s.RtxPresent && (s.RtxDState != "D3" || s.RootPortDState != "D3" || s.NvHdaDState != "D3");

            var ranked = new List<AttributionItem>();
            foreach (var kv in groups)
            {
                var g = kv.Value;
                if (g.RamMbSum <= 0 && g.CpuPctSum <= 0 && !_attrEwma.ContainsKey(g.AppGroup)) continue;
                double raw = g.CpuPctSum * 14.0 + g.IoMBsSum * 5.0 + (g.RamMbSum / 260.0) + (g.CausedGpuWake ? 40.0 : 0.0);
                if (elevatedDrain && g.CpuPctSum >= 0.3) { raw += 12.0; g.CoOccurredWithDrainSpike = true; }
                double prev = _attrEwma.ContainsKey(g.AppGroup) ? _attrEwma[g.AppGroup] : raw;
                double ewma = prev * 0.65 + raw * 0.35;
                _attrEwma[g.AppGroup] = ewma;

                g.Tier = (g.CausedGpuWake || ewma >= 18.0 || g.CpuPctSum >= 2.2) ? "High"
                       : (ewma >= 5.0 || g.CpuPctSum >= 0.4 || g.RamMbSum >= 280) ? "Medium" : "Low";
                g.Evidence = g.CausedGpuWake
                    ? string.Format("Active dGPU hold · {0:N1}% CPU · {1:N0} MB", g.CpuPctSum, g.RamMbSum)
                    : string.Format("{0:N1}% CPU · {1:N0} MB · {2:N1} IO/s", g.CpuPctSum, g.RamMbSum, g.IoMBsSum);
                ranked.Add(g);
            }

            ranked.Sort((a, b) =>
            {
                double sa = _attrEwma.ContainsKey(a.AppGroup) ? _attrEwma[a.AppGroup] : 0;
                double sb = _attrEwma.ContainsKey(b.AppGroup) ? _attrEwma[b.AppGroup] : 0;
                return sb.CompareTo(sa);
            });
            Attributions.Clear();
            Attributions.AddRange(ranked);

            if (ranked.Count > 0)
            {
                string c3Str = double.IsNaN(s.C3Pct) ? "--" : ((int)Math.Round(s.C3Pct) + "%");
                string gpuState = !s.RtxPresent ? "UMA" : (gpuNotCold ? (s.RtxDState + "/" + s.RootPortDState) : "3-Bus D3");
                CorrelationNote = string.Format("{0:HH:mm:ss} {1} ({2:N1}% CPU) -> C3 {3} -> GPU {4} -> {5} {6:N1}W",
                    DateTime.Now, ranked[0].AppGroup, ranked[0].CpuPctSum, c3Str, gpuState, s.AcOnLine ? "Si" : "Batt", battW);
            }
        }
        public static string ExportCsvToDesktop()
        {
            FlushCsvTail();
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string dst = Path.Combine(desktop, "OmenDeck_Power_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                var sb = new StringBuilder();
                sb.AppendLine("UtcTimestamp,BatteryW,CpuPkgW,ApuSiliconW,dGpuW,CpuTempC,IGpuTempC,SocTempC,NvmeTempC,C3Pct,BattPct,VoltageMv,AcOnline,Profile");
                for (int i = 0; i < History.Count; i++)
                {
                    var p = History[i];
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1:F2},{2:F2},{3:F1},{4:F1},{5},{6},{7},{8},{9:F1},{10:F1},{11},{12},{13}\r\n",
                        p.Utc.ToString("o"), p.BatteryW, p.CpuPkgW, p.ApuAsicW, p.RtxW, p.CpuTempC, p.IGpuTempC, p.SocTempC, p.NvmeTempC,
                        p.C3Pct, p.BattPct, p.VoltageMv, p.AcOn, p.ProfileTag.Replace(",", " "));
                }
                File.WriteAllText(dst, sb.ToString());
                return dst;
            }
            catch (Exception ex) { return "CSV export failed: " + ex.Message; }
        }

        public static string CorrelationNote = "Correlating activity -> CPU idle -> GPU state -> Battery W...";
    }
}
