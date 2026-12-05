using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace LiteOSD
{
    // Overlay'e verilen anlik olcumler. null = veri yok ("--").
    internal sealed class Metrics
    {
        public float? Fps;
        public float? CpuPercent;
        public float? CpuTemp;
        public float? GpuPercent;
        public float? GpuTemp;
        public float? GpuVramMb;
    }

    internal sealed class TextSpan
    {
        public readonly string Text;
        public readonly Color Col;

        public TextSpan(string text, Color col)
        {
            Text = text;
            Col = col;
        }
    }

    // Katmanli, seffaf, tiklama geciren, her zaman ustte pencere.
    // Cizim UpdateLayeredWindow ile (per-pixel alpha) yapilir.
    internal sealed class OverlayForm : Form
    {
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x8000000;
        private const int WS_EX_TOPMOST = 0x8;

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_TOGGLE = 1;
        private const int HOTKEY_CORNER = 2;
        private const int HOTKEY_SETTINGS = 3;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;
        private const uint VK_F10 = 0x79;
        private const uint VK_F11 = 0x7A;
        private const uint VK_F12 = 0x7B;

        private const uint ULW_ALPHA = 2;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int LABEL_ALPHA = 150;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly Color GoodColor = Color.FromArgb(255, 90, 230, 90);
        private static readonly Color WarnColor = Color.FromArgb(255, 255, 210, 60);
        private static readonly Color BadColor = Color.FromArgb(255, 255, 90, 90);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;

            public NativePoint(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize
        {
            public int cx;
            public int cy;

            public NativeSize(int x, int y)
            {
                cx = x;
                cy = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BlendFunction
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize,
            IntPtr hdcSrc, ref NativePoint pprSrc, uint crKey, ref BlendFunction pblend, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteObject(IntPtr obj);

        public event EventHandler ToggleRequested;
        public event EventHandler CornerRequested;
        public event EventHandler SettingsRequested;

        private readonly Settings settings;
        private readonly float scale;
        private string lastKey;
        private bool hotkeysOk;

        public OverlayForm(Settings settings)
        {
            this.settings = settings;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);

            using (Graphics g = CreateGraphics())
            {
                scale = g.DpiX / 96f;
            }

            IntPtr h = Handle; // pencere tutamacini olustur
        }

        public bool HotkeysRegistered
        {
            get { return hotkeysOk; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            bool a = RegisterHotKey(Handle, HOTKEY_TOGGLE, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_F10);
            bool b = RegisterHotKey(Handle, HOTKEY_CORNER, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_F11);
            bool c = RegisterHotKey(Handle, HOTKEY_SETTINGS, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_F12);
            hotkeysOk = a && b && c;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterHotKey(Handle, HOTKEY_TOGGLE);
            UnregisterHotKey(Handle, HOTKEY_CORNER);
            UnregisterHotKey(Handle, HOTKEY_SETTINGS);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_TOGGLE) Raise(ToggleRequested);
                else if (id == HOTKEY_CORNER) Raise(CornerRequested);
                else if (id == HOTKEY_SETTINGS) Raise(SettingsRequested);
                return;
            }
            base.WndProc(ref m);
        }

        private static void Raise(EventHandler h)
        {
            if (h != null) h(null, EventArgs.Empty);
        }

        // Bir sonraki ShowMetrics cagrisinda yeniden ciz (ayar degisince).
        public void RequestRedraw()
        {
            lastKey = null;
        }

        public void ToggleVisibility()
        {
            Visible = !Visible;
            lastKey = null;
        }

        // Oyunlar en uste kendini koyabildigi icin her tick'te topmost'u tazeler.
        public void KeepTopmost()
        {
            if (!IsHandleCreated || !Visible) return;
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        // Metinler degistiyse (veya konum/ayar degistiyse) yeniden ciz.
        public void ShowMetrics(Metrics m)
        {
            if (!Visible) return;

            Rectangle b = ForegroundScreenBounds();
            List<List<TextSpan>> lines = BuildLines(m);
            string key = BuildKey(lines) + "|" + settings.Corner + "|" + b.X + "," + b.Y + "," + b.Width + "," + b.Height;
            if (key == lastKey) return;
            lastKey = key;

            Draw(lines, b);
        }

        private static Rectangle ForegroundScreenBounds()
        {
            IntPtr fg = GetForegroundWindow();
            Screen s = fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen;
            return s.Bounds;
        }

        private List<List<TextSpan>> BuildLines(Metrics m)
        {
            List<List<TextSpan>> lines = new List<List<TextSpan>>();
            Color value = settings.TextColor;
            Color label = Color.FromArgb(LABEL_ALPHA, value.R, value.G, value.B);

            if (settings.ShowFps)
            {
                List<TextSpan> l = new List<TextSpan>();
                l.Add(new TextSpan("FPS ", label));
                l.Add(new TextSpan(FpsText(m.Fps), FpsColor(m.Fps, value)));
                lines.Add(l);
            }

            if (settings.ShowCpuUsage || settings.ShowCpuTemp)
            {
                List<TextSpan> l = new List<TextSpan>();
                l.Add(new TextSpan("CPU ", label));
                if (settings.ShowCpuUsage)
                {
                    l.Add(new TextSpan(PercentText(m.CpuPercent), value));
                }
                if (settings.ShowCpuTemp)
                {
                    if (settings.ShowCpuUsage) l.Add(new TextSpan("  ", value));
                    l.Add(new TextSpan(TempText(m.CpuTemp), TempColor(m.CpuTemp, value)));
                }
                lines.Add(l);
            }

            if (settings.ShowGpuUsage || settings.ShowGpuTemp)
            {
                List<TextSpan> l = new List<TextSpan>();
                l.Add(new TextSpan("GPU ", label));
                if (settings.ShowGpuUsage)
                {
                    l.Add(new TextSpan(PercentText(m.GpuPercent), value));
                }
                if (settings.ShowGpuTemp)
                {
                    if (settings.ShowGpuUsage) l.Add(new TextSpan("  ", value));
                    l.Add(new TextSpan(TempText(m.GpuTemp), TempColor(m.GpuTemp, value)));
                }
                lines.Add(l);
            }

            if (settings.ShowGpuMem)
            {
                List<TextSpan> l = new List<TextSpan>();
                l.Add(new TextSpan("VRAM ", label));
                l.Add(new TextSpan(VramText(m.GpuVramMb), value));
                lines.Add(l);
            }

            return lines;
        }

        private static string FpsText(float? v)
        {
            return v.HasValue ? ((int)Math.Round(v.Value)).ToString(CultureInfo.InvariantCulture).PadLeft(4) : "--".PadLeft(4);
        }

        private static string PercentText(float? v)
        {
            return v.HasValue ? ((int)Math.Round(v.Value)).ToString(CultureInfo.InvariantCulture) + "%" : "--";
        }

        private static string TempText(float? t)
        {
            return t.HasValue ? ((int)Math.Round(t.Value)).ToString(CultureInfo.InvariantCulture) + "\u00B0C" : "--";
        }

        private static string VramText(float? mb)
        {
            return mb.HasValue ? (mb.Value / 1024f).ToString("0.0", CultureInfo.InvariantCulture) + "G" : "--";
        }

        private Color FpsColor(float? v, Color normal)
        {
            if (!v.HasValue) return normal;
            if (v.Value >= 60f) return GoodColor;
            if (v.Value >= 30f) return WarnColor;
            return BadColor;
        }

        private Color TempColor(float? t, Color normal)
        {
            if (!t.HasValue) return normal;
            if (t.Value > settings.CritTemp) return BadColor;
            if (t.Value > settings.WarnTemp) return WarnColor;
            return normal;
        }

        private static string BuildKey(List<List<TextSpan>> lines)
        {
            StringBuilder sb = new StringBuilder();
            foreach (List<TextSpan> line in lines)
            {
                foreach (TextSpan sp in line)
                {
                    sb.Append(sp.Text).Append('|').Append(sp.Col.ToArgb()).Append(';');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private void Draw(List<List<TextSpan>> lines, Rectangle screen)
        {
            if (lines.Count == 0)
            {
                // Gosterilecek satir yok: tamamen seffaf 1x1 pencere.
                using (Bitmap empty = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                {
                    empty.SetResolution(96f, 96f);
                    PushToLayeredWindow(empty, new Point(screen.Left, screen.Top), 1, 1);
                }
                return;
            }

            float fontPt = settings.FontSize * scale;
            using (Font font = new Font("Consolas", fontPt, FontStyle.Bold, GraphicsUnit.Point))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                int pad = Math.Max(4, (int)Math.Round(8 * scale));
                float lineH;
                float maxW = 0f;

                using (Bitmap mb = new Bitmap(1, 1, PixelFormat.Format32bppArgb))
                {
                    mb.SetResolution(96f, 96f);
                    using (Graphics mg = Graphics.FromImage(mb))
                    {
                        lineH = font.GetHeight(mg);
                        foreach (List<TextSpan> line in lines)
                        {
                            float w = MeasureLine(mg, font, sf, line);
                            if (w > maxW) maxW = w;
                        }
                    }
                }

                int width = (int)Math.Ceiling(maxW) + pad * 2;
                int height = (int)Math.Ceiling(lineH * lines.Count) + pad * 2;

                using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                {
                    bmp.SetResolution(96f, 96f);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        g.SmoothingMode = SmoothingMode.AntiAlias;

                        int alpha = (int)Math.Round(Math.Max(0f, Math.Min(1f, settings.Opacity)) * 255f);
                        int radius = Math.Max(3, (int)Math.Round(7 * scale));
                        Color bg = settings.BackColor;
                        using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, width, height), radius))
                        using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(alpha, bg.R, bg.G, bg.B)))
                        {
                            g.FillPath(bgBrush, path);
                        }

                        // ClearType alpha yuzeyinde bozulur; gri-olcekli AA kullan.
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                        float y = pad;
                        foreach (List<TextSpan> line in lines)
                        {
                            float x = pad;
                            foreach (TextSpan sp in line)
                            {
                                using (SolidBrush br = new SolidBrush(sp.Col))
                                {
                                    g.DrawString(sp.Text, font, br, x, y, sf);
                                }
                                x += g.MeasureString(sp.Text, font, PointF.Empty, sf).Width;
                            }
                            y += lineH;
                        }
                    }

                    PremultiplyAlpha(bmp);
                    PushToLayeredWindow(bmp, Position(screen, width, height), width, height);
                }
            }
        }

        private static float MeasureLine(Graphics g, Font font, StringFormat sf, List<TextSpan> line)
        {
            float w = 0f;
            foreach (TextSpan sp in line)
            {
                w += g.MeasureString(sp.Text, font, PointF.Empty, sf).Width;
            }
            return w;
        }

        private Point Position(Rectangle b, int w, int h)
        {
            int m = Math.Max(0, (int)Math.Round(settings.Margin * scale));
            switch (settings.Corner)
            {
                case 1:
                    return new Point(b.Right - w - m, b.Top + m);
                case 2:
                    return new Point(b.Right - w - m, b.Bottom - h - m);
                case 3:
                    return new Point(b.Left + m, b.Bottom - h - m);
                default:
                    return new Point(b.Left + m, b.Top + m);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // GDI+ ciktisi non-premultiplied; UpdateLayeredWindow premultiplied bekler.
        private static void PremultiplyAlpha(Bitmap bmp)
        {
            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int len = Math.Abs(data.Stride) * bmp.Height;
                byte[] px = new byte[len];
                Marshal.Copy(data.Scan0, px, 0, len);
                for (int i = 0; i < len; i += 4)
                {
                    int a = px[i + 3];
                    if (a == 255) continue;
                    px[i] = (byte)(px[i] * a / 255);
                    px[i + 1] = (byte)(px[i + 1] * a / 255);
                    px[i + 2] = (byte)(px[i + 2] * a / 255);
                }
                Marshal.Copy(px, 0, data.Scan0, len);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private void PushToLayeredWindow(Bitmap bmp, Point pos, int w, int h)
        {
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr screenDc = IntPtr.Zero;
            IntPtr memDc = IntPtr.Zero;
            IntPtr oldObj = IntPtr.Zero;
            try
            {
                screenDc = GetDC(IntPtr.Zero);
                memDc = CreateCompatibleDC(screenDc);
                oldObj = SelectObject(memDc, hBmp);

                NativePoint dst = new NativePoint(pos.X, pos.Y);
                NativeSize size = new NativeSize(w, h);
                NativePoint src = new NativePoint(0, 0);
                BlendFunction blend = new BlendFunction();
                blend.BlendOp = 0;                 // AC_SRC_OVER
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = 1;             // AC_SRC_ALPHA

                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (memDc != IntPtr.Zero)
                {
                    if (oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
                    DeleteDC(memDc);
                }
                if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
            }
        }
    }
}
