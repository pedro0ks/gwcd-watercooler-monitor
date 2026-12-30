using System.Drawing.Drawing2D;
using static Gwcd.Manager.Ui.Widgets;

namespace Gwcd.Manager.Ui;

internal sealed partial class MonitoringPage : Panel
{
    private readonly string _overlayPath;
    private readonly Button _btnActive = new() { Width = 360, Height = 38 };
    private bool _isActive;
    private readonly ComboBox _cmbFont = new() { Width = 175, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _chkBold = new() { Text = "Negrito", AutoSize = true, ForeColor = Theme.Text };
    private readonly NumericUpDown _numSize = new() { Minimum = 8, Maximum = 120, Value = 22, Width = 62 };
    private readonly NumericUpDown _numW = new() { Minimum = 0, Maximum = 400, Value = 160, Width = 65 };
    private readonly NumericUpDown _numH = new() { Minimum = 0, Maximum = 150, Value = 46, Width = 60 };
    private readonly NumericUpDown _numAlpha = new() { Minimum = 0, Maximum = 255, Value = 180, Width = 62 };
    private readonly Button _btnTxtColor = new() { Text = "Cor Texto", Width = 100, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.Black };
    private readonly Button _btnBgColor = new() { Text = "Cor Fundo", Width = 100, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.Black, ForeColor = Color.White };

    private readonly CheckBox _chkCpu = new() { Text = "CPU", AutoSize = true, ForeColor = Theme.Text, Checked = true };
    private readonly TextBox _txtCpuFmt = new() { Width = 105, Text = "CPU {v}%" };
    private int _cpuX = 240, _cpuY = 90;

    private readonly CheckBox _chkGpu = new() { Text = "GPU", AutoSize = true, ForeColor = Theme.Text, Checked = true };
    private readonly TextBox _txtGpuFmt = new() { Width = 105, Text = "GPU {v}%" };
    private int _gpuX = 240, _gpuY = 390;

    private readonly CheckBox _chkRam = new() { Text = "RAM", AutoSize = true, ForeColor = Theme.Text, Checked = false };
    private readonly TextBox _txtRamFmt = new() { Width = 105, Text = "RAM {v}%" };
    private int _ramX = 240, _ramY = 240;

    private readonly ScreenCanvas _canvas;
    private bool _loading;
    private readonly CheckBox _chkGrid = new() { Text = "Grade", AutoSize = true, ForeColor = Theme.Text, Checked = true };
    private readonly Button _btnTransparent = new() { Text = "Fundo Transparente", Height = 30, FlatStyle = FlatStyle.Flat };
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 200 };

    public MonitoringPage(Action onClose)
    {
        Dock = DockStyle.Fill; BackColor = Theme.Background; Padding = new Padding(28, 16, 28, 16); AutoScroll = true;
        _overlayPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GWCD", "overlay.txt");
        foreach (var fam in FontFamily.Families) _cmbFont.Items.Add(fam.Name);
        if (_cmbFont.Items.Contains("Segoe UI")) _cmbFont.SelectedItem = "Segoe UI"; else if (_cmbFont.Items.Count > 0) _cmbFont.SelectedIndex = 0;

        _canvas = new ScreenCanvas(this) { Size = new Size(280, 280), Margin = new Padding(0, 4, 24, 0) };

        var root = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Background };
        var header = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        var title = new Label { Text = "EDITOR VISUAL DE MONITORAMENTO", Font = Theme.Font(11.5f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0, 6, 20, 0) };
        var btnBack = new Button(); StyleButton(btnBack, "Voltar", primary: false); btnBack.Width = 110; btnBack.Click += (_, _) => onClose();
        header.Controls.AddRange([title, btnBack]);
        root.Controls.Add(header);

        var body = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var leftCol = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        leftCol.Controls.Add(_canvas);
        leftCol.Controls.Add(new Label { Text = "Arraste CPU, GPU ou RAM com o mouse dentro do círculo", ForeColor = Theme.TextMuted, AutoSize = true, Margin = new Padding(0, 8, 0, 0) });
        body.Controls.Add(leftCol);

        var rightCol = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        UpdateActiveBtn(); _btnActive.Margin = new Padding(0, 0, 0, 12);
        _btnActive.Click += (_, _) => { _isActive = !_isActive; UpdateActiveBtn(); SaveToFile(); };
        rightCol.Controls.Add(_btnActive);

        var r1 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        r1.Controls.Add(_cmbFont); r1.Controls.Add(_numSize); _chkBold.Margin = new Padding(8, 4, 8, 0); r1.Controls.Add(_chkBold);
        rightCol.Controls.Add(r1);

