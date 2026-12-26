using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace OmenDeck
{
    // ==================== TAB 2: POWER ANALYTICS & A/B COMPARATOR ====================
    sealed class PowerAnalyticsView : Panel
    {
        public TelemetrySnapshot Snap;
        public int WindowSeconds = 900; // default 15m
        public event Action<string> StatusMsg;
        public event Action<int> WindowChanged;

        ObsidianCard _cardChart, _cardProfiles, _cardAb, _cardAttr;
        SegmentedBar _segWin;
        PillButton _btnPinA, _btnResetA, _btnSaveClean, _btnExportCsv;
        static readonly Font _fBig = Theme.FBig;
        static readonly Font _fSub = Theme.FLine;
        static readonly Font _fMono = Theme.FMono;
        static readonly Font _fMicro = Theme.FStripLbl;
        static readonly Font _fKpi = Theme.FStripVal;
        static readonly Font _fDisc = Theme.FStripSmall;

        public PowerAnalyticsView()
        {
            BackColor = Theme.Canvas;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));

            _cardChart = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Power Analytics Engine · Live History (1m / 15m / 1h)", Accent = Theme.Amber, Margin = new Padding(0, 0, 0, 8) };
            _segWin = new SegmentedBar
            {
                Labels = new[] { "1m Window", "15m Window", "1h Window" },
                Colors = new[] { Theme.Cyan, Theme.Amber, Theme.Mint },
                SelectedIndex = 1,
                Size = new Size(Theme.S(280), Theme.S(26))
            };
            _segWin.SegmentClicked += idx =>
            {
                SetWindowSeconds(idx == 0 ? 60 : idx == 1 ? 900 : 3600);
                if (WindowChanged != null) WindowChanged(WindowSeconds);
            };
            _cardChart.Controls.Add(_segWin);
            _cardChart.Resize += (s, e) => { _segWin.Location = new Point(_cardChart.Width - _segWin.Width - 14, 7); };
            _cardChart.Paint += PaintPowerChart;

            var bot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Canvas };
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.4f));
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));

            _cardProfiles = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Profiles & Regression", Accent = Theme.Cyan, Margin = new Padding(0, 0, 7, 0) };
            _btnSaveClean = new PillButton { Text = "Set Base", Accent = Theme.Mint, Size = new Size(78, 24) };
            _btnSaveClean.Click += (s, e) =>
            {
                if (Snap != null && !Snap.AcOnLine)
                {
                    var ws = OmenDeckAnalytics.ComputeWindowStats(60, Snap.RemMWh, Snap.FullMWh, Snap.AcOnLine);
                    double val = ws.AvgW > 2.0 ? ws.AvgW : Math.Abs(Snap.BattWatts);
                    bool saved = OmenDeckAnalytics.SetCleanIdleBaseline(val);
                    _cardProfiles.Invalidate();
                    if (StatusMsg != null) StatusMsg(saved
                        ? string.Format("Saved clean idle baseline: {0:N2} W.", val)
                        : string.Format("Ignored {0:N2} W: Clean Idle Baseline requires 2.0 - 45.0 W.", val));
                }
                else if (StatusMsg != null) StatusMsg("Unplug AC first. Clean Idle Baseline only tracks battery discharge.");
            };
            _btnExportCsv = new PillButton { Text = "CSV", Accent = Theme.Cyan, Size = new Size(52, 24) };
            _btnExportCsv.Click += (s, e) => { string p = OmenDeckAnalytics.ExportCsvToDesktop(); if (StatusMsg != null) StatusMsg("Exported CSV -> " + p); };
            _cardProfiles.Controls.AddRange(new Control[] { _btnSaveClean, _btnExportCsv });
            _cardProfiles.Resize += (s, e) =>
            {
                _btnExportCsv.Location = new Point(_cardProfiles.Width - _btnExportCsv.Width - 10, 8);
                _btnSaveClean.Location = new Point(_btnExportCsv.Left - _btnSaveClean.Width - 6, 8);
            };
            _cardProfiles.Paint += PaintProfilesCard;

            _cardAb = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "A/B Comparison Mode", Accent = Theme.Violet, Margin = new Padding(0, 0, 7, 0) };
            _btnPinA = new PillButton { Text = "Pin A", Accent = Theme.Violet, Size = new Size(68, 24) };
            _btnPinA.Click += (s, e) => { if (Snap != null) { OmenDeckAnalytics.PinBaselineA(Snap); _cardAb.Invalidate(); if (StatusMsg != null) StatusMsg("Pinned A/B Baseline A -> adjust setting and compare live wattage."); } };
            _btnResetA = new PillButton { Text = "Clear", Accent = Theme.TextSub, Size = new Size(56, 24) };
            _btnResetA.Click += (s, e) => { OmenDeckAnalytics.BaselineA = null; _cardAb.Invalidate(); if (StatusMsg != null) StatusMsg("Cleared A/B comparison baseline."); };
            _cardAb.Controls.AddRange(new Control[] { _btnPinA, _btnResetA });
            _cardAb.Resize += (s, e) =>
            {
                _btnResetA.Location = new Point(_cardAb.Width - _btnResetA.Width - 10, 8);
                _btnPinA.Location = new Point(_btnResetA.Left - _btnPinA.Width - 6, 8);
            };
            _cardAb.Paint += PaintAbCard;

            _cardAttr = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Power Attribution (Estimated)", Accent = Theme.Mint, Margin = Padding.Empty };
            _cardAttr.Paint += PaintAttributionCard;

            bot.Controls.Add(_cardProfiles, 0, 0);
            bot.Controls.Add(_cardAb, 1, 0);
            bot.Controls.Add(_cardAttr, 2, 0);
            root.Controls.Add(_cardChart, 0, 0);
            root.Controls.Add(bot, 0, 1);
            Controls.Add(root);
        }

        public void SetWindowSeconds(int sec)
        {
            WindowSeconds = (sec <= 60) ? 60 : (sec >= 3600 ? 3600 : 900);
            if (_segWin != null)
            {
                _segWin.SelectedIndex = WindowSeconds == 60 ? 0 : (WindowSeconds == 3600 ? 2 : 1);
                _segWin.Invalidate();
            }
            if (_cardChart != null) _cardChart.Invalidate();
        }

        public void UpdateData(TelemetrySnapshot s)
        {
            Snap = s;
            _cardChart.Invalidate();
            _cardProfiles.Invalidate();
            _cardAb.Invalidate();
            _cardAttr.Invalidate();
        }

        void PaintPowerChart(object sender, PaintEventArgs e)
        {
            if (_cardChart.Width < 120 || _cardChart.Height < 120) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap;
            if (s == null) return;

            var ws = OmenDeckAnalytics.ComputeWindowStats(WindowSeconds, s.RemMWh, s.FullMWh, s.AcOnLine);
            var pts = OmenDeckAnalytics.SliceWindow(WindowSeconds);

            int ky = Theme.S(42), kw = (_cardChart.Width - Theme.S(60)) / 5;
            DrawMiniKpi(g, Theme.S(16), ky, kw, "WINDOW AVG", string.Format("{0:N2} W", ws.AvgW), Theme.Amber);
            DrawMiniKpi(g, Theme.S(16) + kw + Theme.S(7), ky, kw, "MIN / MAX", string.Format("{0:N1} / {1:N1} W", ws.MinW, ws.MaxW), Theme.Cyan);
            DrawMiniKpi(g, Theme.S(16) + (kw + Theme.S(7)) * 2, ky, kw, "ROLLING ETA", ws.RollingEta, Theme.Mint);
            string splitHdr = s.IsAmdApu ? "CPU PKG vs APU" : (s.IsIntelCpu && !s.RtxPresent && !double.IsNaN(s.IntelIGpuW)) ? "CPU PKG vs iGPU" : "CPU PKG vs dGPU";
            string splitVal = s.IsAmdApu ? string.Format("{0:N2}W / {1:N1}W", ws.AvgCpuPkgW, ws.AvgApuW)
                            : (s.IsIntelCpu && !s.RtxPresent && !double.IsNaN(s.IntelIGpuW)) ? string.Format("{0:N2}W / {1:N1}W", ws.AvgCpuPkgW, s.IntelIGpuW)
                            : string.Format("{0:N2}W / {1:N1}W", ws.AvgCpuPkgW, (!double.IsNaN(s.RtxPowerW) ? s.RtxPowerW : 0));
            DrawMiniKpi(g, Theme.S(16) + (kw + Theme.S(7)) * 3, ky, kw, splitHdr, splitVal, Theme.Violet);
            DrawMiniKpi(g, Theme.S(16) + (kw + Theme.S(7)) * 4, ky, kw, "BURN · C3 AVG", string.Format("{0:N1}%/h · {1:N0}% C3", ws.BurnPctHr, ws.AvgC3Pct), Theme.Text);

            var plot = new Rectangle(Theme.S(50), Theme.S(94), _cardChart.Width - Theme.S(66), _cardChart.Height - Theme.S(140));
            if (plot.Width < 100 || plot.Height < 60) return;

            using (var gp = Theme.RoundRect(plot, 8))
            using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);

            double maxV = 25.0;
            for (int i = 0; i < pts.Count; i++)
            {
                if (pts[i].BatteryW > maxV) maxV = pts[i].BatteryW;
                if (pts[i].ApuAsicW > maxV) maxV = pts[i].ApuAsicW;
            }
            maxV = Math.Ceiling(maxV * 1.15);

            DateTime nowUtc = DateTime.UtcNow;
            DateTime startUtc = nowUtc.AddSeconds(-WindowSeconds);

            using (var pGrid = new Pen(Color.FromArgb(46, 36, 24), 1f) { DashStyle = DashStyle.Dot })
            using (var bLbl = new SolidBrush(Theme.TextMuted))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            using (var sfX = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
            {
                for (int k = 0; k <= 4; k++)
                {
                    int gy = plot.Bottom - (int)Math.Round(plot.Height * (k / 4.0));
                    g.DrawLine(pGrid, plot.Left, gy, plot.Right, gy);
                    g.DrawString(string.Format("{0:N0}W", maxV * k / 4.0), _fSub, bLbl, new RectangleF(4, gy - 8, 42, 16), sf);
                }

                // True fixed time-axis ticks (-60m..NOW / -15m..NOW / -60s..NOW)
                int xTicks = WindowSeconds == 900 ? 3 : 4;
                for (int k = 0; k <= xTicks; k++)
                {
                    float frac = (float)k / xTicks;
                    int gx = plot.Left + (int)Math.Round(plot.Width * frac);
                    if (k > 0 && k < xTicks) g.DrawLine(pGrid, gx, plot.Top, gx, plot.Bottom);
                    int agoSec = (int)Math.Round(WindowSeconds * (1.0 - frac));
                    string tLbl = agoSec == 0 ? "NOW" : (WindowSeconds <= 60 ? ("-" + agoSec + "s") : ("-" + (int)Math.Round(agoSec / 60.0) + "m"));
                    sfX.Alignment = k == 0 ? StringAlignment.Near : (k == xTicks ? StringAlignment.Far : StringAlignment.Center);
                    g.DrawString(tLbl, _fMicro, bLbl, new RectangleF(gx - (k == 0 ? 0 : k == xTicks ? 42 : 24), plot.Bottom + 3, k == 0 || k == xTicks ? 42 : 48, 14), sfX);
                }
            }

            if (pts.Count >= 2)
            {
                using (var gpClip = Theme.RoundRect(plot, 8))
                {
                    g.SetClip(gpClip);
                    DrawTimeSeries(g, plot, pts, p => p.BatteryW, startUtc, WindowSeconds, maxV, Theme.Amber, true);
                    DrawTimeSeries(g, plot, pts, p => p.ApuAsicW, startUtc, WindowSeconds, maxV, Theme.Cyan, false);
                    DrawTimeSeries(g, plot, pts, p => p.CpuPkgW, startUtc, WindowSeconds, maxV, Theme.Violet, false);

                    int baseY = plot.Bottom - (int)Math.Round(Math.Min(1.0, OmenDeckAnalytics.CleanIdleBaselineW / maxV) * (plot.Height - 6));
                    using (var pBase = new Pen(Color.FromArgb(140, Theme.Mint), 1.1f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(pBase, plot.Left, baseY, plot.Right, baseY);
                    g.ResetClip();
                }
            }

            string spanLbl = "";
            if (pts.Count >= 2)
            {
                double gapLim = WindowSeconds <= 60 ? 12.0 : 24.0;
                double coveredSec = 0;
                for (int i = 1; i < pts.Count; i++)
                {
                    double dt = (pts[i].Utc - pts[i - 1].Utc).TotalSeconds;
                    if (dt > 0 && dt <= gapLim) coveredSec += dt;
                }
                spanLbl = WindowSeconds <= 60
                    ? string.Format(" · {0:N0}s / 60s", Math.Min(60, coveredSec))
                    : string.Format(" · {0:N0}m / {1:N0}m", Math.Min(WindowSeconds / 60.0, coveredSec / 60.0), WindowSeconds / 60.0);
            }
            int ly = _cardChart.Height - 23;
            DrawLegendDot(g, 52, ly, Theme.Amber, "Battery Total W");
            DrawLegendDot(g, 198, ly, Theme.Cyan, s.IsAmdApu ? "APU Silicon (ADL: SoC+iGPU)" : "Total Silicon W");
            DrawLegendDot(g, 420, ly, Theme.Violet, "CPU Core Pkg (Win RAPL)");
            DrawLegendDot(g, 630, ly, Theme.Mint, string.Format("Clean Idle Ref ({0:N2}W)", OmenDeckAnalytics.CleanIdleBaselineW));
            using (var bS = new SolidBrush(Theme.TextMuted))
            using (var sfR = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(string.Format("Samples: {0}{1}", pts.Count, spanLbl), _fSub, bS, new RectangleF(_cardChart.Width - 210, ly - 1, 196, 18), sfR);
        }

        static void DrawTimeSeries(Graphics g, Rectangle plot, List<PowerSamplePoint> pts, Func<PowerSamplePoint, double> valFn, DateTime startUtc, double windowSec, double maxVal, Color color, bool fill)
        {
            if (pts == null || pts.Count < 2 || maxVal <= 0 || windowSec <= 0 || plot.Width < 10 || plot.Height < 10) return;
            double gapBreakSec = windowSec <= 60 ? 12.0 : 24.0;
            var seg = new List<PointF>(pts.Count);
            Action flush = () =>
            {
                if (seg.Count >= 2)
                {
                    if (fill)
                    {
                        var poly = new List<PointF>(seg.Count + 2);
                        poly.Add(new PointF(seg[0].X, plot.Bottom - 1));
                        poly.AddRange(seg);
                        poly.Add(new PointF(seg[seg.Count - 1].X, plot.Bottom - 1));
                        using (var br = new LinearGradientBrush(plot, Color.FromArgb(62, color), Color.FromArgb(4, color), 90f))
                            g.FillPolygon(br, poly.ToArray());
                    }
                    using (var pen = new Pen(color, 1.7f))
                        g.DrawLines(pen, seg.ToArray());
                }
                else if (seg.Count == 1)
                {
                    using (var br = new SolidBrush(color))
                        g.FillEllipse(br, seg[0].X - 2f, seg[0].Y - 2f, 4f, 4f);
                }
                seg.Clear();
            };

            DateTime prevUtc = DateTime.MinValue;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                double v = valFn(p);
                if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) v = 0;
                double frac = (p.Utc - startUtc).TotalSeconds / windowSec;
                if (frac < 0) frac = 0;
                if (frac > 1) frac = 1;
                float x = plot.Left + (float)(frac * (plot.Width - 1));
                float y = plot.Bottom - 2 - (float)(Math.Min(1.0, v / maxVal) * (plot.Height - 6));
                if (prevUtc != DateTime.MinValue && (p.Utc - prevUtc).TotalSeconds > gapBreakSec) flush();
                seg.Add(new PointF(x, y));
                prevUtc = p.Utc;
            }
            flush();
        }

        void DrawMiniKpi(Graphics g, int x, int y, int w, string title, string val, Color col)
        {
            var r = new Rectangle(x, y, w, Theme.S(44));
            using (var gp = Theme.RoundRect(r, 6))
            {
                using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var bd = new Pen(Theme.Border, 1f)) g.DrawPath(bd, gp);
            }
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                using (var bt = new SolidBrush(Theme.TextMuted)) g.DrawString(title, _fMicro, bt, new RectangleF(x + Theme.S(8), y + Theme.S(5), w - Theme.S(14), Theme.S(14)), sf);
                using (var bv = new SolidBrush(col)) g.DrawString(val, _fKpi, bv, new RectangleF(x + Theme.S(8), y + Theme.S(20), w - Theme.S(14), Theme.S(20)), sf);
            }
        }

        void DrawLegendDot(Graphics g, int x, int y, Color c, string text)
        {
            using (var br = new SolidBrush(c)) g.FillEllipse(br, x, y + 3, 8, 8);
            using (var bt = new SolidBrush(Theme.TextSub)) g.DrawString(text, _fSub, bt, x + 12, y);
        }

        void PaintProfilesCard(object sender, PaintEventArgs e)
        {
            if (_cardProfiles.Width < 80 || _cardProfiles.Height < 80) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rAlert = new Rectangle(14, 42, _cardProfiles.Width - 28, 38);
            Color rc = OmenDeckAnalytics.RegressionActive ? Theme.Coral : Theme.Mint;
            using (var gp = Theme.RoundRect(rAlert, 6))
            {
                using (var bg = new SolidBrush(Color.FromArgb(22, rc))) g.FillPath(bg, gp);
                using (var bd = new Pen(Color.FromArgb(120, rc), 1f)) g.DrawPath(bd, gp);
            }
            using (var bt = new SolidBrush(rc))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(OmenDeckAnalytics.RegressionMessage, _fSub, bt, new RectangleF(rAlert.X + 10, rAlert.Y, rAlert.Width - 20, rAlert.Height), sf);

            int y = 92;
            using (var bh = new SolidBrush(Theme.TextMuted)) g.DrawString("MEASURED CONSUMPTION BY PROFILE (DC):", _fMicro, bh, 14, y);
            y += 20;

            var list = new List<ProfileBucket>(OmenDeckAnalytics.Profiles.Values);
            list.Sort((a, b) => a.AvgW.CompareTo(b.AvgW));
            if (list.Count == 0)
            {
                using (var bs = new SolidBrush(Theme.TextSub)) g.DrawString("Collecting battery profile buckets (leave on DC for a few samples)...", _fSub, bs, 14, y);
                return;
            }
            for (int i = 0; i < list.Count && y + 26 < _cardProfiles.Height - 10; i++)
            {
                var p = list[i];
                var rr = new Rectangle(14, y, _cardProfiles.Width - 28, 24);
                using (var gp = Theme.RoundRect(rr, 5)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var bn = new SolidBrush(Theme.Text)) g.DrawString(p.Name, _fSub, bn, rr.X + 8, rr.Y + 4);
                string stat = string.Format("{0:N1}W avg ({1:N1}-{2:N1} · n={3})", p.AvgW, p.MinW, p.MaxW, p.Samples);
                using (var bm = new SolidBrush(p.AvgW <= 10.5 ? Theme.Mint : Theme.Amber))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(stat, _fMono, bm, new RectangleF(rr.X + 122, rr.Y + 5, rr.Width - 130, 16), sf);
                y += 28;
            }
        }

        void PaintAbCard(object sender, PaintEventArgs e)
        {
            if (_cardAb.Width < 80 || _cardAb.Height < 80) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap;
            if (s == null) return;
            var a = OmenDeckAnalytics.BaselineA;
            if (a == null)
            {
                using (var bt = new SolidBrush(Theme.TextSub))
                    g.DrawString("How A/B Benchmarker works:\n\n1. Click 'Pin A' above to snapshot current wattage.\n2. Apply a change (e.g., throttle browsers, drop to 60 Hz, unplug USB).\n3. Watch exact Δ Watts, % saved, and hours gained right here.",
                        _fSub, bt, new RectangleF(16, 48, _cardAb.Width - 32, _cardAb.Height - 60));
                return;
            }

            var cur = OmenDeckAnalytics.ComputeWindowStats(20, s.RemMWh, s.FullMWh, s.AcOnLine);
            double bW = cur.AvgW > 0.1 ? cur.AvgW : Math.Abs(s.BattWatts);
            double diffW = a.BattW - bW;
            double pctSaved = a.BattW > 0.1 ? (diffW / a.BattW) * 100.0 : 0;
            Color dc = diffW >= 0.3 ? Theme.Mint : diffW <= -0.3 ? Theme.Coral : Theme.TextSub;

            int y = 46;
            DrawAbRow(g, 14, y, (_cardAb.Width - 36) / 2, "BEFORE (PINNED A)", string.Format("{0:N2} W", a.BattW), string.Format("{0} · C3 {1:N0}% · CPU {2:N2}W", a.Label, a.C3Pct, a.CpuPkgW), Theme.Amber);
            DrawAbRow(g, 22 + (_cardAb.Width - 36) / 2, y, (_cardAb.Width - 36) / 2, "AFTER (LIVE B)", string.Format("{0:N2} W", bW), string.Format("{0} · C3 {1:N0}% · CPU {2:N2}W", s.ProfileTag, cur.AvgC3Pct, cur.AvgCpuPkgW), Theme.Cyan);

            var rRes = new Rectangle(14, 134, _cardAb.Width - 28, Math.Max(60, _cardAb.Height - 148));
            using (var gp = Theme.RoundRect(rRes, 8))
            {
                using (var bg = new SolidBrush(Color.FromArgb(20, dc))) g.FillPath(bg, gp);
                using (var bd = new Pen(Color.FromArgb(130, dc), 1f)) g.DrawPath(bd, gp);
            }
            string headline = diffW >= 0 ? string.Format("SAVING {0:N2}W ({1:N0}%)", diffW, pctSaved)
                                           : string.Format("INCR +{0:N2}W (+{1:N0}%)", -diffW, -pctSaved);
            using (var bh = new SolidBrush(dc)) g.DrawString(headline, _fBig, bh, rRes.X + 10, rRes.Y + 10);

            double etaA = a.BattW > 0.5 ? (s.FullMWh / 1000.0) / a.BattW : 0;
            double etaB = bW > 0.5 ? (s.FullMWh / 1000.0) / bW : 0;
            string extra = string.Format("Est Life: A={0:N1}h -> B={1:N1}h ({2:+0.0;-0.0;0.0}h)",
                etaA, etaB, etaB - etaA);
            using (var bs = new SolidBrush(Theme.Text)) g.DrawString(extra, _fSub, bs, rRes.X + 10, rRes.Y + 38);
        }

        void PaintAttributionCard(object sender, PaintEventArgs e)
        {
            if (_cardAttr.Width < 80 || _cardAttr.Height < 80) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int y = 38, w = _cardAttr.Width - 24;
            var items = OmenDeckAnalytics.Attributions;
            for (int i = 0; i < items.Count && i < 4 && y + 26 < _cardAttr.Height - 54; i++)
            {
                var it = items[i];
                Color tc = it.Tier == "High" ? Theme.Coral : it.Tier == "Medium" ? Theme.Amber : Theme.Mint;
                var rr = new Rectangle(12, y, w, 24);
                using (var gp = Theme.RoundRect(rr, 5)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var bn = new SolidBrush(Theme.Text)) g.DrawString(it.AppGroup, _fSub, bn, rr.X + 7, rr.Y + 4);
                using (var bt = new SolidBrush(tc))
                using (var sf = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(it.Tier + " · " + it.Evidence, _fMono, bt, new RectangleF(rr.X + 86, rr.Y + 5, Math.Max(60, rr.Width - 94), 15), sf);
                y += 27;
            }

            if (!string.IsNullOrEmpty(OmenDeckAnalytics.CorrelationNote) && y + 30 < _cardAttr.Height - 20)
            {
                using (var bh = new SolidBrush(Theme.TextMuted)) g.DrawString("DETECTED CORRELATION:", _fMicro, bh, 12, y + 2);
                using (var bc = new SolidBrush(Theme.Amber))
                    g.DrawString(OmenDeckAnalytics.CorrelationNote, _fMono, bc, new RectangleF(12, y + 16, w, Math.Max(28, _cardAttr.Height - y - 36)));
            }

            using (var bd = new SolidBrush(Theme.TextMuted))
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString("Correlated estimate only (not a physical per-process watt meter).", _fDisc, bd, new RectangleF(12, _cardAttr.Height - Theme.S(21), w, Theme.S(16)), sf);
        }

        void DrawAbRow(Graphics g, int x, int y, int w, string title, string big, string sub, Color col)
        {
            var r = new Rectangle(x, y, w, 78);
            using (var gp = Theme.RoundRect(r, 7)) { using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp); using (var bd = new Pen(Theme.Border, 1f)) g.DrawPath(bd, gp); }
            using (var bt = new SolidBrush(Theme.TextMuted)) g.DrawString(title, _fMicro, bt, x + 10, y + 7);
            using (var bv = new SolidBrush(col)) g.DrawString(big, _fBig, bv, x + 10, y + 23);
            using (var bs = new SolidBrush(Theme.TextSub)) using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(sub, _fSub, bs, new RectangleF(x + 10, y + 54, w - 20, 18), sf);
        }

    }

    // ==================== TAB 3: GPU WAKEUP & DRIVER ANALYZER ====================
    sealed class WakeupDetectiveView : Panel
    {
        public TelemetrySnapshot Snap;
        public event Action<string> StatusMsg;
        public event Action<string> GpuPinAppRequested;
        ObsidianCard _cardGpuLog, _cardIdleNet, _cardDevices, _cardSleepAudit;
        PillButton _btnClearLog, _btnScanSleep;
        readonly List<Rectangle> _offPinRects = new List<Rectangle>();
        readonly List<string> _offPinNames = new List<string>();
        int _hoverOffPin = -1;
        static readonly Font _fSub = Theme.FLine;
        static readonly Font _fMono = Theme.FMono;
        static readonly Font _fMicro = Theme.FStripLbl;

        public WakeupDetectiveView()
        {
            BackColor = Theme.Canvas;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));

            var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Canvas, Margin = new Padding(0, 0, 0, 8) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));

            _cardGpuLog = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "dGPU & PCIe Root-Port Wakeup Detective", Accent = Theme.Coral, Margin = new Padding(0, 0, 8, 0) };
            _btnClearLog = new PillButton { Text = "Clear", Accent = Theme.TextSub, Size = new Size(64, 24) };
            _btnClearLog.Click += (s, e) => { OmenDeckAnalytics.ClearWakeHistory(); _cardGpuLog.Invalidate(); _cardIdleNet.Invalidate(); if (StatusMsg != null) StatusMsg("Cleared GPU wakeup log and offender counters."); };
            _cardGpuLog.Controls.Add(_btnClearLog);
            _cardGpuLog.Resize += (s, e) => { _btnClearLog.Location = new Point(_cardGpuLog.Width - _btnClearLog.Width - 14, 8); };
            _cardGpuLog.Paint += PaintGpuLog;

            _cardIdleNet = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Idle C-State Analyzer, Repeat Offenders & Wi-Fi", Accent = Theme.Cyan, Margin = Padding.Empty };
            _cardIdleNet.Paint += PaintIdleAndOffenders;
            _cardIdleNet.MouseMove += (s, e) =>
            {
                int hit = -1;
                for (int i = 0; i < _offPinRects.Count; i++) if (_offPinRects[i].Contains(e.Location)) { hit = i; break; }
                if (hit != _hoverOffPin) { _hoverOffPin = hit; _cardIdleNet.Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default; _cardIdleNet.Invalidate(); }
            };
            _cardIdleNet.MouseLeave += (s, e) => { if (_hoverOffPin >= 0) { _hoverOffPin = -1; _cardIdleNet.Cursor = Cursors.Default; _cardIdleNet.Invalidate(); } };
            _cardIdleNet.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                for (int i = 0; i < _offPinRects.Count && i < _offPinNames.Count; i++)
                    if (_offPinRects[i].Contains(e.Location)) { if (GpuPinAppRequested != null) GpuPinAppRequested(_offPinNames[i]); return; }
            };

            var bot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Canvas, Margin = Padding.Empty };
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));

            _cardDevices = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "USB, Audio & PCIe D0 Device Scan (CM_Get_DevNode)", Accent = Theme.Amber, Margin = new Padding(0, 0, 8, 0) };
            _cardDevices.Paint += PaintDevices;

            _cardSleepAudit = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Modern Standby (S0ix) Sleep Blockers & Last Wake", Accent = Theme.Violet, Margin = Padding.Empty };
            _btnScanSleep = new PillButton { Text = "Scan Sleep", Accent = Theme.Violet, Size = new Size(Theme.S(92), Theme.S(24)) };
            _btnScanSleep.Click += (s, e) => TriggerSleepScan(true);
            _cardSleepAudit.Controls.Add(_btnScanSleep);
            _cardSleepAudit.Resize += (s, e) => { _btnScanSleep.Location = new Point(_cardSleepAudit.Width - _btnScanSleep.Width - 12, 8); };
            _cardSleepAudit.Paint += PaintSleepAudit;

            top.Controls.Add(_cardGpuLog, 0, 0);
            top.Controls.Add(_cardIdleNet, 1, 0);
            bot.Controls.Add(_cardDevices, 0, 0);
            bot.Controls.Add(_cardSleepAudit, 1, 0);
            root.Controls.Add(top, 0, 0);
            root.Controls.Add(bot, 0, 1);
            Controls.Add(root);

            TriggerSleepScan(false);
        }

        void TriggerSleepScan(bool userClicked)
        {
            if (SleepAuditStore.Scanning) return;
            _btnScanSleep.Text = "Scanning...";
            _btnScanSleep.Invalidate();
            SleepAuditStore.ScanAsync(() =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (IsDisposed) return;
                        _btnScanSleep.Text = "Scan Sleep";
                        _btnScanSleep.Invalidate();
                        _cardSleepAudit.Invalidate();
                        if (userClicked && StatusMsg != null)
                        {
                            int n; lock (SleepAuditStore.LockObj) n = SleepAuditStore.ActiveRequests.Count;
                            StatusMsg(string.Format("Sleep Audit: {0} active powercfg /requests blocker(s) found.", n));
                        }
                    }));
                }
                catch { }
            });
        }

        public void UpdateData(TelemetrySnapshot s)
        {
            Snap = s;
            if (s != null)
                _cardGpuLog.HeaderText = s.RtxPresent
                    ? (s.GpuShortName + " & PCIe Root-Port Wakeup Detective")
                    : "Integrated GPU Configuration (UMA · No Discrete GPU)";
            _cardGpuLog.Invalidate(); _cardIdleNet.Invalidate(); _cardDevices.Invalidate();
        }

        void PaintGpuLog(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap; if (s == null) return;
            if (!s.RtxPresent)
            {
                using (var bt = new SolidBrush(Theme.Mint))
                    g.DrawString("No discrete NVIDIA/Radeon GPU detected on PCIe. Running cleanly on integrated UMA graphics.", _fSub, bt, 14, 42);
                return;
            }
            string busSummary = s.IsNvidiaGpu
                ? string.Format("GPU ({6}): {0}  |  RootPort: {1}  |  HDA: {2}  |  D0 Wakes: {3} · D3hot Wakes: {4} ({5}s awake)",
                    s.RtxDState, s.RootPortDState, s.NvHdaDState, OmenDeckAnalytics.TotalD0Wakes, OmenDeckAnalytics.TotalD3HotWakes, OmenDeckAnalytics.TotalWakeSeconds, s.GpuShortName)
                : string.Format("GPU ({5}): {0}  |  RootPort: {1}  |  D0 Wakes: {2} · D3hot Wakes: {3} ({4}s awake)",
                    s.RtxDState, s.RootPortDState, OmenDeckAnalytics.TotalD0Wakes, OmenDeckAnalytics.TotalD3HotWakes, OmenDeckAnalytics.TotalWakeSeconds, s.GpuShortName);
            bool cold = s.RtxDState == "D3" && s.RootPortDState == "D3" && s.NvHdaDState == "D3";
            using (var bs = new SolidBrush(cold ? Theme.Mint : Theme.Amber))
                g.DrawString(busSummary, _fSub, bs, 14, 38);

            int y = 62;
            if (OmenDeckAnalytics.WakeEvents.Count == 0)
            {
                using (var bt = new SolidBrush(Theme.TextSub))
                    g.DrawString("Zero " + s.GpuShortName + " D0 wakeups detected in this session.\nGPU, PCIe root port, and HD Audio all report Windows D3 (NVML skipped; D3hot/D3cold subtype not separated by PnP D-state).", _fSub, bt, 14, y + 6);
                return;
            }
            for (int i = 0; i < OmenDeckAnalytics.WakeEvents.Count && y + 34 < _cardGpuLog.Height - 10; i++)
            {
                var ev = OmenDeckAnalytics.WakeEvents[i];
                var rr = new Rectangle(14, y, _cardGpuLog.Width - 28, 32);
                using (var gp = Theme.RoundRect(rr, 5)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                string l1 = string.Format("{0:HH:mm:ss}  |  {1}  |  {2}s  |  Peak {3:N1}W", ev.StartUtc.ToLocalTime(), ev.Kind, ev.DurationSec, ev.PeakRtxW);
                string l2 = string.Format("Culprit: {0}  |  Pre-Wake Top CPU: {1}", ev.Culprits, ev.PreWakeTop);
                using (var b1 = new SolidBrush(ev.Kind.Contains("D0 GPU") ? Theme.Coral : Theme.Amber)) g.DrawString(l1, _fMono, b1, rr.X + 8, rr.Y + 3);
                using (var b2 = new SolidBrush(Theme.TextSub)) using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(l2, _fSub, b2, new RectangleF(rr.X + 8, rr.Y + 17, rr.Width - 16, 15), sf);
                y += 36;
            }
        }

        void PaintIdleAndOffenders(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap; if (s == null) return;

            double c3 = double.IsNaN(s.C3Pct) ? 0 : s.C3Pct;
            double c2 = double.IsNaN(s.C2Pct) ? 0 : s.C2Pct;
            double c1 = double.IsNaN(s.C1Pct) ? 0 : s.C1Pct;
            double act = Math.Max(0, 100.0 - c3 - c2 - c1);

            int rw = _cardIdleNet.Width - 28;
            using (var bt = new SolidBrush(Theme.Text))
                g.DrawString(string.Format(s.IsIntelCpu ? "OS Core Sleep (PDH): C3 {0:N1}% · C2 {1:N1}% · C1 {2:N1}% · Act {3:N1}%" : "Idle Residency: C3 {0:N1}% · C2 {1:N1}% · C1 {2:N1}% · Active {3:N1}%", c3, c2, c1, act), _fSub, bt, 14, 38);

            var bar = new Rectangle(14, 58, rw, 12);
            using (var gp = Theme.RoundRect(bar, 5))
            {
                using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                g.SetClip(gp);
                int w3 = (int)Math.Round(rw * c3 / 100.0), w2 = (int)Math.Round(rw * c2 / 100.0), w1 = (int)Math.Round(rw * c1 / 100.0);
                using (var b3 = new SolidBrush(Theme.Mint)) g.FillRectangle(b3, bar.X, bar.Y, w3, bar.Height);
                using (var b2 = new SolidBrush(Theme.Cyan)) g.FillRectangle(b2, bar.X + w3, bar.Y, w2, bar.Height);
                using (var b1 = new SolidBrush(Theme.Amber)) g.FillRectangle(b1, bar.X + w3 + w2, bar.Y, w1, bar.Height);
                g.ResetClip();
            }

            Color tCol = s.TimerResMs < 14.5 ? Theme.Amber : Theme.Mint;
            using (var bt = new SolidBrush(tCol))
                g.DrawString(string.Format("Win Timer: {0:N2} ms ({1})  |  CPU Freq: {2:N0} MHz ({3:N0}% Max)",
                    s.TimerResMs, s.TimerResMs < 14.5 ? "HIGH WAKE TICK!" : "Default Low-Wake", s.CpuFreqMhz, s.CpuPctMaxFreq), _fSub, bt, 14, 78);

            Color wfCol = s.WifiSaveOn ? Theme.Mint : Theme.Amber;
            using (var bw = new SolidBrush(wfCol))
                g.DrawString(string.Format("{0}: {1}  |  Rx {2:N1} KB/s · Tx {3:N1} KB/s", s.WifiNicName, s.WifiPowerMode, s.NetRxKBs, s.NetTxKBs), _fSub, bw, 14, 98);

            int y = 126;
            using (var bh = new SolidBrush(Theme.TextMuted)) g.DrawString("REPEAT GPU WAKE OFFENDERS (CLICK TO PIN -> iGPU):", _fMicro, bh, 14, y);
            y += 18;
            _offPinRects.Clear(); _offPinNames.Clear();
            if (OmenDeckAnalytics.Offenders.Count == 0)
            {
                using (var bt = new SolidBrush(Theme.TextSub)) g.DrawString("No repeat GPU wake offenders recorded yet.", _fSub, bt, 14, y);
                return;
            }
            var list = new List<OffenderSummary>(OmenDeckAnalytics.Offenders.Values);
            list.Sort((a, b) => b.WakeCount.CompareTo(a.WakeCount));
            int pinW = Theme.S(62);
            for (int i = 0; i < list.Count && y + 22 < _cardIdleNet.Height - 8; i++)
            {
                var o = list[i];
                var pr = new Rectangle(_cardIdleNet.Width - pinW - Theme.S(14), y, pinW, Theme.S(18));
                _offPinRects.Add(pr); _offPinNames.Add(o.AppName);
                string txt = string.Format("{0}  ->  {1} wakes ({2}s)", o.AppName, o.WakeCount, o.TotalSec);
                using (var bt = new SolidBrush(Theme.Coral))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(txt, _fMono, bt, new RectangleF(14, y + 1, pr.Left - 20, 18), sf);
                bool hov = (i == _hoverOffPin);
                using (var gpP = Theme.RoundRect(pr, 4))
                using (var sfP = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    using (var bgP = new SolidBrush(hov ? Color.FromArgb(55, Theme.Mint) : Color.FromArgb(22, Theme.Mint))) g.FillPath(bgP, gpP);
                    using (var bdP = new Pen(Color.FromArgb(hov ? 220 : 110, Theme.Mint), 1f)) g.DrawPath(bdP, gpP);
                    using (var fgP = new SolidBrush(hov ? Theme.Text : Theme.Mint)) g.DrawString("+ Pin iGPU", Theme.FBtn, fgP, pr, sfP);
                }
                y += 22;
            }
        }

        void PaintDevices(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap; if (s == null) return;
            var list = new List<DevicePowerEntry>(s.AwakeDevices);
            list.Sort((a, b) => b.SuspiciousWake.CompareTo(a.SuspiciousWake));

            int y = Theme.S(40), rowH = Theme.S(20);
            for (int i = 0; i < list.Count && y + rowH < _cardDevices.Height - 8; i++)
            {
                var d = list[i];
                var rr = new Rectangle(Theme.S(14), y, _cardDevices.Width - Theme.S(28), rowH);
                using (var gp = Theme.RoundRect(rr, 5)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                string tag = d.SuspiciousWake ? "[D0 LEAK] " : "[D0] ";
                using (var bc = new SolidBrush(d.SuspiciousWake ? Theme.Amber : Theme.TextSub))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(tag + d.Bus + " · " + d.Name, _fMono, bc, new RectangleF(rr.X + Theme.S(8), rr.Y + Theme.S(3), rr.Width - Theme.S(16), Theme.S(15)), sf);
                y += Theme.S(23);
            }
        }

        void PaintSleepAudit(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            string lw; List<string> reqs;
            lock (SleepAuditStore.LockObj)
            {
                lw = SleepAuditStore.LastWakeSummary;
                reqs = new List<string>(SleepAuditStore.ActiveRequests);
            }
            using (var blw = new SolidBrush(Theme.Cyan))
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString("Last Wake -> " + lw, _fSub, blw, new RectangleF(Theme.S(14), Theme.S(38), _cardSleepAudit.Width - Theme.S(28), Theme.S(18)), sf);

            int y = Theme.S(60);
            if (reqs.Count == 0)
            {
                using (var bm = new SolidBrush(Theme.Mint))
                    g.DrawString(SleepAuditStore.LastScanUtc == DateTime.MinValue
                        ? "Scanning Windows powercfg /requests..."
                        : "Zero active Modern Standby (S0ix) wake locks found.", _fSub, bm, Theme.S(14), y + 4);
                return;
            }
            int rowH = Theme.S(20);
            for (int i = 0; i < reqs.Count && y + rowH < _cardSleepAudit.Height - 8; i++)
            {
                var rr = new Rectangle(Theme.S(14), y, _cardSleepAudit.Width - Theme.S(28), rowH);
                using (var gp = Theme.RoundRect(rr, 5))
                {
                    using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                    using (var pBd = new Pen(Color.FromArgb(65, Theme.Amber), 1f)) g.DrawPath(pBd, gp);
                }
                bool isSys = reqs[i].StartsWith("[SYSTEM]") || reqs[i].Contains("[DRIVER]");
                using (var bt = new SolidBrush(isSys ? Theme.Coral : Theme.Amber))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(reqs[i], _fMono, bt, new RectangleF(rr.X + Theme.S(8), rr.Y + Theme.S(3), rr.Width - Theme.S(16), Theme.S(15)), sf);
                y += Theme.S(23);
            }
        }
    }

    // ==================== TAB 4: THERMAL INTELLIGENCE, BATTERY HEALTH & AUTOMATION ====================
    sealed class ThermalsBatteryView : Panel
    {
        public TelemetrySnapshot Snap;
        public event Action<string> StatusMsg;
        public event Action<int> ChargeModeChanged;
        public event Action<bool> BiosOptimizerToggleRequested;
        public event Action<bool> LidHibernateToggled;
        public event Action AutomationChanged;
        public event Action ApplyDcNowClicked;
        public event Action ApplyCustomCurveRequested;
        public event Action CheckUpdatesClicked;
        public int SelectedChargeMode = 0; // 0=Auto, 1=80% Limit, 2=Hold (Inhibit)
        public string FirmwareChargeStatus = "0x2B: Checking...";

        ObsidianCard _cardTherm, _cardHealth, _cardAuto, _cardCalib;
        PillButton _btnRefreshReport, _btnApplyAutoNow, _btnBiosOpt, _btnApplyCurve, _btnCheckUpdates;
        bool _biosOptSupported, _biosOptEnabled, _biosOptReadOnly, _chargeModeSupported = true, _kbdAutoSupported = true, _thermalAutoSupported = true, _panelFixedHz = false;
        bool _curveEditMode = false;
        int _minFanUnit = 20, _maxFanUnit = 62;
        bool _fanScalePct = false;
        int _dragCurveIdx = -1, _hoverCurveIdx = -1;
        Rectangle _curvePlotRect = Rectangle.Empty;
        SegmentedBar _segChargeMode, _segThermView, _segCurvePower, _segCurvePreset;
        ToggleSwitchRow _chkAutoHz, _chkAutoOverlay, _chkAutoThermal, _chkAutoKbd, _chkAutoPoll, _chkAutoEcoApps, _chkAutoAcDrop, _chkAutoLidHib, _tglCurveZero, _tglCurveAutoAcDc;
        static readonly Font _fBig = Theme.FBigXl;
        static readonly Font _fSub = Theme.FLine;
        static readonly Font _fMono = Theme.FMono;
        static readonly Font _fBarLbl = Theme.FBarLbl;
        static readonly Font _fBarVal = Theme.FBarVal;
        static readonly Font _fMicro = Theme.FStripLbl;

        public ThermalsBatteryView()
        {
            BackColor = Theme.Canvas;
            bool adm = HpWmiBios.IsUserAdmin();
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));

            _cardTherm = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Thermal Intelligence · Trends, Throttling & Fan Response", Accent = Theme.Amber, Margin = new Padding(0, 0, 0, Theme.S(8)) };
            _segThermView = new SegmentedBar { Labels = new[] { "Live Trends", "Fan Curve" }, Colors = new[] { Theme.Cyan, Theme.Amber }, SelectedIndex = 0, Size = new Size(Theme.S(198), Theme.S(24)) };
            _segThermView.SegmentClicked += idx =>
            {
                _curveEditMode = (idx == 1);
                _segThermView.SelectedIndex = idx;
                _segThermView.Invalidate();
                SyncCurveControlsVisibility();
                _cardTherm.Invalidate();
            };
            CustomFanCurveStore.EnsureLoaded();
            _segCurvePower = new SegmentedBar { Labels = new[] { "DC Battery", "AC Charger" }, Colors = new[] { Theme.Mint, Theme.Cyan }, SelectedIndex = CustomFanCurveStore.EditProfileIsAc ? 1 : 0, Size = new Size(Theme.S(240), Theme.S(23)), Visible = false };
            _segCurvePower.SegmentClicked += idx =>
            {
                CustomFanCurveStore.EditProfileIsAc = (idx == 1);
                CustomFanCurveStore.Save();
                _segCurvePower.SelectedIndex = idx;
                _segCurvePower.Invalidate();
                _segCurvePreset.SelectedIndex = PresetIdx(CustomFanCurveStore.PresetName);
                _segCurvePreset.Invalidate();
                _tglCurveZero.Checked = CustomFanCurveStore.ZeroRpmBelowT1;
                _cardTherm.Invalidate();
                if (StatusMsg != null) StatusMsg("Editing " + (idx == 1 ? "AC Charger" : "DC Battery") + " 5-point fan curve.");
            };
            _segCurvePreset = new SegmentedBar { Labels = new[] { "Quiet", "Balanced", "Cool", "Custom" }, Colors = new[] { Theme.Mint, Theme.Cyan, Theme.Coral, Theme.Amber }, SelectedIndex = PresetIdx(CustomFanCurveStore.PresetName), Size = new Size(Theme.S(280), Theme.S(23)), Visible = false };
            _segCurvePreset.SegmentClicked += idx =>
            {
                if (idx < 3)
                {
                    CustomFanCurveStore.ApplyPreset(idx == 0 ? "Quiet" : idx == 1 ? "Balanced" : "Cool");
                    _segCurvePreset.SelectedIndex = idx;
                    _segCurvePreset.Invalidate();
                    _tglCurveZero.Checked = CustomFanCurveStore.ZeroRpmBelowT1;
                    _cardTherm.Invalidate();
                    if (StatusMsg != null) StatusMsg("Loaded '" + CustomFanCurveStore.PresetName + "' onto " + (CustomFanCurveStore.EditProfileIsAc ? "AC Charger" : "DC Battery") + " curve.");
                }
            };
            _tglCurveZero = new ToggleSwitchRow { Text = "0-RPM Idle < T1 (<55C)", Checked = CustomFanCurveStore.ZeroRpmBelowT1, Accent = Theme.Amber, Size = new Size(Theme.S(220), Theme.S(20)), Visible = false };
            _tglCurveZero.Toggled += (s, e) => { CustomFanCurveStore.ZeroRpmBelowT1 = _tglCurveZero.Checked; CustomFanCurveStore.Save(); _cardTherm.Invalidate(); };
            _tglCurveAutoAcDc = new ToggleSwitchRow { Text = "Auto-Switch Curve AC/DC", Checked = CustomFanCurveStore.AutoSwitchAcDc, Accent = Theme.Cyan, Size = new Size(Theme.S(220), Theme.S(20)), Visible = false };
            _tglCurveAutoAcDc.Toggled += (s, e) => { CustomFanCurveStore.AutoSwitchAcDc = _tglCurveAutoAcDc.Checked; CustomFanCurveStore.Save(); _cardTherm.Invalidate(); };
            _btnApplyCurve = new PillButton { Text = "Apply Curve", Accent = Theme.Amber, Active = true, Locked = !adm, Size = new Size(Theme.S(112), Theme.S(24)), Visible = false };
            _btnApplyCurve.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_thermalAutoSupported ? "HP OMEN/Victus BIOS fan control WMI is not supported on this laptop." : "Custom fan curve requires Administrator."); };
            _btnApplyCurve.Click += (s, e) => { if (ApplyCustomCurveRequested != null) ApplyCustomCurveRequested(); };
            _cardTherm.Controls.AddRange(new Control[] { _segThermView, _segCurvePower, _segCurvePreset, _tglCurveZero, _tglCurveAutoAcDc, _btnApplyCurve });
            _cardTherm.Resize += (s, e) =>
            {
                _segThermView.Location = new Point(_cardTherm.Width - _segThermView.Width - Theme.S(14), Theme.S(7));
                int rx = (int)(_cardTherm.Width * 0.63) + 6, rw = Math.Max(Theme.S(200), _cardTherm.Width - rx - Theme.S(14));
                _segCurvePower.Location = new Point(rx, Theme.S(61));
                _segCurvePower.Width = rw;
                _segCurvePreset.Location = new Point(rx, Theme.S(88));
                _segCurvePreset.Width = rw;
                _tglCurveZero.Location = new Point(rx, Theme.S(115));
                _tglCurveZero.Width = rw;
                _tglCurveAutoAcDc.Location = new Point(rx, Theme.S(137));
                _tglCurveAutoAcDc.Width = rw;
                _btnApplyCurve.Location = new Point(rx, Theme.S(161));
                _btnApplyCurve.Width = Math.Min(Theme.S(148), rw);
            };
            _cardTherm.MouseDown += CurveMouseDown;
            _cardTherm.MouseMove += CurveMouseMove;
            _cardTherm.MouseUp += (s, e) => { _dragCurveIdx = -1; };
            _cardTherm.MouseLeave += (s, e) => { _dragCurveIdx = -1; if (_hoverCurveIdx >= 0) { _hoverCurveIdx = -1; _cardTherm.Cursor = Cursors.Default; _cardTherm.Invalidate(); } };
            _cardTherm.Paint += PaintThermals;

            var bot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Canvas };
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            bot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

            _cardHealth = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Battery Health Lab · Wear, Design vs Full & History", Accent = Theme.Mint, Margin = new Padding(0, 0, Theme.S(8), 0) };
            _btnRefreshReport = new PillButton { Text = "Refresh History", Accent = Theme.Cyan, Size = new Size(Theme.S(124), Theme.S(24)) };
            _btnRefreshReport.Click += (s, e) =>
            {
                bool ok = OmenDeckAnalytics.RefreshBatteryReportXml(true);
                _cardHealth.Invalidate();
                if (StatusMsg != null) StatusMsg(ok ? "Updated battery capacity history from powercfg." : "Could not run powercfg /batteryreport.");
            };
            _cardHealth.Controls.Add(_btnRefreshReport);
            _segChargeMode = new SegmentedBar
            {
                Labels = new[] { "Normal (Auto)", "80% Limit", "Hold Charge" },
                Colors = new[] { Theme.Mint, Theme.Amber, Theme.Coral },
                SelectedIndex = 0,
                Size = new Size(Theme.S(276), Theme.S(24)),
                Locked = !adm
            };
            _segChargeMode.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_chargeModeSupported ? "Battery Charge Mode (0x2B) is not supported on this laptop." : "Battery Charge Mode (0x2B) requires Administrator."); };
            _segChargeMode.SegmentClicked += idx =>
            {
                SelectedChargeMode = idx;
                _segChargeMode.SelectedIndex = idx; _segChargeMode.Invalidate();
                if (ChargeModeChanged != null) ChargeModeChanged(idx);
                _cardHealth.Invalidate();
            };
            _cardHealth.Controls.Add(_segChargeMode);
            _btnBiosOpt = new PillButton { Text = "Adaptive Opt: --", Accent = Theme.TextMuted, Size = new Size(Theme.S(184), Theme.S(24)), Locked = !adm };
            _btnBiosOpt.LockedClick += (s, e) =>
            {
                if (StatusMsg == null) return;
                if (!_biosOptSupported) StatusMsg("Adaptive Battery Extender/Optimizer is not supported on this laptop's BIOS.");
                else if (_biosOptReadOnly) StatusMsg("Adaptive Battery Extender is locked (Read-Only) in this laptop's BIOS.");
                else StatusMsg("Adaptive Battery Extender requires Administrator.");
            };
            _btnBiosOpt.Click += (s, e) => { if (BiosOptimizerToggleRequested != null && _biosOptSupported && !_biosOptReadOnly) BiosOptimizerToggleRequested(!_biosOptEnabled); };
            _cardHealth.Controls.Add(_btnBiosOpt);
            _cardHealth.Resize += (s, e) =>
            {
                _btnRefreshReport.Location = new Point(_cardHealth.Width - _btnRefreshReport.Width - Theme.S(14), Theme.S(8));
                int avail = Math.Max(Theme.S(280), _cardHealth.Width - Theme.S(28));
                int optW = Math.Min(Theme.S(190), Math.Max(Theme.S(136), avail * 39 / 100));
                int segW = Math.Max(Theme.S(150), avail - optW - Theme.S(8));
                _segChargeMode.Location = new Point(Theme.S(14), Theme.S(102));
                _segChargeMode.Width = segW;
                _btnBiosOpt.Location = new Point(_segChargeMode.Right + Theme.S(8), Theme.S(102));
                _btnBiosOpt.Size = new Size(Math.Max(Theme.S(120), avail - segW - Theme.S(8)), Theme.S(24));
            };
            _cardHealth.Paint += PaintBatteryHealth;

            var rightCol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas, Margin = Padding.Empty };
            rightCol.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(246)));
            rightCol.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _cardAuto = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "AC / DC Automation & Battery Policies", Accent = Theme.Amber, Margin = new Padding(0, 0, 0, Theme.S(8)) };
            _btnApplyAutoNow = new PillButton { Text = "Apply DC Now", Accent = Theme.Mint, Active = true, Size = new Size(Theme.S(106), Theme.S(22)) };
            _btnApplyAutoNow.Click += (s, e) => { if (ApplyDcNowClicked != null) ApplyDcNowClicked(); };
            _cardAuto.Controls.Add(_btnApplyAutoNow);

            int ay = Theme.S(48), astep = Theme.S(22);
            bool hibOk = SystemControls.HasHibernateSupport();
            _chkAutoHz = MakeAutoToggle("Auto Refresh Rate (Battery / AC) [Std]", Theme.Mint, false, ay, v => { AcDcAutoPolicy.AutoRefreshHz = v; }, false);
            _chkAutoHz.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(_panelFixedHz ? "Panel only exposes a single fixed refresh rate." : "Requires Administrator."); };
            _chkAutoOverlay = MakeAutoToggle("Auto Power Mode Overlay (Best Eff DC) [Std]", Theme.Cyan, false, ay + astep, v => { AcDcAutoPolicy.AutoPowerOverlay = v; });
            _chkAutoThermal = MakeAutoToggle("Auto Thermal Profile (Eco DC / Bal AC) [Admin]", Theme.Amber, !adm, ay + astep * 2, v => { AcDcAutoPolicy.AutoThermalProfile = v; }, false);
            _chkAutoThermal.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_thermalAutoSupported ? "HP OMEN/Victus BIOS fan/thermal WMI is not supported on this laptop." : "Requires Administrator. Click 'Unlock BIOS Fans' at top right."); };
            _chkAutoKbd = MakeAutoToggle("Auto Kbd Light OFF on Battery [Admin]", Theme.Amber, !adm, ay + astep * 3, v => { AcDcAutoPolicy.AutoKbdOffOnDc = v; }, false);
            _chkAutoKbd.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_kbdAutoSupported ? "Keyboard WMI backlight control is unavailable on this laptop." : "Requires Administrator. Click 'Unlock BIOS Fans' at top right."); };
            _chkAutoPoll = MakeAutoToggle("Auto Slow Telemetry Poll on DC (5s / 2s) [Std]", Theme.Mint, false, ay + astep * 4, v => { AcDcAutoPolicy.AutoSlowPollOnDc = v; });
            _chkAutoEcoApps = MakeAutoToggle("Auto EcoQoS Apps & iGPU Pin on Unplug [Std]", Theme.Cyan, false, ay + astep * 5, v => { AcDcAutoPolicy.AutoEcoAppsOnDc = v; });
            _chkAutoAcDrop = MakeAutoToggle("Alert if Charger Drops Near Full (>=95%) [Std]", Theme.Coral, false, ay + astep * 6, v => { AcDcAutoPolicy.AutoAcDropAlert = v; });
            _chkAutoLidHib = MakeAutoToggle(hibOk ? "Lid Close -> Hibernate on Battery (No Sleep Drain) [Admin]" : "Lid Close -> Hibernate (Unavailable on this laptop)", Theme.Violet, !adm || !hibOk, ay + astep * 7, v => { AcDcAutoPolicy.AutoLidHibernateOnDc = v; if (LidHibernateToggled != null) LidHibernateToggled(v); }, hibOk);
            if (!hibOk) _chkAutoLidHib.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg("Hibernate is unavailable/disabled on this laptop (run 'powercfg /h on' to enable)."); };

            _cardAuto.Controls.AddRange(new Control[] { _chkAutoHz, _chkAutoOverlay, _chkAutoThermal, _chkAutoKbd, _chkAutoPoll, _chkAutoEcoApps, _chkAutoAcDrop, _chkAutoLidHib });
            _cardAuto.Resize += (s, e) =>
            {
                _btnApplyAutoNow.Location = new Point(_cardAuto.Width - _btnApplyAutoNow.Width - Theme.S(14), Theme.S(7));
                int tw = Math.Max(Theme.S(200), _cardAuto.Width - Theme.S(28));
                foreach (var c in new Control[] { _chkAutoHz, _chkAutoOverlay, _chkAutoThermal, _chkAutoKbd, _chkAutoPoll, _chkAutoEcoApps, _chkAutoAcDrop, _chkAutoLidHib }) c.Width = tw;
            };
            _cardAuto.Paint += PaintAutomationHeader;
            SyncAutomationUi();

            _cardCalib = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Runtime Matrix & Calibration Log", Accent = Theme.Cyan, Margin = Padding.Empty };
            _btnCheckUpdates = new PillButton { Text = "Check Updates", Accent = Theme.Cyan, Size = new Size(Theme.S(116), Theme.S(22)) };
            _btnCheckUpdates.Click += (s, e) => { if (CheckUpdatesClicked != null) CheckUpdatesClicked(); };
            _cardCalib.Controls.Add(_btnCheckUpdates);
            _cardCalib.Resize += (s, e) => { _btnCheckUpdates.Location = new Point(_cardCalib.Width - _btnCheckUpdates.Width - Theme.S(14), Theme.S(7)); };
            _cardCalib.Paint += PaintCalibAndRuntime;

            rightCol.Controls.Add(_cardAuto, 0, 0);
            rightCol.Controls.Add(_cardCalib, 0, 1);

            bot.Controls.Add(_cardHealth, 0, 0);
            bot.Controls.Add(rightCol, 1, 0);
            root.Controls.Add(_cardTherm, 0, 0);
            root.Controls.Add(bot, 0, 1);
            Controls.Add(root);
        }

        ToggleSwitchRow MakeAutoToggle(string text, Color accent, bool locked, int y, Action<bool> setter, bool attachDefaultAdminMsg = true)
        {
            var t = new ToggleSwitchRow { Text = text, Accent = accent, Locked = locked, Location = new Point(Theme.S(14), y), Size = new Size(Theme.S(420), Theme.S(21)) };
            if (attachDefaultAdminMsg)
                t.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg("Requires Administrator. Click 'Unlock BIOS Fans' at top right."); };
            t.Toggled += (s, e) =>
            {
                setter(t.Checked);
                if (t.Checked) AcDcAutoPolicy.MasterEnabled = true;
                AcDcAutoPolicy.Save();
                _cardAuto.Invalidate();
                if (AutomationChanged != null) AutomationChanged();
            };
            return t;
        }

        public void SyncChargeModeState(bool supported, bool isAdmin, string statusText, int selectedMode = -1)
        {
            _chargeModeSupported = supported;
            FirmwareChargeStatus = statusText;
            if (selectedMode >= 0 && selectedMode <= 2) SelectedChargeMode = selectedMode;
            if (_segChargeMode != null)
            {
                _segChargeMode.Locked = !isAdmin || !supported;
                if (selectedMode >= 0 && selectedMode <= 2) _segChargeMode.SelectedIndex = selectedMode;
                _segChargeMode.Invalidate();
            }
            if (_cardHealth != null) _cardHealth.Invalidate();
        }

        public void SyncUniversalCapabilities(uint lowHz, uint highHz, bool kbdSupported, bool thermalSupported, bool isAdmin)
        {
            if (_chkAutoHz != null)
            {
                _panelFixedHz = (lowHz == highHz);
                _chkAutoHz.Text = _panelFixedHz
                    ? string.Format("Auto Refresh Rate (Fixed {0}Hz Panel)", lowHz)
                    : string.Format("Auto Refresh Rate ({0}Hz DC / {1}Hz AC) [Std]", lowHz, highHz);
                _chkAutoHz.Locked = _panelFixedHz;
                _chkAutoHz.Invalidate();
            }
            if (_chkAutoKbd != null)
            {
                _kbdAutoSupported = kbdSupported;
                _chkAutoKbd.Locked = !isAdmin || (isAdmin && !kbdSupported);
                _chkAutoKbd.Text = (isAdmin && !kbdSupported) ? "Auto Kbd Light OFF on Battery (N/A)" : "Auto Kbd Light OFF on Battery [Admin]";
                _chkAutoKbd.Invalidate();
            }
            if (_chkAutoThermal != null)
            {
                _thermalAutoSupported = thermalSupported;
                _chkAutoThermal.Locked = !isAdmin || !thermalSupported;
                _chkAutoThermal.Text = !thermalSupported ? "Auto Thermal Profile (N/A - No HP WMI)" : "Auto Thermal Profile (Eco DC / Bal AC) [Admin]";
                _chkAutoThermal.Invalidate();
            }
            if (_btnApplyCurve != null) _btnApplyCurve.Locked = !isAdmin || !thermalSupported;
        }

        static int PresetIdx(string name) { return name == "Quiet" ? 0 : name == "Balanced" ? 1 : name == "Cool" ? 2 : 3; }

        void SyncCurveControlsVisibility()
        {
            if (_segThermView != null) { _segThermView.SelectedIndex = _curveEditMode ? 1 : 0; _segThermView.Invalidate(); }
            if (_segCurvePower != null) { _segCurvePower.Visible = _curveEditMode; _segCurvePower.SelectedIndex = CustomFanCurveStore.EditProfileIsAc ? 1 : 0; _segCurvePower.Invalidate(); }
            if (_segCurvePreset != null) { _segCurvePreset.Visible = _curveEditMode; _segCurvePreset.SelectedIndex = PresetIdx(CustomFanCurveStore.PresetName); _segCurvePreset.Invalidate(); }
            if (_tglCurveZero != null) { _tglCurveZero.Visible = _curveEditMode; _tglCurveZero.Checked = CustomFanCurveStore.ZeroRpmBelowT1; }
            if (_tglCurveAutoAcDc != null) { _tglCurveAutoAcDc.Visible = _curveEditMode; _tglCurveAutoAcDc.Checked = CustomFanCurveStore.AutoSwitchAcDc; }
            if (_btnApplyCurve != null) _btnApplyCurve.Visible = _curveEditMode;
        }

        internal int ThermViewSelectedIndex { get { return _segThermView != null ? _segThermView.SelectedIndex : -1; } }
        internal bool IsCurveEditMode { get { return _curveEditMode; } }
        internal void ClickThermViewSegment(int idx) { if (_segThermView != null) _segThermView.SimulateSegmentClick(idx); }

        public void OpenFanCurveEditor()
        {
            _curveEditMode = true;
            if (_segThermView != null) { _segThermView.SelectedIndex = 1; _segThermView.Invalidate(); }
            SyncCurveControlsVisibility();
            if (_cardTherm != null) _cardTherm.Invalidate();
        }

        public void SetFanBounds(int minUnit, int maxUnit, bool scalePct)
        {
            _minFanUnit = minUnit; _maxFanUnit = maxUnit; _fanScalePct = scalePct;
            if (_curveEditMode && _cardTherm != null) _cardTherm.Invalidate();
        }

        PointF CurvePointToPx(FanCurvePoint pt, Rectangle plot)
        {
            float fx = (pt.TempC - 35f) / 60f;
            float fy = pt.DutyPct / 100f;
            return new PointF(plot.X + 8 + fx * Math.Max(10, plot.Width - 16), plot.Bottom - 6 - fy * Math.Max(10, plot.Height - 12));
        }

        void CurveMouseDown(object sender, MouseEventArgs e)
        {
            if (!_curveEditMode || e.Button != MouseButtons.Left || _curvePlotRect.Width < 40) return;
            for (int i = 0; i < 5; i++)
            {
                var px = CurvePointToPx(CustomFanCurveStore.Points[i], _curvePlotRect);
                float dx = e.X - px.X, dy = e.Y - px.Y;
                if (dx * dx + dy * dy <= 169f) { _dragCurveIdx = i; _hoverCurveIdx = i; return; }
            }
        }

        void CurveMouseMove(object sender, MouseEventArgs e)
        {
            if (!_curveEditMode || _curvePlotRect.Width < 40) return;
            if (_dragCurveIdx >= 0)
            {
                int tc = (int)Math.Round(35.0 + Math.Max(0.0, Math.Min(1.0, (double)(e.X - (_curvePlotRect.X + 8)) / Math.Max(10, _curvePlotRect.Width - 16))) * 60.0);
                int dp = (int)Math.Round((1.0 - Math.Max(0.0, Math.Min(1.0, (double)(e.Y - (_curvePlotRect.Top + 6)) / Math.Max(10, _curvePlotRect.Height - 12)))) * 100.0);
                CustomFanCurveStore.UpdatePoint(_dragCurveIdx, tc, dp);
                _segCurvePreset.SelectedIndex = 3;
                _segCurvePreset.Invalidate();
                _cardTherm.Invalidate();
                return;
            }
            int hit = -1;
            for (int i = 0; i < 5; i++)
            {
                var px = CurvePointToPx(CustomFanCurveStore.Points[i], _curvePlotRect);
                float dx = e.X - px.X, dy = e.Y - px.Y;
                if (dx * dx + dy * dy <= 144f) { hit = i; break; }
            }
            if (hit != _hoverCurveIdx) { _hoverCurveIdx = hit; _cardTherm.Cursor = hit >= 0 ? Cursors.SizeAll : Cursors.Default; _cardTherm.Invalidate(); }
        }

        public void SyncBiosOptimizerState(bool supported, bool readOnly, bool enabled, bool activated, bool isAdmin, bool pendingReboot = false)
        {
            _biosOptSupported = supported;
            _biosOptReadOnly = readOnly;
            _biosOptEnabled = enabled;
            if (_btnBiosOpt == null) return;
            _btnBiosOpt.Locked = !isAdmin || !supported || readOnly;
            if (!supported) { _btnBiosOpt.Text = "Adaptive Opt: N/A"; _btnBiosOpt.Accent = Theme.TextMuted; _btnBiosOpt.Active = false; }
            else if (pendingReboot)
            {
                _btnBiosOpt.Text = enabled ? "Adaptive Opt: ON (Reboot)" : "Adaptive Opt: OFF (Reboot)";
                _btnBiosOpt.Accent = Theme.Amber;
                _btnBiosOpt.Active = true;
            }
            else if (enabled)
            {
                _btnBiosOpt.Text = activated ? "Adaptive Opt: ON (Active)" : "Adaptive Opt: ON";
                _btnBiosOpt.Accent = Theme.Mint;
                _btnBiosOpt.Active = true;
            }
            else
            {
                _btnBiosOpt.Text = "Adaptive Opt: OFF";
                _btnBiosOpt.Accent = Theme.Amber;
                _btnBiosOpt.Active = false;
            }
            _btnBiosOpt.Invalidate();
        }

        public void SyncAutomationUi()
        {
            _chkAutoHz.Checked = AcDcAutoPolicy.AutoRefreshHz;
            _chkAutoOverlay.Checked = AcDcAutoPolicy.AutoPowerOverlay;
            _chkAutoThermal.Checked = AcDcAutoPolicy.AutoThermalProfile;
            _chkAutoKbd.Checked = AcDcAutoPolicy.AutoKbdOffOnDc;
            _chkAutoPoll.Checked = AcDcAutoPolicy.AutoSlowPollOnDc;
            _chkAutoEcoApps.Checked = AcDcAutoPolicy.AutoEcoAppsOnDc;
            _chkAutoAcDrop.Checked = AcDcAutoPolicy.AutoAcDropAlert;
            _chkAutoLidHib.Checked = AcDcAutoPolicy.AutoLidHibernateOnDc;
            if (_cardAuto != null) _cardAuto.Invalidate();
        }

        void PaintAutomationHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            string sub = AcDcAutoPolicy.MasterEnabled
                ? string.Format("{0}/8 rules armed · Runs on AC/DC switch & resume (saved in power_prefs.ini)", AcDcAutoPolicy.ActiveCount())
                : "Master AC/DC switch paused on Overview (enable a toggle below or in Overview)";
            using (var bt = new SolidBrush(AcDcAutoPolicy.MasterEnabled ? Theme.Mint : Theme.Amber))
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(sub, _fSub, bt, new RectangleF(Theme.S(14), Theme.S(31), _cardAuto.Width - Theme.S(28), Theme.S(16)), sf);
        }

        public void UpdateData(TelemetrySnapshot s) { Snap = s; _cardTherm.Invalidate(); _cardHealth.Invalidate(); _cardAuto.Invalidate(); _cardCalib.Invalidate(); }

        void PaintThermals(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap; if (s == null) return;
            var tr = OmenDeckAnalytics.Thermal;

            var plot = new Rectangle(46, 62, (int)(_cardTherm.Width * 0.62) - 52, _cardTherm.Height - 90);
            _curvePlotRect = plot;
            if (!_curveEditMode)
            {
                Color alertCol = tr.ThrottlingDetected ? Theme.Coral : tr.UnexpectedRiseAlert ? Theme.Amber : Theme.Mint;
                using (var ba = new SolidBrush(alertCol)) g.DrawString(tr.Summary + "  |  " + tr.FanCurveState, _fSub, ba, 14, 38);
            }
            if (_curveEditMode && plot.Width > 80 && plot.Height > 50)
            {
                CustomFanCurveStore.EnsureLoaded();
                using (var bSub = new SolidBrush(Theme.Amber)) g.DrawString("5-Point Interactive Fan Curve · Drag any node (Temp C vs Fan Duty)", _fSub, bSub, 14, 38);
                using (var gp = Theme.RoundRect(plot, 8)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var pGrid = new Pen(Color.FromArgb(52, Theme.BorderHi), 1f) { DashStyle = DashStyle.Dot })
                using (var bLbl = new SolidBrush(Theme.TextMuted))
                {
                    for (int k = 0; k <= 4; k++)
                    {
                        int gy = plot.Bottom - 6 - (int)Math.Round((plot.Height - 12) * (k / 4.0));
                        g.DrawLine(pGrid, plot.Left, gy, plot.Right, gy);
                        int val = CustomFanCurveStore.DutyPctToFanVal(k * 25, _minFanUnit, _maxFanUnit);
                        string yTxt = _fanScalePct ? ((val / 100) + "%") : (val == 0 ? "0" : string.Format("{0:0.0}k", val / 1000.0));
                        g.DrawString(yTxt, _fMicro, bLbl, 6, gy - 7);
                    }
                    int[] xTemps = new[] { 35, 50, 65, 80, 95 };
                    foreach (int tc in xTemps)
                    {
                        int gx = plot.X + 8 + (int)Math.Round(((tc - 35.0) / 60.0) * Math.Max(10, plot.Width - 16));
                        g.DrawLine(pGrid, gx, plot.Top, gx, plot.Bottom);
                        g.DrawString(tc + "°", _fMicro, bLbl, gx - 8, plot.Bottom + 4);
                    }
                }

                var ptsPx = new PointF[5];
                for (int i = 0; i < 5; i++) ptsPx[i] = CurvePointToPx(CustomFanCurveStore.Points[i], plot);
                var polyArea = new PointF[7];
                polyArea[0] = new PointF(ptsPx[0].X, plot.Bottom - 2);
                for (int i = 0; i < 5; i++) polyArea[i + 1] = ptsPx[i];
                polyArea[6] = new PointF(ptsPx[4].X, plot.Bottom - 2);
                using (var br = new LinearGradientBrush(plot, Color.FromArgb(65, Theme.Amber), Color.FromArgb(6, Theme.Amber), 90f))
                    g.FillPolygon(br, polyArea);
                using (var pCurve = new Pen(Theme.Amber, 2.2f))
                    g.DrawLines(pCurve, ptsPx);

                int liveT = s.CpuTempC > 0 ? Math.Max(s.CpuTempC, s.RtxTempC) : 48;
                bool evalAc = CustomFanCurveStore.ActiveProfileIsAc();
                int livePct = CustomFanCurveStore.InterpolateDutyPct(CustomFanCurveStore.EditProfileIsAc, liveT);
                int liveEvalPct = CustomFanCurveStore.InterpolateDutyPct(evalAc, liveT);
                var livePx = CurvePointToPx(new FanCurvePoint { TempC = liveT, DutyPct = livePct }, plot);
                using (var pCross = new Pen(Color.FromArgb(110, Theme.Mint), 1f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pCross, livePx.X, plot.Top, livePx.X, plot.Bottom);
                using (var bLive = new SolidBrush(Theme.Mint))
                    g.FillEllipse(bLive, livePx.X - 4, livePx.Y - 4, 8, 8);

                for (int i = 0; i < 5; i++)
                {
                    bool act = (i == _dragCurveIdx || i == _hoverCurveIdx);
                    var p = ptsPx[i];
                    if (act) using (var bh = new SolidBrush(Color.FromArgb(80, Theme.Amber))) g.FillEllipse(bh, p.X - 10, p.Y - 10, 20, 20);
                    using (var bf = new SolidBrush(act ? Theme.Text : Theme.Amber)) g.FillEllipse(bf, p.X - 5.5f, p.Y - 5.5f, 11, 11);
                    using (var pr = new Pen(Theme.Canvas, 1.5f)) g.DrawEllipse(pr, p.X - 5.5f, p.Y - 5.5f, 11, 11);
                }

                int crx = (int)(_cardTherm.Width * 0.63) + 6, crw = _cardTherm.Width - crx - 14;
                int inspectIdx = _dragCurveIdx >= 0 ? _dragCurveIdx : (_hoverCurveIdx >= 0 ? _hoverCurveIdx : -1);
                string activeTag = CustomFanCurveStore.AutoSwitchAcDc ? (evalAc ? "Active:AC" : "Active:DC") : "Locked";
                string readTxt = inspectIdx >= 0
                    ? string.Format("Node P{0}: {1}°C -> {2} ({3}%)", inspectIdx + 1, CustomFanCurveStore.Points[inspectIdx].TempC,
                        _fanScalePct ? ((CustomFanCurveStore.DutyPctToFanVal(CustomFanCurveStore.EditProfileIsAc, CustomFanCurveStore.Points[inspectIdx].DutyPct, _minFanUnit, _maxFanUnit) / 100) + "%")
                                     : (CustomFanCurveStore.DutyPctToFanVal(CustomFanCurveStore.EditProfileIsAc, CustomFanCurveStore.Points[inspectIdx].DutyPct, _minFanUnit, _maxFanUnit) + " RPM"),
                        CustomFanCurveStore.Points[inspectIdx].DutyPct)
                    : string.Format("{0}°C -> {1} ({2})", liveT,
                        _fanScalePct ? ((CustomFanCurveStore.DutyPctToFanVal(evalAc, liveEvalPct, _minFanUnit, _maxFanUnit) / 100) + "%")
                                     : (CustomFanCurveStore.DutyPctToFanVal(evalAc, liveEvalPct, _minFanUnit, _maxFanUnit) + " RPM"), activeTag);
                using (var bP = new SolidBrush(Theme.Mint)) g.DrawString(readTxt, _fMono, bP, new RectangleF(crx, 42, crw, 17));
                string summaryPts = string.Format("P1:{0}°/{1}% · P2:{2}°/{3}% · P3:{4}°/{5}%\nP4:{6}°/{7}% · P5:{8}°/{9}% · 3°C hyst",
                    CustomFanCurveStore.Points[0].TempC, CustomFanCurveStore.Points[0].DutyPct,
                    CustomFanCurveStore.Points[1].TempC, CustomFanCurveStore.Points[1].DutyPct,
                    CustomFanCurveStore.Points[2].TempC, CustomFanCurveStore.Points[2].DutyPct,
                    CustomFanCurveStore.Points[3].TempC, CustomFanCurveStore.Points[3].DutyPct,
                    CustomFanCurveStore.Points[4].TempC, CustomFanCurveStore.Points[4].DutyPct);
                using (var bS = new SolidBrush(Theme.TextSub)) g.DrawString(summaryPts, _fMono, bS, new RectangleF(crx, Theme.S(190), crw, 34));
                return;
            }

            if (plot.Width > 80 && plot.Height > 50)
            {
                using (var gp = Theme.RoundRect(plot, 8)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var pGrid = new Pen(Color.FromArgb(46, Theme.BorderHi), 1f) { DashStyle = DashStyle.Dot })
                {
                    g.DrawLine(pGrid, plot.Left, plot.Top + plot.Height / 4, plot.Right, plot.Top + plot.Height / 4);
                    g.DrawLine(pGrid, plot.Left, plot.Top + plot.Height / 2, plot.Right, plot.Top + plot.Height / 2);
                    g.DrawLine(pGrid, plot.Left, plot.Top + (plot.Height * 3) / 4, plot.Right, plot.Top + (plot.Height * 3) / 4);
                }
                var pts = OmenDeckAnalytics.SliceWindow(900);
                var lCpu = new List<double>(); var lGpu = new List<double>(); var lNvm = new List<double>();
                for (int i = 0; i < pts.Count; i++) { if (pts[i].CpuTempC > 0) lCpu.Add(pts[i].CpuTempC); if (pts[i].IGpuTempC > 0) lGpu.Add(pts[i].IGpuTempC); if (pts[i].NvmeTempC > 0) lNvm.Add(pts[i].NvmeTempC); }
                using (var gpClip = Theme.RoundRect(plot, 8))
                {
                    g.SetClip(gpClip);
                    Theme.DrawSparkSeries(g, plot, lCpu, 100.0, Theme.Coral, false);
                    Theme.DrawSparkSeries(g, plot, lGpu, 100.0, Theme.Cyan, false);
                    Theme.DrawSparkSeries(g, plot, lNvm, 100.0, Theme.Mint, false);
                    g.ResetClip();
                }
                using (var bL = new SolidBrush(Theme.TextMuted))
                {
                    g.DrawString("100°C", _fSub, bL, 4, plot.Top - 2);
                    g.DrawString("50°C", _fSub, bL, 10, plot.Top + plot.Height / 2 - 7);
                    g.DrawString("0°C", _fSub, bL, 16, plot.Bottom - 12);
                }
                int ly = _cardTherm.Height - 22;
                string gLabel = s.IsAmdApu ? "iGPU" : "GFX/SoC";
                using (var bc = new SolidBrush(Theme.Coral)) g.DrawString(string.Format("CPU DIE {0} ({1:+0.0;-0.0;0.0}°/m)", s.CpuTempC > 0 ? s.CpuTempC + "°C" : "--", tr.CpuRatePerMin), _fSub, bc, 48, ly);
                using (var bg = new SolidBrush(Theme.Cyan)) g.DrawString(string.Format("{0} {1}", gLabel, s.IGpuTempC > 0 ? s.IGpuTempC + "°C" : "--"), _fSub, bg, 236, ly);
                using (var bn = new SolidBrush(Theme.Mint)) g.DrawString(string.Format("NVMe {0} ({1:+0.0;-0.0;0.0}°/m)", s.NvmeTempC > 0 ? s.NvmeTempC + "°C" : "--", tr.NvmeRatePerMin), _fSub, bn, 370, ly);
            }

            int rx = (int)(_cardTherm.Width * 0.63) + 6, rw = _cardTherm.Width - rx - 14;
            string igpuName = s.IsAmdApu ? "iGPU / Die" : "GFX / Pkg";
            string fanLine = s.FanCount == 1
                ? string.Format("System Fan:     {0} RPM (Single-Fan)", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--")
                : string.Format("Fans: CPU {0} RPM · GPU {1} RPM", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--", s.GpuFanRpm >= 0 ? s.GpuFanRpm.ToString() : "--");
            string[] lines = new[]
            {
                string.Format("CPU Die Temp:   {0}  (Headroom {1})", s.CpuTempC > 0 ? s.CpuTempC + "°C" : "--", tr.CpuHeadroomC >= 0 ? tr.CpuHeadroomC + "°C" : "--"),
                string.Format("{0}:     {1}  |  SoC: {2}", igpuName, s.IGpuTempC > 0 ? s.IGpuTempC + "°C" : "--", s.SocTempC > 0 ? s.SocTempC + "°C" : "--"),
                string.Format("NVMe SSD Temp:  {0}  (Headroom {1})", s.NvmeTempC > 0 ? s.NvmeTempC + "°C" : "--", tr.NvmeHeadroomC >= 0 ? tr.NvmeHeadroomC + "°C" : "--"),
                string.Format("BIOS Skin/Amb:  {0} / {1}", s.BiosSkinC > 0 ? s.BiosSkinC + "°C" : (s.IsAdmin ? "--" : "Admin"), s.BiosAmbientC > 0 ? s.BiosAmbientC + "°C" : "--"),
                string.Format("BIOS PCH/VRM:   {0} / {1}", s.BiosPchC > 0 ? s.BiosPchC + "°C" : "--", s.BiosVrmC > 0 ? s.BiosVrmC + "°C" : "--"),
                fanLine,
                string.Format("Throttle State: {0}", tr.ThrottlingDetected ? "ACTIVE THROTTLE!" : "None (Boost Clean)")
            };
            int ry = 66;
            for (int i = 0; i < lines.Length && ry + 20 < _cardTherm.Height - 8; i++)
            {
                using (var bt = new SolidBrush(i == 6 && tr.ThrottlingDetected ? Theme.Coral : Theme.TextSub))
                    g.DrawString(lines[i], _fMono, bt, new RectangleF(rx, ry, rw, 18));
                ry += 22;
            }
        }

        void PaintBatteryHealth(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var bh = HardwareProbe.BattHealth;
            using (var bv = new SolidBrush(Theme.Mint))
                g.DrawString(string.Format("{0:N1}% Health  ({1:N1}% Wear)", bh.HealthPct, bh.WearPct), _fBig, bv, Theme.S(14), Theme.S(36));
            using (var bs = new SolidBrush(Theme.TextSub))
                g.DrawString(string.Format("Design: {0:N0} mWh  |  Full Charge: {1:N0} mWh  |  {2} · {3}",
                    bh.DesignMWh, bh.FullMWh, bh.Chemistry, bh.DeviceName), _fSub, bs, Theme.S(14), Theme.S(64));
            using (var bc = new SolidBrush(Theme.TextMuted))
                g.DrawString(string.Format("ACPI Cycles: {0}  ·  {1}", bh.CycleCount, FirmwareChargeStatus), _fSub, bc, Theme.S(14), Theme.S(81));

            var chart = new Rectangle(Theme.S(14), Theme.S(134), _cardHealth.Width - Theme.S(28), _cardHealth.Height - Theme.S(150));
            if (chart.Width < 100 || chart.Height < 50) return;
            using (var gp = Theme.RoundRect(chart, 7)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);

            var bars = bh.HistoryBars;
            if (bars.Count == 0)
            {
                using (var bt = new SolidBrush(Theme.TextSub))
                    g.DrawString("Click 'Refresh History' above to chart historical daily capacity from powercfg.", _fSub, bt, chart.X + 14, chart.Y + 20);
                return;
            }
            int bw = Math.Max(14, (chart.Width - 24) / bars.Count - 6);
            double maxCap = Math.Max(40000.0, bh.DesignMWh);
            double healthyCut = bh.DesignMWh > 0 ? bh.DesignMWh * 0.85 : 60000.0;
            for (int i = 0; i < bars.Count; i++)
            {
                int bx = chart.X + 12 + i * (bw + 6);
                int bhPx = (int)Math.Round((chart.Height - 36) * Math.Min(1.0, bars[i].Value / maxCap));
                var rBar = new Rectangle(bx, chart.Bottom - 22 - bhPx, bw, bhPx);
                using (var br = new SolidBrush(bars[i].Value >= healthyCut ? Theme.Mint : Theme.Cyan)) g.FillRectangle(br, rBar);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                using (var bt = new SolidBrush(Theme.TextMuted))
                {
                    g.DrawString(bars[i].Key, _fBarLbl, bt, new RectangleF(bx - 4, chart.Bottom - 18, bw + 8, 14), sf);
                    g.DrawString((bars[i].Value / 1000.0).ToString("N1"), _fBarVal, bt, new RectangleF(bx - 4, rBar.Top - 13, bw + 8, 12), sf);
                }
            }
        }

        void PaintCalibAndRuntime(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap; if (s == null) return;
            double remWh = s.RemMWh / 1000.0, fullWh = s.FullMWh / 1000.0;

            int lx = Theme.S(14), colW = Math.Max(Theme.S(120), (_cardCalib.Width - Theme.S(36)) / 2), rx = lx + colW + Theme.S(8);
            int y = Theme.S(34);
            using (var bh = new SolidBrush(Theme.TextMuted)) g.DrawString("MULTI-RATE RUNTIME PROJECTIONS (Remaining -> Full):", _fMicro, bh, lx, y);
            y += Theme.S(17);
            double[] rates = new[] { 8.0, 10.0, 14.0, 20.0 };
            for (int i = 0; i < rates.Length; i++)
            {
                double w = rates[i];
                int cx = (i % 2 == 0) ? lx : rx;
                int cy = y + (i / 2) * Theme.S(17);
                string line = string.Format("@ {0,2:N0}W -> Now {1:N1}h | Full {2:N1}h", w, remWh / w, fullWh / w);
                using (var br = new SolidBrush(w <= 10.0 ? Theme.Mint : Theme.TextSub))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(line, _fMono, br, new RectangleF(cx, cy, colW, Theme.S(16)), sf);
            }
            y += Theme.S(38);

            if (OmenDeckAnalytics.TopBufferClampActive && y + Theme.S(36) < _cardCalib.Height)
            {
                using (var bc = new SolidBrush(Theme.Amber)) g.DrawString(OmenDeckAnalytics.TopBufferNote, _fSub, bc, lx, y);
                y += Theme.S(17);
            }

            using (var bh = new SolidBrush(Theme.TextMuted)) g.DrawString("CALIBRATION & SLEEP DRAIN AUDIT:", _fMicro, bh, lx, y);
            y += Theme.S(15);
            string sleepLine = HardwareProbe.BattHealth.SleepDrainSummary;
            if (y + Theme.S(16) < _cardCalib.Height)
            {
                Color sleepCol = sleepLine.Contains("S0ix: -") ? Theme.Amber : Theme.Mint;
                using (var bsl = new SolidBrush(sleepCol))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(sleepLine, _fMono, bsl, new RectangleF(lx, y, _cardCalib.Width - Theme.S(28), Theme.S(15)), sf);
                y += Theme.S(16);
            }
            var logs = HardwareProbe.BattHealth.CalibrationLog;
            for (int i = 0; i < logs.Count && y + Theme.S(15) < _cardCalib.Height - Theme.S(4); i++)
            {
                using (var bl = new SolidBrush(Theme.TextSub))
                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(logs[i], _fMono, bl, new RectangleF(lx, y, _cardCalib.Width - Theme.S(28), Theme.S(15)), sf);
                y += Theme.S(16);
            }
        }
    }

    // ==================== TAB 5: PROCESS INTELLIGENCE, BOUNDARY & ROLLBACK ====================
    sealed class ProcessGovernorView : Panel
    {
        public event Action<ProcEntry> EndTaskClicked;
        public event Action<ProcEntry> EcoClicked;
        public event Action<ProcEntry> GpuPinClicked;
        public event Action<ProcSortMode> SortChanged;
        public event Action<bool> AdaptiveGovChanged;
        public event Action<int> MuxModeRequested;
        public event Action<OmenKeyAction> OmenKeyActionChanged;
        public event Action<string> BiosSettingToggleRequested;
        public event Action<string> StatusMsg;

        ObsidianCard _cardRibbon;
        ProcessManagerPanel _procPanel;
        PillButton _btnThrottleBrowsers, _btnExportDiag, _btnUndoLast, _btnRollbackAll, _btnKeyDaemon, _btnBiosFanOn, _btnBiosActionKey;
        bool _fanBiosSup, _fanBiosRo, _fnBiosSup, _fnBiosRo, _omenKeySupported = true;
        ToggleSwitchRow _tglAdaptive;
        SegmentedBar _segSort, _segMux, _segOmenKey;
        Label _lblMux, _lblOmenKey;
        int[] _muxValues = new[] { 0, 1 };
        int _pendingMuxMode = -1;
        static readonly Font _fSub = Theme.FLine;
        static readonly Font _fMono = Theme.FMono;
        TelemetrySnapshot _lastSnap;

        public ProcessGovernorView()
        {
            BackColor = Theme.Canvas;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(178)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _cardRibbon = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Privilege Boundary, MUX Switch, OMEN Key & Rollback", Accent = Theme.Mint, Margin = new Padding(0, 0, 0, Theme.S(8)) };
            _btnThrottleBrowsers = new PillButton { Text = "Eco Apps/Web", Accent = Theme.Amber, Location = new Point(Theme.S(14), Theme.S(34)), Size = new Size(Theme.S(116), Theme.S(25)) };
            _btnThrottleBrowsers.Click += (s, e) =>
            {
                int n = SystemControls.ApplyBackgroundEcoQoS();
                if (_procPanel != null && _procPanel.Entries != null)
                {
                    foreach (var p in _procPanel.Entries)
                        if (RollbackVault.ModifiedEcoPids.Contains(p.Pid)) p.Throttled = true;
                    _procPanel.Invalidate();
                }
                if (StatusMsg != null) StatusMsg("Applied Windows Efficiency Mode (EcoQoS) to " + n + " browser & background processes.");
            };

            _btnExportDiag = new PillButton { Text = "Export Diag", Accent = Theme.Cyan, Location = new Point(Theme.S(136), Theme.S(34)), Size = new Size(Theme.S(106), Theme.S(25)) };
            _btnExportDiag.Click += (s, e) => { string m = HardwareProbe.ExportSanitizedDiagnostics(_lastSnap); if (StatusMsg != null) StatusMsg(m); };

            _btnUndoLast = new PillButton { Text = "Undo Last", Accent = Theme.Violet, Location = new Point(Theme.S(248), Theme.S(34)), Size = new Size(Theme.S(92), Theme.S(25)) };
            _btnUndoLast.Click += (s, e) => { string m; RollbackVault.UndoLast(out m); _cardRibbon.Invalidate(); if (StatusMsg != null) StatusMsg(m); };

            _btnRollbackAll = new PillButton { Text = "Rollback All", Accent = Theme.Coral, Location = new Point(Theme.S(346), Theme.S(34)), Size = new Size(Theme.S(100), Theme.S(25)) };
            _btnRollbackAll.Click += (s, e) => { string m; RollbackVault.RollbackAllToBaseline(out m); _cardRibbon.Invalidate(); if (StatusMsg != null) StatusMsg(m); };

            _tglAdaptive = new ToggleSwitchRow { Text = "Adaptive Battery Governor (<15% Eco / >45% Bal)", Location = new Point(Theme.S(458), Theme.S(35)), Size = new Size(Theme.S(390), Theme.S(23)), Accent = Theme.Mint, Locked = !HpWmiBios.IsUserAdmin() };
            _tglAdaptive.Toggled += (s, e) => { if (AdaptiveGovChanged != null) AdaptiveGovChanged(_tglAdaptive.Checked); };
            _tglAdaptive.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg("Adaptive Governor requires Admin. Click 'Unlock BIOS Fans' at top right."); };

            _lblMux = new Label { Text = "MUX (0x52):", BackColor = Color.Transparent, UseMnemonic = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Location = new Point(Theme.S(14), Theme.S(66)), Size = new Size(Theme.S(84), Theme.S(25)), ForeColor = Theme.Amber, Font = Theme.FTitle };
            _segMux = new SegmentedBar { Location = new Point(Theme.S(100), Theme.S(66)), Size = new Size(Theme.S(196), Theme.S(25)), Labels = new[] { "Hybrid", "Discrete" }, Colors = new[] { Theme.Mint, Theme.Amber }, SelectedIndex = -1, Locked = !HpWmiBios.IsUserAdmin() };
            _segMux.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg("GPU MUX Switch (0x52) requires Admin or is unsupported on this board."); };
            _segMux.SegmentClicked += idx =>
            {
                if (idx >= 0 && idx < _muxValues.Length && MuxModeRequested != null) MuxModeRequested(_muxValues[idx]);
            };

            _lblOmenKey = new Label { Text = "OMEN Key:", BackColor = Color.Transparent, UseMnemonic = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Location = new Point(Theme.S(310), Theme.S(66)), Size = new Size(Theme.S(80), Theme.S(25)), ForeColor = Theme.TextSub, Font = Theme.FLine };
            _segOmenKey = new SegmentedBar
            {
                Location = new Point(Theme.S(392), Theme.S(66)),
                Size = new Size(Theme.S(392), Theme.S(25)),
                Labels = new[] { "Off", "App", "MaxFan", "Mode", "Hz", "Kbd" },
                Colors = new[] { Theme.TextMuted, Theme.Cyan, Theme.Coral, Theme.Amber, Theme.Mint, Theme.Violet },
                SelectedIndex = (int)OmenKeyWatcher.CurrentAction,
                Locked = !HpWmiBios.IsUserAdmin()
            };
            _segOmenKey.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_omenKeySupported ? "HP OMEN Key WMI event (hpqBEvnt) is not present on this laptop." : "OMEN Key listener (hpqBEvnt) requires Administrator."); };
            _segOmenKey.SegmentClicked += idx =>
            {
                var act = (OmenKeyAction)Math.Max(0, Math.Min(5, idx));
                _segOmenKey.SelectedIndex = (int)act;
                _segOmenKey.Invalidate();
                if (OmenKeyActionChanged != null) OmenKeyActionChanged(act);
                _cardRibbon.Invalidate();
            };

            bool keyTaskInstalled = KeyWatcherHost.IsTaskInstalled();
            string keyTaskSecWhy;
            bool keyTaskPathOk = ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out keyTaskSecWhy);
            _btnKeyDaemon = new PillButton { Text = keyTaskInstalled ? "Key Daemon: ON" : "Key Daemon: OFF", Accent = keyTaskInstalled ? Theme.Mint : Theme.TextSub, Active = keyTaskInstalled, Locked = !HpWmiBios.IsUserAdmin() || (!keyTaskInstalled && (!OmenKeyWatcher.HasEventSchema() || !keyTaskPathOk)), Location = new Point(Theme.S(794), Theme.S(66)), Size = new Size(Theme.S(118), Theme.S(25)) };
            _btnKeyDaemon.LockedClick += (s, e) =>
            {
                if (StatusMsg == null) return;
                if (!HpWmiBios.IsUserAdmin()) StatusMsg("Administrator required to install or remove Key Watcher task.");
                else if (!_omenKeySupported) StatusMsg("OMEN Key Daemon (hpqBEvnt) is unavailable on this laptop.");
                else
                {
                    string secWhy;
                    ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out secWhy);
                    StatusMsg(secWhy);
                }
            };
            _btnKeyDaemon.Click += (s, e) =>
            {
                string msg;
                bool ok;
                if (KeyWatcherHost.IsTaskInstalled()) ok = KeyWatcherHost.RemoveTask(out msg);
                else ok = KeyWatcherHost.InstallTask(Application.ExecutablePath, out msg);
                bool on = KeyWatcherHost.IsTaskInstalled();
                string secWhy;
                bool pathTrusted = ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out secWhy);
                _btnKeyDaemon.Locked = !HpWmiBios.IsUserAdmin() || (!on && (!_omenKeySupported || !pathTrusted));
                _btnKeyDaemon.Text = on ? "Key Daemon: ON" : (_omenKeySupported ? "Key Daemon: OFF" : "Key Daemon: N/A");
                _btnKeyDaemon.Active = on;
                _btnKeyDaemon.Accent = on ? Theme.Mint : (_omenKeySupported ? Theme.TextSub : Theme.TextMuted);
                _btnKeyDaemon.Invalidate();
                if (StatusMsg != null) StatusMsg(msg);
                _cardRibbon.Invalidate();
            };

            _btnBiosFanOn = new PillButton { Text = "BIOS Fan Always On: --", Accent = Theme.TextMuted, Location = new Point(Theme.S(14), Theme.S(98)), Size = new Size(Theme.S(198), Theme.S(24)), Locked = true };
            _btnBiosFanOn.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_fanBiosSup ? "Fan Always On BIOS setting is not supported on this laptop." : _fanBiosRo ? "Fan Always On is locked (Read-Only) in this laptop's BIOS." : "Requires Administrator."); };
            _btnBiosFanOn.Click += (s, e) => { if (BiosSettingToggleRequested != null && _fanBiosSup && !_fanBiosRo) BiosSettingToggleRequested("FanAlwaysOn"); };

            _btnBiosActionKey = new PillButton { Text = "BIOS Action Keys: --", Accent = Theme.TextMuted, Location = new Point(Theme.S(220), Theme.S(98)), Size = new Size(Theme.S(198), Theme.S(24)), Locked = true };
            _btnBiosActionKey.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!_fnBiosSup ? "Action Key Mode BIOS setting is not supported on this laptop." : _fnBiosRo ? "Action Key Mode is locked (Read-Only) in this laptop's BIOS." : "Requires Administrator."); };
            _btnBiosActionKey.Click += (s, e) => { if (BiosSettingToggleRequested != null && _fnBiosSup && !_fnBiosRo) BiosSettingToggleRequested("ActionKey"); };

            _cardRibbon.Controls.AddRange(new Control[] { _btnThrottleBrowsers, _btnExportDiag, _btnUndoLast, _btnRollbackAll, _tglAdaptive, _lblMux, _segMux, _lblOmenKey, _segOmenKey, _btnKeyDaemon, _btnBiosFanOn, _btnBiosActionKey });
            _cardRibbon.Resize += (s, e) =>
            {
                _tglAdaptive.Width = Math.Max(Theme.S(220), _cardRibbon.Width - _tglAdaptive.Left - Theme.S(12));
                if (_btnKeyDaemon != null) { _btnKeyDaemon.Left = Math.Max(_segOmenKey.Right + Theme.S(8), _cardRibbon.Width - _btnKeyDaemon.Width - Theme.S(12)); }
                int bHalf = Math.Min(Theme.S(230), Math.Max(Theme.S(170), (_cardRibbon.Width - Theme.S(36)) / 2));
                _btnBiosFanOn.Width = bHalf;
                _btnBiosActionKey.Left = _btnBiosFanOn.Right + Theme.S(8);
                _btnBiosActionKey.Width = bHalf;
            };
            _cardRibbon.Paint += PaintBoundaryAndVault;

            _procPanel = new ProcessManagerPanel { Dock = DockStyle.Fill, HeaderText = "Process Intelligence · Live CPU%, RAM, Disk I/O, EcoQoS & End Task", Accent = Theme.Cyan, ShowExtendedIo = true, Margin = Padding.Empty };
            _segSort = new SegmentedBar
            {
                Labels = new[] { "Live CPU%", "High RAM", "Total CPU", "Disk I/O", "GPU Holds" },
                Colors = new[] { Theme.Cyan, Theme.Violet, Theme.Mint, Theme.Amber, Theme.Coral },
                SelectedIndex = 0,
                Size = new Size(Theme.S(392), Theme.S(24))
            };
            _segSort.SegmentClicked += idx => { _segSort.SelectedIndex = idx; _segSort.Invalidate(); if (SortChanged != null) SortChanged((ProcSortMode)idx); };
            _procPanel.Controls.Add(_segSort);
            _procPanel.Resize += (s, e) => { _segSort.Location = new Point(_procPanel.Width - _segSort.Width - Theme.S(14), Theme.S(7)); };
            _procPanel.EndTaskClicked += p => { if (EndTaskClicked != null) EndTaskClicked(p); };
            _procPanel.EcoClicked += p => { if (EcoClicked != null) EcoClicked(p); };
            _procPanel.GpuPinClicked += p => { if (GpuPinClicked != null) GpuPinClicked(p); };

            root.Controls.Add(_cardRibbon, 0, 0);
            root.Controls.Add(_procPanel, 0, 1);
            Controls.Add(root);
        }

        public void SyncAdaptiveGov(bool on)
        {
            if (_tglAdaptive != null)
            {
                _tglAdaptive.Checked = on;
                _tglAdaptive.Invalidate();
            }
        }

        public void SyncHardwareControls(byte muxMask, int curMuxMode, int pendingMuxMode, OmenKeyAction keyAction, bool omenKeySupported)
        {
            _pendingMuxMode = pendingMuxMode;
            _omenKeySupported = omenKeySupported;
            var labels = new List<string>();
            var colors = new List<Color>();
            var vals = new List<int>();
            if ((muxMask & 0x02) != 0) { labels.Add("Hybrid"); colors.Add(Theme.Mint); vals.Add(0); }
            if ((muxMask & 0x04) != 0) { labels.Add("Discrete"); colors.Add(Theme.Amber); vals.Add(1); }
            if ((muxMask & 0x08) != 0) { labels.Add("Optimus"); colors.Add(Theme.Cyan); vals.Add(2); }
            if ((muxMask & 0x01) != 0) { labels.Add("UMA"); colors.Add(Theme.Violet); vals.Add(3); }
            if (labels.Count == 0)
            {
                _segMux.Labels = new[] { "N/A" };
                _segMux.Colors = new[] { Theme.TextMuted };
                _segMux.Locked = true;
                _segMux.SelectedIndex = -1;
                _muxValues = new int[0];
            }
            else
            {
                _muxValues = vals.ToArray();
                _segMux.Labels = labels.ToArray();
                _segMux.Colors = colors.ToArray();
                _segMux.Locked = !HpWmiBios.IsUserAdmin();
                int target = pendingMuxMode >= 0 ? pendingMuxMode : curMuxMode;
                _segMux.SelectedIndex = Array.IndexOf(_muxValues, target);
                int w = Math.Max(Theme.S(180), labels.Count * Theme.S(96));
                _segMux.Width = w;
                _lblOmenKey.Width = Theme.S(76);
                _lblOmenKey.Left = _segMux.Right + Theme.S(14);
                _segOmenKey.Left = _lblOmenKey.Right + Theme.S(4);
                _segOmenKey.Width = Math.Max(Theme.S(270), Math.Min(Theme.S(360), _cardRibbon.Width - _segOmenKey.Left - _btnKeyDaemon.Width - Theme.S(22)));
                _btnKeyDaemon.Left = _segOmenKey.Right + Theme.S(8);
            }
            if (_btnKeyDaemon != null)
            {
                bool on = KeyWatcherHost.IsTaskInstalled();
                string _;
                bool pathTrusted = ScheduledTaskSecurity.ValidateElevatedTaskExecutablePath(Application.ExecutablePath, out _);
                _btnKeyDaemon.Locked = !HpWmiBios.IsUserAdmin() || (!on && (!omenKeySupported || !pathTrusted));
                _btnKeyDaemon.Text = on ? "Key Daemon: ON" : (omenKeySupported ? "Key Daemon: OFF" : "Key Daemon: N/A");
                _btnKeyDaemon.Active = on;
                _btnKeyDaemon.Accent = on ? Theme.Mint : (omenKeySupported ? Theme.TextSub : Theme.TextMuted);
                _btnKeyDaemon.Invalidate();
            }
            _segMux.Invalidate();
            _segOmenKey.SelectedIndex = omenKeySupported ? (int)keyAction : -1;
            _segOmenKey.Locked = !HpWmiBios.IsUserAdmin() || !omenKeySupported;
            _segOmenKey.Invalidate();
            _cardRibbon.Invalidate();
        }

        static void ApplyBiosPillStyle(PillButton b, string prefix, bool sup, bool ro, bool en, bool pending, bool isAdmin)
        {
            if (b == null) return;
            b.Locked = !isAdmin || !sup || ro;
            if (!sup) { b.Text = prefix + ": N/A"; b.Accent = Theme.TextMuted; b.Active = false; }
            else if (pending) { b.Text = prefix + ": " + (en ? "ON (Reboot)" : "OFF (Reboot)"); b.Accent = Theme.Amber; b.Active = true; }
            else { b.Text = prefix + ": " + (en ? "ON" : "OFF"); b.Accent = en ? Theme.Mint : Theme.TextSub; b.Active = en; }
            b.Invalidate();
        }

        public void SyncBiosSettingControls(bool fanSup, bool fanRo, bool fanEn, bool fanPending, bool fnSup, bool fnRo, bool fnEn, bool fnPending, bool isAdmin)
        {
            _fanBiosSup = fanSup; _fanBiosRo = fanRo;
            _fnBiosSup = fnSup; _fnBiosRo = fnRo;
            ApplyBiosPillStyle(_btnBiosFanOn, "BIOS Fan Always On", fanSup, fanRo, fanEn, fanPending, isAdmin);
            ApplyBiosPillStyle(_btnBiosActionKey, "BIOS Action Keys", fnSup, fnRo, fnEn, fnPending, isAdmin);
        }

        void PaintBoundaryAndVault(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var muxRect = new Rectangle(_lblMux.Left - Theme.S(4), _lblMux.Top - Theme.S(2), Math.Max(Theme.S(180), _segMux.Right - _lblMux.Left + Theme.S(8)), _segMux.Height + Theme.S(4));
            using (var gpMux = Theme.RoundRect(muxRect, 5))
            {
                using (var bgMux = new SolidBrush(Color.FromArgb(18, Theme.Amber))) g.FillPath(bgMux, gpMux);
                using (var penMux = new Pen(Color.FromArgb(150, Theme.Amber), 1.15f)) g.DrawPath(penMux, gpMux);
            }
            bool adm = HpWmiBios.IsUserAdmin();
            string pendingNote = _pendingMuxMode >= 0 ? " · MUX reboot pending!" : "";
            string boundaryLine = string.Format("Boundary -> Std: Telemetry, EcoQoS, Hz, Bright  |  Admin ({0}): BIOS Fans, 0x52 MUX, OMEN Key [{1}]{2}",
                adm ? "ACTIVE" : "LOCKED", OmenKeyWatcher.StatusText, pendingNote);
            using (var bt = new SolidBrush(_pendingMuxMode >= 0 ? Theme.Amber : (adm ? Theme.Mint : Theme.Amber)))
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(boundaryLine, _fSub, bt, new RectangleF(Theme.S(14), Theme.S(130), _cardRibbon.Width - Theme.S(28), Theme.S(16)), sf);

            string lastUndo = RollbackVault.UndoStack.Count > 0 ? ("Next Undo: " + RollbackVault.UndoStack[0].Description) : "None queued";
            string vaultLine = string.Format("Rollback Baseline: OrigHz={0} · Bright={1}% · ABM=L{2} · UndoQueue={3} ({4})",
                RollbackVault.OrigRefreshHz, RollbackVault.OrigBrightness, RollbackVault.OrigVariBright, RollbackVault.UndoStack.Count, lastUndo);
            using (var bv = new SolidBrush(Theme.TextSub))
            using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(vaultLine, _fMono, bv, new RectangleF(Theme.S(14), Theme.S(150), _cardRibbon.Width - Theme.S(28), Theme.S(16)), sf);
        }

        public void UpdateData(TelemetrySnapshot s, string footer)
        {
            if (s == null) return;
            _lastSnap = s;
            _cardRibbon.Invalidate();
            _procPanel.Entries = s.TopProcs;
            _procPanel.FooterStatus = footer;
            _procPanel.Invalidate();
        }
    }

    // ==================== THEMED GPU MUX SWITCH CONFIRMATION DIALOG ====================
    sealed class MuxSwitchDialog : Form
    {
        readonly string _title, _badge, _fromName, _fromDetail, _toName, _toDetail, _impact, _warnText;
        readonly Color _fromCol, _toCol;
        bool _dragging;
        Point _dragOffset;
        static readonly Font _fTitle = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        static readonly Font _fBadge = new Font("Consolas", 8.0f, FontStyle.Bold);
        static readonly Font _fBody = new Font("Segoe UI", 8.75f);
        static readonly Font _fWarn = new Font("Segoe UI", 8.0f, FontStyle.Bold);
        static readonly Font _fRoute = new Font("Segoe UI", 9.0f, FontStyle.Bold);
        static readonly Font _fRouteSub = new Font("Consolas", 7.4f);
        PillButton _btnRestart, _btnLater, _btnCancel;
        WindowChromeButton _btnClose;

        public MuxSwitchDialog(int fromMode, int toMode)
            : this("GPU MUX Switch", "WMI 0x52", ModeShort(fromMode), ModeDetail(fromMode), ModeColor(fromMode),
                   ModeShort(toMode), ModeDetail(toMode), ModeColor(toMode), ImpactNote(toMode),
                   "  !  A Windows restart is required before the new display path takes effect.")
        { }

        public MuxSwitchDialog(string title, string badge, string fromName, string fromDetail, Color fromCol,
            string toName, string toDetail, Color toCol, string impact, string warnText)
        {
            _title = title; _badge = badge;
            _fromName = fromName; _fromDetail = fromDetail; _fromCol = fromCol;
            _toName = toName; _toDetail = toDetail; _toCol = toCol;
            _impact = impact; _warnText = warnText;
            Func<int, int> S = Theme.S;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Well;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            KeyPreview = true;
            ClientSize = new Size(S(492), S(268));

            _btnClose = new WindowChromeButton { Kind = 2, Location = new Point(ClientSize.Width - S(40), S(8)), Size = new Size(S(30), S(26)) };
            _btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_btnClose);

            int btnY = ClientSize.Height - S(52);
            int btnH = S(34);
            _btnRestart = new PillButton { Text = "Restart Now", Accent = Theme.Coral, Active = true, Location = new Point(S(20), btnY), Size = new Size(S(142), btnH) };
            _btnRestart.Click += (s, e) => { DialogResult = DialogResult.Yes; Close(); };

            _btnLater = new PillButton { Text = "Apply & Restart Later", Accent = Theme.Mint, Location = new Point(S(172), btnY), Size = new Size(S(186), btnH) };
            _btnLater.Click += (s, e) => { DialogResult = DialogResult.No; Close(); };

            _btnCancel = new PillButton { Text = "Cancel", Accent = Theme.TextSub, Location = new Point(S(368), btnY), Size = new Size(S(104), btnH) };
            _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { _btnRestart, _btnLater, _btnCancel });

            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && e.Y <= S(44)) { _dragging = true; _dragOffset = e.Location; } };
            MouseMove += (s, e) => { if (_dragging) Location = new Point(Location.X + e.X - _dragOffset.X, Location.Y + e.Y - _dragOffset.Y); };
            MouseUp += (s, e) => { _dragging = false; };
        }

        public static DialogResult ShowPrompt(IWin32Window owner, int fromMode, int toMode)
        {
            using (var dlg = new MuxSwitchDialog(fromMode, toMode))
                return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        }

        public static DialogResult ShowBiosOptimizerPrompt(IWin32Window owner, bool curEnabled, bool curActivated, bool wantEnable, double designWh = 0)
        {
            string fullCapShort = designWh > 1.0 ? string.Format("~{0:N0} Wh Cap", designWh) : "Full Cap";
            string fullCapProse = designWh > 1.0 ? string.Format("~{0:N0} Wh capacity", designWh) : "full battery capacity";
            string impact = wantEnable
                ? "Enables HP Adaptive Battery Extender in firmware so EC lowers the full-charge ceiling to protect cell health while plugged in or shut down."
                : ("Disables HP Adaptive Battery Extender in firmware to restore " + fullCapProse + " for max unplugged runtime. OmenDeck's 80% Limit guards only while open.");
            using (var dlg = new MuxSwitchDialog(
                "Adaptive Battery Extender", "BIOS WMI",
                curEnabled ? "Enabled" : "Disabled",
                curActivated ? "Activated" : (curEnabled ? "Idle" : "Full Cap"),
                curEnabled ? Theme.Mint : Theme.Amber,
                wantEnable ? "Enabled" : "Disabled",
                wantEnable ? "EC Guard" : fullCapShort,
                wantEnable ? Theme.Mint : Theme.Amber,
                impact,
                "  !  Restart to apply firmware change (pick Apply & Restart Later to queue with MUX)."))
            {
                return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
            }
        }

        public static DialogResult ShowBiosTogglePrompt(IWin32Window owner, string title, string curSub, string toSub, string impact, bool curEnabled, bool wantEnable)
        {
            using (var dlg = new MuxSwitchDialog(
                title, "BIOS WMI",
                curEnabled ? "Enabled" : "Disabled", curSub, curEnabled ? Theme.Mint : Theme.Amber,
                wantEnable ? "Enabled" : "Disabled", toSub, wantEnable ? Theme.Mint : Theme.Amber,
                impact,
                "  !  Restart Windows to apply BIOS change (or pick Apply & Restart Later to queue)."))
            {
                return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        static string ModeShort(int m)
        {
            if (m == 0) return "Hybrid";
            if (m == 1) return "Discrete";
            if (m == 2) return "Optimus / DDS";
            if (m == 3) return "UMA Only";
            return "Unknown";
        }

        static string ModeDetail(int m)
        {
            if (m == 0) return "iGPU + dGPU D3";
            if (m == 1) return "dGPU Direct";
            if (m == 2) return "Dynamic DDS";
            if (m == 3) return "iGPU Only";
            return "BIOS query";
        }

        static Color ModeColor(int m)
        {
            if (m == 0) return Theme.Mint;
            if (m == 1) return Theme.Amber;
            if (m == 2) return Theme.Cyan;
            if (m == 3) return Theme.Violet;
            return Theme.TextSub;
        }

        static string ImpactNote(int toMode)
        {
            if (toMode == 1) return "Routes your internal display directly to the dedicated GPU for lower latency and peak gaming FPS. Idle battery draw will be noticeably higher.";
            if (toMode == 0) return "Routes your internal display through the integrated GPU so the dedicated GPU can enter D3 sleep during idle.";
            if (toMode == 2) return "Enables dynamic Optimus / DDS routing where supported by your display panel and NVIDIA driver.";
            if (toMode == 3) return "Disables the dedicated GPU output path and runs strictly on integrated graphics for lowest idle power.";
            return "Updates the BIOS display routing register (0x52).";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Func<int, int> S = Theme.S;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Main background + outer crisp hairline frame
            using (var bg = new LinearGradientBrush(ClientRectangle, Theme.CardTop, Theme.CardBot, LinearGradientMode.Vertical))
                g.FillRectangle(bg, ClientRectangle);
            using (var topBar = new SolidBrush(Theme.Well))
                g.FillRectangle(topBar, new Rectangle(0, 0, ClientSize.Width, S(42)));
            using (var accLine = new SolidBrush(Theme.Cyan))
                g.FillRectangle(accLine, new Rectangle(0, 0, ClientSize.Width, S(2)));
            using (var sep = new Pen(Theme.Border))
                g.DrawLine(sep, 0, S(42), ClientSize.Width, S(42));
            using (var border = new Pen(Theme.BorderHi, 1f))
                g.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);

            // Title bar text + badge
            using (var dot = new SolidBrush(Theme.Amber))
                g.FillEllipse(dot, S(18), S(17), S(8), S(8));
            using (var bt = new SolidBrush(Theme.Text))
                g.DrawString(_title, _fTitle, bt, new PointF(S(34), S(11)));
            int titleW = (int)Math.Ceiling(g.MeasureString(_title, _fTitle).Width);
            int badgeW = (int)Math.Ceiling(g.MeasureString(_badge, _fBadge).Width) + S(16);
            using (var bb = new SolidBrush(Color.FromArgb(46, Theme.Cyan)))
            using (var bp = new Pen(Color.FromArgb(120, Theme.Cyan)))
            using (var btxt = new SolidBrush(Theme.Amber))
            {
                var br = new Rectangle(S(42) + titleW, S(12), badgeW, S(20));
                g.FillRectangle(bb, br); g.DrawRectangle(bp, br);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(_badge, _fBadge, btxt, br, sf);
            }

            // Route card: FROM -> TO
            var rCard = new Rectangle(S(20), S(56), ClientSize.Width - S(40), S(60));
            using (var wb = new SolidBrush(Theme.Well))
            using (var wp = new Pen(Theme.BorderHi))
            {
                g.FillRectangle(wb, rCard);
                g.DrawRectangle(wp, rCard);
            }

            int boxW = S(194);
            int boxH = S(42);
            var fromBox = new Rectangle(rCard.Left + S(10), rCard.Top + S(9), boxW, boxH);
            var toBox = new Rectangle(rCard.Right - S(10) - boxW, rCard.Top + S(9), boxW, boxH);
            DrawRouteBox(g, fromBox, "CURRENT", _fromName, _fromDetail, _fromCol, false);
            DrawRouteBox(g, toBox, "SWITCH TO", _toName, _toDetail, _toCol, true);

            // Arrow between boxes
            int ax1 = fromBox.Right + S(12);
            int ax2 = toBox.Left - S(12);
            int ay = rCard.Top + rCard.Height / 2;
            using (var ap = new Pen(Theme.Cyan, 2f) { EndCap = LineCap.ArrowAnchor })
                g.DrawLine(ap, ax1, ay, ax2, ay);

            // Impact description
            using (var bt = new SolidBrush(Theme.TextSub))
                g.DrawString(_impact, _fBody, bt, new RectangleF(S(20), S(128), ClientSize.Width - S(40), S(42)));

            // Reboot callout pill
            var warnBox = new Rectangle(S(20), S(176), ClientSize.Width - S(40), S(28));
            using (var wb = new SolidBrush(Color.FromArgb(30, Theme.Amber)))
            using (var wp = new Pen(Color.FromArgb(115, Theme.Amber)))
            using (var wt = new SolidBrush(Theme.Amber))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.FillRectangle(wb, warnBox);
                g.DrawRectangle(wp, warnBox);
                g.DrawString(_warnText, _fWarn, wt, warnBox, sf);
            }
        }

        void DrawRouteBox(Graphics g, Rectangle r, string tag, string name, string sub, Color col, bool highlight)
        {
            Func<int, int> S = Theme.S;
            using (var bg = new SolidBrush(highlight ? Color.FromArgb(26, col) : Theme.BtnBase))
            using (var p = new Pen(highlight ? col : Theme.Border))
            {
                g.FillRectangle(bg, r);
                g.DrawRectangle(p, r);
            }
            using (var bTag = new SolidBrush(highlight ? col : Theme.TextMuted))
                g.DrawString(tag, _fRouteSub, bTag, new PointF(r.Left + S(10), r.Top + S(4)));
            using (var bName = new SolidBrush(Theme.Text))
                g.DrawString(name, _fRoute, bName, new PointF(r.Left + S(10), r.Top + S(18)));
            using (var bSub = new SolidBrush(Theme.TextSub))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(sub, _fRouteSub, bSub, new RectangleF(r.Left + S(62), r.Top + S(4), r.Width - S(70), S(14)), sf);
        }

        public void RenderPreviewToPng(string path)
        {
            Show(); PerformLayout(); Application.DoEvents();
            using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            Close();
        }
    }

    // ==================== TAB 6: KEYBOARD 4-ZONE RGB STUDIO ====================
    sealed class KeyboardRgbView : Panel
    {
        public event Action<string> StatusMsg;
        public event Action BacklightStateChanged;

        ObsidianCard _cardDeck, _cardMixer;
        SegmentedBar _segZone;
        SleekSlider _sldR, _sldG, _sldB;
        PillButton _btnApply, _btnPower, _btnPicker, _btnRead;
        readonly Color[] _zones = new[]
        {
            Color.FromArgb(255, 158, 44),
            Color.FromArgb(255, 158, 44),
            Color.FromArgb(255, 158, 44),
            Color.FromArgb(255, 158, 44)
        };
        int _selectedZone = 0; // 0 = All 4, 1..4 = Z1..Z4
        bool _kbdOn = true;
        bool _rgbSupported = false;
        int _kbdType = 0;
        string _hwStatus = "Probing 0x20009...";
        readonly Rectangle[] _zoneHit = new Rectangle[4];
        static readonly Font _fBig = Theme.FBigCompact;
        static readonly Font _fSub = Theme.FLine;
        static readonly Font _fMono = Theme.FMono;
        static readonly Font _fMicro = Theme.FStripLbl;
        bool _suppressSliders = false;

        public KeyboardRgbView()
        {
            BackColor = Theme.Canvas;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Theme.Canvas };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            _cardDeck = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "4-Zone Keyboard Backlight Preview · Click Any Zone to Select", Accent = Theme.Amber, Margin = new Padding(0, 0, 0, Theme.S(8)) };
            _btnRead = new PillButton { Text = "Read HW", Accent = Theme.Cyan, Size = new Size(Theme.S(82), Theme.S(24)) };
            _btnRead.Click += (s, e) => { ProbeFromHardware(); if (StatusMsg != null) StatusMsg("Keyboard probe: " + _hwStatus); };
            _btnPower = new PillButton { Text = "Light: ON", Accent = Theme.Mint, Active = true, Locked = !HpWmiBios.IsUserAdmin(), Size = new Size(Theme.S(92), Theme.S(24)) };
            _btnPower.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!HpWmiBios.IsUserAdmin() ? "Administrator required for keyboard backlight control." : "Keyboard WMI backlight control unavailable on this board."); };
            _btnPower.Click += (s, e) => ToggleMasterPower();
            _cardDeck.Controls.AddRange(new Control[] { _btnRead, _btnPower });
            _cardDeck.Resize += (s, e) =>
            {
                _btnPower.Location = new Point(_cardDeck.Width - _btnPower.Width - Theme.S(12), Theme.S(7));
                _btnRead.Location = new Point(_btnPower.Left - _btnRead.Width - Theme.S(6), Theme.S(7));
            };
            _cardDeck.MouseClick += (s, e) =>
            {
                for (int z = 0; z < 4; z++)
                {
                    if (_zoneHit[z].Contains(e.Location))
                    {
                        _selectedZone = z + 1;
                        _segZone.SelectedIndex = z + 1; _segZone.Invalidate();
                        LoadSlidersFromSelection();
                        _cardDeck.Invalidate(); _cardMixer.Invalidate();
                        return;
                    }
                }
            };
            _cardDeck.Paint += PaintKeyboardDeck;

            _cardMixer = new ObsidianCard { Dock = DockStyle.Fill, HeaderText = "Zone Color Mixer & Instant Presets (WMI 0x20009 / 0x03)", Accent = Theme.Cyan, Margin = Padding.Empty };
            _segZone = new SegmentedBar
            {
                Labels = new[] { "All 4 Zones", "Z1 · Left", "Z2 · Mid-L", "Z3 · Mid-R", "Z4 · Right" },
                Colors = new[] { Theme.Amber, Theme.Cyan, Theme.Cyan, Theme.Cyan, Theme.Cyan },
                SelectedIndex = 0,
                Location = new Point(Theme.S(14), Theme.S(36)),
                Size = new Size(Theme.S(460), Theme.S(26))
            };
            _segZone.SegmentClicked += idx =>
            {
                _selectedZone = idx;
                _segZone.SelectedIndex = idx; _segZone.Invalidate();
                LoadSlidersFromSelection();
                _cardDeck.Invalidate(); _cardMixer.Invalidate();
            };

            _sldR = new SleekSlider { Location = new Point(Theme.S(30), Theme.S(74)), Size = new Size(Theme.S(344), Theme.S(24)), Minimum = 0, Maximum = 255, Value = 255, FormatSuffix = "", Accent = Theme.Coral };
            _sldG = new SleekSlider { Location = new Point(Theme.S(30), Theme.S(102)), Size = new Size(Theme.S(344), Theme.S(24)), Minimum = 0, Maximum = 255, Value = 158, FormatSuffix = "", Accent = Theme.Mint };
            _sldB = new SleekSlider { Location = new Point(Theme.S(30), Theme.S(130)), Size = new Size(Theme.S(344), Theme.S(24)), Minimum = 0, Maximum = 255, Value = 44, FormatSuffix = "", Accent = Color.FromArgb(88, 176, 255) };
            EventHandler onRgb = (s, e) => { if (!_suppressSliders) { ApplySliderColorToSelection(); } };
            _sldR.ValueLiveChanged += onRgb; _sldG.ValueLiveChanged += onRgb; _sldB.ValueLiveChanged += onRgb;

            _btnPicker = new PillButton { Text = "Color Picker...", Accent = Theme.Violet, Location = new Point(Theme.S(14), Theme.S(168)), Size = new Size(Theme.S(120), Theme.S(27)) };
            _btnPicker.Click += (s, e) =>
            {
                using (var cd = new ColorDialog { Color = CurrentColor(), FullOpen = true })
                {
                    if (cd.ShowDialog() == DialogResult.OK)
                    {
                        SetSelectionColor(cd.Color);
                        LoadSlidersFromSelection();
                        _cardDeck.Invalidate(); _cardMixer.Invalidate();
                    }
                }
            };
            _btnApply = new PillButton { Text = "Apply Colors to Keyboard", Accent = Theme.Amber, Active = true, Locked = !HpWmiBios.IsUserAdmin(), Location = new Point(Theme.S(142), Theme.S(168)), Size = new Size(Theme.S(232), Theme.S(27)) };
            _btnApply.LockedClick += (s, e) => { if (StatusMsg != null) StatusMsg(!HpWmiBios.IsUserAdmin() ? "Administrator required for 4-Zone RGB control." : ("4-Zone RGB unsupported on this board (" + _hwStatus + ").")); };
            _btnApply.Click += (s, e) => CommitColorsToHardware();

            // 8 one-click mood presets on the right side
            var presets = new[]
            {
                new { Name = "Amber",  Cols = new[] { Color.FromArgb(255,158,44), Color.FromArgb(255,158,44), Color.FromArgb(255,158,44), Color.FromArgb(255,158,44) }, Acc = Theme.Amber },
                new { Name = "White",  Cols = new[] { Color.FromArgb(255,255,255), Color.FromArgb(255,255,255), Color.FromArgb(255,255,255), Color.FromArgb(255,255,255) }, Acc = Theme.Text },
                new { Name = "Ember",  Cols = new[] { Color.FromArgb(255,91,70), Color.FromArgb(255,158,44), Color.FromArgb(255,192,105), Color.FromArgb(255,91,70) }, Acc = Theme.Coral },
                new { Name = "Matrix", Cols = new[] { Color.FromArgb(32,255,96), Color.FromArgb(32,255,96), Color.FromArgb(32,255,96), Color.FromArgb(32,255,96) }, Acc = Theme.Mint },
                new { Name = "Sunset", Cols = new[] { Color.FromArgb(255,48,80), Color.FromArgb(255,122,40), Color.FromArgb(255,184,48), Color.FromArgb(128,48,255) }, Acc = Theme.Amber },
                new { Name = "Ice",    Cols = new[] { Color.FromArgb(56,189,248), Color.FromArgb(99,102,241), Color.FromArgb(56,189,248), Color.FromArgb(34,211,238) }, Acc = Color.FromArgb(56,189,248) },
                new { Name = "Cyber",  Cols = new[] { Color.FromArgb(255,0,128), Color.FromArgb(121,40,202), Color.FromArgb(0,112,243), Color.FromArgb(0,223,216) }, Acc = Color.FromArgb(255,0,128) },
                new { Name = "Off",    Cols = new[] { Color.FromArgb(0,0,0), Color.FromArgb(0,0,0), Color.FromArgb(0,0,0), Color.FromArgb(0,0,0) }, Acc = Theme.TextSub }
            };
            var pBtns = new PillButton[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                var pr = presets[i];
                var b = new PillButton { Text = pr.Name, Accent = pr.Acc, Size = new Size(Theme.S(92), Theme.S(27)) };
                b.Click += (s, e) =>
                {
                    if (pr.Name == "Off")
                    {
                        if (!HpWmiBios.IsUserAdmin()) { if (StatusMsg != null) StatusMsg("Requires Administrator."); return; }
                        if (HpWmiBios.SetKeyboardBacklight(false))
                        {
                            _kbdOn = false; SyncPowerBtn();
                            HardwareProbe.InvalidateSlowCaches();
                            if (BacklightStateChanged != null) BacklightStateChanged();
                            _cardDeck.Invalidate(); _cardMixer.Invalidate();
                            if (StatusMsg != null) StatusMsg("Keyboard backlight turned OFF.");
                        }
                        else if (StatusMsg != null) StatusMsg("Keyboard backlight OFF rejected (" + _hwStatus + ").");
                        return;
                    }
                    for (int z = 0; z < 4; z++) _zones[z] = pr.Cols[z];
                    LoadSlidersFromSelection();
                    _cardDeck.Invalidate(); _cardMixer.Invalidate();
                    if (!_kbdOn && HpWmiBios.IsUserAdmin()) { HpWmiBios.SetKeyboardBacklight(true); _kbdOn = true; SyncPowerBtn(); }
                    CommitColorsToHardware();
                };
                pBtns[i] = b;
                _cardMixer.Controls.Add(b);
            }

            _cardMixer.Controls.AddRange(new Control[] { _segZone, _sldR, _sldG, _sldB, _btnPicker, _btnApply });
            _cardMixer.Resize += (s, e) =>
            {
                int leftW = Math.Max(Theme.S(340), (int)(_cardMixer.Width * 0.48));
                _segZone.Width = Math.Min(_cardMixer.Width - Theme.S(28), Math.Max(Theme.S(360), leftW));
                _sldR.Width = leftW - Theme.S(46); _sldG.Width = _sldR.Width; _sldB.Width = _sldR.Width;
                _btnApply.Width = Math.Max(Theme.S(160), leftW - Theme.S(16) - _btnPicker.Width - Theme.S(8));
                int px0 = leftW + Theme.S(24);
                int pw = Math.Max(Theme.S(76), (_cardMixer.Width - px0 - Theme.S(26)) / 2);
                for (int i = 0; i < pBtns.Length; i++)
                {
                    pBtns[i].Size = new Size(pw, Theme.S(28));
                    pBtns[i].Location = new Point(px0 + (i % 2) * (pw + Theme.S(8)), Theme.S(68) + (i / 2) * Theme.S(36));
                }
            };
            _cardMixer.Paint += PaintMixerOverlay;

            root.Controls.Add(_cardDeck, 0, 0);
            root.Controls.Add(_cardMixer, 0, 1);
            Controls.Add(root);

            var saved = HpWmiBios.LoadRgbColors();
            if (saved != null) for (int z = 0; z < 4; z++) _zones[z] = saved[z];
            LoadSlidersFromSelection();
        }

        public void ProbeFromHardware()
        {
            if (!HpWmiBios.IsUserAdmin())
            {
                _rgbSupported = false; _hwStatus = "Administrator required for 0x20009 RGB control.";
                _btnApply.Locked = true; _btnPower.Locked = true;
                _cardDeck.Invalidate(); return;
            }
            bool sup, on; string lbl;
            HpWmiBios.GetBacklightState(out sup, out on, out lbl);
            _kbdOn = on;
            Color[] hw; int type; string st;
            _rgbSupported = HpWmiBios.GetRgbZones(out hw, out type, out st);
            _kbdType = type; _hwStatus = st + "  ·  " + lbl;
            if (_rgbSupported && hw != null)
            {
                for (int z = 0; z < 4; z++) _zones[z] = hw[z];
                LoadSlidersFromSelection();
            }
            _btnApply.Locked = !_rgbSupported;
            _btnPower.Locked = !sup;
            SyncPowerBtn();
            _cardDeck.Invalidate(); _cardMixer.Invalidate();
        }

        void SyncPowerBtn()
        {
            _btnPower.Text = _kbdOn ? "Light: ON" : "Light: OFF";
            _btnPower.Active = _kbdOn;
            _btnPower.Accent = _kbdOn ? Theme.Mint : Theme.TextSub;
            _btnPower.Invalidate();
        }

        void ToggleMasterPower()
        {
            if (!HpWmiBios.IsUserAdmin()) { if (StatusMsg != null) StatusMsg("Requires Administrator."); return; }
            bool target = !_kbdOn;
            if (HpWmiBios.SetKeyboardBacklight(target))
            {
                _kbdOn = target; SyncPowerBtn();
                HardwareProbe.InvalidateSlowCaches();
                if (BacklightStateChanged != null) BacklightStateChanged();
                if (StatusMsg != null) StatusMsg("Keyboard backlight -> " + (target ? "ON" : "OFF"));
            }
            else if (StatusMsg != null) StatusMsg("Keyboard backlight toggle rejected (rc=" + HpWmiBios.LastReturnCode + ").");
            _cardDeck.Invalidate();
        }

        Color CurrentColor() { return _selectedZone == 0 ? _zones[0] : _zones[_selectedZone - 1]; }
        void SetSelectionColor(Color c)
        {
            if (_selectedZone == 0) for (int z = 0; z < 4; z++) _zones[z] = c;
            else _zones[_selectedZone - 1] = c;
        }
        void LoadSlidersFromSelection()
        {
            _suppressSliders = true;
            var c = CurrentColor();
            _sldR.Value = c.R; _sldG.Value = c.G; _sldB.Value = c.B;
            _suppressSliders = false;
        }
        void ApplySliderColorToSelection()
        {
            SetSelectionColor(Color.FromArgb(_sldR.Value, _sldG.Value, _sldB.Value));
            _cardDeck.Invalidate(); _cardMixer.Invalidate();
        }
        void CommitColorsToHardware()
        {
            if (!_rgbSupported) { if (StatusMsg != null) StatusMsg("4-Zone RGB unsupported on this board (" + _hwStatus + ")."); return; }
            string d;
            bool ok = HpWmiBios.SetRgbZones(_zones, out d);
            if (ok && !_kbdOn) { HpWmiBios.SetKeyboardBacklight(true); _kbdOn = true; SyncPowerBtn(); }
            if (BacklightStateChanged != null) BacklightStateChanged();
            if (StatusMsg != null) StatusMsg(ok ? ("4-Zone RGB: " + d) : ("4-Zone RGB failed: " + d));
            _cardDeck.Invalidate(); _cardMixer.Invalidate();
        }

        void PaintKeyboardDeck(object sender, PaintEventArgs e)
        {
            if (_cardDeck == null || _cardDeck.IsDisposed || _cardDeck.Width <= 50 || _cardDeck.Height <= 80) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (var bs = new SolidBrush(_rgbSupported ? Theme.Mint : Theme.Amber))
                g.DrawString(_hwStatus, _fSub, bs, Theme.S(14), Theme.S(36));

            var deck = new Rectangle(Theme.S(20), Theme.S(60), _cardDeck.Width - Theme.S(40), Math.Max(Theme.S(100), _cardDeck.Height - Theme.S(78)));
            using (var gp = Theme.RoundRect(deck, 10))
            {
                using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var bd = new Pen(Theme.BorderHi, 1.2f)) g.DrawPath(bd, gp);
            }

            int pad = Theme.S(14), gap = Theme.S(6);
            int zw = (deck.Width - pad * 2 - gap * 3) / 4;
            int zh = deck.Height - pad * 2;
            string[] zNames = new[] { "ZONE 1 · ESC/WASD", "ZONE 2 · CENTER-L", "ZONE 3 · CENTER-R", "ZONE 4 · ARROWS/NUM" };
            for (int z = 0; z < 4; z++)
            {
                var zr = new Rectangle(deck.X + pad + z * (zw + gap), deck.Y + pad, zw, zh);
                _zoneHit[z] = zr;
                Color c = _kbdOn ? _zones[z] : Color.FromArgb(40, 32, 22);
                bool sel = (_selectedZone == 0 || _selectedZone == z + 1);
                using (var gp = Theme.RoundRect(zr, 7))
                {
                    using (var br = new LinearGradientBrush(zr, Color.FromArgb(_kbdOn ? 92 : 30, c), Color.FromArgb(_kbdOn ? 24 : 10, c), 90f))
                        g.FillPath(br, gp);
                    using (var pen = new Pen(sel ? c : Theme.Border, sel ? 1.8f : 1f))
                        g.DrawPath(pen, gp);
                }

                // Stylized keycap rows glowing with the zone color
                int rows = 4, cols = 4, kp = Theme.S(8), kg = Theme.S(5);
                int kw = Math.Max(Theme.S(8), (zr.Width - kp * 2 - kg * (cols - 1)) / cols);
                int kh = Math.Max(Theme.S(8), (zr.Height - Theme.S(34) - kg * (rows - 1)) / rows);
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < cols; k++)
                    {
                        var kr = new Rectangle(zr.X + kp + k * (kw + kg), zr.Y + Theme.S(10) + r * (kh + kg), kw, kh);
                        using (var kgp = Theme.RoundRect(kr, 3))
                        {
                            using (var kb = new SolidBrush(Color.FromArgb(20, 16, 12))) g.FillPath(kb, kgp);
                            using (var kpen = new Pen(Color.FromArgb(_kbdOn ? 165 : 50, c), 1f)) g.DrawPath(kpen, kgp);
                        }
                    }

                string hex = string.Format("#{0:X2}{1:X2}{2:X2}", _zones[z].R, _zones[z].G, _zones[z].B);
                using (var bt = new SolidBrush(Theme.Text))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(zNames[z] + " · " + hex, _fMicro, bt, new RectangleF(zr.X + 4, zr.Bottom - Theme.S(19), zr.Width - 8, Theme.S(16)), sf);
            }
        }

        void PaintMixerOverlay(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var c = CurrentColor();
            string label = string.Format("R {0}  ·  G {1}  ·  B {2}  ·  #{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
            int leftW = Math.Max(Theme.S(340), (int)(_cardMixer.Width * 0.48));
            int px0 = leftW + Theme.S(24);
            using (var bR = new SolidBrush(Theme.Coral)) g.DrawString("R", _fMono, bR, Theme.S(14), Theme.S(78));
            using (var bG = new SolidBrush(Theme.Mint)) g.DrawString("G", _fMono, bG, Theme.S(14), Theme.S(106));
            using (var bB = new SolidBrush(Color.FromArgb(88, 176, 255))) g.DrawString("B", _fMono, bB, Theme.S(14), Theme.S(134));
            using (var bh = new SolidBrush(Theme.TextMuted))
                g.DrawString("INSTANT MOOD PRESETS (APPLIES & VERIFIES):", _fMicro, bh, px0, Theme.S(46));
            int swY = Theme.S(212);
            using (var bl = new SolidBrush(Theme.TextSub))
                g.DrawString(label, _fMono, bl, Theme.S(14), swY + Theme.S(2));
            var sw = new Rectangle(Math.Max(Theme.S(14), leftW - Theme.S(96)), swY, Theme.S(80), Theme.S(20));
            using (var gp = Theme.RoundRect(sw, 4))
            {
                using (var br = new SolidBrush(c)) g.FillPath(br, gp);
                using (var bd = new Pen(Theme.BorderHi, 1f)) g.DrawPath(bd, gp);
            }
        }
    }

    // ==================== COMPACT SYSTEM TRAY QUICK FLYOUT POPUP ====================
    sealed class TrayFlyoutForm : Form
    {
        public event Action<int> ThermalPresetClicked; // 0=Eco, 1=Auto, 2=Perf, 3=MaxFan
        public event Action ToggleHzClicked;
        public event Action ToggleKbdClicked;
        public event Action SleepGpuClicked;
        public event Action MaxBatteryClicked;
        public event Action OpenFullDeckClicked;
        public event Action FlyoutClosed;

        public bool SuppressDeactivate = false;
        public DateTime LastDeactivateUtc = DateTime.MinValue;
        TelemetrySnapshot _snap;
        uint _lowHz = 60, _highHz = 144;
        string _statusLine = "Esc or click outside to close · Double-click tray for Full Deck";
        bool _fanSupported = true;

        WindowChromeButton _btnClose;
        SegmentedBar _segMode;
        PillButton _btnHz, _btnKbd, _btnGpuSleep, _btnOpenDeck, _btnMaxBatt;

        static readonly Font _fTitle = Theme.FTitle;
        static readonly Font _fBig = Theme.FBig;
        static readonly Font _fSub = Theme.FStripSmall;
        static readonly Font _fMicro = Theme.FStripLbl;

        public TrayFlyoutForm()
        {
            Func<int, int> S = Theme.S;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Canvas;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            ClientSize = new Size(S(348), S(308));

            int pad = S(12), innerW = ClientSize.Width - pad * 2, halfW = (innerW - S(8)) / 2;

            _btnClose = new WindowChromeButton { Kind = 2, Location = new Point(ClientSize.Width - S(34), S(7)), Size = new Size(S(24), S(22)) };
            _btnClose.Click += (s, e) => CloseFlyout();

            _segMode = new SegmentedBar
            {
                Location = new Point(pad, S(130)),
                Size = new Size(innerW, S(28)),
                Labels = new[] { "Eco", "Auto", "Perf", "Max Fan" },
                Colors = new[] { Theme.Mint, Theme.Cyan, Theme.Amber, Theme.Coral },
                SelectedIndex = 1
            };
            _segMode.LockedClick += (s, e) => SetStatus(!HpWmiBios.IsUserAdmin() ? "Fans require Administrator (Unlock in Full Deck)." : "HP OMEN/Victus Fan WMI unavailable on this board.");
            _segMode.SegmentClicked += idx => { if (ThermalPresetClicked != null) ThermalPresetClicked(idx); };

            _btnHz = new PillButton { Text = "60 / 144 Hz", Accent = Theme.Cyan, Location = new Point(pad, S(166)), Size = new Size(halfW, S(28)) };
            _btnHz.LockedClick += (s, e) => SetStatus("Panel exposes a single fixed refresh rate.");
            _btnHz.Click += (s, e) => { if (ToggleHzClicked != null) ToggleHzClicked(); };

            _btnKbd = new PillButton { Text = "Kbd Light: --", Accent = Theme.Amber, Location = new Point(pad + halfW + S(8), S(166)), Size = new Size(innerW - halfW - S(8), S(28)) };
            _btnKbd.LockedClick += (s, e) => SetStatus(!HpWmiBios.IsUserAdmin() ? "Keyboard control requires Administrator." : "Keyboard WMI backlight unavailable on this model.");
            _btnKbd.Click += (s, e) => { if (ToggleKbdClicked != null) ToggleKbdClicked(); };

            _btnGpuSleep = new PillButton { Text = "Sleep dGPU -> D3", Accent = Theme.Violet, Location = new Point(pad, S(202)), Size = new Size(halfW, S(28)) };
            _btnGpuSleep.Click += (s, e) => { if (SleepGpuClicked != null) SleepGpuClicked(); };

            _btnOpenDeck = new PillButton { Text = "Open Full Deck", Accent = Theme.Cyan, Active = true, Location = new Point(pad + halfW + S(8), S(202)), Size = new Size(innerW - halfW - S(8), S(28)) };
            _btnOpenDeck.Click += (s, e) => { CloseFlyout(); if (OpenFullDeckClicked != null) OpenFullDeckClicked(); };

            _btnMaxBatt = new PillButton { Text = "1-Click Max Battery Saver", Accent = Theme.Mint, Active = true, Location = new Point(pad, S(238)), Size = new Size(innerW, S(30)) };
            _btnMaxBatt.Click += (s, e) => { if (MaxBatteryClicked != null) MaxBatteryClicked(); };

            Controls.AddRange(new Control[] { _btnClose, _segMode, _btnHz, _btnKbd, _btnGpuSleep, _btnOpenDeck, _btnMaxBatt });

            Deactivate += (s, e) => { if (!SuppressDeactivate && !IsDisposed && Visible) { LastDeactivateUtc = DateTime.UtcNow; CloseFlyout(); } };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1; NativeWin32.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                int roundPref = 2; NativeWin32.DwmSetWindowAttribute(Handle, 33, ref roundPref, 4);
                int borderCol = 0x0017212A; NativeWin32.DwmSetWindowAttribute(Handle, 34, ref borderCol, 4);
            }
            catch { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { CloseFlyout(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        public void PositionNearAnchor(Point anchorScreen)
        {
            var wa = Screen.FromPoint(anchorScreen).WorkingArea;
            int x = Math.Max(wa.Left + Theme.S(8), Math.Min(wa.Right - Width - Theme.S(8), anchorScreen.X - Width / 2));
            int y;
            if (anchorScreen.Y >= wa.Bottom - Theme.S(12)) y = wa.Bottom - Height - Theme.S(10);
            else if (anchorScreen.Y <= wa.Top + Theme.S(12)) y = wa.Top + Theme.S(10);
            else y = Math.Max(wa.Top + Theme.S(10), Math.Min(wa.Bottom - Height - Theme.S(10), anchorScreen.Y - Height / 2));
            Location = new Point(x, y);
        }

        public void SetStatus(string msg)
        {
            if (!string.IsNullOrEmpty(msg)) _statusLine = msg;
            Invalidate();
        }

        public void CloseFlyout()
        {
            if (IsDisposed || !Visible) return;
            Hide();
            if (FlyoutClosed != null) FlyoutClosed();
        }

        public void SyncState(TelemetrySnapshot s, uint lowHz, uint highHz, int thermalModeIdx, bool maxFanRequested, bool profileFloorActive, bool manualFanActive, string statusMsg = null)
        {
            _snap = s;
            _lowHz = lowHz;
            _highHz = highHz;
            if (!string.IsNullOrEmpty(statusMsg)) _statusLine = statusMsg;

            bool isAdmin = HpWmiBios.IsUserAdmin();
            bool hasWmi = s != null ? s.HasHpGamingWmi : HpWmiBios.HasGamingWmiSchema();
            _fanSupported = hasWmi && (!isAdmin || (s != null ? s.FanControlSupported : HpWmiBios.FanControlSupported));

            _segMode.Locked = !isAdmin || !_fanSupported;
            if (maxFanRequested || (s != null && s.MaxFan == 1)) _segMode.SelectedIndex = 3;
            else if (profileFloorActive) _segMode.SelectedIndex = (thermalModeIdx == 0) ? 0 : (thermalModeIdx == 2 ? 2 : 1);
            else if (!manualFanActive) _segMode.SelectedIndex = (thermalModeIdx == 0) ? 0 : (thermalModeIdx == 2 ? 2 : 1);
            else _segMode.SelectedIndex = -1;
            _segMode.Invalidate();

            uint curHz = (s != null && s.RefreshHz > 0) ? s.RefreshHz : _highHz;
            bool fixedHz = (_highHz == _lowHz);
            _btnHz.Locked = fixedHz;
            _btnHz.Text = fixedHz ? (curHz + " Hz (Fixed)") : (curHz <= _lowHz + 12 ? (_lowHz + " Hz -> " + _highHz + " Hz") : (_highHz + " Hz -> " + _lowHz + " Hz"));
            _btnHz.Active = !fixedHz && curHz <= _lowHz + 12;
            _btnHz.Accent = _btnHz.Active ? Theme.Mint : Theme.Cyan;
            _btnHz.Invalidate();

            bool kbdSup = s != null && s.BacklightSupported;
            bool kbdOn = s != null && s.BacklightOn;
            _btnKbd.Locked = !isAdmin || !hasWmi || !kbdSup;
            _btnKbd.Text = !hasWmi ? "Kbd: N/A" : (!isAdmin ? "Kbd (Admin)" : (!kbdSup ? "Kbd: N/A" : (kbdOn ? "Kbd Light: ON" : "Kbd Light: OFF")));
            _btnKbd.Active = kbdSup && kbdOn;
            _btnKbd.Accent = _btnKbd.Active ? Theme.Amber : Theme.TextSub;
            _btnKbd.Invalidate();

            bool hasDgpu = s != null && s.RtxPresent;
            bool dgpuAwake = hasDgpu && s.RtxDState != "D3";
            _btnGpuSleep.Text = !hasDgpu ? "Pin UI -> iGPU" : (dgpuAwake ? "Sleep dGPU -> D3" : "dGPU: D3 Sleep (Pin)");
            bool coldOrPin = hasDgpu ? !dgpuAwake : (s != null && s.ExplorerPinnedIGpu);
            _btnGpuSleep.Active = coldOrPin || dgpuAwake;
            _btnGpuSleep.Accent = !hasDgpu ? Theme.Violet : (dgpuAwake ? Theme.Coral : Theme.Mint);
            _btnGpuSleep.Invalidate();

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (IsDisposed || Width < 60 || Height < 60) return;
            Func<int, int> S = Theme.S;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var bgRect = new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            using (var bg = new LinearGradientBrush(bgRect, Theme.CardTop, Theme.CardBot, 90f)) g.FillRectangle(bg, bgRect);
            using (var hdrBg = new SolidBrush(Theme.Well)) g.FillRectangle(hdrBg, 0, 0, ClientSize.Width, S(37));
            using (var topAcc = new LinearGradientBrush(new Rectangle(0, 0, ClientSize.Width, S(2)), Theme.Cyan, Theme.Mint, 0f)) g.FillRectangle(topAcc, 0, 0, ClientSize.Width, S(2));
            using (var sep = new Pen(Theme.Border, 1f)) g.DrawLine(sep, 0, S(37), ClientSize.Width, S(37));
            using (var frame = new Pen(Theme.BorderHi, 1f)) g.DrawRectangle(frame, bgRect);

            using (var dot = new SolidBrush(Theme.Cyan)) g.FillEllipse(dot, S(12), S(14), S(8), S(8));
            using (var bHdr = new SolidBrush(Theme.Text)) g.DrawString("OMEN DECK · QUICK", _fTitle, bHdr, S(25), S(11));

            var s = _snap;
            string modeTxt = s == null ? "PROBE" : (!s.BatteryPresent ? "AC DESK" : (s.AcOnLine ? (s.Charging ? "AC CHG" : "AC FULL") : string.Format("BAT {0:N0}%", s.BattPct)));
            Color modeCol = s == null ? Theme.TextSub : (s.AcOnLine ? (s.Charging ? Theme.Amber : Theme.Cyan) : Theme.Mint);
            using (var bMode = new SolidBrush(modeCol))
            using (var sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(modeTxt, _fMicro, bMode, new RectangleF(S(160), S(9), ClientSize.Width - S(202), S(20)), sfR);

            int pad = S(12), cardW = (ClientSize.Width - pad * 2 - S(8)) / 2, cardH = S(76);
            var rPwr = new Rectangle(pad, S(45), cardW, cardH);
            var rThm = new Rectangle(pad + cardW + S(8), S(45), ClientSize.Width - pad * 2 - cardW - S(8), cardH);
            DrawSummaryCard(g, rPwr, Theme.Cyan);
            DrawSummaryCard(g, rThm, Theme.Amber);

            using (var bMicro = new SolidBrush(Theme.TextMuted))
            {
                g.DrawString("POWER & WATT", _fMicro, bMicro, rPwr.X + S(10), rPwr.Y + S(7));
                g.DrawString("THERMAL & FANS", _fMicro, bMicro, rThm.X + S(10), rThm.Y + S(7));
            }

            if (s != null)
            {
                double battW = Math.Abs(s.BattWatts);
                double siW = s.ApuAsicW > 0 ? s.ApuAsicW : (!double.IsNaN(s.CpuPkgW) ? s.CpuPkgW : -1);
                string pwrVal; Color pwrCol;
                if (!s.BatteryPresent)
                {
                    pwrVal = siW >= 0 ? string.Format("{0:N1} W Pkg", siW) : "AC Idle";
                    pwrCol = Theme.Cyan;
                }
                else if (!s.AcOnLine)
                {
                    pwrVal = string.Format("-{0:N1} W", battW);
                    pwrCol = battW <= 9.5 ? Theme.Mint : battW <= 14.0 ? Theme.Amber : Theme.Coral;
                }
                else if (s.Charging && s.BattWatts > 0.2)
                {
                    pwrVal = string.Format("+{0:N1} W", s.BattWatts);
                    pwrCol = Theme.Amber;
                }
                else
                {
                    pwrVal = siW >= 0 ? (s.ApuAsicW > 0 ? (s.ApuAsicW + " W Si") : string.Format("{0:N1} W Pkg", s.CpuPkgW)) : "AC Full";
                    pwrCol = Theme.Cyan;
                }
                string pwrL1 = !s.AcOnLine && battW > 0.5 && s.RemMWh > 0
                    ? string.Format("{0} · ETA {1:N1}h", siW >= 0 ? string.Format("Si {0:N0}W", siW) : ("Batt " + s.BattPct.ToString("N0") + "%"), (s.RemMWh / 1000.0) / battW)
                    : (s.VoltageMv > 0 ? string.Format("Batt {0:N0}% · {1:N2}V", s.BattPct, s.VoltageMv / 1000.0) : string.Format("Wall AC · Batt {0:N0}%", s.BattPct));
                bool gpuAwake = s.RtxPresent && s.RtxDState == "D0";
                string pwrL2 = !s.RtxPresent ? "GPU: UMA Integrated"
                    : (gpuAwake ? (!double.IsNaN(s.RtxPowerW) ? string.Format("GPU Active: {0:N0}W (D0)", s.RtxPowerW) : "GPU: Active (D0)") : "GPU: D3 Sleep");
                Color pwrL2Col = (!s.RtxPresent || !gpuAwake) ? Theme.Mint : Theme.Coral;

                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                {
                    using (var bv = new SolidBrush(pwrCol)) g.DrawString(pwrVal, _fBig, bv, new RectangleF(rPwr.X + S(10), rPwr.Y + S(21), rPwr.Width - S(16), S(24)), sf);
                    using (var bs = new SolidBrush(Theme.TextSub)) g.DrawString(pwrL1, _fSub, bs, new RectangleF(rPwr.X + S(10), rPwr.Y + S(44), rPwr.Width - S(16), S(15)), sf);
                    using (var bg = new SolidBrush(pwrL2Col)) g.DrawString(pwrL2, _fSub, bg, new RectangleF(rPwr.X + S(10), rPwr.Y + S(58), rPwr.Width - S(16), S(15)), sf);
                }

                Color thmCol = Theme.TempColor(s.CpuTempC);
                string thmVal = s.CpuTempC > 0 ? string.Format("CPU {0}°C", s.CpuTempC) : "CPU --°C";
                string thmL1 = (gpuAwake && s.RtxTempC > 0)
                    ? string.Format("GPU {0}°C · SSD {1}", s.RtxTempC, s.NvmeTempC > 0 ? (s.NvmeTempC + "°C") : "--")
                    : (!s.RtxPresent && s.IGpuTempC > 0)
                        ? string.Format("iGPU {0}°C · SSD {1}", s.IGpuTempC, s.NvmeTempC > 0 ? (s.NvmeTempC + "°C") : "--")
                        : string.Format("dGPU D3 · SSD {0}", s.NvmeTempC > 0 ? (s.NvmeTempC + "°C") : "--");
                string thmL2 = !HpWmiBios.IsUserAdmin() ? "Fans: Admin Locked"
                    : !_fanSupported ? "Fans: N/A (OEM BIOS)"
                    : s.FanCount == 1 ? string.Format("Fan: {0} RPM", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--")
                    : (s.CpuFanRpm >= 0 || s.GpuFanRpm >= 0) ? string.Format("Fans: {0}/{1} RPM", s.CpuFanRpm >= 0 ? s.CpuFanRpm.ToString() : "--", s.GpuFanRpm >= 0 ? s.GpuFanRpm.ToString() : "--")
                    : "Fans: Auto BIOS";

                using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                {
                    using (var bv = new SolidBrush(thmCol)) g.DrawString(thmVal, _fBig, bv, new RectangleF(rThm.X + S(10), rThm.Y + S(21), rThm.Width - S(16), S(24)), sf);
                    using (var bs = new SolidBrush(Theme.TextSub)) g.DrawString(thmL1, _fSub, bs, new RectangleF(rThm.X + S(10), rThm.Y + S(44), rThm.Width - S(16), S(15)), sf);
                    using (var bf = new SolidBrush(Theme.TextSub)) g.DrawString(thmL2, _fSub, bf, new RectangleF(rThm.X + S(10), rThm.Y + S(58), rThm.Width - S(16), S(15)), sf);
                }
            }

            using (var bSt = new SolidBrush(Theme.TextMuted))
            using (var sfSt = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
                g.DrawString(_statusLine, _fSub, bSt, new RectangleF(pad, S(275), ClientSize.Width - pad * 2, S(22)), sfSt);
        }

        static void DrawSummaryCard(Graphics g, Rectangle r, Color acc)
        {
            using (var gp = Theme.RoundRect(r, 7))
            {
                using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                using (var bd = new Pen(Theme.Border, 1f)) g.DrawPath(bd, gp);
            }
            using (var bTop = new LinearGradientBrush(new Rectangle(r.X + 8, r.Y, 38, 2), acc, Color.FromArgb(20, acc), 0f))
                g.FillRectangle(bTop, r.X + 8, r.Y, 36, 2);
        }

        public void RenderPreviewToPng(string path)
        {
            Show(); PerformLayout(); Application.DoEvents();
            using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            Close();
        }
    }
}
