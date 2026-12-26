using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace OmenDeck
{
    static class Theme
    {
        public static readonly Color Canvas = Color.FromArgb(11, 9, 6);        // #0B0906
        public static readonly Color CardTop = Color.FromArgb(23, 18, 12);     // #17120C
        public static readonly Color CardBot = Color.FromArgb(16, 13, 9);      // #100D09
        public static readonly Color Well = Color.FromArgb(21, 16, 10);        // #15100A
        public static readonly Color BtnBase = Color.FromArgb(26, 20, 13);     // #1A140D
        public static readonly Color BtnHover = Color.FromArgb(38, 29, 19);    // #261D13
        public static readonly Color Border = Color.FromArgb(42, 33, 23);      // #2A2117
        public static readonly Color BorderHi = Color.FromArgb(74, 58, 38);    // #4A3A26

        public static readonly Color Text = Color.FromArgb(244, 238, 227);     // #F4EEE3
        public static readonly Color TextSub = Color.FromArgb(184, 170, 151);  // #B8AA97
        public static readonly Color TextMuted = Color.FromArgb(143, 128, 109);// #8F806D

        public static readonly Color Mint = Color.FromArgb(136, 214, 126);     // #88D67E (phosphor ok / 3-bus D3)
        public static readonly Color Cyan = Color.FromArgb(255, 158, 44);      // #FF9E2C (primary phosphor amber)
        public static readonly Color Amber = Color.FromArgb(255, 192, 105);    // #FFC069 (bright warm gold-amber)
        public static readonly Color Coral = Color.FromArgb(255, 91, 70);      // #FF5B46 (hot signal red-orange)
        public static readonly Color Violet = Color.FromArgb(200, 146, 90);    // #C8925A (warm bronze/copper)

        public static readonly Font FTitle = new Font("Segoe UI Semibold", 8.25f);
        public static readonly Font FBig = new Font("Segoe UI Semibold", 12.25f);
        public static readonly Font FBigCompact = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font FLine = new Font("Segoe UI", 8.0f);
        public static readonly Font FRingVal = new Font("Segoe UI Semibold", 9.0f);
        public static readonly Font FRingSub = new Font("Segoe UI Semibold", 6.5f);
        public static readonly Font FStripLbl = new Font("Segoe UI Semibold", 7.15f);
        public static readonly Font FStripVal = new Font("Segoe UI Semibold", 9.8f);
        public static readonly Font FStripSmall = new Font("Segoe UI", 7.65f);
        public static readonly Font FPill = new Font("Segoe UI Semibold", 8.3f);
        public static readonly Font FSeg = new Font("Segoe UI Semibold", 8.15f);
        public static readonly Font FSlider = new Font("Segoe UI Semibold", 8.5f);
        public static readonly Font FToggle = new Font("Segoe UI", 8.2f);
        public static readonly Font FRow = new Font("Segoe UI Semibold", 8.3f);
        public static readonly Font FMono = new Font("Consolas", 8.1f);
        public static readonly Font FBtn = new Font("Segoe UI Semibold", 7.4f);
        public static readonly Font FBigXl = new Font("Segoe UI Semibold", 13.5f);
        public static readonly Font FBarLbl = new Font("Segoe UI", 6.8f);
        public static readonly Font FBarVal = new Font("Consolas", 6.8f);

        public static readonly float DpiScale = ComputeDpiScale();
        static float ComputeDpiScale()
        {
            try { uint d = NativeWin32.GetDpiForSystem(); if (d >= 96) return Math.Max(1.0f, Math.Min(2.5f, d / 96f)); } catch { }
            return 1.0f;
        }
        // Baseline coordinates are tuned around 100-125% DPI; scale proportionally above 125% to eliminate clipping at 150-175%.
        public static int S(int px) { return (int)Math.Round(px * Math.Max(1.0f, DpiScale / 1.15f)); }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var gp = new GraphicsPath();
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static Color TempColor(int tempC)
        {
            if (tempC < 0) return TextMuted;
            if (tempC <= 55) return Mint;
            if (tempC <= 75) return Cyan;
            if (tempC <= 85) return Amber;
            return Coral;
        }

        public static void DrawSparkSeries(Graphics g, Rectangle bounds, List<double> pts, double maxVal, Color color, bool fillArea)
        {
            if (pts.Count < 2 || maxVal <= 0) return;
            var poly = new PointF[pts.Count];
            int innerW = Math.Max(4, bounds.Width - 4);
            int innerH = Math.Max(4, bounds.Height - 6);
            for (int i = 0; i < pts.Count; i++)
            {
                float x = bounds.X + 2 + (float)i / Math.Max(1, pts.Count - 1) * innerW;
                float y = bounds.Bottom - 3 - (float)Math.Min(1.0, Math.Max(0.0, pts[i] / maxVal)) * innerH;
                poly[i] = new PointF(x, y);
            }
            if (fillArea)
            {
                var area = new PointF[pts.Count + 2];
                Array.Copy(poly, area, pts.Count);
                area[pts.Count] = new PointF(poly[pts.Count - 1].X, bounds.Bottom);
                area[pts.Count + 1] = new PointF(poly[0].X, bounds.Bottom);
                using (var br = new LinearGradientBrush(bounds, Color.FromArgb(65, color), Color.FromArgb(5, color), 90f))
                    g.FillPolygon(br, area);
            }
            using (var pen = new Pen(color, 1.6f))
                g.DrawLines(pen, poly);
        }
    }

    class ObsidianCard : Panel
    {
        public string HeaderText = "";
        public Color Accent = Theme.Cyan;
        public int Radius = 10;

        public ObsidianCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBot;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (IsDisposed || Disposing || Width <= 6 || Height <= 6) return;
            try
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(Parent != null ? Parent.BackColor : Theme.Canvas);

                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var gp = Theme.RoundRect(rect, Radius))
                {
                    using (var bg = new LinearGradientBrush(rect, Theme.CardTop, Theme.CardBot, 92f))
                        g.FillPath(bg, gp);

                    int innerW = Width - 3, innerH = Height - 3;
                    if (innerW > 4 && innerH > 4)
                    {
                        using (var gpInner = Theme.RoundRect(new Rectangle(1, 1, innerW, innerH), Math.Max(4, Radius - 1)))
                        using (var brSpec = new LinearGradientBrush(new Rectangle(0, 0, Width, Math.Min(28, Height)), Color.FromArgb(22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                        using (var pSpec = new Pen(brSpec, 1f))
                        {
                            g.SetClip(new Rectangle(0, 0, Width, Math.Min(24, Height)));
                            g.DrawPath(pSpec, gpInner);
                            g.ResetClip();
                        }
                    }

                    using (var pen = new Pen(Theme.Border, 1f))
                        g.DrawPath(pen, gp);
                }
                if (!string.IsNullOrEmpty(HeaderText) && Width > 40)
                {
                    using (var brGlow = new LinearGradientBrush(new Rectangle(14, 0, 58, 3), Accent, Color.FromArgb(20, Accent), 0f))
                        g.FillRectangle(brGlow, 14, 0, 54, 2);
                    using (var bAura = new SolidBrush(Color.FromArgb(45, Accent))) g.FillEllipse(bAura, 11, 11, 12, 12);
                    using (var bDot = new SolidBrush(Accent)) g.FillEllipse(bDot, 14, 14, 6, 6);
                    using (var bTxt = new SolidBrush(Theme.TextSub))
                    using (var sf = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                        g.DrawString(HeaderText.ToUpperInvariant(), Theme.FTitle, bTxt, new RectangleF(26, 10, Math.Max(10, Width - 34), 18), sf);
                    if (Height > 54)
                        using (var brLine = new LinearGradientBrush(new Rectangle(14, 30, Math.Min(260, Width - 28), 1), Color.FromArgb(65, Theme.BorderHi), Color.FromArgb(8, Theme.Border), 0f))
                            g.FillRectangle(brLine, 14, 30, Math.Min(260, Width - 28), 1);
                }
            }
            catch (Exception ex) { DiagLog.Record("ObsidianCard.OnPaint", ex); }
            base.OnPaint(e);
        }
    }

    sealed class MetricHeroCard : ObsidianCard
    {
        public string BigValue = "--";
        public Color BigColor = Theme.Cyan;
        public string Line1 = "", Line2 = "", Line3 = "";
        public float RingRatio = 0f;
        public string RingLabel = "", RingSub = "";
        public Color RingColor = Theme.Cyan;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int ringSz = Theme.S(56), ringX = Width - ringSz - Theme.S(13), ringY = Theme.S(13);
            var rArc = new Rectangle(ringX, ringY, ringSz, ringSz);
            using (var bWash = new SolidBrush(Color.FromArgb(14, RingColor))) g.FillEllipse(bWash, ringX + 2, ringY + 2, ringSz - 4, ringSz - 4);
            using (var pTrack = new Pen(Color.FromArgb(42, 33, 23), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pTrack, rArc, 135, 270);

            float sweep = Math.Max(0.02f, Math.Min(1f, RingRatio)) * 270f;
            using (var pGlow = new Pen(Color.FromArgb(55, RingColor), 8.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pGlow, rArc, 135, sweep);
            using (var pFill = new Pen(RingColor, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pFill, rArc, 135, sweep);

            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                using (var bV = new SolidBrush(Theme.Text)) g.DrawString(RingLabel, Theme.FRingVal, bV, new RectangleF(ringX - 2, ringY + Theme.S(12), ringSz + 4, Theme.S(24)), sf);
                using (var bS = new SolidBrush(Theme.TextSub)) g.DrawString(RingSub, Theme.FRingSub, bS, new RectangleF(ringX - 6, ringY + ringSz - Theme.S(12), ringSz + 12, Theme.S(14)), sf);
            }

            int bigW = Math.Max(Theme.S(90), ringX - Theme.S(18));
            using (var bBig = new SolidBrush(BigColor))
            using (var sfBig = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(BigValue, (BigValue != null && BigValue.Length >= 17) ? Theme.FBigCompact : Theme.FBig, bBig, new RectangleF(Theme.S(14), Theme.S(34), bigW, Theme.S(29)), sfBig);

            using (var bL = new SolidBrush(Theme.TextSub))
            using (var sfL = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(Line1, Theme.FLine, bL, new RectangleF(Theme.S(13), Theme.S(74), Width - Theme.S(24), Theme.S(19)), sfL);
                g.DrawString(Line2, Theme.FLine, bL, new RectangleF(Theme.S(13), Theme.S(95), Width - Theme.S(24), Theme.S(19)), sfL);
                g.DrawString(Line3, Theme.FLine, bL, new RectangleF(Theme.S(13), Theme.S(116), Width - Theme.S(24), Theme.S(19)), sfL);
            }
        }
    }

    sealed class ThermalPowerStrip : ObsidianCard
    {
        public TelemetrySnapshot Snap;

        public ThermalPowerStrip() { HeaderText = ""; Accent = Theme.Cyan; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var s = Snap;
            if (s == null) return;

            int leftW = (int)(Width * 0.56);
            int pad = 12;

            string gpuLbl = s.GpuShortName.Length > 10 ? "dGPU" : s.GpuShortName;
            string igpuLbl = s.IsAmdApu ? "iGPU" : "SOC/GFX";
            var items = new[]
            {
                new { Name = "CPU DIE", Temp = s.CpuTempC, Txt = s.CpuTempC > 0 ? s.CpuTempC + "°C" : "--", IsGpu = false },
                new { Name = igpuLbl, Temp = s.IGpuTempC, Txt = s.IGpuTempC > 0 ? s.IGpuTempC + "°C" : "--", IsGpu = false },
                new { Name = "SoC / PKG", Temp = s.SocTempC, Txt = s.SocTempC > 0 ? s.SocTempC + "°C" : "--", IsGpu = false },
                new { Name = "NVMe SSD", Temp = s.NvmeTempC, Txt = s.NvmeTempC > 0 ? s.NvmeTempC + "°C" : "--", IsGpu = false },
                new { Name = gpuLbl, Temp = s.RtxTempC, Txt = !s.RtxPresent ? "UMA" : (s.RtxDState == "D3" ? "ASLEEP" : (s.RtxTempC > 0 ? s.RtxTempC + "°C" : s.RtxDState)), IsGpu = true },
                new { Name = "PCH / VRM", Temp = Math.Max(s.BiosPchC, s.BiosVrmC), Txt = s.IsAdmin ? string.Format("{0}/{1}", s.BiosPchC > 0 ? s.BiosPchC + "°" : "--", s.BiosVrmC > 0 ? s.BiosVrmC + "°" : "--") : "Admin", IsGpu = false }
            };

            int chipGap = 6;
            int chipW = (leftW - pad * 2 - chipGap * (items.Length - 1)) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var cr = new Rectangle(pad + i * (chipW + chipGap), 8, chipW, Height - 16);
                Color tc = (items[i].IsGpu && (!s.RtxPresent || s.RtxDState == "D3")) ? Theme.Mint : Theme.TempColor(items[i].Temp);
                using (var gp = Theme.RoundRect(cr, 6))
                {
                    using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
                    using (var tint = new SolidBrush(Color.FromArgb(12, tc))) g.FillPath(tint, gp);
                    using (var pen = new Pen(Color.FromArgb(70, tc), 1f)) g.DrawPath(pen, gp);
                }
                int barFill = items[i].Temp > 0 ? (int)Math.Round((chipW - 12) * Math.Min(1.0, items[i].Temp / 95.0)) : 0;
                using (var bt = new SolidBrush(Color.FromArgb(38, 29, 19))) g.FillRectangle(bt, cr.X + 6, cr.Bottom - 6, chipW - 12, 3);
                if (barFill > 0 || tc == Theme.Mint)
                    using (var bf = new SolidBrush(tc)) g.FillRectangle(bf, cr.X + 6, cr.Bottom - 6, Math.Max(10, barFill), 3);

                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap })
                {
                    using (var bL = new SolidBrush(Theme.TextSub)) g.DrawString(items[i].Name, Theme.FStripLbl, bL, new RectangleF(cr.X + 2, cr.Y + 4, cr.Width - 4, 14), sf);
                    using (var bV = new SolidBrush(tc)) g.DrawString(items[i].Txt, Theme.FStripVal, bV, new RectangleF(cr.X + 2, cr.Y + 18, cr.Width - 4, 20), sf);
                }
            }

            int rx = leftW + 10, rw = Width - rx - 14;
            using (var sep = new Pen(Theme.Border, 1f)) g.DrawLine(sep, leftW, 10, leftW, Height - 10);

            double pkgW = double.IsNaN(s.CpuPkgW) ? 0 : s.CpuPkgW;
            double apuTotalW = s.ApuAsicW > 0 ? s.ApuAsicW : pkgW;
            double siliconDomainW = Math.Max(pkgW, apuTotalW);
            double rtxW = (s.RtxPresent && s.RtxDState == "D0" && !double.IsNaN(s.RtxPowerW)) ? s.RtxPowerW : 0;
            double totW = s.AcOnLine ? Math.Max(1.0, siliconDomainW + rtxW) : Math.Max(1.0, Math.Abs(s.BattWatts));
            double platformW = Math.Max(0, totW - siliconDomainW - rtxW);

            string splitTitle = s.AcOnLine
                ? string.Format("AC SILICON:  CPU Pkg {0:N2}W (RAPL) · Total Si {1:N1}W · dGPU {2:N1}W", pkgW, apuTotalW, rtxW)
                : string.Format("RAILS ({0:N1}W):  CPU Pkg {1:N2}W · Si {2:N1}W · dGPU {3:N0}W · Platform {4:N1}W", totW, pkgW, apuTotalW, rtxW, platformW);

            using (var bHdr = new SolidBrush(Theme.Text))
            using (var sfH = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(splitTitle, Theme.FStripSmall, bHdr, new RectangleF(rx, 8, rw, 16), sfH);

            var barR = new Rectangle(rx, 28, rw, 10);
            using (var gpBar = Theme.RoundRect(barR, 5))
            {
                using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gpBar);
                int wPkg = (int)Math.Round(rw * Math.Min(1.0, Math.Min(pkgW, siliconDomainW) / totW));
                int wUncore = (int)Math.Round(rw * Math.Min(1.0, Math.Max(0, siliconDomainW - pkgW) / totW));
                int wRtx = (int)Math.Round(rw * Math.Min(1.0, rtxW / totW));
                int wBrd = Math.Max(0, rw - wPkg - wUncore - wRtx);
                g.SetClip(gpBar);
                if (wPkg > 0) using (var b = new SolidBrush(Theme.Violet)) g.FillRectangle(b, rx, barR.Y, wPkg, barR.Height);
                if (wUncore > 0) using (var b = new SolidBrush(Theme.Cyan)) g.FillRectangle(b, rx + wPkg, barR.Y, wUncore, barR.Height);
                if (wRtx > 0) using (var b = new SolidBrush(Theme.Coral)) g.FillRectangle(b, rx + wPkg + wUncore, barR.Y, wRtx, barR.Height);
                if (wBrd > 0) using (var b = new SolidBrush(platformW > 10 ? Theme.Amber : Theme.Mint)) g.FillRectangle(b, rx + wPkg + wUncore + wRtx, barR.Y, wBrd, barR.Height);
                g.ResetClip();
            }

            string hint; Color hc;
            if (!string.IsNullOrEmpty(s.ConflictingControllers) && (s.ConflictingControllers.Contains("HPOmenCap") || s.ConflictingControllers.Contains("LightStudio")))
            { hint = "Notice: OEM services also active (" + s.ConflictingControllers + ")"; hc = Theme.Coral; }
            else if (!string.IsNullOrEmpty(s.UsbAwakeDevices)) { hint = "USB Awake (D0): " + s.UsbAwakeDevices; hc = Theme.Amber; }
            else if (OmenDeckAnalytics.TopBufferClampActive) { hint = OmenDeckAnalytics.TopBufferNote; hc = Theme.Amber; }
            else if (OmenDeckAnalytics.RegressionActive) { hint = "Regression: " + OmenDeckAnalytics.RegressionMessage; hc = Theme.Coral; }
            else if (s.WifiSupportsVendorPower && !s.WifiSaveOn && !s.AcOnLine) { hint = "Notice: " + s.WifiNicName + " in Perf/HighTX · Battery drains faster"; hc = Theme.Amber; }
            else { hint = s.ApuAsicW > 0 ? "RAPL=Core Compute Pkg · ADL=Whole APU Die · Zero-WinRing0 Secure Guard" : "RAPL=CPU Pkg · Smart Fan Keepalive + 3-Bus D3 Guard · Zero-WinRing0"; hc = Theme.TextSub; }

            using (var bHint = new SolidBrush(hc))
            using (var sfH = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(hint, Theme.FStripSmall, bHint, new RectangleF(rx, 42, rw, 15), sfH);
        }
    }

    sealed class PillButton : Control
    {
        public Color Accent = Theme.Cyan;
        public bool Active = false, Locked = false;
        public event EventHandler LockedClick;
        bool _hover = false, _down = false;

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Size = new Size(120, 29);
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && !Locked) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnClick(EventArgs e) { if (Locked) { if (LockedClick != null) LockedClick(this, EventArgs.Empty); return; } base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBot);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fillTop = Active ? Color.FromArgb(56, Accent) : (_down ? Color.FromArgb(19, 14, 9) : (_hover && !Locked ? Theme.BtnHover : Theme.BtnBase));
            Color fillBot = Active ? Color.FromArgb(24, Accent) : (_down ? Color.FromArgb(14, 11, 7) : Theme.CardBot);
            Color border = Active ? Accent : (_hover && !Locked ? Theme.BorderHi : Theme.Border);
            Color fg = Locked ? Theme.TextMuted : (Active ? Accent : Theme.Text);
            using (var gp = Theme.RoundRect(r, 6))
            {
                using (var br = new LinearGradientBrush(r, fillTop, fillBot, 90f)) g.FillPath(br, gp);
                if (!Locked && Width > 16)
                    using (var pSheen = new Pen(Color.FromArgb(Active ? 45 : 22, 255, 240, 215), 1f))
                        g.DrawLine(pSheen, 6, 1, Width - 7, 1);
                using (var pen = new Pen(border, Active ? 1.25f : 1f)) g.DrawPath(pen, gp);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            using (var bTxt = new SolidBrush(fg)) g.DrawString(Text, Theme.FPill, bTxt, new RectangleF(6, 0, Width - 12, Height), sf);
        }
    }

    sealed class WindowChromeButton : Control
    {
        public int Kind = 0; // 0 = Minimize, 1 = Maximize/Restore, 2 = Close
        public bool IsMaximized = false;
        bool _hover = false, _down = false;

        public WindowChromeButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Size = new Size(28, 24);
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBot);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = Kind == 2
                ? (_down ? Color.FromArgb(148, 42, 30) : (_hover ? Color.FromArgb(120, 34, 24) : Color.FromArgb(24, 19, 12)))
                : (_down ? Color.FromArgb(46, 34, 21) : (_hover ? Theme.BtnHover : Color.FromArgb(24, 19, 12)));
            Color border = Kind == 2
                ? (_hover ? Theme.Coral : Theme.Border)
                : (_hover ? Theme.Cyan : Theme.Border);
            Color glyph = Kind == 2
                ? (_hover ? Color.FromArgb(255, 228, 220) : Theme.TextSub)
                : (_hover ? Theme.Text : Theme.TextSub);

            using (var gp = Theme.RoundRect(r, 3))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, gp);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, gp);
            }

            float cx = Width / 2f, cy = Height / 2f;
            using (var gp = new Pen(glyph, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (Kind == 0)
                {
                    g.DrawLine(gp, cx - 4.5f, cy + 2f, cx + 4.5f, cy + 2f);
                }
                else if (Kind == 1)
                {
                    if (IsMaximized)
                    {
                        g.DrawRectangle(gp, cx - 4.5f, cy - 2.5f, 7f, 7f);
                        g.DrawLines(gp, new[] { new PointF(cx - 2.5f, cy - 2.5f), new PointF(cx - 2.5f, cy - 4.5f), new PointF(cx + 4.5f, cy - 4.5f), new PointF(cx + 4.5f, cy + 2.5f), new PointF(cx + 2.5f, cy + 2.5f) });
                    }
                    else
                    {
                        g.DrawRectangle(gp, cx - 4.5f, cy - 4.5f, 9f, 9f);
                    }
                }
                else
                {
                    g.DrawLine(gp, cx - 4f, cy - 4f, cx + 4f, cy + 4f);
                    g.DrawLine(gp, cx + 4f, cy - 4f, cx - 4f, cy + 4f);
                }
            }
        }
    }

    sealed class SegmentedBar : Control
    {
        public string[] Labels = new string[0];
        public Color[] Colors = new Color[0];
        public int SelectedIndex = -1;
        public bool Locked = false;
        int _hoverIdx = -1;
        public event Action<int> SegmentClicked;
        public event EventHandler LockedClick;

        public SegmentedBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            Cursor = Cursors.Hand; Size = new Size(260, 28);
        }
        int HitIndex(int x) { return Labels.Length == 0 ? -1 : Math.Max(0, Math.Min(Labels.Length - 1, (x * Labels.Length) / Math.Max(1, Width))); }
        protected override void OnMouseMove(MouseEventArgs e) { int idx = HitIndex(e.X); if (idx != _hoverIdx) { _hoverIdx = idx; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hoverIdx = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button != MouseButtons.Left || Labels.Length == 0) return; if (Locked) { if (LockedClick != null) LockedClick(this, EventArgs.Empty); return; } if (SegmentClicked != null) SegmentClicked(HitIndex(e.X)); base.OnMouseClick(e); }
        internal void SimulateSegmentClick(int idx) { if (Labels.Length == 0 || idx < 0 || idx >= Labels.Length) return; if (Locked) { if (LockedClick != null) LockedClick(this, EventArgs.Empty); return; } if (SegmentClicked != null) SegmentClicked(idx); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBot);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var gp = Theme.RoundRect(r, 6)) { using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp); using (var p = new Pen(Theme.Border, 1f)) g.DrawPath(p, gp); }
            if (Labels.Length == 0) return;
            float segW = (float)Width / Labels.Length;
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                for (int i = 0; i < Labels.Length; i++)
                {
                    var sr = new Rectangle((int)(i * segW) + 2, 2, Math.Max(4, (int)segW - 4), Height - 5);
                    Color acc = (Colors != null && i < Colors.Length) ? Colors[i] : Theme.Cyan;
                    bool sel = i == SelectedIndex, hov = i == _hoverIdx && !Locked;
                    if (sel || hov) using (var gp2 = Theme.RoundRect(sr, 4))
                    {
                        using (var br = sel ? (Brush)new LinearGradientBrush(sr, Color.FromArgb(62, acc), Color.FromArgb(24, acc), 90f) : new SolidBrush(Theme.BtnHover)) g.FillPath(br, gp2);
                        if (sel)
                        {
                            using (var pen = new Pen(Color.FromArgb(205, acc), 1f)) g.DrawPath(pen, gp2);
                            if (sr.Width > 16)
                                using (var pInd = new Pen(acc, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                    g.DrawLine(pInd, sr.X + 8, sr.Bottom - 2, sr.Right - 8, sr.Bottom - 2);
                        }
                    }
                    using (var bTxt = new SolidBrush(Locked ? Theme.TextMuted : (sel ? acc : Theme.TextSub))) g.DrawString(Labels[i], Theme.FSeg, bTxt, sr, sf);
                }
            }
        }
    }

    sealed class SleekSlider : Control
    {
        public int Minimum = 0, Maximum = 100;
        int _value = 30;
        public int Value { get { return _value; } set { int nv = Math.Max(Minimum, Math.Min(Maximum, value)); if (nv != _value) { _value = nv; Invalidate(); } } }
        public Color Accent = Theme.Cyan;
        public bool Locked = false;
        public string FormatSuffix = "%";
        public int DisplayMultiplier = 1;
        public event EventHandler ValueLiveChanged;
        public event EventHandler ValueCommitted;
        public event EventHandler LockedClick;
        bool _dragging = false;

        public SleekSlider() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; Size = new Size(260, 24); }
        int TrackLeft { get { return 8; } }
        int TrackRight { get { return Width - 80; } }
        void SetFromX(int x) { int span = Math.Max(1, TrackRight - TrackLeft); int nv = Minimum + (int)Math.Round(Math.Max(0f, Math.Min(1f, (float)(x - TrackLeft) / span)) * (Maximum - Minimum)); if (nv != _value) { _value = nv; Invalidate(); if (ValueLiveChanged != null) ValueLiveChanged(this, EventArgs.Empty); } }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (Locked) { if (LockedClick != null) LockedClick(this, EventArgs.Empty); } else { _dragging = true; SetFromX(e.X); } } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging && !Locked) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (_dragging && !Locked) { _dragging = false; SetFromX(e.X); if (ValueCommitted != null) ValueCommitted(this, EventArgs.Empty); } base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBot);
            int cy = Height / 2, tl = TrackLeft, tr = Math.Max(tl + 20, TrackRight);
            float ratio = Maximum > Minimum ? (float)(_value - Minimum) / (Maximum - Minimum) : 0f;
            int tx = tl + (int)Math.Round(ratio * (tr - tl));
            using (var gp = Theme.RoundRect(new Rectangle(tl, cy - 3, tr - tl, 6), 3)) using (var bg = new SolidBrush(Theme.Well)) g.FillPath(bg, gp);
            Color ac = Locked ? Theme.TextMuted : Accent;
            if (tx > tl + 3) using (var gp = Theme.RoundRect(new Rectangle(tl, cy - 3, tx - tl, 6), 3)) using (var bg = new SolidBrush(ac)) g.FillPath(bg, gp);
            using (var halo = new SolidBrush(Color.FromArgb(65, ac))) g.FillEllipse(halo, tx - 9, cy - 9, 18, 18);
            using (var knob = new SolidBrush(Locked ? Color.FromArgb(143, 128, 109) : Theme.Text)) g.FillEllipse(knob, tx - 6, cy - 6, 12, 12);
            using (var ring = new Pen(ac, 1.5f)) g.DrawEllipse(ring, tx - 6, cy - 6, 12, 12);
            using (var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var bTxt = new SolidBrush(Locked ? Theme.TextMuted : Theme.Text)) g.DrawString((_value * DisplayMultiplier) + FormatSuffix, Theme.FSlider, bTxt, new RectangleF(tr + 4, 0, Width - tr - 6, Height), sf);
        }
    }

    sealed class ToggleSwitchRow : Control
    {
        bool _checked = false;
        public bool Checked { get { return _checked; } set { if (value != _checked) { _checked = value; Invalidate(); } } }
        public Color Accent = Theme.Mint;
        public bool Locked = false;
        public event EventHandler Toggled;
        public event EventHandler LockedClick;
        public ToggleSwitchRow() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; Size = new Size(270, 24); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (Locked) { if (LockedClick != null) LockedClick(this, EventArgs.Empty); } else { _checked = !_checked; Invalidate(); if (Toggled != null) Toggled(this, EventArgs.Empty); } } base.OnMouseClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBot);
            var pill = new Rectangle(1, (Height - 18) / 2, 34, 18);
            using (var gp = Theme.RoundRect(pill, 9)) { using (var bg = new SolidBrush(_checked && !Locked ? Color.FromArgb(65, Accent) : Theme.Well)) g.FillPath(bg, gp); using (var p = new Pen(_checked && !Locked ? Accent : Theme.Border, 1f)) g.DrawPath(p, gp); }
            int kx = _checked ? pill.Right - 15 : pill.Left + 3;
            using (var kb = new SolidBrush(Locked ? Theme.TextMuted : (_checked ? Accent : Theme.TextSub))) g.FillEllipse(kb, kx, pill.Top + 3, 12, 12);
            using (var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            using (var bt = new SolidBrush(Locked ? Theme.TextMuted : Theme.TextSub)) g.DrawString(Text, Theme.FToggle, bt, new RectangleF(42, 0, Width - 44, Height), sf);
        }
    }

    sealed class ProcessManagerPanel : ObsidianCard
    {
        public List<ProcEntry> Entries = new List<ProcEntry>();
        public string FooterStatus = "";
        public bool ShowExtendedIo = false;
        public event Action<ProcEntry> EndTaskClicked;
        public event Action<ProcEntry> EcoClicked;
        public event Action<ProcEntry> GpuPinClicked;

        readonly List<Rectangle> _endRects = new List<Rectangle>();
        readonly List<Rectangle> _ecoRects = new List<Rectangle>();
        readonly List<Rectangle> _igpuRects = new List<Rectangle>();
        int _hoverEnd = -1, _hoverEco = -1, _hoverIgpu = -1;

        public ProcessManagerPanel()
        {
            MouseMove += (s, e) =>
            {
                int he = -1, hq = -1, hg = -1;
                for (int i = 0; i < _endRects.Count && i < Entries.Count; i++)
                {
                    if (!Entries[i].Protected && _endRects[i].Contains(e.Location)) { he = i; break; }
                    if (!Entries[i].Protected && i < _ecoRects.Count && _ecoRects[i].Contains(e.Location)) { hq = i; break; }
                    if (!Entries[i].Protected && i < _igpuRects.Count && _igpuRects[i].Contains(e.Location)) { hg = i; break; }
                }
                if (he != _hoverEnd || hq != _hoverEco || hg != _hoverIgpu)
                { _hoverEnd = he; _hoverEco = hq; _hoverIgpu = hg; Cursor = (he >= 0 || hq >= 0 || hg >= 0) ? Cursors.Hand : Cursors.Default; Invalidate(); }
            };
            MouseLeave += (s, e) => { if (_hoverEnd >= 0 || _hoverEco >= 0 || _hoverIgpu >= 0) { _hoverEnd = -1; _hoverEco = -1; _hoverIgpu = -1; Cursor = Cursors.Default; Invalidate(); } };
            MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                for (int i = 0; i < _endRects.Count && i < Entries.Count; i++)
                {
                    if (!Entries[i].Protected && _endRects[i].Contains(e.Location)) { if (EndTaskClicked != null) EndTaskClicked(Entries[i]); return; }
                    if (!Entries[i].Protected && i < _ecoRects.Count && _ecoRects[i].Contains(e.Location)) { if (EcoClicked != null) EcoClicked(Entries[i]); return; }
                    if (!Entries[i].Protected && i < _igpuRects.Count && _igpuRects[i].Contains(e.Location)) { if (GpuPinClicked != null) GpuPinClicked(Entries[i]); return; }
                }
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            _endRects.Clear(); _ecoRects.Clear(); _igpuRects.Clear();

            int y = Theme.S(37);
            double maxRam = 300.0;
            foreach (var p in Entries) if (p.RamMb > maxRam) maxRam = p.RamMb;

            int rowH = Theme.S(21);
            int rowStep = Theme.S(23);
            int endW = Theme.S(66), ecoW = Theme.S(54), pinW = Theme.S(50);
            int endX = Width - endW - Theme.S(14);
            int ecoX = endX - ecoW - Theme.S(5);
            int pinX = ecoX - pinW - Theme.S(5);
            int statW = Theme.S(ShowExtendedIo ? 344 : 264);
            int statX = pinX - statW - Theme.S(8);
            int barX = Theme.S(190);
            int barW = Math.Max(Theme.S(55), statX - barX - Theme.S(14));

            for (int i = 0; i < Entries.Count; i++)
            {
                var p = Entries[i];
                if (y + rowH > Height - Theme.S(8)) break;

                var rowR = new Rectangle(Theme.S(12), y, Width - Theme.S(24), rowH);
                using (var bgRow = new SolidBrush(p.HoldsRtx ? Color.FromArgb(24, Theme.Coral) : Theme.Well))
                using (var gpRow = Theme.RoundRect(rowR, 6))
                {
                    g.FillPath(bgRow, gpRow);
                    if (p.HoldsRtx) using (var pRtx = new Pen(Color.FromArgb(75, Theme.Coral), 1f)) g.DrawPath(pRtx, gpRow);
                }

                string label = p.HoldsRtx ? ("[GPU] " + p.Name) : p.Name;
                using (var bName = new SolidBrush(p.HoldsRtx ? Theme.Coral : Theme.Text))
                using (var sfN = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(label, Theme.FRow, bName, new RectangleF(Theme.S(18), y + Theme.S(3), barX - Theme.S(22), Theme.S(17)), sfN);

                int cpuW = (int)Math.Round(barW * Math.Min(1.0, p.LiveCpuPct / 15.0));
                int ramW = (int)Math.Round(barW * Math.Min(1.0, p.RamMb / maxRam));
                using (var bTrack = new SolidBrush(Color.FromArgb(35, 27, 18))) { g.FillRectangle(bTrack, barX, y + Theme.S(5), barW, Theme.S(4)); g.FillRectangle(bTrack, barX, y + Theme.S(12), barW, Theme.S(4)); }
                using (var bCpu = new SolidBrush(p.LiveCpuPct > 2.0 ? Theme.Coral : Theme.Cyan)) g.FillRectangle(bCpu, barX, y + Theme.S(5), Math.Max(3, cpuW), Theme.S(4));
                using (var bRam = new SolidBrush(Theme.Violet)) g.FillRectangle(bRam, barX, y + Theme.S(12), Math.Max(3, ramW), Theme.S(4));

                string stats = ShowExtendedIo
                    ? string.Format("{0,4:N1}% | {1,4:N0} MB | {2,4:N1}IO | {3,5:N0}s | #{4}", p.LiveCpuPct, p.RamMb, p.IoMBs, p.CpuSec, p.Pid)
                    : string.Format("{0,4:N1}% | {1,4:N0} MB | {2,5:N0}s | #{3}", p.LiveCpuPct, p.RamMb, p.CpuSec, p.Pid);
                using (var bStat = new SolidBrush(Theme.TextSub))
                using (var sfS = new StringFormat { FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(stats, Theme.FMono, bStat, new RectangleF(statX, y + Theme.S(3), statW, Theme.S(17)), sfS);

                var pr = new Rectangle(pinX, y + 2, pinW, rowH - 4);
                var qr = new Rectangle(ecoX, y + 2, ecoW, rowH - 4);
                var br = new Rectangle(endX, y + 2, endW, rowH - 4);
                _igpuRects.Add(pr); _ecoRects.Add(qr); _endRects.Add(br);

                using (var sfB = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    if (p.Protected)
                    {
                        using (var gpE = Theme.RoundRect(br, 5))
                        {
                            using (var bBg = new SolidBrush(Color.FromArgb(26, 20, 13))) g.FillPath(bBg, gpE);
                            using (var pBd = new Pen(Color.FromArgb(75, Theme.Border), 1f)) g.DrawPath(pBd, gpE);
                            using (var bFg = new SolidBrush(Theme.TextMuted)) g.DrawString("SYSTEM", Theme.FBtn, bFg, br, sfB);
                        }
                    }
                    else
                    {
                        bool hg = (i == _hoverIgpu);
                        Color pinAcc = p.PinnedIGpu ? Theme.Mint : Theme.Amber;
                        using (var gpP = Theme.RoundRect(pr, 5))
                        {
                            using (var bBg = new SolidBrush(p.PinnedIGpu ? Color.FromArgb(48, Theme.Mint) : (hg ? Color.FromArgb(44, Theme.Amber) : Color.FromArgb(16, Theme.Amber)))) g.FillPath(bBg, gpP);
                            using (var pBd = new Pen(Color.FromArgb(hg || p.PinnedIGpu ? 200 : 85, pinAcc), 1f)) g.DrawPath(pBd, gpP);
                            using (var bFg = new SolidBrush(hg ? Theme.Text : pinAcc)) g.DrawString(p.PinnedIGpu ? "iGPU" : "+iGPU", Theme.FBtn, bFg, pr, sfB);
                        }
                        bool hq = (i == _hoverEco);
                        using (var gpQ = Theme.RoundRect(qr, 5))
                        {
                            using (var bBg = new SolidBrush(p.Throttled ? Color.FromArgb(50, Theme.Mint) : (hq ? Color.FromArgb(55, Theme.Mint) : Color.FromArgb(20, Theme.Mint)))) g.FillPath(bBg, gpQ);
                            using (var pBd = new Pen(Color.FromArgb(hq || p.Throttled ? 210 : 100, Theme.Mint), 1f)) g.DrawPath(pBd, gpQ);
                            using (var bFg = new SolidBrush(p.Throttled ? Theme.Mint : (hq ? Theme.Text : Theme.Mint))) g.DrawString(p.Throttled ? "Eco ON" : "EcoQoS", Theme.FBtn, bFg, qr, sfB);
                        }
                        bool he = (i == _hoverEnd);
                        using (var gpE = Theme.RoundRect(br, 5))
                        {
                            using (var bBg = new SolidBrush(he ? Color.FromArgb(75, Theme.Coral) : Color.FromArgb(26, Theme.Coral))) g.FillPath(bBg, gpE);
                            using (var pBd = new Pen(Color.FromArgb(he ? 220 : 120, Theme.Coral), 1f)) g.DrawPath(pBd, gpE);
                            using (var bFg = new SolidBrush(he ? Theme.Text : Theme.Coral)) g.DrawString("End Task", Theme.FBtn, bFg, br, sfB);
                        }
                    }
                }
                y += rowStep;
            }
        }
    }
}
