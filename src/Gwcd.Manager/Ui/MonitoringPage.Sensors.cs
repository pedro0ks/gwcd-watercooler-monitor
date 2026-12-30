namespace Gwcd.Manager.Ui;

internal sealed partial class MonitoringPage
{
    private readonly CheckBox _chkGpuPower = new() { Text = "Consumo GPU (W)", AutoSize = true, ForeColor = Theme.Text, Checked = false };
    private readonly TextBox _txtGpuPowerFmt = new() { Width = 105, Text = "{v:0.0} W" };
    private readonly ComboBox _cmbGpuPowerFont = new() { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _numGpuPowerSize = new() { Minimum = 0, Maximum = 120, Value = 0, Width = 52 };
    private readonly Button _btnGpuPowerColor = new() { Text = "Cor", Width = 54, Height = 26, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.Black };
    private bool _gpuPowerColorSet;

    private readonly CheckBox _chkGpuTemp = new() { Text = "Temp GPU (°C)", AutoSize = true, ForeColor = Theme.Text, Checked = false };
    private readonly TextBox _txtGpuTempFmt = new() { Width = 105, Text = "GPU {v}C" };
    private readonly ComboBox _cmbGpuTempFont = new() { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _numGpuTempSize = new() { Minimum = 0, Maximum = 120, Value = 0, Width = 52 };
    private readonly Button _btnGpuTempColor = new() { Text = "Cor", Width = 54, Height = 26, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.Black };
    private bool _gpuTempColorSet;

    private readonly CheckBox _chkCpuTemp = new() { Text = "Temp CPU (°C)", AutoSize = true, ForeColor = Theme.Text, Checked = false };
    private readonly TextBox _txtCpuTempFmt = new() { Width = 105, Text = "CPU {v}C" };
    private readonly ComboBox _cmbCpuTempFont = new() { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _numCpuTempSize = new() { Minimum = 0, Maximum = 120, Value = 0, Width = 52 };
    private readonly Button _btnCpuTempColor = new() { Text = "Cor", Width = 54, Height = 26, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.Black };
    private bool _cpuTempColorSet;

    private void InitExtendedSensorControls(FlowLayoutPanel host)
    {
        foreach (var cmb in new[] { _cmbGpuPowerFont, _cmbGpuTempFont, _cmbCpuTempFont })
        {
            cmb.Items.Add("(Padrão)");
            foreach (var fam in FontFamily.Families) cmb.Items.Add(fam.Name);
            cmb.SelectedIndex = 0;
            cmb.SelectedIndexChanged += (_, _) => SaveToFile();
        }

        void WireColor(Button btn, Action markSet) => btn.Click += (_, _) =>
        {
            using var d = new ColorDialog { Color = btn.BackColor, FullOpen = true };
            if (d.ShowDialog(this) == DialogResult.OK) { btn.BackColor = d.Color; markSet(); SaveToFile(); }
        };
        WireColor(_btnGpuPowerColor, () => _gpuPowerColorSet = true);
        WireColor(_btnGpuTempColor, () => _gpuTempColorSet = true);
        WireColor(_btnCpuTempColor, () => _cpuTempColorSet = true);

        foreach (var chk in new[] { _chkGpuPower, _chkGpuTemp, _chkCpuTemp }) chk.CheckedChanged += (_, _) => SaveToFile();
        foreach (var tb in new[] { _txtGpuPowerFmt, _txtGpuTempFmt, _txtCpuTempFmt }) tb.TextChanged += (_, _) => SaveToFile();
        foreach (var num in new[] { _numGpuPowerSize, _numGpuTempSize, _numCpuTempSize }) num.ValueChanged += (_, _) => SaveToFile();

        FlowLayoutPanel Card(CheckBox chk, TextBox fmt, ComboBox font, NumericUpDown size, Button colorBtn)
        {
            var box = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 10, 14, 0) };
            var styleRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            styleRow.Controls.AddRange([font, size, colorBtn]);
            box.Controls.AddRange([chk, fmt, styleRow]);
            return box;
        }

        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        row.Controls.Add(Card(_chkGpuPower, _txtGpuPowerFmt, _cmbGpuPowerFont, _numGpuPowerSize, _btnGpuPowerColor));
        row.Controls.Add(Card(_chkGpuTemp, _txtGpuTempFmt, _cmbGpuTempFont, _numGpuTempSize, _btnGpuTempColor));
        row.Controls.Add(Card(_chkCpuTemp, _txtCpuTempFmt, _cmbCpuTempFont, _numCpuTempSize, _btnCpuTempColor));
        host.Controls.Add(row);
    }

    internal bool GpuPowerEnabled => _chkGpuPower.Checked;
    internal bool GpuTempEnabled => _chkGpuTemp.Checked;
    internal bool CpuTempEnabled => _chkCpuTemp.Checked;
    internal string GpuPowerFormat => _txtGpuPowerFmt.Text;
    internal string GpuTempFormat => _txtGpuTempFmt.Text;
    internal string CpuTempFormat => _txtCpuTempFmt.Text;
    internal int GpuPowerX = 240, GpuPowerY = 330;
    internal int GpuTempX = 240, GpuTempY = 440;
    internal int CpuTempX = 240, CpuTempY = 140;
    internal string BuildExtendedOverlayLines()
    {
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        static string FontVal(ComboBox cmb) => cmb.SelectedIndex <= 0 ? "" : (cmb.SelectedItem?.ToString() ?? "");
        return string.Join("\r\n",
            $"GpuPowerAtivo={(_chkGpuPower.Checked ? "sim" : "nao")}",
            $"GpuPowerX={GpuPowerX}",
            $"GpuPowerY={GpuPowerY}",
            $"GpuPowerFmt={_txtGpuPowerFmt.Text}",
            $"GpuPowerFonte={FontVal(_cmbGpuPowerFont)}",
            $"GpuPowerTamanho={_numGpuPowerSize.Value}",
            $"GpuPowerCor={(_gpuPowerColorSet ? Hex(_btnGpuPowerColor.BackColor) : "")}",
            $"GpuTempAtivo={(_chkGpuTemp.Checked ? "sim" : "nao")}",
            $"GpuTempX={GpuTempX}",
            $"GpuTempY={GpuTempY}",
            $"GpuTempFmt={_txtGpuTempFmt.Text}",
            $"GpuTempFonte={FontVal(_cmbGpuTempFont)}",
            $"GpuTempTamanho={_numGpuTempSize.Value}",
            $"GpuTempCor={(_gpuTempColorSet ? Hex(_btnGpuTempColor.BackColor) : "")}",
            $"CpuTempAtivo={(_chkCpuTemp.Checked ? "sim" : "nao")}",
            $"CpuTempX={CpuTempX}",
            $"CpuTempY={CpuTempY}",
            $"CpuTempFmt={_txtCpuTempFmt.Text}",
            $"CpuTempFonte={FontVal(_cmbCpuTempFont)}",
            $"CpuTempTamanho={_numCpuTempSize.Value}",
            $"CpuTempCor={(_cpuTempColorSet ? Hex(_btnCpuTempColor.BackColor) : "")}"
        ) + "\r\n";
    }

    internal void ApplyExtendedOverlayKey(string key, string value)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        static bool IsYes(string v) => v.Equals("sim", StringComparison.OrdinalIgnoreCase) || v == "1";
        static void SetFont(ComboBox cmb, string v)
        {
            if (string.IsNullOrWhiteSpace(v)) { cmb.SelectedIndex = 0; return; }
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                if (string.Equals(cmb.Items[i]?.ToString(), v, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
        }
        static void SetColor(Button btn, ref bool flag, string v)
        {
            if (string.IsNullOrWhiteSpace(v)) { flag = false; return; }
            try { btn.BackColor = ColorTranslator.FromHtml(v); flag = true; } catch { }
        }
        static void SetSize(NumericUpDown num, string v, System.Globalization.CultureInfo c)
        {
            if (decimal.TryParse(v, System.Globalization.NumberStyles.Number, c, out var d))
                num.Value = Math.Clamp(d, num.Minimum, num.Maximum);
        }

        switch (key)
        {
            case "gpupowerativo": _chkGpuPower.Checked = IsYes(value); break;
            case "gpupowerx": if (int.TryParse(value, inv, out var gpx)) GpuPowerX = Math.Clamp(gpx, 0, 480); break;
            case "gpupowery": if (int.TryParse(value, inv, out var gpy)) GpuPowerY = Math.Clamp(gpy, 0, 480); break;
            case "gpupowerfmt": _txtGpuPowerFmt.Text = value; break;
            case "gpupowerfonte": SetFont(_cmbGpuPowerFont, value); break;
            case "gpupowertamanho": SetSize(_numGpuPowerSize, value, inv); break;
            case "gpupowercor": SetColor(_btnGpuPowerColor, ref _gpuPowerColorSet, value); break;

            case "gputempativo": _chkGpuTemp.Checked = IsYes(value); break;
            case "gputempx": if (int.TryParse(value, inv, out var gtx)) GpuTempX = Math.Clamp(gtx, 0, 480); break;
            case "gputempy": if (int.TryParse(value, inv, out var gty)) GpuTempY = Math.Clamp(gty, 0, 480); break;
            case "gputempfmt": _txtGpuTempFmt.Text = value; break;
            case "gputempfonte": SetFont(_cmbGpuTempFont, value); break;
            case "gputemptamanho": SetSize(_numGpuTempSize, value, inv); break;
            case "gputempcor": SetColor(_btnGpuTempColor, ref _gpuTempColorSet, value); break;

            case "cputempativo": _chkCpuTemp.Checked = IsYes(value); break;
            case "cputempx": if (int.TryParse(value, inv, out var ctx)) CpuTempX = Math.Clamp(ctx, 0, 480); break;
            case "cputempy": if (int.TryParse(value, inv, out var cty)) CpuTempY = Math.Clamp(cty, 0, 480); break;
            case "cputempfmt": _txtCpuTempFmt.Text = value; break;
            case "cputempfonte": SetFont(_cmbCpuTempFont, value); break;
            case "cputemptamanho": SetSize(_numCpuTempSize, value, inv); break;
            case "cputempcor": SetColor(_btnCpuTempColor, ref _cpuTempColorSet, value); break;
        }
    }
}

