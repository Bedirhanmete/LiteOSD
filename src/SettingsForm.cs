using System;
using System.Drawing;
using System.Windows.Forms;

namespace LiteOSD
{
    // Ayar penceresi. "Uygula" degisiklikleri canli uygular (Changed olayi).
    // "Kaydet" uygular ve LiteOSD.ini'ye yazar. "Iptal" acilistaki duruma geri doner.
    internal sealed class SettingsForm : Form
    {
        private readonly Settings live;
        private readonly Settings snapshot;
        private Color textColor;
        private Color backColor;

        private readonly ComboBox cmbCorner = new ComboBox();
        private readonly NumericUpDown nudFont = new NumericUpDown();
        private readonly NumericUpDown nudInterval = new NumericUpDown();
        private readonly TrackBar trkOpacity = new TrackBar();
        private readonly Label lblOpacity = new Label();
        private readonly NumericUpDown nudMargin = new NumericUpDown();
        private readonly NumericUpDown nudWarn = new NumericUpDown();
        private readonly NumericUpDown nudCrit = new NumericUpDown();
        private readonly CheckBox chkFps = new CheckBox();
        private readonly CheckBox chkCpuUse = new CheckBox();
        private readonly CheckBox chkCpuTemp = new CheckBox();
        private readonly CheckBox chkGpuUse = new CheckBox();
        private readonly CheckBox chkGpuTemp = new CheckBox();
        private readonly CheckBox chkVram = new CheckBox();
        private readonly Panel swText = new Panel();
        private readonly Panel swBack = new Panel();
        private readonly Button btnText = new Button();
        private readonly Button btnBack = new Button();
        private readonly Button btnDefault = new Button();
        private readonly Button btnApply = new Button();
        private readonly Button btnSave = new Button();
        private readonly Button btnCancel = new Button();

        public event EventHandler Changed;

        public SettingsForm(Settings live)
        {
            this.live = live;
            snapshot = live.Clone();
            BuildUi();
            LoadControls(live);
        }

        // Ana pencere (or. tepsi/kose degisikligi) ayari degistirdiginde cagrilir.
        public void ReloadFromLive()
        {
            snapshot.CopyFrom(live);
            LoadControls(live);
        }

        private void BuildUi()
        {
            Text = "LiteOSD Ayarlar\u0131";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            ClientSize = new Size(500, 560);
            Font = new Font("Segoe UI", 9f);

            AddHeader("Genel", 10);

            int y = 36;
            AddLabel("K\u00F6\u015Fe", 14, y, 170);
            Place(cmbCorner, 190, y, 200, 24);
            cmbCorner.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCorner.Items.AddRange(new object[] { "Sol \u00FCst", "Sa\u011F \u00FCst", "Sa\u011F alt", "Sol alt" });
            y += 30;

            AddLabel("Yaz\u0131 boyutu", 14, y, 170);
            Place(nudFont, 190, y, 80, 24);
            nudFont.Minimum = 8;
            nudFont.Maximum = 32;
            y += 30;

            AddLabel("G\u00FCncelleme aral\u0131\u011F\u0131 (ms)", 14, y, 170);
            Place(nudInterval, 190, y, 100, 24);
            nudInterval.Minimum = 250;
            nudInterval.Maximum = 5000;
            nudInterval.Increment = 250;
            y += 30;

            AddLabel("Arka plan opakl\u0131\u011F\u0131", 14, y, 170);
            Place(trkOpacity, 190, y, 180, 30);
            trkOpacity.Minimum = 0;
            trkOpacity.Maximum = 100;
            trkOpacity.TickFrequency = 10;
            Place(lblOpacity, 378, y + 4, 60, 22);
            trkOpacity.ValueChanged += delegate { UpdateOpacityLabel(); };
            y += 30;

            AddLabel("Kenar bo\u015Flu\u011Fu (px)", 14, y, 170);
            Place(nudMargin, 190, y, 80, 24);
            nudMargin.Minimum = 0;
            nudMargin.Maximum = 200;
            y += 30;

            AddLabel("Yaz\u0131 rengi", 14, y, 170);
            swText.BorderStyle = BorderStyle.FixedSingle;
            Place(swText, 190, y + 1, 40, 22);
            Place(btnText, 240, y, 80, 24);
            btnText.Text = "Se\u00E7...";
            btnText.Click += delegate { PickColor(true); };
            y += 30;

            AddLabel("Arka plan rengi", 14, y, 170);
            swBack.BorderStyle = BorderStyle.FixedSingle;
            Place(swBack, 190, y + 1, 40, 22);
            Place(btnBack, 240, y, 80, 24);
            btnBack.Text = "Se\u00E7...";
            btnBack.Click += delegate { PickColor(false); };
            y += 30;

            AddLabel("S\u0131cakl\u0131k uyar\u0131 e\u015Fi\u011Fi (sar\u0131, \u00B0C)", 14, y, 170);
            Place(nudWarn, 190, y, 80, 24);
            nudWarn.Minimum = 30;
            nudWarn.Maximum = 120;
            y += 30;

            AddLabel("K\u0131rm\u0131z\u0131 e\u015Fik (\u00B0C)", 14, y, 170);
            Place(nudCrit, 190, y, 80, 24);
            nudCrit.Minimum = 30;
            nudCrit.Maximum = 150;
            y += 36;

            AddHeader("G\u00F6ster", y);
            y += 26;
            Place(chkFps, 14, y, 220, 24);
            chkFps.Text = "FPS";
            Place(chkCpuUse, 250, y, 220, 24);
            chkCpuUse.Text = "CPU kullan\u0131m\u0131";
            y += 26;
            Place(chkCpuTemp, 14, y, 220, 24);
            chkCpuTemp.Text = "CPU s\u0131cakl\u0131\u011F\u0131";
            Place(chkGpuUse, 250, y, 220, 24);
            chkGpuUse.Text = "GPU kullan\u0131m\u0131";
            y += 26;
            Place(chkGpuTemp, 14, y, 220, 24);
            chkGpuTemp.Text = "GPU s\u0131cakl\u0131\u011F\u0131";
            Place(chkVram, 250, y, 220, 24);
            chkVram.Text = "VRAM";
            y += 36;

            AddHeader("K\u0131sayollar", y);
            y += 26;
            AddLabel("Ctrl+Shift+F10: G\u00F6ster/Gizle", 14, y, 470);
            y += 20;
            AddLabel("Ctrl+Shift+F11: K\u00F6\u015Fe de\u011Fi\u015Ftir", 14, y, 470);
            y += 20;
            AddLabel("Ctrl+Shift+F12: Ayarlar penceresini a\u00E7", 14, y, 470);

            Place(btnDefault, 14, 516, 110, 30);
            btnDefault.Text = "Varsay\u0131lan";
            btnDefault.Click += delegate { LoadControls(Settings.CreateDefault()); };

            Place(btnApply, 170, 516, 100, 30);
            btnApply.Text = "Uygula";
            btnApply.Click += delegate { ApplyToLive(); };

            Place(btnSave, 278, 516, 100, 30);
            btnSave.Text = "Kaydet";
            btnSave.Click += delegate { SaveAndClose(); };

            Place(btnCancel, 386, 516, 100, 30);
            btnCancel.Text = "\u0130ptal";
            btnCancel.Click += delegate { RevertAndClose(); };

            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void AddHeader(string text, int y)
        {
            Label l = AddLabel(text, 10, y, 300);
            l.Font = new Font(Font, FontStyle.Bold);
        }

        private Label AddLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.AutoSize = false;
            l.Text = text;
            l.TextAlign = ContentAlignment.MiddleLeft;
            Place(l, x, y, w, 22);
            return l;
        }

