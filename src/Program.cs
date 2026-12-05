using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LiteOSD
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Global\\LiteOSD_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("LiteOSD zaten \u00E7al\u0131\u015F\u0131yor.", "LiteOSD",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) { Log(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e) { Log(e.ExceptionObject); };

                App app = null;
                try
                {
                    Settings settings = Settings.Load();
                    app = new App(settings);
                    Application.Run(app);
                }
                catch (Exception ex)
                {
                    Log(ex);
                }
                finally
                {
                    if (app != null) app.Shutdown();
                }
            }
        }

        internal static void Log(object ex)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LiteOSD_error.log");
                string text = ex == null ? "(null)" : ex.ToString();
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + text + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception)
            {
            }
        }
    }

    // Tepsi ikonu, ayar penceresi, zamanlayici ve olcum kaynaklarinin sahibi.
    internal sealed class App : ApplicationContext
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        private readonly Settings settings;
        private readonly FpsCounter fps;
        private readonly CpuUsage cpu;
        private readonly Sensors sensors;
        private readonly OverlayForm overlay;
        private readonly NotifyIcon tray;
        private readonly System.Windows.Forms.Timer timer;
        private readonly int ownPid = Process.GetCurrentProcess().Id;
        private int gamePid;
        private int lastFgPid = -1;
        private bool lastFgIgnored;
        private Metrics lastMetrics = new Metrics();
        private SettingsForm settingsForm;
        private bool shutdownDone;

        public App(Settings settings)
        {
            this.settings = settings;

            sensors = new Sensors();
            sensors.Open();
            if (!string.IsNullOrEmpty(sensors.LastError)) Program.Log("Sensors: " + sensors.LastError);

            cpu = new CpuUsage();
            fps = new FpsCounter();
            bool fpsOk = fps.Start();
            if (!fpsOk) Program.Log("FPS izleme baslatilamadi: " + fps.LastError);

            overlay = new OverlayForm(settings);
            overlay.ToggleRequested += delegate { ToggleOverlay(); };
            overlay.CornerRequested += delegate { CycleCorner(); };
            overlay.SettingsRequested += delegate { ShowSettings(); };
            if (!overlay.HotkeysRegistered) Program.Log("Kisayollar kaydedilemedi (baska uygulama kullaniyor olabilir).");

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Ayarlar...", null, delegate { ShowSettings(); });
            settingsItem.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(settingsItem);
            menu.Items.Add(new ToolStripMenuItem("G\u00F6ster/Gizle", null, delegate { ToggleOverlay(); }));
            menu.Items.Add(new ToolStripMenuItem("K\u00F6\u015Fe de\u011Fi\u015Ftir", null, delegate { CycleCorner(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("\u00C7\u0131k\u0131\u015F", null, delegate { ExitThread(); }));

            tray = new NotifyIcon();
            tray.Icon = SystemIcons.Application;
            tray.Text = "LiteOSD";
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowSettings(); };
            tray.Visible = true;

            timer = new System.Windows.Forms.Timer();
            timer.Interval = settings.IntervalMs;
            timer.Tick += OnTick;

            Application.ApplicationExit += OnAppExit;
            AppDomain.CurrentDomain.ProcessExit += OnAppExit;

            overlay.Show();
            timer.Start();
            OnTick(null, EventArgs.Empty);

            if (!fpsOk)
            {
                tray.ShowBalloonTip(4000, "LiteOSD",
                    "FPS \u00F6l\u00E7\u00FCm\u00FC ba\u015Flat\u0131lamad\u0131 (y\u00F6netici izni gerekir).",
                    ToolTipIcon.Warning);
            }

            // Ilk calistirmada ayar penceresini ac.
            if (settings.IsFirstRun) ShowSettings();
        }

        public void Shutdown()
        {
            if (shutdownDone) return;
            shutdownDone = true;

            try { timer.Stop(); timer.Dispose(); } catch (Exception) { }
            try { tray.Visible = false; tray.Dispose(); } catch (Exception) { }
            try { if (settingsForm != null) settingsForm.Dispose(); } catch (Exception) { }
            try { overlay.Dispose(); } catch (Exception) { }
            try { fps.Dispose(); } catch (Exception) { }
            try { sensors.Dispose(); } catch (Exception) { }
        }

        protected override void ExitThreadCore()
        {
            Shutdown();
            base.ExitThreadCore();
        }

        private void OnAppExit(object sender, EventArgs e)
        {
            Shutdown();
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                int pid = ForegroundGamePid();
                double f = fps.GetFps(pid);
                float? cpuPct = cpu.Sample();
                sensors.Update();

                Metrics m = new Metrics();
                m.Fps = f < 0 ? (float?)null : (float)f;
                m.CpuPercent = cpuPct;
                m.CpuTemp = sensors.CpuTemp;
                m.GpuPercent = sensors.GpuLoad;
                m.GpuTemp = sensors.GpuTemp;
                m.GpuVramMb = sensors.GpuVramMb;
                lastMetrics = m;

                overlay.ShowMetrics(m);
                overlay.KeepTopmost();
            }
            catch (Exception ex)
            {
                Program.Log(ex);
            }
        }

        private void ApplySettingsChanged()
        {
            timer.Interval = settings.IntervalMs;
            overlay.RequestRedraw();
            overlay.ShowMetrics(lastMetrics);
            overlay.KeepTopmost();
        }

        private void ToggleOverlay()
        {
            overlay.ToggleVisibility();
        }

        private void CycleCorner()
        {
            settings.Corner = (settings.Corner + 1) % 4;
            settings.Save();
            ApplySettingsChanged();
            if (settingsForm != null && !settingsForm.IsDisposed) settingsForm.ReloadFromLive();
        }

        // Tek ayar penceresi: zaten aciksa one getirir.
        private void ShowSettings()
        {
            if (settingsForm != null && !settingsForm.IsDisposed)
            {
                if (settingsForm.WindowState == FormWindowState.Minimized)
                {
                    settingsForm.WindowState = FormWindowState.Normal;
                }
                settingsForm.Activate();
                settingsForm.BringToFront();
                return;
            }

            settingsForm = new SettingsForm(settings);
            settingsForm.Changed += delegate { ApplySettingsChanged(); };
            settingsForm.FormClosed += delegate { settingsForm = null; };
            settingsForm.Show();
            settingsForm.Activate();
        }

        // On plandaki oyunun PID'si. Kendi surecimiz ve masaustu/shell surecleri yok sayilir;
        // o durumda son oyun PID'si korunur.
        private int ForegroundGamePid()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return gamePid;

            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == 0 || pid == (uint)ownPid) return gamePid;

            if ((int)pid != lastFgPid)
            {
                lastFgPid = (int)pid;
                lastFgIgnored = IsShellProcess((int)pid);
            }

            if (!lastFgIgnored) gamePid = (int)pid;
            return gamePid;
        }

        private static bool IsShellProcess(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    string n = p.ProcessName;
                    return string.Equals(n, "explorer", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "SearchHost", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
