using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiteOSD
{
    // LiteOSD.ini: exe'nin yaninda tutulur (registry kullanilmaz -> tasinabilir).
    internal sealed class Settings
    {
        public Settings()
        {
            FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LiteOSD.ini");
            SetDefaults();
        }

        public int Corner { get; set; }            // 0 sol-ust, 1 sag-ust, 2 sag-alt, 3 sol-alt
        public float FontSize { get; set; }        // punto, 8-32
        public int IntervalMs { get; set; }        // guncelleme araligi, 250-5000
        public float Opacity { get; set; }         // arka plan opakligi, 0.0-1.0
        public int Margin { get; set; }            // kenar boslugu (px), 0-200
        public int WarnTemp { get; set; }          // sari esik (C)
        public int CritTemp { get; set; }          // kirmizi esik (C)
        public bool ShowFps { get; set; }
        public bool ShowCpuUsage { get; set; }
        public bool ShowCpuTemp { get; set; }
        public bool ShowGpuUsage { get; set; }
        public bool ShowGpuTemp { get; set; }
        public bool ShowGpuMem { get; set; }       // VRAM satiri
        public Color TextColor { get; set; }
        public Color BackColor { get; set; }

        public bool IsFirstRun { get; private set; }
        public string FilePath { get; private set; }

        public static Settings CreateDefault()
        {
            return new Settings();
        }

        public static Settings Load()
        {
            Settings s = new Settings();

            if (!File.Exists(s.FilePath))
            {
                s.IsFirstRun = true;
                s.Save();
                return s;
            }

            try
            {
                string[] lines = File.ReadAllLines(s.FilePath, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    s.Apply(key, val);
                }
            }
            catch (Exception)
            {
                // Bozuk ini: varsayilanlarla devam et.
            }

            s.Normalize();
            return s;
        }

        // Ini dosyasina yazar. Basarisizsa false doner.
        public bool Save()
        {
            try
            {
                File.WriteAllLines(FilePath, BuildLines(), Encoding.UTF8);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public Settings Clone()
        {
            Settings c = new Settings();
            c.CopyFrom(this);
            c.IsFirstRun = IsFirstRun;
            return c;
        }

        public void CopyFrom(Settings o)
        {
            Corner = o.Corner;
            FontSize = o.FontSize;
            IntervalMs = o.IntervalMs;
            Opacity = o.Opacity;
            Margin = o.Margin;
            WarnTemp = o.WarnTemp;
            CritTemp = o.CritTemp;
            ShowFps = o.ShowFps;
            ShowCpuUsage = o.ShowCpuUsage;
            ShowCpuTemp = o.ShowCpuTemp;
            ShowGpuUsage = o.ShowGpuUsage;
            ShowGpuTemp = o.ShowGpuTemp;
            ShowGpuMem = o.ShowGpuMem;
            TextColor = o.TextColor;
            BackColor = o.BackColor;
        }

        // Tum degerleri gecerli araliga sikistirir.
        public void Normalize()
        {
            Corner = ClampI(Corner, 0, 3);
            FontSize = ClampF(FontSize, 8f, 32f);
            IntervalMs = ClampI(IntervalMs, 250, 5000);
            Opacity = ClampF(Opacity, 0f, 1f);
            Margin = ClampI(Margin, 0, 200);
            WarnTemp = ClampI(WarnTemp, 30, 120);
            CritTemp = ClampI(CritTemp, 30, 150);
            if (CritTemp < WarnTemp) CritTemp = WarnTemp;
        }

        public static string ColorToHex(Color c)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private void SetDefaults()
        {
            Corner = 0;
            FontSize = 12f;
            IntervalMs = 1000;
            Opacity = 0.45f;
            Margin = 10;
            WarnTemp = 70;
            CritTemp = 80;
            ShowFps = true;
            ShowCpuUsage = true;
            ShowCpuTemp = true;
            ShowGpuUsage = true;
            ShowGpuTemp = true;
            ShowGpuMem = true;
            TextColor = Color.White;
            BackColor = Color.FromArgb(10, 10, 12);
        }

        private void Apply(string key, string val)
        {
            string k = key.ToLowerInvariant();

            if (k == "corner") Corner = ParseInt(val, Corner);
            else if (k == "fontsize") FontSize = ParseFloat(val, FontSize);
            else if (k == "intervalms") IntervalMs = ParseInt(val, IntervalMs);
            else if (k == "opacity") Opacity = ParseFloat(val, Opacity);
            else if (k == "margin") Margin = ParseInt(val, Margin);
            else if (k == "warntemp") WarnTemp = ParseInt(val, WarnTemp);
            else if (k == "crittemp") CritTemp = ParseInt(val, CritTemp);
            else if (k == "showfps") ShowFps = ParseBool(val, ShowFps);
            else if (k == "showcpuusage") ShowCpuUsage = ParseBool(val, ShowCpuUsage);
            else if (k == "showcputemp") ShowCpuTemp = ParseBool(val, ShowCpuTemp);
            else if (k == "showgpuusage") ShowGpuUsage = ParseBool(val, ShowGpuUsage);
            else if (k == "showgputemp") ShowGpuTemp = ParseBool(val, ShowGpuTemp);
            else if (k == "showgpumem") ShowGpuMem = ParseBool(val, ShowGpuMem);
            else if (k == "textcolor")
            {
                Color c;
                if (TryParseColor(val, out c)) TextColor = c;
            }
            else if (k == "backcolor")
            {
                Color c;
                if (TryParseColor(val, out c)) BackColor = c;
            }
        }

        private string[] BuildLines()
        {
            return new string[]
            {
                "; LiteOSD ayarlar\u0131 (de\u011Fi\u015Fiklikler bir sonraki a\u00E7\u0131l\u0131\u015Fta da ge\u00E7erlidir)",
                "; K\u00F6\u015Fe: 0 = sol-\u00FCst, 1 = sa\u011F-\u00FCst, 2 = sa\u011F-alt, 3 = sol-alt",
                "Corner=" + Corner.ToString(CultureInfo.InvariantCulture),
                "",
                "; Yaz\u0131 boyutu (punto, 8-32)",
                "FontSize=" + FontSize.ToString("0.##", CultureInfo.InvariantCulture),
                "",
                "; G\u00FCncelleme aral\u0131\u011F\u0131 (milisaniye, 250-5000)",
                "IntervalMs=" + IntervalMs.ToString(CultureInfo.InvariantCulture),
                "",
                "; Arka plan opakl\u0131\u011F\u0131 (0.0 = tamamen \u015Ffaf, 1.0 = tam koyu)",
                "Opacity=" + Opacity.ToString("0.##", CultureInfo.InvariantCulture),
                "",
                "; Kenar bo\u015Flu\u011Fu (px)",
                "Margin=" + Margin.ToString(CultureInfo.InvariantCulture),
                "",
                "; S\u0131cakl\u0131k uyar\u0131 e\u015Fikleri (\u00B0C): sar\u0131 ve k\u0131rm\u0131z\u0131",
                "WarnTemp=" + WarnTemp.ToString(CultureInfo.InvariantCulture),
                "CritTemp=" + CritTemp.ToString(CultureInfo.InvariantCulture),
                "",
                "; G\u00F6sterilecek sat\u0131rlar (true/false)",
                "ShowFps=" + ShowFps.ToString().ToLowerInvariant(),
                "ShowCpuUsage=" + ShowCpuUsage.ToString().ToLowerInvariant(),
                "ShowCpuTemp=" + ShowCpuTemp.ToString().ToLowerInvariant(),
                "ShowGpuUsage=" + ShowGpuUsage.ToString().ToLowerInvariant(),
                "ShowGpuTemp=" + ShowGpuTemp.ToString().ToLowerInvariant(),
                "ShowGpuMem=" + ShowGpuMem.ToString().ToLowerInvariant(),
                "",
                "; Yaz\u0131 rengi ve arka plan rengi (RRGGBB, hex)",
                "TextColor=" + ColorToHex(TextColor),
                "BackColor=" + ColorToHex(BackColor)
            };
        }

        private static bool TryParseColor(string val, out Color c)
        {
            c = Color.Black;
            string h = val.TrimStart('#');
            int v;
            if (h.Length == 6 && int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
            {
                c = Color.FromArgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
                return true;
            }
            return false;
        }

        private static int ParseInt(string v, int current)
        {
            int i;
            return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : current;
        }

        private static float ParseFloat(string v, float current)
        {
            float f;
            return float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : current;
        }

        private static bool ParseBool(string v, bool current)
        {
            bool b;
            return bool.TryParse(v, out b) ? b : current;
        }

        private static int ClampI(int v, int lo, int hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }

        private static float ClampF(float v, float lo, float hi)
        {
            if (float.IsNaN(v)) return lo;
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }
}
