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

    readonly TextBox _name = new() { Width = 260, MaxLength = MirrorSettings.MaxNameBytes };
    readonly ComboBox _resolution = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly ComboBox _fps = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
    readonly CheckBox _lowLatency = new() { Text = "โหมดหน่วงต่ำ", AutoSize = true };
    readonly CheckBox _audio = new() { Text = "เสียง", AutoSize = true };
    readonly Button _start = new() { Text = "เริ่ม", Width = 120, Height = 36 };
    readonly Button _stop = new() { Text = "หยุด", Width = 120, Height = 36, Enabled = false };
    readonly Button _firewall = new() { Text = "อนุญาต Firewall", Width = 140, Height = 36 };
    readonly Label _status = new() { AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 11f, FontStyle.Bold) };
    readonly TextBox _logBox = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font(FontFamily.GenericMonospace, 9f) };
    readonly System.Windows.Forms.Timer _logTimer = new() { Interval = 500 };
    int _shownLogCount = -1;
    string? _shownLastLine;
    bool _closing;

    public MainForm()
    {
        Text = "Wahed Mirror";
        Font = new Font("Tahoma", 10f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 520);
        MinimumSize = new Size(560, 420);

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

        var form = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(form, "ชื่อเครื่อง", _name);
        AddRow(form, "ความละเอียด", _resolution);
        AddRow(form, "FPS", _fps);
        var toggles = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        toggles.Controls.AddRange(new Control[] { _lowLatency, _audio });
        AddRow(form, "", toggles);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12, 0, 12, 0) };
        buttons.Controls.AddRange(new Control[] { _start, _stop, _firewall });

        var statusRow = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(16, 8, 12, 0) };
        statusRow.Controls.Add(_status);

        var logGroup = new GroupBox { Text = "บันทึกการทำงาน", Dock = DockStyle.Fill, Padding = new Padding(8) };
        logGroup.Controls.Add(_logBox);

        Controls.Add(logGroup);
        Controls.Add(statusRow);
        Controls.Add(buttons);
        Controls.Add(form);

        _start.Click += (_, _) => StartMirror();
        _stop.Click += (_, _) => _uxplay.Stop();
        _firewall.Click += (_, _) => AllowFirewall();
        _logTimer.Tick += (_, _) => RefreshLog();

        LoadSettings();
        SetRunning(false);
        if (!File.Exists(_exePath))
        {
            _start.Enabled = false;
            _firewall.Enabled = false;
            _status.Text = "ไม่พบ uxplay.exe";
            _status.ForeColor = Color.Firebrick;
        }
        _logTimer.Start();
    }

    static void AddRow(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 12, 3) });
        t.Controls.Add(c);
    }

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
            _status.Text = $"uxplay หยุดทำงาน (รหัส {code})";
            _status.ForeColor = Color.Firebrick;
            MessageBox.Show(this, $"uxplay หยุดทำงาน (รหัส {code})\r\n\r\n{_log.Tail(10)}", "Wahed Mirror", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void SetRunning(bool running)
    {
        _start.Enabled = !running && File.Exists(_exePath);
        _stop.Enabled = running;
        foreach (Control c in new Control[] { _name, _resolution, _fps, _lowLatency, _audio }) c.Enabled = !running;
        _status.Text = running ? "กำลังรอไอแพด… (ศูนย์ควบคุม → การสะท้อนหน้าจอ)" : "หยุดแล้ว";
        _status.ForeColor = running ? Color.ForestGreen : SystemColors.ControlText;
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

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _closing = true;
        _logTimer.Stop();
        _uxplay.Dispose();
        base.OnFormClosing(e);
    }
}
