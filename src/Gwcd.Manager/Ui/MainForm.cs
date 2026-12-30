using System.Globalization;
using Gwcd.Core.Ipc;
using Gwcd.Core.Localization;
using Gwcd.Core.Player;
using Gwcd.Core.Settings;
using Gwcd.Manager.Imaging;
using Gwcd.Manager.Library;
using Gwcd.Manager.Services;
using static Gwcd.Manager.Ui.Widgets;

namespace Gwcd.Manager.Ui;

/// <summary>
/// Janela de gerenciamento. SÃ³ existe enquanto estÃ¡ aberta: fechar a janela nÃ£o para a tela,
/// quem toca Ã© o player em segundo plano.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly AppPaths _paths = AppPaths.Default;
    private readonly LibraryStore _library;
    private readonly PlayerControl _player;
    private AppSettings _settings;
    private readonly Texts _texts;

    private readonly Label _statusDot = new();
    private readonly Label _statusText = new();
    private readonly RoundPreview _preview = new();
    private readonly Label _currentName = new();
    private readonly Button _stopButton = new();
    private readonly Button _settingsButton = new();
    private readonly Button _monitorButton = new();
    private MonitoringPage? _monitorPage;
    private readonly Panel _content = new() { Dock = DockStyle.Fill };
    private SettingsPage? _settingsPage;
    private readonly FlowLayoutPanel _gallery = new();
    private readonly Panel _progressPanel = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _progressText = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 1500 };
    private readonly ContextMenuStrip _tileMenu = new();
    private bool _busy;
    private Point _dragStart;
    private float _dragOriginX, _dragOriginY;
    private bool _draggingPreview;
    private float _mediaOffsetXVal, _mediaOffsetYVal, _mediaScaleVal = 1f;
    private Label? _framingBadge;
    private bool _previewWired;
    private CheckBox? _textEnabled;
    private TextBox? _textInput;
    private NumericUpDown? _textX, _textY, _textSize;
    private string _textFontName = "Segoe UI";
    private bool _textFontBold = true;
    private Color _textColor = Color.White;

    /// <summary>
    /// Preenchido quando a janela fecha para reabrir em outro idioma: os textos sÃ£o montados uma vez,
    /// entÃ£o trocar de idioma recria a janela no mesmo lugar (ver Program).
    /// </summary>
    public WindowPlacement? ReopenAt { get; private set; }

    public readonly record struct WindowPlacement(Rectangle Bounds, FormWindowState State);

    public MainForm(WindowPlacement? placement = null)
    {
        _library = new LibraryStore(_paths);
        _player = new PlayerControl(_paths);
        _player.MigrateLegacyAutostart();
        _settings = AppSettings.Load(_paths.SettingsFile);
        _texts = Texts.For(_settings.Language);

        Text = _texts.WindowTitle;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(1000, 660);
        MinimumSize = new Size(840, 580);
        StartPosition = FormStartPosition.CenterScreen;
        if (placement is { } p)
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = p.Bounds;
            WindowState = p.State == FormWindowState.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        }
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        AllowDrop = true;

        BuildLayout();
        RefreshGallery();
        UpdateCurrent();
        WireDragAndDrop(this);

        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();
        RefreshStatus();

        // Garante que o que estava tocando continue (ex.: player foi fechado).
        if (_settings.Current is not null)
            _player.StartPlayer();
    }

    // ---------------- layout ----------------

    private void BuildLayout()
    {
        // CabeÃ§alho
        var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Theme.Panel, Padding = new Padding(24, 0, 24, 0) };
        var title = new Label
        {
            Text = "GWCD", Font = Theme.Font(17, FontStyle.Bold), ForeColor = Theme.Text,
            AutoSize = true, Location = new Point(22, 10),
        };
        var subtitle = new Label
        {
            Text = _texts.Subtitle, ForeColor = Theme.TextMuted,
            AutoSize = true, Location = new Point(25, 44),
        };
        var status = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Padding = new Padding(0, 17, 0, 0), BackColor = Theme.Panel,
        };
        _statusDot.Text = "â—";
        _statusDot.AutoSize = true;
        _statusDot.Font = Theme.Font(12);
        _statusDot.Margin = new Padding(0, 0, 4, 0);
        _statusText.AutoSize = true;
        _statusText.MaximumSize = new Size(420, 0);
        _statusText.Margin = new Padding(0, 0, 20, 0);
        _statusText.ForeColor = Theme.Text;
        StyleButton(_settingsButton, _texts.SettingsButton, primary: false);
        _settingsButton.Width = 160;
        _settingsButton.Margin = new Padding(0);
        // Com as configuraÃ§Ãµes abertas o botÃ£o fica destacado (nÃ£o desativado: o cinza de desativado
        // some no fundo escuro) e clicar nele de novo volta para a biblioteca.
        _settingsButton.Click += (_, _) =>
        {
            if (_settingsPage is null)
                OpenSettings();
            else
                CloseSettings();
        };
        StyleButton(_monitorButton, "Monitoramento", primary: false); _monitorButton.Width = 145; _monitorButton.Margin = new Padding(0, 0, 10, 0); _monitorButton.Click += (_, _) => { if (_monitorPage is null) { if (_settingsPage is not null) CloseSettings(); _monitorPage = new MonitoringPage(() => { Controls.Remove(_monitorPage); _monitorPage.Dispose(); _monitorPage = null; _content.Visible = true; }); _content.Visible = false; Controls.Add(_monitorPage); _monitorPage.BringToFront(); } else { Controls.Remove(_monitorPage); _monitorPage.Dispose(); _monitorPage = null; _content.Visible = true; } };
        status.Controls.AddRange([_statusDot, _statusText, _monitorButton, _settingsButton]);
        RowLayout.CenterOn(_settingsButton, _statusDot, _statusText);
        header.Controls.AddRange([status, title, subtitle]);

        // Coluna esquerda: o que estÃ¡ na tela
        var left = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 330, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(28, 20, 20, 20), BackColor = Theme.Background, AutoScroll = true,
        };
        left.Controls.Add(SectionLabel(_texts.NowOnScreen));
        _preview.Size = new Size(270, 270);
        _preview.Margin = new Padding(0, 6, 0, 6);
        _preview.Placeholder = _texts.NothingPlaying;
        left.Controls.Add(_preview);

        _currentName.AutoSize = false;
        _currentName.Size = new Size(270, 26);
        _currentName.TextAlign = ContentAlignment.MiddleCenter;
        _currentName.Font = Theme.Font(11, FontStyle.Bold);
        left.Controls.Add(_currentName);
        BuildMediaAndTextControls(left);

        StyleButton(_stopButton, _texts.StopAnimation, primary: false);
        _stopButton.Width = 270;
        _stopButton.Click += (_, _) => Play(null);
        left.Controls.Add(_stopButton);
        BuildMediaAndTextControls(left);

        // Ãrea da biblioteca
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 20, 24, 12), BackColor = Theme.Background };
        var libHeader = new Panel { Dock = DockStyle.Top, Height = 64 };
        var libTitle = new Label { Text = _texts.Library, Font = Theme.Font(9, FontStyle.Bold), ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(8, 0) };
        var libHint = new Label
        {
            Text = _texts.LibraryHint,
            ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(8, 24),
        };
        var addButton = new Button();
        StyleButton(addButton, _texts.AddGifButton, primary: true);
        addButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        addButton.Click += (_, _) => PickFiles();
        libHeader.Controls.AddRange([libTitle, libHint, addButton]);
        libHeader.Resize += (_, _) => HeaderLayout.Apply(libHeader, libHint, addButton);

        _gallery.Dock = DockStyle.Fill;
        _gallery.AutoScroll = true;
        _gallery.BackColor = Theme.Background;
        _gallery.Padding = new Padding(0, 4, 0, 4);
        right.Controls.Add(_gallery);
        right.Controls.Add(libHeader);

        // Barra de progresso (importaÃ§Ã£o / reconversÃ£o)
        _progressPanel.Dock = DockStyle.Bottom;
        _progressPanel.Height = 44;
        _progressPanel.BackColor = Theme.Panel;
        _progressPanel.Visible = false;
        _progressPanel.Padding = new Padding(24, 12, 24, 12);
        _progress.Dock = DockStyle.Right;
        _progress.Width = 300;
        _progressText.Dock = DockStyle.Fill;
        _progressText.TextAlign = ContentAlignment.MiddleLeft;
        _progressPanel.Controls.AddRange([_progressText, _progress]);

        var removeItem = new ToolStripMenuItem(_texts.MenuRemove);
        removeItem.Click += async (_, _) =>
        {
            if (_tileMenu.SourceControl is Tile t)
                await Remove(t.ItemId, t.Text);
        };
        var playItem = new ToolStripMenuItem(_texts.MenuShowOnScreen);
        playItem.Click += (_, _) =>
        {
            if (_tileMenu.SourceControl is Tile t)
                Play(t.ItemId);
        };
                var renameItem = new ToolStripMenuItem("Renomear");
        renameItem.Click += (_, _) =>
        {
            if (_tileMenu.SourceControl is not Tile t)
                return;
            using var dlg = new Form
            {
                Text = "Renomear mídia",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(340, 115),
                MinimizeBox = false,
                MaximizeBox = false
            };
            var tb = new TextBox { Text = t.Text, Left = 14, Top = 16, Width = 312 };
            var ok = new Button { Text = "Salvar", DialogResult = DialogResult.OK, Left = 162, Top = 58, Width = 78 };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Left = 248, Top = 58, Width = 78 };
            dlg.Controls.AddRange([tb, ok, cancel]);
            dlg.AcceptButton = ok;
            dlg.CancelButton = cancel;
            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;
            try
            {
                _library.Rename(t.ItemId, tb.Text);
                RefreshGallery();
                if (_settings.Current == t.ItemId)
                    UpdateCurrent();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, TrayText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        _tileMenu.Items.AddRange([playItem, renameItem, removeItem]);

        // Biblioteca + coluna esquerda ficam num painel sÃ³, que some enquanto as configuraÃ§Ãµes estÃ£o abertas.
        _content.Controls.Add(right);
        _content.Controls.Add(left);
        Controls.Add(_content);
        Controls.Add(_progressPanel);
        Controls.Add(header);
    }

    // ---------------- estado ----------------

    private void RefreshGallery()
    {
        _gallery.SuspendLayout();
        foreach (Control c in _gallery.Controls.Cast<Control>().ToList())
            c.Dispose();
        _gallery.Controls.Clear();

        var add = new Tile("", _texts.AddGif, null, isAddButton: true);
        add.Activated += (_, _) => PickFiles();
        _gallery.Controls.Add(add);

        foreach (var item in _library.List())
        {
            var tile = new Tile(item.Id, item.Name, LoadThumb(item.ThumbPath)) { IsCurrent = item.Id == _settings.Current };
            tile.Activated += (_, _) => Play(item.Id);
            tile.RemoveRequested += async (_, _) => await Remove(item.Id, item.Name);
            tile.ContextMenuStrip = _tileMenu;
            _gallery.Controls.Add(tile);
        }
        _gallery.ResumeLayout();
        WireDragAndDrop(_gallery);
    }

    private static Image? LoadThumb(string path)
    {
        try
        {
            // CÃ³pia em memÃ³ria: nÃ£o deixa o arquivo travado (precisa poder apagar/regravar).
            using var ms = new MemoryStream(File.ReadAllBytes(path));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch (Exception e) when (e is IOException or ArgumentException or OutOfMemoryException)
        {
            return null;
        }
    }

    private void UpdateCurrent()
    {
        var item = _library.TryRead(_settings.Current);
        _preview.Fit = _settings.Fit;
        Image? image = null;
        if (item is not null)
        {
            try
            {
                image = Image.FromFile(item.SourcePath);
            }
            catch (Exception e) when (e is IOException or OutOfMemoryException or ArgumentException)
            {
                image = null;
            }
        }
        _preview.SetImage(image);
        _currentName.Text = item?.Name ?? "";
        _stopButton.Enabled = item is not null;
        foreach (var tile in _gallery.Controls.OfType<Tile>())
            tile.IsCurrent = item is not null && tile.ItemId == item.Id;
    }

    private void RefreshStatus()
    {
        var status = _player.ReadStatus(_texts);
        _statusDot.ForeColor = status.State switch
        {
            PlayerState.Playing => Theme.Ok,
            PlayerState.NoDevice => Theme.Warn,
            PlayerState.Error => Theme.Error,
            _ => Theme.TextMuted,
        };
        _statusText.Text = status.Message;
        RowLayout.CenterOn(_settingsButton, _statusDot, _statusText); // a mensagem pode quebrar linha
    }

    // ---------------- aÃ§Ãµes ----------------

    private void Play(string? id)
    {
        if (_busy)
            return;
        _settings = _settings with { Current = id };
        _player.Apply(_settings);
        UpdateCurrent();
        RefreshStatus();
    }

    private void PickFiles()
    {
        if (_busy)
            return;
        using var dialog = new OpenFileDialog
        {
            Title = _texts.PickFilesTitle,
            Filter = _texts.PickFilesFilter,
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _ = AddFiles(dialog.FileNames);
    }

    private async Task AddFiles(IReadOnlyList<string> files)
    {
        if (_busy)
            return;
        var supported = files.Where(f => FrameImporter.SupportedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if (supported.Count == 0)
        {
            MessageBox.Show(this, _texts.NoSupportedFiles, TrayText.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var options = ImportOptions.From(_settings);
        var errors = new List<string>();
        LibraryItem? last = null;
        await RunBusy(async report =>
        {
            for (var i = 0; i < supported.Count; i++)
            {
                var file = supported[i];
                var prefix = supported.Count > 1 ? $"({i + 1}/{supported.Count}) " : "";
                report(prefix + _texts.Converting(Path.GetFileName(file)), 0);
                try
                {
                    last = await Task.Run(() => _library.Add(file, options,
                        new Progress<double>(p => report(prefix + _texts.Converting(Path.GetFileName(file)), p))));
                }
                catch (Exception e) when (e is ImportException or IOException or UnauthorizedAccessException)
                {
                    errors.Add($"{Path.GetFileName(file)}: {ErrorText(e)}");
                }
            }
        });

        RefreshGallery();
        if (last is not null)
            Play(last.Id); // quem adiciona um GIF quase sempre quer vÃª-lo na tela
        if (errors.Count > 0)
            MessageBox.Show(this, _texts.SomeFilesFailed + "\n\n" + string.Join("\n", errors),
                TrayText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private async Task Remove(string id, string name)
    {
        if (_busy)
            return;
        if (MessageBox.Show(this, _texts.ConfirmRemove(name), TrayText.AppName,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        if (_settings.Current == id)
            Play(null); // solta o arquivo no player e na prÃ©-visualizaÃ§Ã£o antes de apagar
        await RunBusy(async report =>
        {
            report(_texts.Removing(name), 0);
            await Task.Run(() => _library.Remove(id));
        });
        RefreshGallery();
    }

    /// <summary>Mostra as configuraÃ§Ãµes no lugar da biblioteca, na prÃ³pria janela.</summary>
    private void OpenSettings()
    {
        if (_busy || _settingsPage is not null)
            return;
        _settingsPage = new SettingsPage(_settings, _player.StartsWithWindows, _texts);
        _settingsPage.Saved += async (_, _) => await SaveSettings();
        _settingsPage.BackRequested += (_, _) => CloseSettings();
        SetActive(_settingsButton, true);
        _content.Visible = false;
        Controls.Add(_settingsPage);
        _settingsPage.BringToFront(); // o Dock = Fill tem de ser resolvido depois do cabeÃ§alho
        _settingsPage.Focus();
        _preview.StopAnimation();
    }

    private void CloseSettings()
    {
        if (_settingsPage is null)
            return;
        Controls.Remove(_settingsPage);
        _settingsPage.Dispose();
        _settingsPage = null;
        _content.Visible = true;
        SetActive(_settingsButton, false);
        if (WindowState != FormWindowState.Minimized)
            _preview.StartAnimation();
    }

    private async Task SaveSettings()
    {
        if (_settingsPage is null)
            return;
        var autostart = _settingsPage.StartsWithWindows;
        var updated = _settingsPage.Result with { Current = _settings.Current };
        CloseSettings();

        if (autostart != _player.StartsWithWindows)
            _player.StartsWithWindows = autostart;
        if (updated == _settings)
            return;
        var rebuild = updated.ChangesConversion(_settings);
        var languageChanged = updated.Language != _settings.Language;
        _settings = updated;
        if (rebuild)
            await RebuildLibrary(); // grava e avisa o player no fim
        else
            _player.Reload(_settings); // o player tambÃ©m mostra textos (Ã­cone, status)

        if (languageChanged)
        {
            ReopenAt = new WindowPlacement(WindowState == FormWindowState.Normal ? Bounds : RestoreBounds, WindowState);
            Close();
        }
    }

    /// <summary>Erro de importaÃ§Ã£o no idioma escolhido; os do sistema jÃ¡ vÃªm no idioma do Windows.</summary>
    private string ErrorText(Exception e) => e is ImportException ie ? ie.Describe(_texts) : e.Message;

    /// <summary>RotaÃ§Ã£o, enquadramento e qualidade ficam "gravados" nos quadros: reconverte tudo.</summary>
    private async Task RebuildLibrary()
    {
        _preview.Fit = _settings.Fit;
        _preview.Invalidate();

        var items = _library.List();
        var options = ImportOptions.From(_settings);
        var errors = new List<string>();
        await RunBusy(async report =>
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var prefix = _texts.ApplyingSettings(i + 1, items.Count, item.Name);
                try
                {
                    await Task.Run(() => _library.Build(item, options, new Progress<double>(p => report(prefix, p))));
                }
                catch (Exception e) when (e is ImportException or IOException or UnauthorizedAccessException)
                {
                    errors.Add($"{item.Name}: {ErrorText(e)}");
                }
            }
        });
        _player.Apply(_settings);
        RefreshGallery();
        UpdateCurrent();
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), TrayText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void BuildMediaAndTextControls(FlowLayoutPanel left)
    {
        WirePreviewFramingGestures();

        var mediaBar = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Width = 270,
            Height = 36,
            Margin = new Padding(0, 8, 0, 0)
        };
        _framingBadge = new Label
        {
            Text = "X: 0  Y: 0  100%",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Width = 126,
            Height = 30,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var resetFraming = new Button { Text = "Reset", Width = 54, Height = 30, Margin = new Padding(0, 0, 4, 0) };
        var applyMedia = new Button { Text = "Aplicar", Width = 78, Height = 30 };
        resetFraming.Click += (_, _) =>
        {
            _mediaOffsetXVal = 0f;
            _mediaOffsetYVal = 0f;
            _mediaScaleVal = 1f;
            UpdateFramingBadge();
            _preview.Invalidate();
        };
        applyMedia.Click += async (_, _) => await ApplyMediaFramingAsync();
        mediaBar.Controls.AddRange([_framingBadge, resetFraming, applyMedia]);

        var textBox = new GroupBox
        {
            Text = "Texto na tela",
            ForeColor = Theme.Text,
            Width = 270,
            Height = 152,
            Margin = new Padding(0, 8, 0, 0)
        };
        _textEnabled = new CheckBox { Text = "Ativo", ForeColor = Theme.Text, Left = 10, Top = 22, Width = 68 };
        _textInput = new TextBox { Left = 82, Top = 20, Width = 176, PlaceholderText = "Digite aqui..." };
        _textX = new NumericUpDown { Left = 10, Top = 54, Width = 76, Minimum = 0, Maximum = 480, Value = 240 };
        _textY = new NumericUpDown { Left = 94, Top = 54, Width = 76, Minimum = 0, Maximum = 480, Value = 240 };
        _textSize = new NumericUpDown { Left = 178, Top = 54, Width = 80, Minimum = 8, Maximum = 160, Value = 28 };
        var fontBtn = new Button { Text = "Fonte", Left = 10, Top = 90, Width = 120, Height = 28 };
        var colorBtn = new Button { Text = "Cor", Left = 138, Top = 90, Width = 120, Height = 28 };
        var saveText = new Button { Text = "Salvar texto", Left = 10, Top = 114, Width = 248, Height = 28 };

        fontBtn.Click += (_, _) =>
        {
            using var fd = new FontDialog { Font = new Font(_textFontName, (float)(_textSize?.Value ?? 28), _textFontBold ? FontStyle.Bold : FontStyle.Regular) };
            if (fd.ShowDialog(this) != DialogResult.OK) return;
            _textFontName = fd.Font.Name;
            _textFontBold = fd.Font.Bold;
            if (_textSize is not null) _textSize.Value = Math.Clamp((decimal)Math.Round(fd.Font.Size), _textSize.Minimum, _textSize.Maximum);
        };
        colorBtn.Click += (_, _) =>
        {
            using var cd = new ColorDialog { Color = _textColor, FullOpen = true };
            if (cd.ShowDialog(this) == DialogResult.OK) _textColor = cd.Color;
        };
        saveText.Click += (_, _) => SaveOverlayText();

        textBox.Controls.AddRange([_textEnabled, _textInput, _textX, _textY, _textSize, fontBtn, colorBtn, saveText]);
        left.Controls.AddRange([mediaBar, textBox]);
        LoadOverlayTextIntoUi();
    }

    private void UpdateFramingBadge()
    {
        if (_framingBadge is not null)
            _framingBadge.Text = $"X: {Math.Round(_mediaOffsetXVal)}  Y: {Math.Round(_mediaOffsetYVal)}  {Math.Round(_mediaScaleVal * 100)}%";
    }

    private void SyncPreviewFraming()
    {
        _preview.OffsetX = _mediaOffsetXVal;
        _preview.OffsetY = _mediaOffsetYVal;
        _preview.Scale = _mediaScaleVal;
        UpdateFramingBadge();
        _preview.Invalidate();
    }


    private sealed class PreviewWheelFilter(MainForm owner) : IMessageFilter
    {
        private const int WM_MOUSEWHEEL = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL || owner.IsDisposed || !owner._preview.IsHandleCreated)
                return false;

            var screenPt = new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF));
            var clientPt = owner._preview.PointToClient(screenPt);
            if (!owner._preview.ClientRectangle.Contains(clientPt))
                return false;

            float d = Math.Min(owner._preview.Width, owner._preview.Height) - 12f;
            float cx = owner._preview.Width / 2f;
            float cy = owner._preview.Height / 2f;
            float r = d / 2f;
            float dx = clientPt.X - cx;
            float dy = clientPt.Y - cy;
            if (dx * dx + dy * dy > r * r)
                return false;

            short delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            float step = delta > 0 ? 0.08f : -0.08f;
            owner._mediaScaleVal = Math.Clamp(owner._mediaScaleVal + step, 0.1f, 3.0f);
            owner.SyncPreviewFraming();
            return true;
        }
    }
    private void WirePreviewFramingGestures()
    {
        if (_previewWired) return;
        _previewWired = true;
        var wheelFilter = new PreviewWheelFilter(this);
        Application.AddMessageFilter(wheelFilter);
        Disposed += (_, _) => Application.RemoveMessageFilter(wheelFilter);

        _preview.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            _draggingPreview = true;
            _dragStart = e.Location;
            _dragOriginX = _mediaOffsetXVal;
            _dragOriginY = _mediaOffsetYVal;
            _preview.Focus();
            _preview.Capture = true;
        };

        _preview.MouseMove += (_, e) =>
        {
            if (!_draggingPreview) return;
            float ratio = 480f / Math.Max(1, Math.Min(_preview.Width, _preview.Height));
            _mediaOffsetXVal = Math.Clamp(_dragOriginX + (e.X - _dragStart.X) * ratio, -480f, 480f);
            _mediaOffsetYVal = Math.Clamp(_dragOriginY + (e.Y - _dragStart.Y) * ratio, -480f, 480f);
            SyncPreviewFraming();
        };

        void EndDrag()
        {
            if (!_draggingPreview) return;
            _draggingPreview = false;
            _preview.Capture = false;
        }

        _preview.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) EndDrag(); };
        _preview.MouseCaptureChanged += (_, _) => EndDrag();

        _preview.MouseWheel += (_, e) =>
        {
            float step = e.Delta > 0 ? 0.08f : -0.08f;
            _mediaScaleVal = Math.Clamp(_mediaScaleVal + step, 0.1f, 3.0f);
            SyncPreviewFraming();
        };

        _preview.DoubleClick += (_, _) =>
        {
            _mediaOffsetXVal = 0f;
            _mediaOffsetYVal = 0f;
            _mediaScaleVal = 1f;
            SyncPreviewFraming();
        };
    }
    private async Task ApplyMediaFramingAsync()
    {
        if (_busy || _settings.Current is null) return;
        var item = _library.TryRead(_settings.Current);
        if (item is null) return;

        var opts = new ImportOptions
        {
            Rotation = _settings.Rotation,
            Fit = _settings.Fit,
            Quality = _settings.JpegQuality,
            OffsetX = _mediaOffsetXVal,
            OffsetY = _mediaOffsetYVal,
            Scale = _mediaScaleVal
        };

        await RunBusy(async report =>
        {
            report("Atualizando enquadramento...", 0);
            await Task.Run(() => _library.Build(item, opts));
        });

        _player.Apply(_settings);
        RefreshGallery();
        UpdateCurrent();
    }

    private string GetOverlayPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GWCD", "overlay.txt");

    private void LoadOverlayTextIntoUi()
    {
        var path = GetOverlayPath();
        if (!File.Exists(path)) return;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || !line.Contains('=')) continue;
            var p = line.Split('=', 2);
            var k = p[0].Trim().ToLowerInvariant();
            var v = p[1].Trim();
            switch (k)
            {
                case "texto_ativo": if (_textEnabled is not null) _textEnabled.Checked = v is "1" or "sim" or "true"; break;
                case "texto_conteudo": if (_textInput is not null) _textInput.Text = v; break;
                case "texto_x": if (_textX is not null && decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var x)) _textX.Value = Math.Clamp(x, _textX.Minimum, _textX.Maximum); break;
                case "texto_y": if (_textY is not null && decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var y)) _textY.Value = Math.Clamp(y, _textY.Minimum, _textY.Maximum); break;
                case "texto_tamanho": if (_textSize is not null && decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var s)) _textSize.Value = Math.Clamp(s, _textSize.Minimum, _textSize.Maximum); break;
                case "texto_fonte": if (!string.IsNullOrWhiteSpace(v)) _textFontName = v; break;
                case "texto_negrito": _textFontBold = v is "1" or "sim" or "true"; break;
                case "texto_cor":
                    try { _textColor = ColorTranslator.FromHtml(v); } catch { }
                    break;
            }
        }
    }

    private void SaveOverlayText()
    {
        var path = GetOverlayPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : [];
        var updates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["texto_ativo"] = (_textEnabled?.Checked ?? false) ? "sim" : "nao",
            ["texto_conteudo"] = (_textInput?.Text ?? "").Replace("\r", " ").Replace("\n", " "),
            ["texto_x"] = (_textX?.Value ?? 240).ToString(CultureInfo.InvariantCulture),
            ["texto_y"] = (_textY?.Value ?? 240).ToString(CultureInfo.InvariantCulture),
            ["texto_tamanho"] = (_textSize?.Value ?? 28).ToString(CultureInfo.InvariantCulture),
            ["texto_fonte"] = _textFontName,
            ["texto_negrito"] = _textFontBold ? "sim" : "nao",
            ["texto_cor"] = $"#{_textColor.R:X2}{_textColor.G:X2}{_textColor.B:X2}"
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#') || !trimmed.Contains('=')) continue;
            var key = trimmed.Split('=', 2)[0].Trim();
            if (updates.Remove(key, out var val))
                lines[i] = $"{key}={val}";
        }
        foreach (var kv in updates)
            lines.Add($"{kv.Key}={kv.Value}");

        File.WriteAllLines(path, lines);
    }

    private async Task RunBusy(Func<Action<string, double>, Task> work)
    {
        _busy = true;
        UseWaitCursor = true;
        _settingsButton.Enabled = _gallery.Enabled = false;
        _progressPanel.Visible = true;
        void Report(string text, double fraction)
        {
            _progressText.Text = text;
            _progress.Value = (int)Math.Clamp(fraction * 100, 0, 100);
        }
        try
        {
            await work(Report);
        }
        finally
        {
            _progressPanel.Visible = false;
            _settingsButton.Enabled = _gallery.Enabled = true;
            UseWaitCursor = false;
            _busy = false;
        }
    }

    // ---------------- arrastar e soltar ----------------

    private void WireDragAndDrop(Control root)
    {
        foreach (var c in Descendants(root).Prepend(root))
        {
            c.AllowDrop = true;
            c.DragEnter -= OnDragEnter;
            c.DragDrop -= OnDragDrop;
            c.DragEnter += OnDragEnter;
            c.DragDrop += OnDragDrop;
        }
    }

    private static IEnumerable<Control> Descendants(Control c) =>
        c.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));

    private void OnDragEnter(object? sender, DragEventArgs e) =>
        e.Effect = !_busy && e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
            _ = AddFiles(files);
    }

    // ---------------- ciclo de vida ----------------

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        // No desligamento do Windows nÃ£o faz sentido subir nem parar nada.
        // Reabrindo em outro idioma: nada de subir ou parar o player.
        if (e.Cancel || e.CloseReason != CloseReason.UserClosing || ReopenAt is not null)
            return;
        if (_settings.OnClose == CloseAction.StopAndExit)
        {
            _player.StopPlayer();
            return;
        }
        // Fechar a janela manda o app para a bandeja: quem fica lÃ¡ Ã© o player (poucos MB), nÃ£o esta
        // janela. Ele pode nÃ£o estar rodando (nada selecionado, ou "Parar a tela e sair" no Ã­cone),
        // entÃ£o Ã© iniciado aqui; sem animaÃ§Ã£o ele sÃ³ espera, com o Ã­cone para reabrir a janela.
        _player.StartPlayer();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // Minimizada (ou escondida atrÃ¡s das configuraÃ§Ãµes) nÃ£o gasta CPU animando a prÃ©-visualizaÃ§Ã£o.
        if (WindowState == FormWindowState.Minimized || _settingsPage is not null)
            _preview.StopAnimation();
        else
            _preview.StartAnimation();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
            _tileMenu.Dispose();
        }
        base.Dispose(disposing);
    }
}








