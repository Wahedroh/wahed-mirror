using System.ComponentModel;
using System.Diagnostics;
using WahedMirror.Core;

namespace WahedMirror.App;

sealed class MainForm : Form
{
    static readonly (string Label, MirrorResolution Value)[] Resolutions =
    [
        ("720p (1280x720)", MirrorResolution.R720),
        ("1080p (1920x1080)", MirrorResolution.R1080),
        ("เต็มจอไอแพด (2160x1620)", MirrorResolution.IPadNative),
    ];

    readonly string _exePath = Path.Combine(AppContext.BaseDirectory, "uxplay", "bin", "uxplay.exe");
    readonly string _settingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");
    readonly LogBuffer _log = new();
    readonly UxPlayProcess _uxplay;

    readonly TextBox _name = new() { MaxLength = MirrorSettings.MaxNameBytes, BorderStyle = BorderStyle.FixedSingle, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    readonly ComboBox _resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    readonly ComboBox _fps = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 90 };
    readonly CheckBox _lowLatency = new() { Text = "โหมดหน่วงต่ำ", AutoSize = true, ForeColor = Theme.Navy, Margin = new Padding(0, 4, 18, 0) };
    readonly CheckBox _audio = new() { Text = "เสียง", AutoSize = true, ForeColor = Theme.Navy, Margin = new Padding(0, 4, 0, 0) };
    readonly PillButton _start = new() { Text = "▶  เริ่ม", Width = 132, Height = 42, Fill = Theme.Yellow, TextColor = Theme.NavyDark, Margin = new Padding(0, 0, 10, 0) };
    readonly PillButton _stop = new() { Text = "■  หยุด", Width = 112, Height = 42, Fill = Theme.Navy, TextColor = Color.White, Enabled = false, Margin = new Padding(0, 0, 10, 0) };
    readonly PillButton _fullscreen = new() { Text = "⛶  เต็มจอ", Width = 136, Height = 42, Fill = Theme.Blue, TextColor = Color.White, Enabled = false, Margin = new Padding(0, 0, 10, 0) };
    readonly MirrorWindow _mirror = new();
    const int HotkeyEsc = 0x5741;
    bool _escRegistered;
    readonly PillButton _firewall = new() { Text = "อนุญาต Firewall", Width = 150, Height = 42, Fill = Color.White, TextColor = Theme.Navy, Outline = Theme.Line, Margin = Padding.Empty };
    readonly StatusChip _status = new() { Dock = DockStyle.Top, Height = 34 };
    readonly TextBox _logBox = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.NavyDark, ForeColor = ColorTranslator.FromHtml("#d7e4f5"), Font = Theme.Mono(9f) };
    readonly System.Windows.Forms.Timer _logTimer = new() { Interval = 500 };
    int _shownLogCount = -1;
    string? _shownLastLine;
    bool _closing;

    public MainForm()
    {
        Text = "Wahed Mirror";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = Theme.Body(10f);
        BackColor = Theme.Paper;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(630, 620);
        MinimumSize = new Size(560, 560);

        _uxplay = new UxPlayProcess(_exePath, _log);
        int stale = UxPlayProcess.KillStale(_exePath);
        if (stale > 0) _log.Add($"ปิด uxplay ที่ค้างอยู่ {stale} ตัว");
        _uxplay.Exited += code =>
        {
            if (_closing || !IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(new Action(() => OnUxPlayExited(code))); }
            catch (InvalidOperationException) { /* window is closing */ }
        };

        foreach (var r in Resolutions) _resolution.Items.Add(r.Label);
        _fps.Items.AddRange(new object[] { "30", "60" });

        // settings card
        var form = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, BackColor = Color.White };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(form, "ชื่อเครื่อง", _name);
        AddRow(form, "ความละเอียด", _resolution);
        AddRow(form, "FPS", _fps);
        var toggles = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(3, 6, 3, 0), BackColor = Color.White, WrapContents = false };
        toggles.Controls.AddRange(new Control[] { _lowLatency, _audio });
        AddRow(form, "", toggles);
        var settingsCard = new Card { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(18, 14, 18, 14) };
        settingsCard.Controls.Add(form);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false, BackColor = Theme.Paper };
        buttons.Controls.AddRange(new Control[] { _start, _stop, _fullscreen, _firewall });

        // log card (dark navy)
        var logTitle = new Label { Text = "บันทึกการทำงาน", Dock = DockStyle.Top, Height = 26, ForeColor = ColorTranslator.FromHtml("#9db4d3"), BackColor = Theme.NavyDark, Font = Theme.Body(9f, FontStyle.Bold) };
        var logCard = new Card { Dock = DockStyle.Fill, Fill = Theme.NavyDark, Border = Theme.NavyDark, Padding = new Padding(16, 10, 10, 12) };
        logCard.Controls.Add(_logBox);
        logCard.Controls.Add(logTitle);

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 20), BackColor = Theme.Paper };
        body.Controls.Add(logCard);                                   // fill (docked last)
        body.Controls.Add(Spacer(12));
        body.Controls.Add(_status);
        body.Controls.Add(Spacer(12));
        body.Controls.Add(buttons);
        body.Controls.Add(Spacer(16));
        body.Controls.Add(settingsCard);                              // top-most

        Controls.Add(body);
        Controls.Add(new HeaderBar { Text = "Wahed Mirror", Subtitle = "สะท้อนจอไอแพดผ่าน WiFi → OBS" });

        _start.Click += (_, _) => StartMirror();
        _stop.Click += (_, _) => _uxplay.Stop();
        _firewall.Click += (_, _) => AllowFirewall();
        _fullscreen.Click += (_, _) => ToggleFullscreen();
        _logTimer.Tick += (_, _) =>
        {
            RefreshLog();
            if (_mirror.IsStale) { _mirror.Forget(); UpdateFullscreenUi(); }   // iPad disconnected / window replaced
        };

        LoadSettings();
        SetRunning(false);
        if (!File.Exists(_exePath))
        {
            _start.Enabled = false;
            _firewall.Enabled = false;
            _status.Set("ไม่พบ uxplay.exe", Theme.Red);
        }
        _logTimer.Start();
    }

    static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Muted, Margin = new Padding(0, 9, 18, 6) });
        c.Margin = new Padding(0, 6, 0, 6);
        t.Controls.Add(c);
    }

    static Control Spacer(int height) => new Panel { Dock = DockStyle.Top, Height = height, BackColor = Theme.Paper };

    void LoadSettings()
    {
        var s = SettingsStore.Load(_settingsPath);
        _name.Text = s.ServerName;
        _resolution.SelectedIndex = Array.FindIndex(Resolutions, r => r.Value == s.Resolution);
        _fps.SelectedItem = s.Fps.ToString();
        _lowLatency.Checked = s.LowLatency;
        _audio.Checked = s.Audio;
    }

    MirrorSettings ReadSettings() => new MirrorSettings(
        _name.Text,
        Resolutions[Math.Max(0, _resolution.SelectedIndex)].Value,
        _fps.SelectedItem as string == "60" ? 60 : 30,
        _lowLatency.Checked,
        _audio.Checked).Normalize();

    void StartMirror()
    {
        var s = ReadSettings();
        _name.Text = s.ServerName;
        try { SettingsStore.Save(_settingsPath, s); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _log.Add("บันทึกค่าไม่ได้: " + ex.Message); }

        try
        {
            _uxplay.Start(s);
            SetRunning(true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _log.Add("เริ่ม uxplay ไม่ได้: " + ex.Message);
            SetRunning(false);
            MessageBox.Show(this, "เริ่ม uxplay ไม่ได้\r\n" + ex.Message, "Wahed Mirror", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void OnUxPlayExited(int code)
    {
        if (_closing || IsDisposed) return;
        SetRunning(false);
        RefreshLog();
        if (!_uxplay.StopRequested)
        {
            _status.Set($"uxplay หยุดทำงาน (รหัส {code})", Theme.Red);
            MessageBox.Show(this, $"uxplay หยุดทำงาน (รหัส {code})\r\n\r\n{_log.Tail(10)}", "Wahed Mirror", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void SetRunning(bool running)
    {
        _start.Enabled = !running && File.Exists(_exePath);
        _stop.Enabled = running;
        _fullscreen.Enabled = running;
        if (!running) { _mirror.Forget(); UpdateFullscreenUi(); }
        foreach (Control c in new Control[] { _name, _resolution, _fps, _lowLatency, _audio }) c.Enabled = !running;
        if (running) _status.Set("กำลังรอไอแพด… (ศูนย์ควบคุม → การสะท้อนหน้าจอ)", Theme.Green);
        else _status.Set("หยุดแล้ว", Theme.Muted);
    }

    void RefreshLog()
    {
        var lines = _log.Lines;
        string? last = lines.Count > 0 ? lines[^1] : null;
        if (lines.Count == _shownLogCount && last == _shownLastLine) return;
        _shownLogCount = lines.Count;
        _shownLastLine = last;
        _logBox.Text = string.Join("\r\n", lines);
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }

    void AllowFirewall()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh", FirewallCommand.NetshArgs(_exePath))
            {
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            p?.WaitForExit(15000);
            bool ok = p is { HasExited: true, ExitCode: 0 };
            MessageBox.Show(this, ok ? "อนุญาต Firewall แล้ว" : "เพิ่มกฎ Firewall ไม่สำเร็จ", "Wahed Mirror",
                MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            MessageBox.Show(this, "ยกเลิกแล้ว", "Wahed Mirror", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    void ToggleFullscreen()
    {
        if (_uxplay.ProcessId is not int pid || !_uxplay.IsRunning) return;
        if (!_mirror.Toggle(pid))
        {
            _status.Set("ยังไม่มีภาพจากไอแพด — กดสะท้อนหน้าจอที่ไอแพดก่อน", Theme.Orange);
            return;
        }
        UpdateFullscreenUi();
    }

    void UpdateFullscreenUi()
    {
        _fullscreen.Text = _mirror.IsFullscreen ? "ออกจากเต็มจอ" : "⛶  เต็มจอ";
        _fullscreen.Invalidate();
        // Esc leaves fullscreen; the key is only taken while the picture is fullscreen
        if (_mirror.IsFullscreen && !_escRegistered) _escRegistered = RegisterHotKey(Handle, HotkeyEsc, 0, 0x1B);
        else if (!_mirror.IsFullscreen && _escRegistered) { UnregisterHotKey(Handle, HotkeyEsc); _escRegistered = false; }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_HOTKEY = 0x0312;
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyEsc)
        {
            _mirror.Restore();
            UpdateFullscreenUi();
            return;
        }
        base.WndProc(ref m);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _mirror.Restore();
        if (_escRegistered) { UnregisterHotKey(Handle, HotkeyEsc); _escRegistered = false; }
        _closing = true;
        _logTimer.Stop();
        _uxplay.Dispose();
        base.OnFormClosing(e);
    }
}
