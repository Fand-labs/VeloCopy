using System.Diagnostics;

namespace VeloCopy;

public sealed class MainForm : Form
{
    private readonly List<string> _sources = new();
    private readonly AppSettings _settings = AppSettings.Load();

    private readonly TextBox _srcBox;
    private readonly TextBox _dstBox;
    private readonly Button _btnAddSource;
    private readonly Button _btnDest;
    private readonly Button _btnCopy;
    private readonly Button _btnMove;
    private readonly Button _btnCancel;
    private readonly Button _btnSkip;
    private readonly Button _btnQueue;
    private readonly Button _btnMenu;
    private readonly CheckBox _chkVerify;
    private readonly CheckBox _chkOverwrite;
    private readonly FlatProgressBar _bar;
    private readonly Label _lblStatus;
    private readonly Label _lblActive;
    private readonly Label _lblErrors;
    private readonly ListView _list;
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 120 };

    private CopyEngine? _engine;
    private CancellationTokenSource? _cts;
    private Task<CopyResult>? _run;
    private long _lastBytes;
    private DateTime _lastSample = DateTime.UtcNow;
    private double _mbps;
    private DateTime _startedAt;
    private int _shownItems;
    private bool _autoScroll = true;
    private readonly Dictionary<string, ListViewItem> _activeRows = new(StringComparer.OrdinalIgnoreCase);
    private double _etaEma = -1;
    private int _stopMode; // 0 = nada, 1 = parada suave pedida, 2 = cancelamento imediato

    private sealed class Job
    {
        public required string[] Sources;
        public required string Dest;
        public bool Move, Verify, Overwrite, FromQueue;
        public string Status = "pendente";
    }

    private readonly List<Job> _queue = new();
    private Job? _current;
    private readonly ListBox _queueList;
    private readonly Panel _queuePanel;
    private readonly RowStyle _queueRow;

    public static MainForm FromArgs(string[] args)
    {
        var sources = new List<string>();
        bool move = false;
        string? dest = null;
        foreach (var a in args)
        {
            if (a.Equals("--move", StringComparison.OrdinalIgnoreCase)) move = true;
            else if (a.Equals("--copy", StringComparison.OrdinalIgnoreCase)) move = false;
            else if (a.StartsWith("--to=")) dest = a["--to=".Length..];
            else if (!a.StartsWith("--")) sources.Add(a);
        }
        return new MainForm(sources, move, dest);
    }

    public MainForm(IEnumerable<string> initialSources, bool preferMove, string? initialDest)
    {
        Text = "VeloCopy";
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Ui;
        MinimumSize = new Size(760, 540);
        Size = new Size(920, 640);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        KeyPreview = true;
        Icon = AppIcon();

        // ---- input panel ----
        var input = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(16, 10, 16, 6),
            ColumnCount = 2,
            RowCount = 5,
        };
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        input.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        input.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        input.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        input.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        input.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var lblSrc = Theme.Label("ORIGEM", Theme.Muted, Theme.Small);
        lblSrc.Margin = new Padding(0, 0, 0, 4);
        var lblDst = Theme.Label("DESTINO", Theme.Muted, Theme.Small);
        lblDst.Margin = new Padding(0, 2, 0, 4);

        _srcBox = Theme.TextBox(true);
        _srcBox.Dock = DockStyle.Fill;
        _srcBox.PlaceholderText = "Arraste arquivos ou pastas, ou use os botões…";
        _srcBox.Margin = new Padding(0, 0, 8, 4);

        _btnAddSource = Theme.Button("＋", false);
        _btnAddSource.Dock = DockStyle.Fill;
        _btnAddSource.Margin = new Padding(0, 0, 0, 4);
        _btnAddSource.Font = new Font("Segoe UI", 12f);
        _btnAddSource.Click += (_, _) => ShowSourceMenu();

        _dstBox = Theme.TextBox(false);
        _dstBox.Dock = DockStyle.Fill;
        _dstBox.PlaceholderText = "Escolha a pasta de destino…";
        _dstBox.Margin = new Padding(0, 0, 8, 4);

        _btnDest = Theme.Button("…", false);
        _btnDest.Dock = DockStyle.Fill;
        _btnDest.Margin = new Padding(0, 0, 0, 4);
        _btnDest.Click += (_, _) => BrowseDest();

        var buttons = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 8, 0, 0) };
        _btnCopy = Theme.Button("Copiar", true);
        _btnCopy.SetBounds(0, 0, 108, 32);
        _btnCopy.Click += (_, _) => Start(false);
        _btnMove = Theme.Button("Mover", false);
        _btnMove.SetBounds(114, 0, 108, 32);
        _btnMove.Click += (_, _) => Start(true);
        _btnCancel = Theme.Button("Cancelar", false);
        _btnCancel.SetBounds(228, 0, 92, 32);
        _btnCancel.Visible = false;
        _btnCancel.Click += (_, _) => CancelRun();
        _btnSkip = Theme.Button("Pular", false);
        _btnSkip.SetBounds(326, 0, 84, 32);
        _btnSkip.Visible = false;
        _btnSkip.Click += (_, _) => SkipCurrent();
        _btnQueue = Theme.Button("Fila", false);
        _btnQueue.SetBounds(416, 0, 84, 32);
        _btnQueue.Click += (_, _) => ShowQueueMenu();

        _chkOverwrite = Theme.Check("Sobrescrever");
        _chkOverwrite.Checked = _settings.Overwrite;
        _chkVerify = Theme.Check("Verificar");
        _chkVerify.Checked = _settings.Verify;
        _btnMenu = Theme.Button("⋯", false);
        _btnMenu.Size = new Size(34, 32);
        _btnMenu.Font = new Font("Segoe UI", 12f);
        _btnMenu.Click += (_, _) => ShowAppMenu();

        var rightFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        rightFlow.Controls.Add(_btnMenu);
        rightFlow.Controls.Add(_chkVerify);
        rightFlow.Controls.Add(_chkOverwrite);
        buttons.Controls.Add(rightFlow);
        buttons.Controls.Add(_btnCopy);
        buttons.Controls.Add(_btnMove);
        buttons.Controls.Add(_btnCancel);
        buttons.Controls.Add(_btnSkip);
        buttons.Controls.Add(_btnQueue);
        buttons.Layout += (_, _) => rightFlow.Location = new Point(buttons.Width - rightFlow.Width, 6);

        input.Controls.Add(lblSrc, 0, 0);
        input.SetColumnSpan(lblSrc, 2);
        input.Controls.Add(_srcBox, 0, 1);
        input.Controls.Add(_btnAddSource, 1, 1);
        input.Controls.Add(lblDst, 0, 2);
        input.SetColumnSpan(lblDst, 2);
        input.Controls.Add(_dstBox, 0, 3);
        input.Controls.Add(_btnDest, 1, 3);
        input.Controls.Add(buttons, 0, 4);
        input.SetColumnSpan(buttons, 2);

        // ---- progress panel ----
        var progress = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(16, 8, 16, 6),
            ColumnCount = 1,
            RowCount = 3,
        };
        progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        progress.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));

        _bar = new FlatProgressBar { Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 6) };
        _lblStatus = Theme.Label("Pronto.", Theme.Muted, Theme.Small);
        _lblActive = Theme.Label("", Theme.Text, Theme.Small);
        _lblActive.AutoSize = false;
        _lblActive.AutoEllipsis = true;
        _lblActive.Dock = DockStyle.Fill;
        progress.Controls.Add(_bar, 0, 0);
        progress.Controls.Add(_lblStatus, 0, 1);
        progress.Controls.Add(_lblActive, 0, 2);

        // ---- list ----
        var listPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(16, 0, 16, 8) };
        var header = new Panel { Dock = DockStyle.Top, Height = 24, BackColor = Theme.Bg };
        var hFile = HeaderLabel("ARQUIVO");
        var hSize = HeaderLabel("TAMANHO");
        var hSpeed = HeaderLabel("VELOCIDADE");
        var hTime = HeaderLabel("TEMPO");
        hSize.TextAlign = ContentAlignment.MiddleRight;
        hSpeed.TextAlign = ContentAlignment.MiddleRight;
        hTime.TextAlign = ContentAlignment.MiddleRight;
        header.Controls.AddRange(new Control[] { hFile, hSize, hSpeed, hTime });

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            HeaderStyle = ColumnHeaderStyle.None,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Ui,
            ShowItemToolTips = true,
        };
        _list.Columns.Add("Arquivo", 500);
        _list.Columns.Add("Tamanho", 90, HorizontalAlignment.Right);
        _list.Columns.Add("Vel.", 90, HorizontalAlignment.Right);
        _list.Columns.Add("Tempo", 80, HorizontalAlignment.Right);
        _list.MouseWheel += (_, _) => _autoScroll = false;
        _list.Resize += (_, _) => LayoutList(header, hFile, hSize, hSpeed, hTime);

        listPanel.Controls.Add(_list);
        listPanel.Controls.Add(header);

        // ---- status bar ----
        var status = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(16, 2, 16, 4) };
        _lblErrors = Theme.Label("v0.1", Theme.Muted, Theme.Small);
        _lblErrors.Dock = DockStyle.Left;
        _lblErrors.AutoSize = false;
        _lblErrors.Width = 500;
        status.Controls.Add(_lblErrors);

        // ---- queue ----
        _queuePanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(16, 0, 16, 4), Visible = false };
        var qHeader = Theme.Label("FILA", Theme.Muted, Theme.Small);
        qHeader.AutoSize = false;
        qHeader.Dock = DockStyle.Top;
        qHeader.Height = 20;
        _queueList = new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Ui,
            IntegralHeight = false,
        };
        var qMenu = new ContextMenuStrip();
        qMenu.Items.Add("Remover selecionado", null, (_, _) => RemoveSelectedQueueItem());
        qMenu.Items.Add("Iniciar fila", null, (_, _) => StartNext());
        qMenu.Items.Add("Limpar fila", null, (_, _) => { _queue.Clear(); RefreshQueue(); });
        _queueList.ContextMenuStrip = qMenu;
        _queuePanel.Controls.Add(_queueList);
        _queuePanel.Controls.Add(qHeader);

        // ---- root ----
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        _queueRow = root.RowStyles[2];
        root.Controls.Add(input, 0, 0);
        root.Controls.Add(progress, 0, 1);
        root.Controls.Add(_queuePanel, 0, 2);
        root.Controls.Add(listPanel, 0, 3);
        root.Controls.Add(status, 0, 4);
        Controls.Add(root);

        // ---- tray ----
        _tray = new NotifyIcon
        {
            Visible = true,
            Text = "VeloCopy",
            Icon = AppIcon(),
        };
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Abrir VeloCopy", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("Abrir pasta do destino", null, (_, _) => OpenDestFolder());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Sair", null, (_, _) => Close());
        _tray.ContextMenuStrip = trayMenu;
        _tray.DoubleClick += (_, _) => RestoreFromTray();

        _timer.Tick += (_, _) => OnTick();
        _btnMove.BackColor = preferMove ? Theme.Accent : Theme.Surface2;
        _btnMove.ForeColor = preferMove ? Color.White : Theme.Text;
        _btnCopy.BackColor = preferMove ? Theme.Surface2 : Theme.Accent;
        _btnCopy.ForeColor = preferMove ? Theme.Text : Color.White;

        if (initialDest is not null) _dstBox.Text = initialDest;
        AddSources(initialSources);

        Shown += (_, _) =>
        {
            if (_sources.Count > 0 && string.IsNullOrWhiteSpace(_dstBox.Text))
                BeginInvoke(BrowseDest);
        };
        FormClosing += OnClosing;

        WireDrop(this);
    }

    private static Label HeaderLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Height = 24,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Theme.Muted,
        Font = Theme.Small,
    };

    private void LayoutList(Panel header, Label hFile, Label hSize, Label hSpeed, Label hTime)
    {
        int width = _list.ClientSize.Width;
        int scrollbar = 22;
        int timeW = 80, speedW = 90, sizeW = 90;
        int right = width - scrollbar - 4;
        hTime.Bounds = new Rectangle(right - timeW, 0, timeW, 24);
        hSpeed.Bounds = new Rectangle(right - timeW - speedW, 0, speedW, 24);
        hSize.Bounds = new Rectangle(right - timeW - speedW - sizeW, 0, sizeW, 24);
        hFile.Bounds = new Rectangle(2, 0, Math.Max(60, hSize.Left - 10), 24);
        if (_list.Columns.Count < 4) return;
        _list.Columns[3].Width = timeW;
        _list.Columns[2].Width = speedW;
        _list.Columns[1].Width = sizeW;
        _list.Columns[0].Width = Math.Max(120, right - timeW - speedW - sizeW - 6);
    }

    private void WireDrop(Control c)
    {
        c.AllowDrop = true;
        c.DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        c.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] items) AddSources(items);
        };
        foreach (Control child in c.Controls) WireDrop(child);
    }

    private void AddSources(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            try
            {
                var full = Path.GetFullPath(p);
                if (!_sources.Contains(full, StringComparer.OrdinalIgnoreCase)) _sources.Add(full);
            }
            catch { }
        }
        RefreshSourceBox();
    }

    private void RefreshSourceBox()
    {
        _srcBox.Text = _sources.Count == 1 ? _sources[0] : string.Join("; ", _sources);
        _srcBox.SelectionStart = 0;
        _srcBox.SelectionLength = 0;
    }

    private void ShowSourceMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Adicionar arquivos…", null, (_, _) =>
        {
            using var od = new OpenFileDialog { Multiselect = true, Title = "Adicionar arquivos" };
            if (od.ShowDialog(this) == DialogResult.OK) AddSources(od.FileNames);
        });
        m.Items.Add("Adicionar pasta…", null, (_, _) =>
        {
            var p = FolderPicker.Pick(Handle);
            if (p is not null) AddSources(new[] { p });
        });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Limpar origens", null, (_, _) => { _sources.Clear(); RefreshSourceBox(); });
        m.Show(_btnAddSource, new Point(0, _btnAddSource.Height));
    }

    private void BrowseDest()
    {
        var p = FolderPicker.Pick(Handle, _dstBox.Text);
        if (p is not null) _dstBox.Text = p;
    }

    private void OpenDestFolder()
    {
        var dest = _dstBox.Text.Trim();
        if (Directory.Exists(dest))
            Process.Start(new ProcessStartInfo("explorer.exe", dest) { UseShellExecute = true });
    }

    private void ShowAppMenu()
    {
        var m = new ContextMenuStrip();
        bool installed = ShellIntegration.IsInstalled();
        m.Items.Add(installed ? "Remover menu de contexto do Explorer" : "Instalar menu de contexto do Explorer",
            null, (_, _) => ToggleIntegration());
        m.Items.Add("Abrir pasta do destino", null, (_, _) => OpenDestFolder());
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Sobre o VeloCopy", null, (_, _) => MessageBox.Show(this,
            "VeloCopy 0.1\nCópia e movimentação rápida de arquivos.\n\n" +
            "· I/O direto, sem cache do sistema\n· Leitura e escrita em paralelo\n· Streaming sem pré-análise\n· Mover no mesmo disco = instantâneo",
            "Sobre o VeloCopy", MessageBoxButtons.OK, MessageBoxIcon.Information));
        m.Show(_btnMenu, new Point(_btnMenu.Width - m.Width, _btnMenu.Height));
    }

    private void ToggleIntegration()
    {
        if (ShellIntegration.IsInstalled())
        {
            ShellIntegration.Uninstall();
            MessageBox.Show(this, "Integração removida.", "VeloCopy");
        }
        else
        {
            ShellIntegration.Install(Application.ExecutablePath);
            MessageBox.Show(this,
                "Integração instalada!\n\nNo Windows 11, os itens aparecem em \"Mostrar mais opções\"\n(menu clássico) do botão direito.\n\nTambém adicionei atalhos em \"Enviar para\"\n(aceita vários arquivos de uma vez).",
                "VeloCopy", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void Start(bool move)
    {
        if (_run is not null) return;
        if (!ValidateSetup(out var dest)) return;
        if (move && !ConfirmMove(dest)) return;
        RunJob(new Job
        {
            Sources = _sources.ToArray(),
            Dest = dest,
            Move = move,
            Verify = _chkVerify.Checked,
            Overwrite = _chkOverwrite.Checked,
            Status = "rodando",
        });
    }

    private bool ValidateSetup(out string dest)
    {
        dest = _dstBox.Text.Trim();
        if (_sources.Count == 0)
        {
            MessageBox.Show(this, "Adicione uma origem primeiro.", "VeloCopy");
            return false;
        }
        if (dest.Length == 0 || !Directory.Exists(dest))
        {
            MessageBox.Show(this, "Escolha uma pasta de destino válida.", "VeloCopy");
            return false;
        }
        return true;
    }

    private bool ConfirmMove(string dest)
    {
        var r = MessageBox.Show(this,
            $"Mover para:\n{dest}\n\nOs originais serão removidos após a cópia.",
            "Mover", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        return r == DialogResult.Yes;
    }

    private void RunJob(Job job)
    {
        if (_run is not null) return;
        _current = job;

        _settings.LastDest = job.Dest;
        _settings.Verify = job.Verify;
        _settings.Overwrite = job.Overwrite;
        _settings.Save();

        _engine = new CopyEngine();
        _cts = new CancellationTokenSource();
        _list.Items.Clear();
        _activeRows.Clear();
        _etaEma = -1;
        _shownItems = 0;
        _mbps = 0;
        _lastBytes = 0;
        _lastSample = DateTime.UtcNow;
        _startedAt = DateTime.UtcNow;
        _autoScroll = true;
        _bar.Indeterminate = true;
        _bar.Value = 0;
        _lblErrors.ForeColor = Theme.Muted;
        _lblErrors.Text = "Copiando…";
        SetRunning(true);
        _timer.Start();

        var opt = new EngineOptions
        {
            Move = job.Move,
            Verify = job.Verify,
            Overwrite = job.Overwrite,
            Workers = _settings.Workers,
            BufferMB = _settings.BufferMB,
        };
        var engine = _engine;
        var cts = _cts;
        var sources = job.Sources;
        var dest = job.Dest;
        _run = Task.Run(() => engine.RunAsync(sources, dest, opt, cts.Token));
        _ = _run.ContinueWith(t =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(() => OnRunFinished(t)); } catch (ObjectDisposedException) { }
        }, TaskScheduler.Default);
    }

    private void ShowQueueMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Adicionar à fila (copiar)", null, (_, _) => EnqueueCurrent(false));
        m.Items.Add("Adicionar à fila (mover)", null, (_, _) => EnqueueCurrent(true));
        m.Items.Add(new ToolStripSeparator());
        var start = m.Items.Add("Iniciar fila", null, (_, _) => StartNext());
        start.Enabled = _run is null && _queue.Count > 0;
        var clear = m.Items.Add("Limpar fila", null, (_, _) => { _queue.Clear(); RefreshQueue(); });
        clear.Enabled = _queue.Count > 0;
        m.Show(_btnQueue, new Point(0, _btnQueue.Height));
    }

    private void EnqueueCurrent(bool move)
    {
        if (!ValidateSetup(out var dest)) return;
        if (move && !ConfirmMove(dest)) return;
        _queue.Add(new Job
        {
            Sources = _sources.ToArray(),
            Dest = dest,
            Move = move,
            Verify = _chkVerify.Checked,
            Overwrite = _chkOverwrite.Checked,
            FromQueue = true,
            Status = "pendente",
        });
        RefreshQueue();
        if (_run is null) StartNext();
    }

    private void StartNext()
    {
        if (_run is not null || _queue.Count == 0) return;
        var j = _queue[0];
        j.Status = "rodando";
        RefreshQueue();
        RunJob(j);
    }

    private void RemoveSelectedQueueItem()
    {
        int i = _queueList.SelectedIndex;
        if (i < 0) return;
        if (_run is not null && i == 0) return;
        _queue.RemoveAt(i);
        RefreshQueue();
    }

    private void RefreshQueue()
    {
        _queueList.BeginUpdate();
        try
        {
            _queueList.Items.Clear();
            foreach (var j in _queue)
                _queueList.Items.Add($"{(j.Move ? "Mover" : "Copiar")} {j.Sources.Length} item(ns) → {j.Dest}   [{j.Status}]");
        }
        finally
        {
            _queueList.EndUpdate();
        }
        bool show = _queue.Count > 0;
        _queuePanel.Visible = show;
        _queueRow.Height = show ? 96 : 0;
    }

    private void CancelRun()
    {
        if (_cts is null || _run is null) return;

        // Já pedimos parada suave: segundo clique escala para parar agora.
        if (_stopMode == 1)
        {
            _cts.Cancel();
            _stopMode = 2;
            _btnCancel.Enabled = false;
            _btnCancel.Text = "Cancelando…";
            return;
        }
        if (_stopMode == 2) return;

        var r = MessageBox.Show(this,
            "Como parar?\n\n" +
            "SIM → terminar o arquivo atual e parar (recomendado)\n" +
            "NÃO → parar agora (o arquivo em andamento é descartado)\n" +
            "CANCELAR → continuar copiando",
            "Cancelar transferência", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return;

        if (r == DialogResult.Yes)
        {
            _engine?.RequestStop();
            _stopMode = 1;
            _btnCancel.Text = "Parar agora"; // continua clicável para escalar
        }
        else
        {
            _cts.Cancel();
            _stopMode = 2;
            _btnCancel.Enabled = false;
            _btnCancel.Text = "Cancelando…";
        }
    }

    private void SkipCurrent()
    {
        var engine = _engine;
        if (engine is null) return;
        string? target = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as string : null;
        target ??= engine.ActiveSnapshot().FirstOrDefault()?.Path;
        if (target is not null) engine.RequestSkip(target);
    }

    private void OnRunFinished(Task<CopyResult> t)
    {
        _timer.Stop();
        DrainDoneItems();
        string msg;
        bool err = false;
        if (t.IsFaulted)
        {
            err = true;
            msg = "Falhou: " + t.Exception?.GetBaseException().Message;
        }
        else
        {
            var r = t.Result;
            var secs = r.Elapsed.TotalSeconds;
            var avg = secs > 0 ? r.Bytes / 1048576.0 / secs : 0;
            if (r.Canceled) msg = $"Cancelado · {Fmt.Size(r.Bytes)} em {Fmt.Time(r.Elapsed)}";
            else if (r.Stopped) msg = $"Parado após o arquivo atual · {Fmt.Size(r.Bytes)} em {Fmt.Time(r.Elapsed)}";
            else msg = $"Concluído em {Fmt.Time(r.Elapsed)} · {Fmt.Size(r.Bytes)} · média {avg:0.0} MB/s · {r.Files + r.Renamed} itens";
            if (r.Skipped > 0) msg += $" · {r.Skipped} pulado(s)";
            if (r.Errors > 0)
            {
                err = true;
                msg += $" · {r.Errors} erro(s)";
            }
            if (!err && !r.Canceled && !r.Stopped) _bar.Value = 1;
        }
        _bar.Indeterminate = false;
        _lblStatus.Text = msg;
        _lblActive.Text = "";
        _lblErrors.ForeColor = err ? Theme.Red : Theme.Green;
        _lblErrors.Text = err ? "⚠ com erros" : "✓ concluído";
        _tray.BalloonTipTitle = err ? "VeloCopy — com erros" : "VeloCopy";
        _tray.BalloonTipText = msg;
        _tray.BalloonTipIcon = err ? ToolTipIcon.Warning : ToolTipIcon.Info;
        try { _tray.ShowBalloonTip(3000); } catch { }
        _tray.Text = "VeloCopy";
        SetRunning(false);
        _run = null;
        _engine = null;
        _cts?.Dispose();
        _cts = null;

        if (t.IsCompletedSuccessfully && t.Result.Canceled && t.Result.CreatedFiles.Count > 0)
        {
            var r = t.Result;
            var del = MessageBox.Show(this,
                "A transferência foi interrompida no meio de um arquivo.\n\n" +
                $"Apagar o que já foi copiado nesta rodada ({r.CreatedFiles.Count} arquivo(s))?\n\n" +
                "NÃO = mantém o que já foi copiado; rode de novo com \"Sobrescrever\" desmarcado para retomar de onde parou.",
                "Transferência cancelada", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (del == DialogResult.Yes)
            {
                CopyEngine.DeleteCreated(r.CreatedFiles, r.CreatedDirs);
                _lblErrors.Text = "parcial apagado";
            }
        }

        var finished = _current;
        bool stopQueue = t.IsFaulted || (t.IsCompletedSuccessfully && (t.Result.Canceled || t.Result.Stopped));
        if (finished is not null && finished.FromQueue && _queue.Count > 0 && ReferenceEquals(_queue[0], finished))
        {
            _queue.RemoveAt(0);
            RefreshQueue();
        }
        _current = null;
        if (_queue.Count > 0 && !stopQueue) BeginInvoke(StartNext);
    }

    private void SetRunning(bool running)
    {
        _btnCopy.Enabled = !running;
        _btnMove.Enabled = !running;
        _btnAddSource.Enabled = !running;
        _btnDest.Enabled = !running;
        _dstBox.ReadOnly = running;
        _btnCancel.Visible = running;
        _btnCancel.Enabled = running;
        _btnCancel.Text = "Cancelar";
        _btnSkip.Visible = running;
        _stopMode = 0;
    }

    private void OnTick()
    {
        _bar.Shimmer();
        var engine = _engine;
        if (engine is null) return;

        long b = engine.BytesDone;
        long disc = Math.Max(engine.BytesDiscovered, b);
        var now = DateTime.UtcNow;
        double dt = (now - _lastSample).TotalSeconds;
        if (dt >= 0.2)
        {
            double inst = (b - _lastBytes) / dt / 1048576.0;
            _mbps = _mbps <= 0 ? Math.Max(0, inst) : _mbps * 0.75 + Math.Max(0, inst) * 0.25;
            _lastSample = now;
            _lastBytes = b;
        }

        _bar.Indeterminate = disc == 0;
        if (disc > 0) _bar.Value = (double)b / disc;

        string eta = "";
        if (_mbps > 0.5 && disc > b)
        {
            double secs = (disc - b) / 1048576.0 / _mbps;
            _etaEma = _etaEma < 0 ? secs : _etaEma * 0.8 + secs * 0.2;
            eta = $" · restam ~{Fmt.Time(TimeSpan.FromSeconds(Math.Max(1, _etaEma)))}";
        }

        var elapsed = DateTime.UtcNow - _startedAt;
        _lblStatus.Text = $"{_mbps:0.0} MB/s · {Fmt.Size(b)} de {Fmt.Size(disc)}{eta} · " +
                          $"{engine.FilesDone + engine.Renamed} itens · {engine.DirsDone} pastas · {Fmt.Time(elapsed)}";

        var act = engine.ActiveSnapshot();
        _lblActive.Text = act.Length == 0 ? "" :
            string.Join("     ", act.Take(2).Select(a =>
                $"{Path.GetFileName(a.Path)}  {(a.Size > 0 ? $"{a.Done * 100 / a.Size:0}%" : "")}")) +
            (act.Length > 2 ? $"     (+{act.Length - 2})" : "");

        var trayText = $"VeloCopy · {_bar.Value * 100:0}% · {_mbps:0.0} MB/s";
        _tray.Text = trayText.Length > 63 ? trayText[..63] : trayText;

        DrainDoneItems();
        SyncActiveRows(act);
    }

    private void SyncActiveRows(ActiveFile[] act)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in act)
        {
            seen.Add(a.Path);
            if (!_activeRows.TryGetValue(a.Path, out var it))
            {
                it = new ListViewItem(Fmt.DisplayPath(a.Path)) { ForeColor = Theme.Accent, Tag = a.Path };
                it.SubItems.Add(Fmt.Size(a.Size));
                it.SubItems.Add(a.Size > 0 ? "0%" : "…");
                it.SubItems.Add("copiando");
                _list.Items.Insert(0, it);
                _activeRows[a.Path] = it;
            }
            else
            {
                it.SubItems[1].Text = Fmt.Size(a.Size);
                it.SubItems[2].Text = a.Size > 0 ? $"{a.Done * 100 / a.Size:0}%" : "…";
            }
        }
        foreach (var kv in _activeRows.Where(kv => !seen.Contains(kv.Key)).ToArray())
        {
            _activeRows.Remove(kv.Key);
            kv.Value.Remove();
        }
    }

    private void DrainDoneItems()
    {
        var engine = _engine;
        if (engine is null) return;
        _list.BeginUpdate();
        try
        {
            int added = 0;
            while (added < 200 && engine.TryDequeueEvent(out var e))
            {
                if (_shownItems >= 3000) continue;
                var it = new ListViewItem(Fmt.DisplayPath(e.Path))
                {
                    ForeColor = e.IsError ? Theme.Red : e.IsSkipped ? Theme.Muted : e.IsRename ? Theme.Green : Theme.Text,
                };
                it.SubItems.Add(e.Size > 0 ? Fmt.Size(e.Size) : "-");
                it.SubItems.Add(e.IsRename ? "inst." : e.IsSkipped ? "pulado" : e.MBps > 0 ? e.MBps.ToString("0.0") : "-");
                it.SubItems.Add(e.Elapsed.TotalSeconds > 0.05 ? e.Elapsed.TotalSeconds.ToString("0.0") + "s" : "-");
                if (e.IsError && e.Error is not null) it.ToolTipText = e.Error;
                _list.Items.Add(it);
                added++;
                _shownItems++;
            }
        }
        finally
        {
            _list.EndUpdate();
        }
        if (_autoScroll && _list.Items.Count > 0)
            _list.EnsureVisible(_list.Items.Count - 1);
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized)
        {
            Hide();
            ShowInTaskbar = false;
        }
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (_run is not null && !_run.IsCompleted)
        {
            var r = MessageBox.Show(this, "Uma transferência está em andamento. Cancelar e sair?",
                "VeloCopy", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            _cts?.Cancel();
        }
        _tray.Visible = false;
        _tray.Dispose();
    }

    private static Icon AppIcon()
    {
        try
        {
            var i = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (i != null) return i;
        }
        catch { }
        return SystemIcons.Application;
    }
}