        private void Place(Control c, int x, int y, int w, int h)
        {
            c.Location = new Point(x, y);
            c.Size = new Size(w, h);
            Controls.Add(c);
        }

        private void UpdateOpacityLabel()
        {
            lblOpacity.Text = trkOpacity.Value.ToString() + "%";
        }

        private void PickColor(bool text)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = text ? textColor : backColor;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    if (text) textColor = dlg.Color;
                    else backColor = dlg.Color;
                    RefreshSwatches();
                }
            }
        }

        private void RefreshSwatches()
        {
            swText.BackColor = textColor;
            swBack.BackColor = backColor;
        }

        private static decimal Dec(int v, int lo, int hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        private void LoadControls(Settings s)
        {
            cmbCorner.SelectedIndex = Math.Max(0, Math.Min(3, s.Corner));
            nudFont.Value = Dec((int)Math.Round((double)s.FontSize), 8, 32);
            nudInterval.Value = Dec(s.IntervalMs, 250, 5000);
            trkOpacity.Value = Math.Max(0, Math.Min(100, (int)Math.Round(s.Opacity * 100.0)));
            UpdateOpacityLabel();
            nudMargin.Value = Dec(s.Margin, 0, 200);
            nudWarn.Value = Dec(s.WarnTemp, 30, 120);
            nudCrit.Value = Dec(s.CritTemp, 30, 150);
            chkFps.Checked = s.ShowFps;
            chkCpuUse.Checked = s.ShowCpuUsage;
            chkCpuTemp.Checked = s.ShowCpuTemp;
            chkGpuUse.Checked = s.ShowGpuUsage;
            chkGpuTemp.Checked = s.ShowGpuTemp;
            chkVram.Checked = s.ShowGpuMem;
            textColor = s.TextColor;
            backColor = s.BackColor;
            RefreshSwatches();
        }

        private void ReadControls(Settings s)
        {
            s.Corner = cmbCorner.SelectedIndex;
            s.FontSize = (float)nudFont.Value;
            s.IntervalMs = (int)nudInterval.Value;
            s.Opacity = trkOpacity.Value / 100f;
            s.Margin = (int)nudMargin.Value;
            s.WarnTemp = (int)nudWarn.Value;
            s.CritTemp = (int)nudCrit.Value;
            s.ShowFps = chkFps.Checked;
            s.ShowCpuUsage = chkCpuUse.Checked;
            s.ShowCpuTemp = chkCpuTemp.Checked;
            s.ShowGpuUsage = chkGpuUse.Checked;
            s.ShowGpuTemp = chkGpuTemp.Checked;
            s.ShowGpuMem = chkVram.Checked;
            s.TextColor = textColor;
            s.BackColor = backColor;
        }

        private void ApplyToLive()
        {
            ReadControls(live);
            live.Normalize();
            LoadControls(live);
            RaiseChanged();
        }

        private void SaveAndClose()
        {
            ApplyToLive();
            if (!live.Save())
            {
                MessageBox.Show(this, "Ayarlar kaydedilemedi (klas\u00F6r yaz\u0131labilir de\u011Fil).",
                    "LiteOSD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Close();
        }

        private void RevertAndClose()
        {
            live.CopyFrom(snapshot);
            RaiseChanged();
            Close();
        }

        private void RaiseChanged()
        {
            EventHandler h = Changed;
            if (h != null) h(this, EventArgs.Empty);
        }
    }
}