        var r2 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        r2.Controls.Add(new Label { Text = "Fundo L:", AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(0, 5, 4, 0) }); r2.Controls.Add(_numW);
        r2.Controls.Add(new Label { Text = "A:", AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(8, 5, 4, 0) }); r2.Controls.Add(_numH);
        r2.Controls.Add(new Label { Text = "Opac:", AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(8, 5, 4, 0) }); r2.Controls.Add(_numAlpha);
        rightCol.Controls.Add(r2);

        var r3 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
        _btnTxtColor.Margin = new Padding(0, 0, 10, 0); r3.Controls.Add(_btnTxtColor); r3.Controls.Add(_btnBgColor);
        var btnCenter = new Button(); StyleButton(btnCenter, "Centralizar X", primary: false); btnCenter.Width = 120; btnCenter.Height = 30; btnCenter.Margin = new Padding(10, 0, 0, 0);
        btnCenter.Click += (_, _) => { _cpuX = 240; _gpuX = 240; _ramX = 240; _canvas.Invalidate(); SaveToFile(); };
        r3.Controls.Add(btnCenter);
        _btnTransparent.Click += (_, _) => { _numAlpha.Value = 0; _canvas.Invalidate(); SaveToFile(); };
        _chkGrid.CheckedChanged += (_, _) => _canvas.Invalidate();
        r3.Controls.Add(_btnTransparent); r3.Controls.Add(_chkGrid);
        rightCol.Controls.Add(r3);
        var rItems = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        void AddItemBox(CheckBox chk, TextBox fmt) { var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 16, 0) }; chk.Font = Theme.Font(9.5f, FontStyle.Bold); p.Controls.Add(chk); p.Controls.Add(fmt); rItems.Controls.Add(p); }
        AddItemBox(_chkCpu, _txtCpuFmt); AddItemBox(_chkGpu, _txtGpuFmt); AddItemBox(_chkRam, _txtRamFmt);
        rightCol.Controls.Add(rItems);

        InitExtendedSensorControls(rightCol);
        body.Controls.Add(rightCol);
        root.Controls.Add(body);
        Controls.Add(root);

        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); FlushToFile(); };
        LoadFromFile();
        foreach (var c in new[] { _chkGpuPower, _chkGpuTemp, _chkCpuTemp }) c.CheckedChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        foreach (var tb in new[] { _txtGpuPowerFmt, _txtGpuTempFmt, _txtCpuTempFmt }) tb.TextChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        foreach (var c in new[] { _chkBold, _chkCpu, _chkGpu, _chkRam }) c.CheckedChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        foreach (var n in new[] { _numSize, _numW, _numH, _numAlpha }) n.ValueChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        foreach (var tb in new[] { _txtCpuFmt, _txtGpuFmt, _txtRamFmt }) tb.TextChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        _cmbFont.SelectedIndexChanged += (_, _) => { _canvas.Invalidate(); SaveToFile(); };
        _btnTxtColor.Click += (_, _) => { using var d = new ColorDialog { Color = _btnTxtColor.BackColor, FullOpen = true }; if (d.ShowDialog(this) == DialogResult.OK) { _btnTxtColor.BackColor = d.Color; _canvas.Invalidate(); SaveToFile(); } };
        _btnBgColor.Click += (_, _) => { using var d = new ColorDialog { Color = _btnBgColor.BackColor, FullOpen = true }; if (d.ShowDialog(this) == DialogResult.OK) { _btnBgColor.BackColor = d.Color; _canvas.Invalidate(); SaveToFile(); } };
    }

    private void SaveToFile() { if (!_loading) { _saveTimer.Stop(); _saveTimer.Start(); } }

    private void FlushToFile()
    {
        string txtHex = $"#{_btnTxtColor.BackColor.R:X2}{_btnTxtColor.BackColor.G:X2}{_btnTxtColor.BackColor.B:X2}";
        string bgHex = $"#{_btnBgColor.BackColor.R:X2}{_btnBgColor.BackColor.G:X2}{_btnBgColor.BackColor.B:X2}";
        string s = $"Ativo={(_isActive ? "sim" : "nao")}\r\nFonte={_cmbFont.SelectedItem}\r\nTamanho={_numSize.Value}\r\nNegrito={(_chkBold.Checked ? "sim" : "nao")}\r\nLarguraFundo={_numW.Value}\r\nAlturaFundo={_numH.Value}\r\nCorTexto={txtHex}\r\nCorFundo={bgHex}\r\nOpacidadeFundo={_numAlpha.Value}\r\nCpuAtivo={(_chkCpu.Checked ? "sim" : "nao")}\r\nCpuX={_cpuX}\r\nCpuY={_cpuY}\r\nCpuFmt={_txtCpuFmt.Text}\r\nGpuAtivo={(_chkGpu.Checked ? "sim" : "nao")}\r\nGpuX={_gpuX}\r\nGpuY={_gpuY}\r\nGpuFmt={_txtGpuFmt.Text}\r\nRamAtivo={(_chkRam.Checked ? "sim" : "nao")}\r\nRamX={_ramX}\r\nRamY={_ramY}\r\nRamFmt={_txtRamFmt.Text}\r\n";
        s += BuildExtendedOverlayLines();
        try { Directory.CreateDirectory(Path.GetDirectoryName(_overlayPath)!); var tmp = _overlayPath + ".tmp"; File.WriteAllText(tmp, s); File.Move(tmp, _overlayPath, overwrite: true); } catch { }
    }

    private void LoadFromFile()
    {
        _loading = true;
        try
        {
            if (!File.Exists(_overlayPath)) { FlushToFile(); return; }
            foreach (var raw in File.ReadAllLines(_overlayPath))
            {
                var p = raw.Split('=', 2); if (p.Length < 2) continue;
                var k = p[0].Trim().Trim('\uFEFF').ToLowerInvariant(); var v = p[1].Trim();
                switch (k)
                {
                    case "ativo": _isActive = v.Equals("sim", StringComparison.OrdinalIgnoreCase); UpdateActiveBtn(); break;
                    case "fonte": if (_cmbFont.Items.Contains(v)) _cmbFont.SelectedItem = v; break;
                    case "tamanho": if (decimal.TryParse(v, out var sz)) _numSize.Value = Math.Clamp(sz, 8, 120); break;
                    case "negrito": _chkBold.Checked = v == "sim"; break;
                    case "largurafundo": if (decimal.TryParse(v, out var bw)) _numW.Value = Math.Clamp(bw, 0, 400); break;
                    case "alturafundo": if (decimal.TryParse(v, out var bh)) _numH.Value = Math.Clamp(bh, 0, 150); break;
                    case "opacidadefundo": if (decimal.TryParse(v, out var al)) _numAlpha.Value = Math.Clamp(al, 0, 255); break;
                    case "cortexto": try { _btnTxtColor.BackColor = ColorTranslator.FromHtml(v); } catch { } break;
                    case "corfundo": try { _btnBgColor.BackColor = ColorTranslator.FromHtml(v); } catch { } break;
                    case "cpuativo": _chkCpu.Checked = v == "sim"; break;
                    case "cpux": if (int.TryParse(v, out var cx)) _cpuX = Math.Clamp(cx, 0, 480); break;
                    case "cpuy": if (int.TryParse(v, out var cy)) _cpuY = Math.Clamp(cy, 0, 480); break;
                    case "cpufmt": _txtCpuFmt.Text = v; break;
                    case "gpuativo": _chkGpu.Checked = v == "sim"; break;
                    case "gpux": if (int.TryParse(v, out var gx)) _gpuX = Math.Clamp(gx, 0, 480); break;
                    case "gpuy": if (int.TryParse(v, out var gy)) _gpuY = Math.Clamp(gy, 0, 480); break;
                    case "gpufmt": _txtGpuFmt.Text = v; break;
                    case "ramativo": _chkRam.Checked = v == "sim"; break;
                    case "ramx": if (int.TryParse(v, out var rx)) _ramX = Math.Clamp(rx, 0, 480); break;
                    case "ramy": if (int.TryParse(v, out var ry)) _ramY = Math.Clamp(ry, 0, 480); break;
                    case "ramfmt": _txtRamFmt.Text = v; break;
                    default: ApplyExtendedOverlayKey(k, v); break;
                }
            }
        }
        finally { _loading = false; _canvas.Invalidate(); }
    }

    private void UpdateActiveBtn()
    {
        _btnActive.Text = _isActive ? "Monitoramento: ATIVADO (Clique para desligar)" : "Monitoramento: DESLIGADO (Clique para ativar)";
        _btnActive.FlatStyle = FlatStyle.Flat; _btnActive.FlatAppearance.BorderSize = 0; _btnActive.ForeColor = Color.White;
        _btnActive.BackColor = _isActive ? Color.FromArgb(35, 134, 54) : Color.FromArgb(60, 63, 68);
        _btnActive.Font = Theme.Font(10, FontStyle.Bold); _btnActive.Invalidate();
    }

    private sealed class ScreenCanvas : Control
    {
        private readonly MonitoringPage _p;
        private int _dragTarget; // 1=CPU, 2=GPU, 3=RAM
        public ScreenCanvas(MonitoringPage p) { _p = p; DoubleBuffered = true; Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Background);
            using var circleBg = new SolidBrush(Color.FromArgb(22, 24, 28));
            
            using var border = new Pen(Color.FromArgb(80, 85, 95), 2);
            g.FillEllipse(circleBg, 2, 2, Width - 5, Height - 5);
            g.DrawEllipse(border, 2, 2, Width - 5, Height - 5);

            float scale = Width / 480f;
            if (_p._chkGrid.Checked) { using var gp = new Pen(Color.FromArgb(45, 255, 255, 255), 1f); using var cp = new Pen(Color.FromArgb(95, 88, 166, 255), 1f); for (int gPos = 60; gPos < 480; gPos += 60) { float v = gPos * scale; g.DrawLine(gp, v, 0, v, Height); g.DrawLine(gp, 0, v, Width, v); } float mid = 240f * scale; g.DrawLine(cp, mid, 0, mid, Height); g.DrawLine(cp, 0, mid, Width, mid); }
            using var font = new Font(_p._cmbFont.SelectedItem?.ToString() ?? "Segoe UI", (float)_p._numSize.Value * scale, _p._chkBold.Checked ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            using var bgBrush = new SolidBrush(Color.FromArgb((int)_p._numAlpha.Value, _p._btnBgColor.BackColor));
            using var txtBrush = new SolidBrush(_p._btnTxtColor.BackColor);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            void DrawNode(bool on, string label, int x, int y)
            {
                if (!on) return;
                float bw = Math.Max(40, (float)_p._numW.Value) * scale, bh = Math.Max(22, (float)_p._numH.Value) * scale;
                var rect = new RectangleF(x * scale - bw / 2f, y * scale - bh / 2f, bw, bh);
                if (_p._numAlpha.Value > 0) g.FillRectangle(bgBrush, rect);
                g.DrawRectangle(Pens.DimGray, rect.X, rect.Y, rect.Width, rect.Height);
                g.DrawString(label, font, txtBrush, rect, sf);
            }

            DrawNode(_p._chkCpu.Checked, _p._txtCpuFmt.Text.Replace("{v}", "25"), _p._cpuX, _p._cpuY);
            DrawNode(_p._chkGpu.Checked, _p._txtGpuFmt.Text.Replace("{v}", "40"), _p._gpuX, _p._gpuY);
            DrawNode(_p._chkRam.Checked, _p._txtRamFmt.Text.Replace("{v}", "55"), _p._ramX, _p._ramY);
            DrawNode(_p.GpuPowerEnabled, _p.GpuPowerFormat.Replace("{v:0.0}", "18.5").Replace("{v}", "18.5"), _p.GpuPowerX, _p.GpuPowerY);
            DrawNode(_p.GpuTempEnabled, _p.GpuTempFormat.Replace("{v}", "47"), _p.GpuTempX, _p.GpuTempY);
            DrawNode(_p.CpuTempEnabled, _p.CpuTempFormat.Replace("{v}", "52"), _p.CpuTempX, _p.CpuTempY);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            float scale = Width / 480f;
            int Hit(bool on, int x, int y) => on && Math.Abs(e.X - x * scale) < 55 && Math.Abs(e.Y - y * scale) < 28 ? 1 : 0;
            if (Hit(_p._chkCpu.Checked, _p._cpuX, _p._cpuY) == 1) _dragTarget = 1;
            else if (Hit(_p._chkGpu.Checked, _p._gpuX, _p._gpuY) == 1) _dragTarget = 2;
            else if (Hit(_p._chkRam.Checked, _p._ramX, _p._ramY) == 1) _dragTarget = 3;
            else if (Hit(_p.GpuPowerEnabled, _p.GpuPowerX, _p.GpuPowerY) == 1) _dragTarget = 4;
            else if (Hit(_p.GpuTempEnabled, _p.GpuTempX, _p.GpuTempY) == 1) _dragTarget = 5;
            else if (Hit(_p.CpuTempEnabled, _p.CpuTempX, _p.CpuTempY) == 1) _dragTarget = 6;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragTarget == 0) return;
            float scale = Width / 480f;
            int nx = Math.Clamp((int)Math.Round(e.X / scale), 20, 460);
            int ny = Math.Clamp((int)Math.Round(e.Y / scale), 20, 460);
            if (_dragTarget == 1) { _p._cpuX = nx; _p._cpuY = ny; }
            else if (_dragTarget == 2) { _p._gpuX = nx; _p._gpuY = ny; }
            else if (_dragTarget == 3) { _p._ramX = nx; _p._ramY = ny; }
            else if (_dragTarget == 4) { _p.GpuPowerX = nx; _p.GpuPowerY = ny; }
            else if (_dragTarget == 5) { _p.GpuTempX = nx; _p.GpuTempY = ny; }
            else if (_dragTarget == 6) { _p.CpuTempX = nx; _p.CpuTempY = ny; }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e) { if (_dragTarget != 0) { _dragTarget = 0; _p.SaveToFile(); } }
    }
}







